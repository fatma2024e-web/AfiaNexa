using System.Text.RegularExpressions;
using MediLink.Models;

namespace MediLink.Services;

public record SuggestedAllergyItem(string Allergen, string Reaction, AllergySeverity Severity, bool NeedsVerification);
public record SuggestedConditionItem(string ConditionName, ConditionStatus Status, string Notes, bool NeedsVerification);
public record SuggestedMedicationItem(string MedicationName, string Dosage, string Frequency, bool NeedsVerification);
public record SuggestedSurgeryItem(string ProcedureName, int? SurgeryYear, string Notes, bool NeedsVerification);

public record ClinicalEntryParseResult(
    bool IsPrototypeMock,
    string Disclaimer,
    List<SuggestedAllergyItem> Allergies,
    List<SuggestedConditionItem> Conditions,
    List<SuggestedMedicationItem> Medications,
    List<SuggestedSurgeryItem> Surgeries,
    List<string> Warnings);

public record MedicalHistorySummaryResult(
    bool IsPrototypeMock,
    string Disclaimer,
    string PatientReference,
    string BloodTypeSummary,
    string AllergiesSummary,
    string ConditionsSummary,
    string MedicationsSummary,
    string SurgeriesSummary,
    string RecentEncountersSummary,
    List<string> MissingOrVerifyFlags);

public record EmergencyFastSummaryResult(
    bool IsPrototypeMock,
    string Disclaimer,
    string PatientReference,
    string AllergiesLine,
    string ConditionsLine,
    string MedicationsLine,
    List<string> VerifyFlags);

public record ReferralSuggestionResult(
    bool IsPrototypeMock,
    string Disclaimer,
    Guid? SuggestedHospitalId,
    string? SuggestedHospitalName,
    string? SuggestedSpecialty,
    List<string> Reasons,
    bool HasMatch);

public partial class AssistiveAiService
{
    public const string PrototypeDisclaimer =
        "Assistive Prototype Tool (Local Deterministic Engine — No external AI provider). " +
        "Does not diagnose or recommend treatment. Clinician review and explicit approval are required.";

    public static string GetDisclaimer(bool isArabic) => isArabic
        ? "أداة ذكاء اصطناعي مساعدة تجريبية (محلية بدون إرسال بيانات للخارج). لا تُشخّص المرضى ولا توصي بعلاج؛ يلزم مراجعة وموافقة الطبيب/الممرض قبل الحفظ."
        : PrototypeDisclaimer;

    private static readonly (string Canonical, string[] Aliases)[] KnownAllergens =
    [
        ("Penicillin", ["Penicillin", "بنسلين", "البنسلين"]),
        ("Amoxicillin", ["Amoxicillin", "أموكسيسيلين"]),
        ("Sulfa", ["Sulfa", "Sulfonamides", "سلفا", "السلفا"]),
        ("Aspirin", ["Aspirin", "أسبرين", "الأسبرين"]),
        ("Ibuprofen", ["Ibuprofen", "إيبوبروفين", "بروفين"]),
        ("NSAIDs", ["NSAIDs", "مسكنات"]),
        ("Latex", ["Latex", "لاتكس"]),
        ("Peanuts", ["Peanuts", "فول سوداني"]),
        ("Shellfish", ["Shellfish", "مأكولات بحرية"]),
        ("Contrast Dye", ["Contrast Dye", "صبغة الأشعة", "صبغة"]),
        ("Iodine", ["Iodine", "يود"]),
        ("Codeine", ["Codeine", "كوديين"]),
        ("Morphine", ["Morphine", "مورفين"])
    ];

    private static readonly (string Canonical, string[] Aliases)[] KnownConditions =
    [
        ("Type 2 Diabetes", ["Type 2 Diabetes", "السكري النوع الثاني", "سكر النوع الثاني", "مرض السكري"]),
        ("Type 1 Diabetes", ["Type 1 Diabetes", "السكري النوع الأول", "سكر النوع الأول"]),
        ("Diabetes", ["Diabetes", "السكري", "سكر"]),
        ("Hypertension", ["Hypertension", "ارتفاع ضغط الدم", "ضغط الدم", "الضغط"]),
        ("Asthma", ["Asthma", "الربو", "ربو"]),
        ("COPD", ["COPD", "انسداد رئوي"]),
        ("Atrial Fibrillation", ["Atrial Fibrillation", "رجفان أذيني"]),
        ("Heart Failure", ["Heart Failure", "قصور القلب", "فشل القلب"]),
        ("Coronary Artery Disease", ["Coronary Artery Disease", "قصور الشرايين التاجية"]),
        ("Chronic Kidney Disease", ["Chronic Kidney Disease", "فشل كلوي مزمن", "قصور كلوي"]),
        ("Hypothyroidism", ["Hypothyroidism", "قصور الغدة الدرقية"]),
        ("Epilepsy", ["Epilepsy", "الصرع"]),
        ("Osteoarthritis", ["Osteoarthritis", "خشونة المفاصل"]),
        ("Migraine", ["Migraine", "صداع نصفي"]),
        ("Anemia", ["Anemia", "أنيميا", "فقر الدم"])
    ];

    private static readonly (string Canonical, string[] Aliases)[] KnownMedications =
    [
        ("Metformin", ["Metformin", "ميتفورمين", "جلوكوفاج"]),
        ("Lisinopril", ["Lisinopril", "ليسينوبريل"]),
        ("Amlodipine", ["Amlodipine", "أملوديبين"]),
        ("Atorvastatin", ["Atorvastatin", "أتورفاستاتين"]),
        ("Albuterol", ["Albuterol", "ألبوتيرول", "فنتولين"]),
        ("Insulin", ["Insulin", "أنسولين", "الأنسولين"]),
        ("Omeprazole", ["Omeprazole", "أوميبرازول"]),
        ("Levothyroxine", ["Levothyroxine", "ليفوثيروكسين"]),
        ("Warfarin", ["Warfarin", "وارفارين"]),
        ("Apixaban", ["Apixaban", "أبيكسابان"]),
        ("Furosemide", ["Furosemide", "لازكس", "فيوروسيميد"]),
        ("Losartan", ["Losartan", "لوسارتان"]),
        ("Aspirin", ["Aspirin", "أسبرين"]),
        ("Prednisone", ["Prednisone", "بريدنيزون"])
    ];

    private static readonly (string Canonical, string[] Aliases)[] KnownSurgeries =
    [
        ("Appendectomy", ["Appendectomy", "استئصال الزائدة", "الزائدة الدودية"]),
        ("Cholecystectomy", ["Cholecystectomy", "استئصال المرارة", "المرارة"]),
        ("Coronary Bypass", ["Coronary Bypass", "تغيير شرايين"]),
        ("Knee Arthroplasty", ["Knee Arthroplasty", "تغيير مفصل الركبة"]),
        ("Hip Replacement", ["Hip Replacement", "تغيير مفصل الحوض"]),
        ("Cesarean Section", ["Cesarean Section", "ولادة قيصرية", "قيصرية"]),
        ("Hernia Repair", ["Hernia Repair", "إصلاح فتق", "فتق"]),
        ("Tonsillectomy", ["Tonsillectomy", "استئصال اللوزتين"]),
        ("Angioplasty", ["Angioplasty", "قسطرة قلبية", "دعامة"]),
        ("Pacemaker Implantation", ["Pacemaker Implantation", "منظم ضربات القلب"])
    ];

    private static readonly Dictionary<string, string[]> SpecialtyKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Cardiology"] = ["chest pain", "cardiac", "heart", "arrhythmia", "afib", "coronary", "hypertension", "ekg", "ecg", "murmur", "قلب", "ألم صدر", "ذبحة", "خفقان"],
        ["Neurology"] = ["stroke", "seizure", "neuro", "migraine", "numbness", "weakness", "tia", "epilepsy", "headache", "مخ", "أعصاب", "جلطة", "تشنج", "صداع"],
        ["Oncology"] = ["tumor", "mass", "biopsy", "cancer", "oncology", "carcinoma", "chemo", "malignancy", "lymphoma", "ورم", "أورام", "كتلة", "خزعة"],
        ["Pulmonology"] = ["lung", "respiratory", "copd", "asthma", "dyspnea", "shortness of breath", "pneumonia", "pulmonary", "hypoxia", "صدر", "رئة", "ضيق تنفس", "ربو"],
        ["Nephrology"] = ["kidney", "renal", "dialysis", "creatinine", "nephro", "ckd", "كلى", "كلوي", "غسيل كلوي"],
        ["Orthopedics"] = ["fracture", "orthopedic", "bone", "joint", "knee", "hip", "spine", "dislocation", "عظام", "كسر", "مفصل", "ركبة"],
        ["General Surgery"] = ["appendicitis", "hernia", "gallbladder", "abdomen", "surgical", "laparoscopy", "bowel", "جراحة", "زائدة", "فتق", "مرارة", "بطن"],
        ["Pediatrics"] = ["pediatric", "child", "infant", "adolescent", "neonatal", "أطفال", "طفل", "رضيع"],
        ["Psychiatry"] = ["psychiatric", "depression", "anxiety", "suicidal", "psychosis", "mental health", "نفسي", "اكتئاب", "قلق"],
        ["Rehabilitation"] = ["rehab", "physical therapy", "mobility", "post-stroke recovery", "occupational therapy", "تأهيل", "علاج طبيعي"],
        ["Emergency Medicine"] = ["trauma", "emergency", "acute", "stabilization", "triage", "طوارئ", "حرج", "حادث"],
        ["Internal Medicine"] = ["diabetes", "metabolic", "chronic", "fever", "infection", "multi-system", "باطنة", "سكري", "حمى"]
    };

    public ClinicalEntryParseResult ParseClinicalNotes(string freeText, bool isArabic = true)
    {
        var allergies = new List<SuggestedAllergyItem>();
        var conditions = new List<SuggestedConditionItem>();
        var medications = new List<SuggestedMedicationItem>();
        var surgeries = new List<SuggestedSurgeryItem>();
        var warnings = new List<string>();
        var disclaimer = GetDisclaimer(isArabic);

        if (string.IsNullOrWhiteSpace(freeText))
        {
            warnings.Add(isArabic ? "لم يتم إدخال نص سريري للتحليل." : "No clinical note text was provided to parse.");
            return new ClinicalEntryParseResult(true, disclaimer, allergies, conditions, medications, surgeries, warnings);
        }

        var normalized = freeText.Trim();
        var segments = normalized.Split(['.', ';', '،', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var (canonical, aliases) in KnownAllergens)
        {
            var matchedSegment = FindMatchingSegment(normalized, segments, aliases);
            if (matchedSegment is null) continue;

            var isAllergyContext = matchedSegment.Contains("allerg", StringComparison.OrdinalIgnoreCase)
                || matchedSegment.Contains("حساسية", StringComparison.OrdinalIgnoreCase)
                || matchedSegment.Contains("hives", StringComparison.OrdinalIgnoreCase)
                || matchedSegment.Contains("طفح", StringComparison.OrdinalIgnoreCase)
                || matchedSegment.Contains("تورم", StringComparison.OrdinalIgnoreCase)
                || matchedSegment.Contains("anaphyl", StringComparison.OrdinalIgnoreCase)
                || canonical is "Penicillin" or "Sulfa" or "Latex" or "Peanuts" or "Shellfish" or "Contrast Dye";

            if (isAllergyContext)
            {
                var severity = matchedSegment.Contains("anaphyl", StringComparison.OrdinalIgnoreCase) || matchedSegment.Contains("اختناق", StringComparison.OrdinalIgnoreCase)
                    ? AllergySeverity.LifeThreatening
                    : matchedSegment.Contains("severe", StringComparison.OrdinalIgnoreCase) || matchedSegment.Contains("شديد", StringComparison.OrdinalIgnoreCase)
                        ? AllergySeverity.Severe
                        : matchedSegment.Contains("mild", StringComparison.OrdinalIgnoreCase) || matchedSegment.Contains("خفيف", StringComparison.OrdinalIgnoreCase)
                            ? AllergySeverity.Mild
                            : AllergySeverity.Moderate;

                var reaction = ExtractReaction(matchedSegment, isArabic);
                var needsVerify = reaction.StartsWith("[", StringComparison.Ordinal);
                allergies.Add(new SuggestedAllergyItem(canonical, reaction, severity, true));
                if (needsVerify)
                {
                    warnings.Add(isArabic
                        ? $"الحساسية '{canonical}': نوع التفاعل غير مذكور بوضوح — يرجى التحقق قبل الحفظ."
                        : $"Allergy '{canonical}': reaction not explicitly stated — marked for clinician verification.");
                }
            }
        }

        foreach (var (canonical, aliases) in KnownConditions)
        {
            var matchedSegment = FindMatchingSegment(normalized, segments, aliases);
            if (matchedSegment is null) continue;

            if (canonical == "Diabetes" && conditions.Any(c => c.ConditionName.Contains("Diabetes", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var status = matchedSegment.Contains("resolved", StringComparison.OrdinalIgnoreCase) || matchedSegment.Contains("شفي", StringComparison.OrdinalIgnoreCase)
                ? ConditionStatus.Resolved
                : matchedSegment.Contains("managed", StringComparison.OrdinalIgnoreCase) || matchedSegment.Contains("controlled", StringComparison.OrdinalIgnoreCase) || matchedSegment.Contains("مستقر", StringComparison.OrdinalIgnoreCase)
                    ? ConditionStatus.Managed
                    : ConditionStatus.Active;

            conditions.Add(new SuggestedConditionItem(
                canonical,
                status,
                isArabic ? "مستخرج من ملاحظات الطبيب — يرجى التحقق من الحالة وتاريخ التشخيص." : "Extracted from clinician free-text note — verify onset date and clinical status.",
                true));
        }

        foreach (var (canonical, aliases) in KnownMedications)
        {
            var matchedSegment = FindMatchingSegment(normalized, segments, aliases);
            if (matchedSegment is null) continue;
            if (matchedSegment.Contains("allerg", StringComparison.OrdinalIgnoreCase) || matchedSegment.Contains("حساسية", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var doseMatch = DoseRegex().Match(matchedSegment);
            var dosage = doseMatch.Success
                ? doseMatch.Value
                : (isArabic ? "[غير محدد — تحقق]" : "[Not specified — verify]");
            var frequency = ExtractFrequency(matchedSegment, isArabic);
            var needsVerify = !doseMatch.Success || frequency.StartsWith("[", StringComparison.Ordinal);

            medications.Add(new SuggestedMedicationItem(canonical, dosage, frequency, true));
            if (needsVerify)
            {
                warnings.Add(isArabic
                    ? $"الدواء '{canonical}': الجرعة أو التكرار غير مكتمل — يرجى التحقق قبل الحفظ."
                    : $"Medication '{canonical}': dosage or frequency incomplete — verify before saving.");
            }
        }

        foreach (var (canonical, aliases) in KnownSurgeries)
        {
            var matchedSegment = FindMatchingSegment(normalized, segments, aliases);
            if (matchedSegment is null) continue;

            var yearMatch = YearRegex().Match(matchedSegment);
            int? year = yearMatch.Success && int.TryParse(yearMatch.Value, out var parsedYear) ? parsedYear : null;

            surgeries.Add(new SuggestedSurgeryItem(
                canonical,
                year,
                year is null
                    ? (isArabic ? "سنة الجراحة غير مذكورة — يرجى التحقق." : "Surgery year not recorded in note — verify.")
                    : (isArabic ? "مستخرج من الملاحظة — يرجى التحقق من المستشفى." : "Extracted from clinician note — verify facility."),
                true));

            if (year is null)
            {
                warnings.Add(isArabic
                    ? $"الجراحة '{canonical}': السنة غير مسجلة في النص — لا يتم تخمينها."
                    : $"Surgery '{canonical}': year not recorded in text — do not guess.");
            }
        }

        if (allergies.Count == 0 && conditions.Count == 0 && medications.Count == 0 && surgeries.Count == 0)
        {
            warnings.Add(isArabic
                ? "لم يتم التعرف تلقائياً على مصطلحات قياسية في النص. يرجى إدخال الحقول يدوياً والتحقق منها."
                : "No structured medical terms matched automatically. Enter fields manually and verify against patient documentation.");
        }

        return new ClinicalEntryParseResult(true, disclaimer, allergies, conditions, medications, surgeries, warnings);
    }

    public MedicalHistorySummaryResult SummarizeMedicalHistory(Patient patient, bool isArabic = true)
    {
        var record = patient.MedicalRecord;
        var flags = new List<string>();
        var notRecorded = isArabic ? "غير مسجل — يرجى التحقق" : "Not recorded — verify";

        var bloodType = string.IsNullOrWhiteSpace(record?.BloodType) ? notRecorded : record.BloodType;
        if (string.IsNullOrWhiteSpace(record?.BloodType))
        {
            flags.Add(isArabic ? "فصيلة الدم غير مسجلة." : "Blood type is not recorded.");
        }

        string allergiesSummary;
        if (record is null || record.Allergies.Count == 0)
        {
            allergiesSummary = isArabic
                ? "غير مسجل — تحقق مع المريض قبل إعطاء أي دواء."
                : "Not recorded — verify allergy status with patient before administering medications.";
            flags.Add(isArabic ? "لا توجد حساسيات مسجلة (تحقق مما إذا كان لا يعاني من حساسية أم لم تُسجل)." : "No allergy entries recorded (verify whether NKDA or unentered).");
        }
        else
        {
            allergiesSummary = string.Join(" | ", record.Allergies.Select(a =>
                $"{a.Allergen} ({a.Severity}: {(string.IsNullOrWhiteSpace(a.Reaction) ? notRecorded : a.Reaction)})"));
        }

        string conditionsSummary;
        if (record is null || record.Conditions.Count == 0)
        {
            conditionsSummary = notRecorded;
            flags.Add(isArabic ? "لا توجد أمراض مزمنة مسجلة." : "No chronic conditions recorded.");
        }
        else
        {
            conditionsSummary = string.Join(" | ", record.Conditions.Select(c => $"{c.ConditionName} [{c.Status}]"));
        }

        string medicationsSummary;
        var activeMeds = record?.Medications.Where(m => m.IsActive).ToList() ?? [];
        if (activeMeds.Count == 0)
        {
            medicationsSummary = notRecorded;
            flags.Add(isArabic ? "لا توجد أدوية حالية مسجلة." : "No active medications recorded.");
        }
        else
        {
            medicationsSummary = string.Join(" | ", activeMeds.Select(m =>
                $"{m.MedicationName} ({(string.IsNullOrWhiteSpace(m.Dosage) ? notRecorded : m.Dosage)}, {(string.IsNullOrWhiteSpace(m.Frequency) ? notRecorded : m.Frequency)})"));
        }

        string surgeriesSummary = record is null || record.Surgeries.Count == 0
            ? notRecorded
            : string.Join(" | ", record.Surgeries.Select(s =>
                $"{s.ProcedureName} ({(s.SurgeryYear.HasValue ? s.SurgeryYear.Value.ToString() : notRecorded)})"));

        var recentEncounters = patient.Encounters.OrderByDescending(e => e.EncounterDateUtc).Take(3).ToList();
        string encountersSummary = recentEncounters.Count == 0
            ? (isArabic ? "لا توجد زيارات سريرية مسجلة." : "No clinical encounters recorded.")
            : string.Join(" | ", recentEncounters.Select(e => $"{e.EncounterDateUtc:yyyy-MM-dd}: {e.ChiefComplaint} ({e.Diagnosis})"));

        return new MedicalHistorySummaryResult(
            true,
            GetDisclaimer(isArabic),
            $"{patient.PatientIdentifier} — {patient.FullName}",
            bloodType,
            allergiesSummary,
            conditionsSummary,
            medicationsSummary,
            surgeriesSummary,
            encountersSummary,
            flags);
    }

    public EmergencyFastSummaryResult SummarizeEmergencyRecord(Patient patient, bool isArabic = true)
    {
        var record = patient.MedicalRecord;
        var flags = new List<string>();
        var notRecorded = isArabic ? "غير مسجل — يرجى التحقق" : "Not recorded — verify";

        string allergiesLine;
        if (record is null || record.Allergies.Count == 0)
        {
            allergiesLine = notRecorded;
            flags.Add(isArabic ? "لا توجد حساسيات مسجلة في السجل؛ تحقق من المريض قبل صرف الدواء." : "No allergies recorded; verify with patient prior to medication.");
        }
        else
        {
            allergiesLine = string.Join(" • ", record.Allergies.Select(a =>
                $"{a.Allergen} ({a.Severity}{(string.IsNullOrWhiteSpace(a.Reaction) ? "" : $" - {a.Reaction}")})"));
        }

        string conditionsLine;
        if (record is null || record.Conditions.Count == 0)
        {
            conditionsLine = notRecorded;
            flags.Add(isArabic ? "الأمراض المزمنة غير مسجلة في السجل." : "Chronic conditions not recorded.");
        }
        else
        {
            conditionsLine = string.Join(" • ", record.Conditions.Select(c => $"{c.ConditionName} [{c.Status}]"));
        }

        var activeMeds = record?.Medications.Where(m => m.IsActive).ToList() ?? [];
        string medicationsLine;
        if (activeMeds.Count == 0)
        {
            medicationsLine = notRecorded;
            flags.Add(isArabic ? "الأدوية الحالية غير مسجلة في السجل." : "Current medications not recorded.");
        }
        else
        {
            medicationsLine = string.Join(" • ", activeMeds.Select(m =>
                $"{m.MedicationName} ({(string.IsNullOrWhiteSpace(m.Dosage) ? notRecorded : m.Dosage)}, {(string.IsNullOrWhiteSpace(m.Frequency) ? notRecorded : m.Frequency)})"));
        }

        return new EmergencyFastSummaryResult(
            true,
            GetDisclaimer(isArabic),
            $"{patient.PatientIdentifier} — {patient.FullName}",
            allergiesLine,
            conditionsLine,
            medicationsLine,
            flags);
    }

    public ReferralSuggestionResult SuggestReferralDestination(
        string? reason,
        string? enteredSpecialty,
        IReadOnlyList<Hospital> destinationHospitals,
        bool isArabic = true)
    {
        var reasons = new List<string>();
        var disclaimer = GetDisclaimer(isArabic);

        if (destinationHospitals.Count == 0)
        {
            reasons.Add(isArabic ? "لا يوجد مستشفى افتراضي بديل متاح." : "No destination virtual hospital is available.");
            return new ReferralSuggestionResult(true, disclaimer, null, null, null, reasons, false);
        }

        var combinedInput = $"{enteredSpecialty} {reason}".Trim();
        if (string.IsNullOrWhiteSpace(combinedInput))
        {
            reasons.Add(isArabic
                ? "أدخل سبب التحويل أو التخصص المطلوب للحصول على اقتراح مساعد."
                : "Enter a referral reason or desired specialty to generate an assistive hospital suggestion.");
            return new ReferralSuggestionResult(true, disclaimer, null, null, null, reasons, false);
        }

        string? matchedSpecialty = null;
        var allServices = destinationHospitals
            .SelectMany(h => h.GetServiceList())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (!string.IsNullOrWhiteSpace(enteredSpecialty) && enteredSpecialty != "أخرى")
        {
            matchedSpecialty = allServices.FirstOrDefault(s =>
                s.Equals(enteredSpecialty.Trim(), StringComparison.OrdinalIgnoreCase) ||
                s.Contains(enteredSpecialty.Trim(), StringComparison.OrdinalIgnoreCase));

            if (matchedSpecialty is not null)
            {
                reasons.Add(isArabic
                    ? $"تطابق التخصص المدخل مباشرة مع الخدمة المهيأة '{matchedSpecialty}'."
                    : $"Matched entered specialty directly to configured service '{matchedSpecialty}'.");
            }
        }

        if (matchedSpecialty is null)
        {
            foreach (var kvp in SpecialtyKeywords)
            {
                var matchedTerms = kvp.Value
                    .Where(kw => combinedInput.Contains(kw, StringComparison.OrdinalIgnoreCase))
                    .Take(3)
                    .ToList();

                if (matchedTerms.Count > 0)
                {
                    matchedSpecialty = kvp.Key;
                    reasons.Add(isArabic
                        ? $"يحتوي سبب التحويل على دلالات ({string.Join("، ", matchedTerms)}) مرتبطة بتخصص '{matchedSpecialty}'."
                        : $"Referral reason contains terms ({string.Join(", ", matchedTerms)}) associated with '{matchedSpecialty}'.");
                    break;
                }
            }
        }

        Hospital? suggestedHospital = null;
        if (matchedSpecialty is not null)
        {
            suggestedHospital = destinationHospitals.FirstOrDefault(h =>
                h.GetServiceList().Any(s => s.Equals(matchedSpecialty, StringComparison.OrdinalIgnoreCase)));
        }

        if (suggestedHospital is not null)
        {
            reasons.Add(isArabic
                ? $"يدعم {suggestedHospital.Name} ({suggestedHospital.Code}) تخصص '{matchedSpecialty}' ضمن قائمة خدماته المهيأة."
                : $"{suggestedHospital.Name} ({suggestedHospital.Code}) lists '{matchedSpecialty}' in its configured virtual hospital services.");
            reasons.Add(isArabic
                ? "تنبيه: هذا الاقتراح يعتمد على قائمة الخدمات المهيأة فقط ولا يدّعي توفر أسرّة أو مواعيد فعلية في الوقت الحقيقي."
                : "Note: Based on configured services only; does not claim real-time bed capacity or appointment availability.");

            return new ReferralSuggestionResult(
                true,
                disclaimer,
                suggestedHospital.Id,
                suggestedHospital.Name,
                matchedSpecialty,
                reasons,
                true);
        }

        var fallback = destinationHospitals[0];
        var fallbackService = fallback.GetServiceList().FirstOrDefault() ?? "Internal Medicine";
        reasons.Add(isArabic
            ? $"لم يطابق النص تخصصاً محدداً؛ يرجى مراجعة الخدمات المهيأة في {fallback.Name} واختيار التخصص المناسب يدوياً (لا تتوفر بيانات سعة فعلية)."
            : $"No exact specialty keyword matched; review configured services at {fallback.Name} and select specialty manually (no real-time capacity data).");

        return new ReferralSuggestionResult(
            true,
            disclaimer,
            fallback.Id,
            fallback.Name,
            enteredSpecialty?.Trim() is { Length: > 0 } sVal && sVal != "أخرى" ? sVal : fallbackService,
            reasons,
            false);
    }

    private static string? FindMatchingSegment(string fullText, string[] segments, string[] aliases)
    {
        foreach (var alias in aliases)
        {
            var isAsciiWord = alias.All(c => c < 128);
            var matched = isAsciiWord
                ? Regex.IsMatch(fullText, $@"\b{Regex.Escape(alias)}\b", RegexOptions.IgnoreCase)
                : fullText.Contains(alias, StringComparison.OrdinalIgnoreCase);

            if (matched)
            {
                return segments.FirstOrDefault(s => s.Contains(alias, StringComparison.OrdinalIgnoreCase)) ?? fullText;
            }
        }

        return null;
    }

    private static string ExtractReaction(string segment, bool isArabic)
    {
        if (segment.Contains("anaphylaxis", StringComparison.OrdinalIgnoreCase) || segment.Contains("اختناق", StringComparison.OrdinalIgnoreCase))
            return "Anaphylaxis (verify)";
        if (segment.Contains("hives", StringComparison.OrdinalIgnoreCase) || segment.Contains("شرى", StringComparison.OrdinalIgnoreCase))
            return "Hives / Urticaria";
        if (segment.Contains("rash", StringComparison.OrdinalIgnoreCase) || segment.Contains("طفح", StringComparison.OrdinalIgnoreCase))
            return "Skin rash";
        if (segment.Contains("swelling", StringComparison.OrdinalIgnoreCase) || segment.Contains("تورم", StringComparison.OrdinalIgnoreCase))
            return "Angioedema / Swelling";
        return isArabic ? "[يرجى التحقق من نوع التفاعل]" : "[Verify reaction with clinician]";
    }

    private static string ExtractFrequency(string segment, bool isArabic)
    {
        if (segment.Contains("twice daily", StringComparison.OrdinalIgnoreCase) || segment.Contains("مرتين", StringComparison.OrdinalIgnoreCase))
            return "Twice daily";
        if (segment.Contains("three times", StringComparison.OrdinalIgnoreCase) || segment.Contains("ثلاث مرات", StringComparison.OrdinalIgnoreCase))
            return "Three times daily";
        if (segment.Contains("once daily", StringComparison.OrdinalIgnoreCase) || segment.Contains("daily", StringComparison.OrdinalIgnoreCase) || segment.Contains("مرة يومياً", StringComparison.OrdinalIgnoreCase) || segment.Contains("يومياً", StringComparison.OrdinalIgnoreCase))
            return "Once daily";
        if (segment.Contains("as needed", StringComparison.OrdinalIgnoreCase) || segment.Contains("عند اللزوم", StringComparison.OrdinalIgnoreCase))
            return "As needed (PRN)";
        return isArabic ? "[غير محدد — تحقق]" : "[Not specified — verify]";
    }

    [GeneratedRegex(@"\b\d+(?:\.\d+)?\s?(?:mg|mcg|g|ml|units|مجم|وحدة)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DoseRegex();

    [GeneratedRegex(@"\b(?:19|20)\d{2}\b")]
    private static partial Regex YearRegex();
}
