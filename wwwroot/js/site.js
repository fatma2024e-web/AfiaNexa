// MediLink UI helpers: loading feedback, confirmations, quick phrases, QR image decoding, and copy links
document.addEventListener("DOMContentLoaded", () => {
    const isArabic = (document.documentElement.lang || "ar").toLowerCase().startsWith("ar");

    document.querySelectorAll("form[data-loading-form]").forEach((form) => {
        form.addEventListener("submit", () => {
            if (typeof form.checkValidity === "function" && !form.checkValidity()) {
                return;
            }
            const submitBtn = form.querySelector("button[type='submit']");
            if (submitBtn && !submitBtn.disabled) {
                submitBtn.dataset.originalText = submitBtn.innerHTML;
                submitBtn.disabled = true;
                const label = isArabic ? "جاري التنفيذ..." : "Processing...";
                submitBtn.innerHTML =
                    `<span class="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>${label}`;
            }
        });
    });

    document.querySelectorAll("[data-confirm]").forEach((el) => {
        el.addEventListener("click", (event) => {
            const msg = el.getAttribute("data-confirm");
            if (msg && !window.confirm(msg)) {
                event.preventDefault();
            }
        });
    });

    // Quick clinical phrase chips for clinician text fields
    document.querySelectorAll("[data-insert-target]").forEach((btn) => {
        btn.addEventListener("click", () => {
            const targetId = btn.getAttribute("data-insert-target");
            const text = btn.getAttribute("data-insert-text");
            const target = targetId ? document.getElementById(targetId) : null;
            if (!target || !text) return;

            const current = target.value.trim();
            target.value = current.length === 0 ? text : `${current}\n${text}`;
            target.focus();
        });
    });

    // Copy the patient's emergency lookup link from the read-only portal
    document.querySelectorAll("[data-copy-target]").forEach((button) => {
        button.addEventListener("click", async () => {
            const target = document.getElementById(button.getAttribute("data-copy-target"));
            if (!target) return;
            target.focus();
            target.select();
            try {
                if (navigator.clipboard && window.isSecureContext) {
                    await navigator.clipboard.writeText(target.value);
                } else if (!document.execCommand("copy")) {
                    throw new Error("Clipboard unavailable");
                }
                const original = button.textContent;
                button.textContent = isArabic ? "تم النسخ" : "Copied";
                window.setTimeout(() => { button.textContent = original; }, 1800);
            } catch {
                window.alert(isArabic
                    ? "حددي الرابط وانسخيه يدويًا باستخدام Ctrl+C."
                    : "Select the link and copy it manually with Ctrl+C.");
            }
        });
    });

    // Decode a selected QR image locally in the browser; the image is never uploaded.
    const qrImageInput = document.getElementById("qrImageFile");
    const qrImageStatus = document.getElementById("qrImageStatus");
    const qrInput = document.getElementById("QrInput");
    const qrForm = document.getElementById("qrLookupForm");
    if (qrImageInput && qrImageStatus) {
        qrImageInput.addEventListener("change", async () => {
            const file = qrImageInput.files && qrImageInput.files[0];
            if (!file) return;
            if (!("BarcodeDetector" in window) || typeof createImageBitmap !== "function") {
                qrImageStatus.textContent = isArabic
                    ? "قراءة الصور غير مدعومة في هذا المتصفح. استخدمي Chrome أو Edge حديثًا، أو الصقي رابط QR يدويًا."
                    : "Image decoding is unsupported in this browser. Use a recent Chrome or Edge, or paste the QR link manually.";
                return;
            }

            qrImageStatus.textContent = isArabic ? "جاري قراءة صورة QR..." : "Reading QR image...";
            let bitmap;
            try {
                bitmap = await createImageBitmap(file);
                const detector = new window.BarcodeDetector({ formats: ["qr_code"] });
                const codes = await detector.detect(bitmap);
                if (!codes || codes.length === 0 || !codes[0].rawValue) {
                    qrImageStatus.textContent = isArabic
                        ? "لم يتم العثور على رمز QR واضح في الصورة. جرّبي صورة أوضح أو الصقي الرابط يدويًا."
                        : "No readable QR code was found. Try a clearer image or paste the link manually.";
                    return;
                }

                if (qrInput) qrInput.value = codes[0].rawValue;
                qrImageStatus.textContent = isArabic ? "تمت قراءة الرمز، جاري فتح سجل الطوارئ..." : "QR read; opening emergency record...";
                if (qrForm && typeof qrForm.requestSubmit === "function") qrForm.requestSubmit();
                else if (qrForm) qrForm.submit();
            } catch {
                qrImageStatus.textContent = isArabic
                    ? "تعذرت قراءة الصورة. تأكدي أنها صورة QR واضحة بصيغة PNG أو JPG."
                    : "Could not read this image. Use a clear QR image in PNG or JPG format.";
            } finally {
                if (bitmap && typeof bitmap.close === "function") bitmap.close();
            }
        });
    }

    initMediLinkHelpChats(isArabic);
});

function initMediLinkHelpChats(isArabic) {
    const containers = Array.from(document.querySelectorAll("[data-help-chat]"));
    if (containers.length === 0) return;

    const userKey = containers[0].getAttribute("data-help-user") || "authenticated";
    const storageKey = `medilink.help.history.${userKey}`;
    let conversation = loadHelpHistory(storageKey);

    function loadHelpHistory(key) {
        try {
            const raw = window.sessionStorage.getItem(key);
            const parsed = raw ? JSON.parse(raw) : [];
            return Array.isArray(parsed)
                ? parsed.filter((m) => m && (m.role === "user" || m.role === "assistant") && typeof m.content === "string")
                : [];
        } catch {
            return [];
        }
    }

    function saveHelpHistory(key, items) {
        try {
            window.sessionStorage.setItem(key, JSON.stringify(items.slice(-24)));
        } catch {
            // Ignore storage quota errors
        }
    }

    function renderAll() {
        containers.forEach((root) => renderContainer(root));
    }

    function renderContainer(root) {
        const listEl = root.querySelector("[data-help-messages]");
        const emptyEl = root.querySelector("[data-help-empty]");
        if (!listEl) return;

        listEl.querySelectorAll(".ml-chat-msg").forEach((node) => node.remove());

        if (conversation.length === 0) {
            if (emptyEl) emptyEl.classList.remove("d-none");
            return;
        }

        if (emptyEl) emptyEl.classList.add("d-none");
        conversation.forEach((msg) => {
            const wrapper = document.createElement("div");
            wrapper.className = `ml-chat-msg ${msg.role === "user" ? "ml-chat-msg-user" : "ml-chat-msg-assistant"}`;

            const meta = document.createElement("div");
            meta.className = "ml-chat-meta d-flex align-items-center gap-2 flex-wrap";
            if (msg.role === "user") {
                meta.textContent = isArabic ? "أنت" : "You";
            } else {
                const nameSpan = document.createElement("span");
                nameSpan.textContent = isArabic ? "مساعد ميدي لينك" : "MediLink AI";
                meta.appendChild(nameSpan);

                if (msg.mode === "operational") {
                    const badge = document.createElement("span");
                    badge.className = "badge bg-success-subtle text-success border border-success-subtle";
                    badge.textContent = isArabic ? "بيانات حية من النظام" : "Live System Data";
                    meta.appendChild(badge);
                    if (msg.retrievedAtUtc) {
                        const timeSpan = document.createElement("span");
                        timeSpan.className = "ltr-inline text-muted fw-normal";
                        timeSpan.textContent = msg.retrievedAtUtc;
                        meta.appendChild(timeSpan);
                    }
                } else if (msg.mode === "knowledge") {
                    const badge = document.createElement("span");
                    badge.className = "badge bg-info-subtle text-info-emphasis border border-info-subtle";
                    badge.textContent = isArabic ? "دليل التوثيق" : "Documentation Guide";
                    meta.appendChild(badge);
                }
            }

            const bubble = document.createElement("div");
            bubble.className = "ml-chat-bubble";
            bubble.setAttribute("dir", "auto");
            bubble.textContent = msg.content;

            wrapper.appendChild(meta);
            wrapper.appendChild(bubble);

            if (msg.role === "assistant" && Array.isArray(msg.records) && msg.records.length > 0) {
                const list = document.createElement("div");
                list.className = "ml-chat-records mt-2";
                msg.records.forEach((rec) => {
                    const card = document.createElement("div");
                    card.className = "ml-chat-record-card";

                    const top = document.createElement("div");
                    top.className = "d-flex justify-content-between align-items-center gap-2 flex-wrap";
                    const titleEl = document.createElement("strong");
                    titleEl.className = "small ltr-inline";
                    titleEl.textContent = rec.title || "";
                    top.appendChild(titleEl);

                    if (rec.status) {
                        const st = document.createElement("span");
                        st.className = "badge bg-secondary";
                        st.textContent = rec.status;
                        top.appendChild(st);
                    }
                    card.appendChild(top);

                    if (rec.subtitle) {
                        const sub = document.createElement("div");
                        sub.className = "small text-muted mt-1 ltr-inline";
                        sub.textContent = rec.subtitle;
                        card.appendChild(sub);
                    }

                    if (rec.url) {
                        const linkWrap = document.createElement("div");
                        linkWrap.className = "mt-1";
                        const link = document.createElement("a");
                        link.href = rec.url;
                        link.className = "btn btn-link btn-sm p-0 text-decoration-none";
                        link.textContent = isArabic ? "فتح السجل في ميدي لينك ←" : "Open record →";
                        linkWrap.appendChild(link);
                        card.appendChild(linkWrap);
                    }

                    list.appendChild(card);
                });
                wrapper.appendChild(list);
            }

            listEl.appendChild(wrapper);
        });

        listEl.scrollTop = listEl.scrollHeight;
    }

    function setLoading(loading) {
        containers.forEach((root) => {
            const loadingEl = root.querySelector("[data-help-loading]");
            const inputEl = root.querySelector("[data-help-input]");
            const submitEl = root.querySelector("[data-help-submit]");
            if (loadingEl) loadingEl.classList.toggle("d-none", !loading);
            if (inputEl) inputEl.disabled = loading;
            if (submitEl) submitEl.disabled = loading;
        });
    }

    function setError(message) {
        containers.forEach((root) => {
            const errorEl = root.querySelector("[data-help-error]");
            if (!errorEl) return;
            if (!message) {
                errorEl.textContent = "";
                errorEl.classList.add("d-none");
            } else {
                errorEl.textContent = message;
                errorEl.classList.remove("d-none");
            }
        });
    }

    async function sendQuestion(root, questionText) {
        const clean = (questionText || "").trim();
        if (!clean) return;

        const endpoint = root.getAttribute("data-help-endpoint") || "/Help?handler=Ask";
        const tokenInput = root.querySelector("input[name='__RequestVerificationToken']");
        const token = tokenInput ? tokenInput.value : "";

        const historyBeforeSend = conversation.slice(-6).map((m) => ({
            role: m.role,
            content: m.content
        }));

        conversation.push({ role: "user", content: clean });
        saveHelpHistory(storageKey, conversation);
        setError(null);
        renderAll();
        setLoading(true);

        try {
            const response = await fetch(endpoint, {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": token
                },
                body: JSON.stringify({
                    question: clean,
                    history: historyBeforeSend
                })
            });

            let payload = null;
            try {
                payload = await response.json();
            } catch {
                payload = null;
            }

            if (!response.ok) {
                const readableError = (payload && payload.message)
                    ? payload.message
                    : (isArabic
                        ? "خدمة المساعد الذكي غير متاحة حالياً. يرجى المحاولة مرة أخرى."
                        : "The AI Help Assistant is currently unavailable. Please try again.");
                setError(readableError);
                return;
            }

            const answer = (payload && typeof payload.answer === "string" && payload.answer.trim())
                ? payload.answer.trim()
                : "I don't have enough information to answer that.";

            conversation.push({
                role: "assistant",
                content: answer,
                mode: (payload && payload.mode) ? payload.mode : "knowledge",
                retrievedAtUtc: (payload && payload.retrievedAtUtc) ? payload.retrievedAtUtc : null,
                records: (payload && Array.isArray(payload.records)) ? payload.records : []
            });
            saveHelpHistory(storageKey, conversation);
            renderAll();
        } catch {
            setError(isArabic
                ? "تعذر الاتصال بالخادم. تحقق من تشغيل التطبيق ثم أعد المحاولة."
                : "Could not reach the server. Check that the application is running and try again.");
        } finally {
            setLoading(false);
            const inputEl = root.querySelector("[data-help-input]");
            if (inputEl) inputEl.focus();
        }
    }

    containers.forEach((root) => {
        const form = root.querySelector("[data-help-form]");
        const input = root.querySelector("[data-help-input]");
        const clearBtn = root.querySelector("[data-help-clear]");

        if (form && input) {
            form.addEventListener("submit", async (event) => {
                event.preventDefault();
                const text = input.value.trim();
                if (!text) return;
                input.value = "";
                await sendQuestion(root, text);
            });
        }

        if (clearBtn) {
            clearBtn.addEventListener("click", () => {
                conversation = [];
                saveHelpHistory(storageKey, conversation);
                setError(null);
                renderAll();
            });
        }

        root.querySelectorAll("[data-help-chip]").forEach((chip) => {
            chip.addEventListener("click", async () => {
                const prompt = chip.getAttribute("data-help-chip");
                if (!prompt) return;
                await sendQuestion(root, prompt);
            });
        });
    });

    const offcanvasEl = document.getElementById("helpAssistantDrawer");
    if (offcanvasEl) {
        offcanvasEl.addEventListener("shown.bs.offcanvas", () => {
            renderAll();
            const input = offcanvasEl.querySelector("[data-help-input]");
            if (input) input.focus();
        });
    }

    renderAll();
}
