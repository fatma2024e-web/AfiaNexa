using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Services;

public sealed record OperationalRecordItem(
    string Title,
    string Subtitle,
    string Status,
    string? Url,
    DateTime? TimestampUtc);

public sealed record OperationalToolResult(
    bool Succeeded,
    bool Authorized,
    string ToolName,
    string SummaryText,
    object StructuredData,
    IReadOnlyList<OperationalRecordItem> Records,
    DateTime RetrievedAtUtc);

public sealed class OperationalAiService
{
    private readonly MediLinkDbContext _db;
    private readonly AuditService _audit;

    public OperationalAiService(MediLinkDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<OperationalToolResult> ExecuteToolAsync(
        string toolName,
        IReadOnlyDictionary<string, string?>? args,
        CurrentStaffContext? staff,
        CurrentPatientContext? patientCtx,
        bool isArabic,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var parameters = args ?? new Dictionary<string, string?>();

        if (staff is null)
        {
            if (patientCtx is not null)
            {
                await _audit.LogPatientEventAsync(
                    patientCtx,
                    AuditActions.OperationalAiDenied,
                    "OperationalAI",
                    toolName,
                    AuditOutcome.Denied,
                    $"Patient account blocked from operational tool '{toolName}'.");
            }

            return Denied(toolName, now, isArabic
                ? "غير مصرح لحساب المريض بالوصول إلى بيانات التشغيل الخاصة بالطاقم الطبي."
                : "Patient Portal accounts are not authorized to query staff operational data.");
        }

        switch (toolName)
        {
            case "GetPendingReferrals":
                return await GetReferralsAsync(staff, ReferralStatus.Pending, null, false, toolName, isArabic, now, ct);

            case "GetReferralsByStatus":
            {
                var status = ParseStatus(parameters.GetValueOrDefault("status"));
                var todayOnly = string.Equals(parameters.GetValueOrDefault("today"), "true", StringComparison.OrdinalIgnoreCase);
                var hospitalCode = NormalizeHospitalCode(parameters.GetValueOrDefault("hospitalCode"));
                return await GetReferralsAsync(staff, status, hospitalCode, todayOnly, toolName, isArabic, now, ct);
            }

            case "GetReferralsByHospital":
            {
                var hospitalCode = NormalizeHospitalCode(parameters.GetValueOrDefault("hospitalCode"));
                var status = ParseStatus(parameters.GetValueOrDefault("status"));
                return await GetReferralsAsync(staff, status, hospitalCode, false, toolName, isArabic, now, ct);
            }

            case "GetReferralById":
                return await GetReferralByIdAsync(staff, parameters.GetValueOrDefault("referralId"), isArabic, now, ct);

            case "GetMyPendingTasks":
                return await GetMyPendingTasksAsync(staff, isArabic, now, ct);

            case "GetReferralStatistics":
                return await GetReferralStatisticsAsync(staff, isArabic, now, ct);

            case "GetHospitalPatientCount":
                return await GetHospitalPatientCountAsync(staff, isArabic, now, ct);

            case "GetRecentReferralActivity":
                return await GetRecentReferralActivityAsync(staff, isArabic, now, ct);

            default:
                return new OperationalToolResult(
                    false,
                    true,
                    toolName,
                    isArabic ? "الطلب غير واضح؛ يرجى توضيح ما تريد الاستعلام عنه." : "The requested operational query was not recognized.",
                    new { },
                    [],
                    now);
        }
    }

    private async Task<OperationalToolResult> GetReferralsAsync(
        CurrentStaffContext staff,
        ReferralStatus? status,
        string? hospitalCode,
        bool todayOnly,
        string toolName,
        bool isArabic,
        DateTime now,
        CancellationToken ct)
    {
        if (!CanViewReferrals(staff))
        {
            await LogDeniedAsync(staff, toolName, $"Role '{staff.Role}' denied referral query.");
            return Denied(toolName, now, isArabic
                ? "دورك الوظيفي لا يملك صلاحية استعراض التحويلات."
                : $"Your role ({staff.RoleDisplay}) is not authorized to view referrals.");
        }

        if (!string.IsNullOrWhiteSpace(hospitalCode) &&
            staff.IsReceivingStaff &&
            !string.Equals(hospitalCode, staff.Hospital.Code, StringComparison.OrdinalIgnoreCase))
        {
            await LogDeniedAsync(staff, toolName, $"Receiving staff at {staff.Hospital.Code} blocked from querying {hospitalCode} referrals.");
            return Denied(toolName, now, isArabic
                ? $"موظف استقبال التحويلات مصرح له فقط بمراجعة التحويلات الواردة إلى مستشفاه ({staff.Hospital.Code})."
                : $"Receiving Hospital Staff can only query incoming referrals addressed to their own hospital ({staff.Hospital.Code}).");
        }

        var query = BuildAuthorizedReferralQuery(staff);

        if (status.HasValue)
        {
            query = query.Where(r => r.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(hospitalCode))
        {
            if (string.Equals(hospitalCode, staff.Hospital.Code, StringComparison.OrdinalIgnoreCase))
            {
                if (status == ReferralStatus.Pending)
                {
                    query = query.Where(r => r.ToHospitalId == staff.HospitalId);
                }
                else
                {
                    query = query.Where(r => r.ToHospital!.Code == hospitalCode || r.FromHospital!.Code == hospitalCode);
                }
            }
            else
            {
                // Partner hospital code requested by Doctor/Nurse/HospitalAdmin: only show referrals involving staff's own hospital AND that destination/partner.
                query = query.Where(r => r.ToHospital!.Code == hospitalCode);
            }
        }

        if (todayOnly)
        {
            var startOfDayUtc = DateTime.SpecifyKind(now.Date, DateTimeKind.Utc);
            var endOfDayUtc = startOfDayUtc.AddDays(1);
            query = query.Where(r => r.UpdatedAtUtc >= startOfDayUtc && r.UpdatedAtUtc < endOfDayUtc);
        }

        var items = await query
            .OrderByDescending(r => r.UpdatedAtUtc)
            .Take(15)
            .ToListAsync(ct);

        await LogSuccessAsync(staff, toolName, $"Queried {items.Count} authorized referral(s).");

        var records = items.Select(r => new OperationalRecordItem(
            $"{r.ReferralNumber} ({r.RequiredSpecialty})",
            $"{r.FromHospital?.Code} → {r.ToHospital?.Code} · Created {r.CreatedAtUtc:yyyy-MM-dd HH:mm} UTC",
            r.Status.ToString(),
            $"/Referrals/Details/{r.Id}",
            r.CreatedAtUtc)).ToList();

        var summary = items.Count == 0
            ? (isArabic ? "لا توجد تحويلات مطابقة ضمن صلاحياتك حالياً." : "No matching referrals were found within your authorized scope.")
            : (isArabic ? $"تم العثور على {items.Count} تحويل(ات) ضمن صلاحياتك." : $"Found {items.Count} authorized referral(s).");

        var data = items.Select(r => new
        {
            referralId = r.ReferralNumber,
            sourceHospital = r.FromHospital?.Code,
            destinationHospital = r.ToHospital?.Code,
            status = r.Status.ToString(),
            urgency = r.Urgency.ToString(),
            specialty = r.RequiredSpecialty,
            createdAtUtc = r.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC",
            updatedAtUtc = r.UpdatedAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC"
        }).ToList();

        return new OperationalToolResult(true, true, toolName, summary, new { count = items.Count, referrals = data }, records, now);
    }

    private async Task<OperationalToolResult> GetReferralByIdAsync(
        CurrentStaffContext staff,
        string? rawId,
        bool isArabic,
        DateTime now,
        CancellationToken ct)
    {
        if (!CanViewReferrals(staff))
        {
            await LogDeniedAsync(staff, "GetReferralById", $"Role '{staff.Role}' denied referral lookup.");
            return Denied("GetReferralById", now, isArabic
                ? "دورك الوظيفي لا يملك صلاحية عرض تفاصيل التحويلات."
                : $"Your role ({staff.RoleDisplay}) is not authorized to view referrals.");
        }

        var cleanId = (rawId ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(cleanId))
        {
            return new OperationalToolResult(
                false,
                true,
                "GetReferralById",
                isArabic ? "يرجى تحديد رقم التحويل (مثال: REF-2026-0001)." : "Please specify a referral identifier (e.g. REF-2026-0001).",
                new { },
                [],
                now);
        }

        // Support both full REF-2026-0001 and short REF-001 suffix matching cleanly
        var candidates = await _db.Referrals
            .AsNoTracking()
            .Include(r => r.FromHospital)
            .Include(r => r.ToHospital)
            .Include(r => r.StatusHistory)
            .Where(r => r.ReferralNumber.ToUpper() == cleanId ||
                        (cleanId.StartsWith("REF-") && r.ReferralNumber.ToUpper().EndsWith("-" + cleanId.Substring(4).PadLeft(4, '0'))))
            .ToListAsync(ct);

        var referral = candidates.FirstOrDefault();
        if (referral is null)
        {
            await LogSuccessAsync(staff, "GetReferralById", $"Referral lookup '{cleanId}' returned no record.");
            return new OperationalToolResult(
                true,
                true,
                "GetReferralById",
                isArabic ? $"لم يتم العثور على تحويل بالرقم {cleanId}." : $"No referral matching '{cleanId}' was found.",
                new { found = false, referralId = cleanId },
                [],
                now);
        }

        var canView = staff.IsReceivingStaff
            ? referral.ToHospitalId == staff.HospitalId
            : (referral.FromHospitalId == staff.HospitalId || referral.ToHospitalId == staff.HospitalId);

        if (!canView)
        {
            await LogDeniedAsync(staff, "GetReferralById", $"Cross-hospital referral lookup blocked for {referral.ReferralNumber}.");
            return Denied("GetReferralById", now, isArabic
                ? "غير مصرح لك بالاطلاع على هذا التحويل لأنه خارج نطاق مستشفاك."
                : "You are not authorized to view that referral because it is outside your hospital scope.");
        }

        await LogSuccessAsync(staff, "GetReferralById", $"Queried referral {referral.ReferralNumber}.");

        var latestHistory = referral.StatusHistory.OrderByDescending(h => h.ChangedAtUtc).FirstOrDefault();
        var recItem = new OperationalRecordItem(
            $"{referral.ReferralNumber} — {referral.RequiredSpecialty}",
            $"{referral.FromHospital?.Code} → {referral.ToHospital?.Code} · Attempt #{referral.AttemptNumber} · Created {referral.CreatedAtUtc:yyyy-MM-dd HH:mm} UTC",
            referral.Status.ToString(),
            $"/Referrals/Details/{referral.Id}",
            referral.UpdatedAtUtc);

        var data = new
        {
            found = true,
            referralId = referral.ReferralNumber,
            sourceHospital = referral.FromHospital?.Code,
            destinationHospital = referral.ToHospital?.Code,
            status = referral.Status.ToString(),
            urgency = referral.Urgency.ToString(),
            specialty = referral.RequiredSpecialty,
            attemptNumber = referral.AttemptNumber,
            rejectionReason = referral.Status == ReferralStatus.Rejected ? referral.RejectionReason : null,
            createdAtUtc = referral.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC",
            updatedAtUtc = referral.UpdatedAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC",
            lastTransition = latestHistory is null ? null : $"{latestHistory.FromStatus?.ToString() ?? "New"} -> {latestHistory.ToStatus} by {latestHistory.ActorName}"
        };

        return new OperationalToolResult(
            true,
            true,
            "GetReferralById",
            isArabic ? $"تم العثور على التحويل {referral.ReferralNumber}." : $"Retrieved status for {referral.ReferralNumber}.",
            data,
            [recItem],
            now);
    }

    private async Task<OperationalToolResult> GetMyPendingTasksAsync(
        CurrentStaffContext staff,
        bool isArabic,
        DateTime now,
        CancellationToken ct)
    {
        var records = new List<OperationalRecordItem>();

        if (staff.IsReceivingStaff)
        {
            var incoming = await _db.Referrals
                .AsNoTracking()
                .Include(r => r.FromHospital)
                .Include(r => r.ToHospital)
                .Where(r => r.ToHospitalId == staff.HospitalId &&
                            (r.Status == ReferralStatus.Pending || r.Status == ReferralStatus.Accepted || r.Status == ReferralStatus.InProgress))
                .OrderByDescending(r => r.Urgency)
                .ThenBy(r => r.CreatedAtUtc)
                .Take(10)
                .ToListAsync(ct);

            records.AddRange(incoming.Select(r => new OperationalRecordItem(
                $"{r.ReferralNumber} ({r.RequiredSpecialty})",
                $"From {r.FromHospital?.Code} → {r.ToHospital?.Code} · {r.Urgency}",
                r.Status.ToString(),
                $"/Referrals/Details/{r.Id}",
                r.CreatedAtUtc)));
        }
        else if (staff.IsDoctor || staff.IsNurse)
        {
            if (staff.IsDoctor)
            {
                var rejected = await _db.Referrals
                    .AsNoTracking()
                    .Include(r => r.FromHospital)
                    .Include(r => r.ToHospital)
                    .Where(r => r.FromHospitalId == staff.HospitalId && r.Status == ReferralStatus.Rejected)
                    .OrderByDescending(r => r.UpdatedAtUtc)
                    .Take(8)
                    .ToListAsync(ct);

                records.AddRange(rejected.Select(r => new OperationalRecordItem(
                    $"{r.ReferralNumber} (Rejected — Needs Resubmission)",
                    $"To {r.ToHospital?.Code} · {r.RequiredSpecialty}",
                    r.Status.ToString(),
                    $"/Referrals/Details/{r.Id}",
                    r.UpdatedAtUtc)));
            }

            var openTemp = await _db.TemporaryEmergencyCases
                .AsNoTracking()
                .Where(t => t.HospitalId == staff.HospitalId && !t.IsResolved)
                .OrderByDescending(t => t.CreatedAtUtc)
                .Take(8)
                .ToListAsync(ct);

            records.AddRange(openTemp.Select(t => new OperationalRecordItem(
                $"{t.TempCaseNumber} — {t.ApproximateLabel}",
                t.TriageChiefComplaint,
                "Unverified",
                "/Emergency/TemporaryCase",
                t.CreatedAtUtc)));
        }
        else if (staff.IsHospitalAdmin)
        {
            var pending = await _db.Referrals
                .AsNoTracking()
                .Include(r => r.FromHospital)
                .Include(r => r.ToHospital)
                .Where(r => (r.FromHospitalId == staff.HospitalId || r.ToHospitalId == staff.HospitalId) && r.Status == ReferralStatus.Pending)
                .OrderByDescending(r => r.CreatedAtUtc)
                .Take(10)
                .ToListAsync(ct);

            records.AddRange(pending.Select(r => new OperationalRecordItem(
                $"{r.ReferralNumber} ({r.RequiredSpecialty})",
                $"{r.FromHospital?.Code} → {r.ToHospital?.Code}",
                r.Status.ToString(),
                $"/Referrals/Details/{r.Id}",
                r.CreatedAtUtc)));
        }
        else if (staff.IsItSecurityAdmin)
        {
            var pendingBg = await _db.BreakGlassAccesses
                .AsNoTracking()
                .Include(b => b.Hospital)
                .Where(b => b.ReviewStatus == BreakGlassReviewStatus.PendingReview)
                .OrderByDescending(b => b.GrantedAtUtc)
                .Take(10)
                .ToListAsync(ct);

            records.AddRange(pendingBg.Select(b => new OperationalRecordItem(
                $"{b.AccessNumber} (Break-Glass Review)",
                $"{b.Hospital?.Code} · {b.Reason}",
                b.ReviewStatus.ToString(),
                "/Emergency/BreakGlassReview",
                b.GrantedAtUtc)));
        }

        await LogSuccessAsync(staff, "GetMyPendingTasks", $"Queried role-scoped pending tasks ({records.Count} items).");

        var summary = records.Count == 0
            ? (isArabic ? "لا توجد مهام معلقة تتطلب انتباهك حالياً." : "No pending tasks currently require your attention.")
            : (isArabic ? $"لديك {records.Count} مهمة/عناصر تتطلب المتابعة." : $"You have {records.Count} item(s) requiring attention.");

        return new OperationalToolResult(
            true,
            true,
            "GetMyPendingTasks",
            summary,
            new { role = staff.Role, hospital = staff.Hospital.Code, count = records.Count, tasks = records },
            records,
            now);
    }

    private async Task<OperationalToolResult> GetReferralStatisticsAsync(
        CurrentStaffContext staff,
        bool isArabic,
        DateTime now,
        CancellationToken ct)
    {
        var query = staff.IsItSecurityAdmin
            ? _db.Referrals.AsNoTracking()
            : BuildAuthorizedReferralQuery(staff);

        var counts = await query
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var byStatus = Enum.GetValues<ReferralStatus>()
            .ToDictionary(s => s.ToString(), s => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0);

        var total = byStatus.Values.Sum();
        await LogSuccessAsync(staff, "GetReferralStatistics", $"Queried referral statistics (total={total}).");

        var scopeLabel = staff.IsItSecurityAdmin ? "System-Wide (SJGH + HVMC)" : staff.Hospital.Code;
        var summary = isArabic
            ? $"إحصائيات التحويلات ({scopeLabel}): الإجمالي {total}."
            : $"Referral statistics ({scopeLabel}): {total} total.";

        return new OperationalToolResult(
            true,
            true,
            "GetReferralStatistics",
            summary,
            new { scope = scopeLabel, total, byStatus },
            [],
            now);
    }

    private async Task<OperationalToolResult> GetHospitalPatientCountAsync(
        CurrentStaffContext staff,
        bool isArabic,
        DateTime now,
        CancellationToken ct)
    {
        if (!staff.IsDoctor && !staff.IsNurse && !staff.IsHospitalAdmin)
        {
            await LogDeniedAsync(staff, "GetHospitalPatientCount", $"Role '{staff.Role}' denied hospital patient count.");
            return Denied("GetHospitalPatientCount", now, isArabic
                ? "دورك الوظيفي لا يملك صلاحية استعلام عدد المرضى المسجلين في المستشفى."
                : $"Your role ({staff.RoleDisplay}) is not authorized to query registered hospital patient counts.");
        }

        var count = await _db.Patients.CountAsync(p => p.HospitalId == staff.HospitalId, ct);
        await LogSuccessAsync(staff, "GetHospitalPatientCount", $"Queried patient count at {staff.Hospital.Code} (count={count}).");

        var summary = isArabic
            ? $"عدد المرضى المسجلين حالياً في {staff.Hospital.Name} ({staff.Hospital.Code}) هو {count}."
            : $"There are currently {count} registered synthetic patients at {staff.Hospital.Name} ({staff.Hospital.Code}).";

        return new OperationalToolResult(
            true,
            true,
            "GetHospitalPatientCount",
            summary,
            new { hospital = staff.Hospital.Name, hospitalCode = staff.Hospital.Code, patientCount = count },
            [],
            now);
    }

    private async Task<OperationalToolResult> GetRecentReferralActivityAsync(
        CurrentStaffContext staff,
        bool isArabic,
        DateTime now,
        CancellationToken ct)
    {
        if (!CanViewReferrals(staff))
        {
            await LogDeniedAsync(staff, "GetRecentReferralActivity", $"Role '{staff.Role}' denied recent referral activity.");
            return Denied("GetRecentReferralActivity", now, isArabic
                ? "دورك الوظيفي لا يملك صلاحية استعراض نشاط التحويلات."
                : $"Your role ({staff.RoleDisplay}) is not authorized to view referral activity.");
        }

        var authorizedReferralIds = BuildAuthorizedReferralQuery(staff).Select(r => r.Id);
        var events = await _db.ReferralStatusHistories
            .AsNoTracking()
            .Include(h => h.Referral)
                .ThenInclude(r => r!.FromHospital)
            .Include(h => h.Referral)
                .ThenInclude(r => r!.ToHospital)
            .Where(h => authorizedReferralIds.Contains(h.ReferralId))
            .OrderByDescending(h => h.ChangedAtUtc)
            .Take(8)
            .ToListAsync(ct);

        await LogSuccessAsync(staff, "GetRecentReferralActivity", $"Queried {events.Count} recent referral activity event(s).");

        var records = events.Select(h => new OperationalRecordItem(
            $"{h.Referral?.ReferralNumber}: {(h.FromStatus.HasValue ? $"{h.FromStatus} → " : "")}{h.ToStatus}",
            $"{h.Referral?.FromHospital?.Code} → {h.Referral?.ToHospital?.Code} · {h.ActorName} ({h.ChangedAtUtc:yyyy-MM-dd HH:mm} UTC)",
            h.ToStatus.ToString(),
            $"/Referrals/Details/{h.ReferralId}",
            h.ChangedAtUtc)).ToList();

        var summary = events.Count == 0
            ? (isArabic ? "لا يوجد نشاط تحويلات مسجل ضمن نطاقك." : "No recent referral activity found within your authorized scope.")
            : (isArabic ? $"تم استرجاع أحدث {events.Count} تحديث(ات) في سير عمل التحويلات." : $"Retrieved {events.Count} recent referral workflow event(s).");

        var data = events.Select(h => new
        {
            referralId = h.Referral?.ReferralNumber,
            fromStatus = h.FromStatus?.ToString() ?? "New",
            toStatus = h.ToStatus.ToString(),
            actor = h.ActorName,
            changedAtUtc = h.ChangedAtUtc.ToString("yyyy-MM-dd HH:mm") + " UTC"
        }).ToList();

        return new OperationalToolResult(true, true, "GetRecentReferralActivity", summary, new { count = events.Count, events = data }, records, now);
    }

    private IQueryable<Referral> BuildAuthorizedReferralQuery(CurrentStaffContext staff)
    {
        var query = _db.Referrals
            .AsNoTracking()
            .Include(r => r.FromHospital)
            .Include(r => r.ToHospital)
            .AsQueryable();

        return staff.IsReceivingStaff
            ? query.Where(r => r.ToHospitalId == staff.HospitalId)
            : query.Where(r => r.FromHospitalId == staff.HospitalId || r.ToHospitalId == staff.HospitalId);
    }

    private static bool CanViewReferrals(CurrentStaffContext staff) =>
        staff.IsDoctor || staff.IsNurse || staff.IsReceivingStaff || staff.IsHospitalAdmin;

    private static ReferralStatus? ParseStatus(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return raw.Trim().ToLowerInvariant() switch
        {
            "pending" => ReferralStatus.Pending,
            "accepted" => ReferralStatus.Accepted,
            "inprogress" or "in_progress" or "in progress" => ReferralStatus.InProgress,
            "completed" => ReferralStatus.Completed,
            "rejected" => ReferralStatus.Rejected,
            _ => null
        };
    }

    private static string? NormalizeHospitalCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var norm = raw.Trim().ToUpperInvariant();
        if (norm.Contains("SJGH") || norm.Contains("CAIRO") || norm.Contains("ST. JUDE") || norm.Contains("القاهرة"))
            return "SJGH";
        if (norm.Contains("HVMC") || norm.Contains("ALEXANDRIA") || norm.Contains("HARBORVIEW") || norm.Contains("الإسكندرية"))
            return "HVMC";
        return null;
    }

    private async Task LogSuccessAsync(CurrentStaffContext staff, string toolName, string summary) =>
        await _audit.LogAsync(staff, AuditActions.OperationalAiQueried, "OperationalAI", toolName, AuditOutcome.Success, summary);

    private async Task LogDeniedAsync(CurrentStaffContext staff, string toolName, string summary) =>
        await _audit.LogAsync(staff, AuditActions.OperationalAiDenied, "OperationalAI", toolName, AuditOutcome.Denied, summary);

    private static OperationalToolResult Denied(string toolName, DateTime now, string message) =>
        new(false, false, toolName, message, new { }, [], now);
}
