using System.ComponentModel.DataAnnotations;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Emergency;

public class IntakeModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;
    private readonly EmergencyIntakeProofService _proofService;
    private readonly AppText _t;

    public IntakeModel(
        MediLinkDbContext db,
        UserContextService userContext,
        AuditService audit,
        EmergencyIntakeProofService proofService,
        AppText t)
    {
        _db = db;
        _userContext = userContext;
        _audit = audit;
        _proofService = proofService;
        _t = t;
    }

    public CurrentStaffContext Staff { get; set; } = default!;

    [BindProperty] public string? QrInput { get; set; }
    [BindProperty] public PartnerSearchInput PartnerSearch { get; set; } = new();
    [BindProperty] public ConfirmMatchInput ConfirmInput { get; set; } = new();

    public VerificationPreview? MatchedVerification { get; set; }
    public bool NoMatchFound { get; set; }
    public int OpenTemporaryCasesCount { get; set; }

    public static readonly IReadOnlyList<(string Value, string Ar, string En)> StandardReasons =
    [
        ("استقبال طوارئ حادة (بدون QR)", "استقبال طوارئ حادة (المريض بدون QR)", "Acute emergency intake (no QR)"),
        ("تقييم سريري عاجل لمريض محول", "تقييم سريري عاجل لمريض محول", "Urgent clinical evaluation for referred patient"),
        ("اشتباه حساسية أو تفاعل دوائي حرج", "اشتباه حساسية أو تفاعل دوائي حرج", "Suspected critical allergy or drug reaction"),
        ("متابعة حالة مزمنة غير مستقرة", "متابعة حالة مزمنة غير مستقرة", "Unstable chronic condition follow-up"),
        ("أخرى", "أخرى (أدخل السبب باختصار أدناه)", "Other (specify brief note below)")
    ];

    public class PartnerSearchInput
    {
        [Required, MaxLength(32)]
        public string SyntheticIdentityNumber { get; set; } = string.Empty;

        [Required, MaxLength(120)]
        public string ReasonCategory { get; set; } = "استقبال طوارئ حادة (بدون QR)";

        [MaxLength(200)]
        public string? BriefNote { get; set; }
    }

    public class ConfirmMatchInput
    {
        public Guid PatientId { get; set; }
        public string ActiveCareContext { get; set; } = string.Empty;
        public bool IdentityConfirmed { get; set; }
    }

    public record VerificationPreview(
        Guid PatientId,
        string PatientIdentifier,
        string FullName,
        DateOnly DateOfBirth,
        string Gender,
        string SourceHospitalName,
        string SourceHospitalCode,
        bool IsPartnerHospital,
        string MaskedSyntheticId);

    public async Task<IActionResult> OnGetAsync()
    {
        var (staff, guard) = await AuthorizeIntakeStaffAsync("Opened Emergency Intake page.");
        if (guard is not null) return guard;
        Staff = staff!;

        OpenTemporaryCasesCount = await _db.TemporaryEmergencyCases
            .CountAsync(t => t.HospitalId == staff!.HospitalId && !t.IsResolved);
        return Page();
    }

    public async Task<IActionResult> OnPostQrLookupAsync()
    {
        var (staff, guard) = await AuthorizeIntakeStaffAsync("Attempted QR intake lookup.");
        if (guard is not null) return guard;
        Staff = staff!;

        var raw = QrInput?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            ModelState.AddModelError(nameof(QrInput), _t.Pick("يرجى مسح أو لصق رابط/رمز QR أولاً.", "Please scan or paste a QR lookup URL or token."));
            OpenTemporaryCasesCount = await _db.TemporaryEmergencyCases.CountAsync(t => t.HospitalId == staff!.HospitalId && !t.IsResolved);
            return Page();
        }

        var token = raw;
        if (raw.Contains("token=", StringComparison.OrdinalIgnoreCase))
        {
            var idx = raw.IndexOf("token=", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                token = raw[(idx + "token=".Length)..].Split('&')[0];
            }
        }

        return RedirectToPage("/Emergency/Lookup", new { token });
    }

    public async Task<IActionResult> OnPostSearchPartnerAsync()
    {
        var (staff, guard) = await AuthorizeIntakeStaffAsync("Attempted partner-hospital emergency lookup.");
        if (guard is not null) return guard;
        Staff = staff!;

        OpenTemporaryCasesCount = await _db.TemporaryEmergencyCases
            .CountAsync(t => t.HospitalId == staff!.HospitalId && !t.IsResolved);

        foreach (var key in ModelState.Keys.Where(k => !k.StartsWith("PartnerSearch.", StringComparison.Ordinal)).ToList())
        {
            ModelState.Remove(key);
        }

        if (PartnerSearch.ReasonCategory == "أخرى" && string.IsNullOrWhiteSpace(PartnerSearch.BriefNote))
        {
            ModelState.AddModelError("PartnerSearch.BriefNote", _t.Pick("يرجى كتابة سبب مختصر عند اختيار (أخرى).", "Please provide a brief note when selecting Other."));
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var contextReason = string.IsNullOrWhiteSpace(PartnerSearch.BriefNote)
            ? PartnerSearch.ReasonCategory.Trim()
            : $"{PartnerSearch.ReasonCategory.Trim()} — {PartnerSearch.BriefNote.Trim()}";

        if (!IdentityMaskingHelper.TryNormalizeSyntheticId(PartnerSearch.SyntheticIdentityNumber, out var normalizedId, out var synError))
        {
            await _audit.LogAsync(
                staff,
                AuditActions.PartnerLookupFailed,
                "EmergencyIntake",
                "InvalidIdentityInput",
                AuditOutcome.Failed,
                $"Rejected partner-hospital search at {staff!.Hospital.Code} due to invalid or prohibited identity format (Context: {contextReason}).");

            ModelState.AddModelError("PartnerSearch.SyntheticIdentityNumber", synError!);
            return Page();
        }

        var patient = await _db.Patients
            .Include(p => p.Hospital)
            .FirstOrDefaultAsync(p => p.SyntheticIdentityNumber == normalizedId);

        if (patient is null)
        {
            NoMatchFound = true;
            await _audit.LogAsync(
                staff,
                AuditActions.PartnerLookupNoMatch,
                "EmergencyIntake",
                "NoMatch",
                AuditOutcome.Failed,
                $"No-match partner-hospital search at {staff!.Hospital.Code} (Context: {contextReason}).");

            return Page();
        }

        var isPartner = patient.HospitalId != staff!.HospitalId;
        MatchedVerification = new VerificationPreview(
            patient.Id,
            patient.PatientIdentifier,
            patient.FullName,
            patient.DateOfBirth,
            patient.Gender,
            patient.Hospital?.Name ?? "Virtual Hospital",
            patient.Hospital?.Code ?? string.Empty,
            isPartner,
            IdentityMaskingHelper.Mask(patient.SyntheticIdentityNumber));

        ConfirmInput = new ConfirmMatchInput
        {
            PatientId = patient.Id,
            ActiveCareContext = contextReason,
            IdentityConfirmed = false
        };

        await _audit.LogAsync(
            staff,
            AuditActions.PartnerLookupMatched,
            "Patient",
            patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Exact match found for {patient.PatientIdentifier} (Source: {patient.Hospital?.Code}) awaiting identity confirmation (Context: {contextReason}).");

        return Page();
    }

    public async Task<IActionResult> OnPostConfirmMatchAsync()
    {
        var (staff, guard) = await AuthorizeIntakeStaffAsync("Attempted partner-hospital match confirmation.");
        if (guard is not null) return guard;
        Staff = staff!;

        var patient = await _db.Patients
            .Include(p => p.Hospital)
            .FirstOrDefaultAsync(p => p.Id == ConfirmInput.PatientId);

        if (patient is null)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.PartnerLookupFailed,
                "EmergencyIntake",
                "NotFound",
                AuditOutcome.Failed,
                "Partner match confirmation failed because target patient was not found.");
            return NotFound();
        }

        var reason = string.IsNullOrWhiteSpace(ConfirmInput.ActiveCareContext)
            ? "استقبال طوارئ حادة"
            : ConfirmInput.ActiveCareContext.Trim();

        if (!ConfirmInput.IdentityConfirmed)
        {
            MatchedVerification = new VerificationPreview(
                patient.Id,
                patient.PatientIdentifier,
                patient.FullName,
                patient.DateOfBirth,
                patient.Gender,
                patient.Hospital?.Name ?? "Virtual Hospital",
                patient.Hospital?.Code ?? string.Empty,
                patient.HospitalId != staff!.HospitalId,
                IdentityMaskingHelper.Mask(patient.SyntheticIdentityNumber));

            OpenTemporaryCasesCount = await _db.TemporaryEmergencyCases
                .CountAsync(t => t.HospitalId == staff.HospitalId && !t.IsResolved);

            ModelState.AddModelError("ConfirmInput.IdentityConfirmed",
                _t.Pick("يجب تأكيد هوية المريض قبل عرض الملخص الطبي المحدود، أو فتح حالة طوارئ مؤقتة إذا كانت الهوية غير مؤكدة.",
                        "You must confirm the patient's identity before viewing the limited summary, or open a Temporary Emergency Case if uncertain."));
            return Page();
        }

        await _audit.LogAsync(
            staff,
            AuditActions.PartnerSummaryConfirmed,
            "Patient",
            patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Confirmed identity and opened limited emergency summary for {patient.PatientIdentifier} (Source: {patient.Hospital?.Code}, Facility: {staff!.Hospital.Code}, Context: {reason}).");

        var proof = _proofService.CreateProof(staff.UserId, patient.Id, reason);
        return RedirectToPage("/Emergency/PartnerSummary", new { patientId = patient.Id, proof });
    }

    private async Task<(CurrentStaffContext? Staff, IActionResult? Guard)> AuthorizeIntakeStaffAsync(string attemptDescription)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null)
        {
            var patientCtx = await _userContext.GetCurrentPatientAsync();
            if (patientCtx is not null)
            {
                await _audit.LogPatientEventAsync(
                    patientCtx,
                    AuditActions.PartnerLookupDenied,
                    "EmergencyIntake",
                    "ProtectedResource",
                    AuditOutcome.Denied,
                    $"Patient account {patientCtx.Patient.PatientIdentifier} blocked from Emergency Intake ({attemptDescription}).");
                return (null, Forbid());
            }

            return (null, Challenge());
        }

        if (!staff.IsDoctor && !staff.IsNurse)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.PartnerLookupDenied,
                "EmergencyIntake",
                "ProtectedResource",
                AuditOutcome.Denied,
                $"Role '{staff.Role}' at {staff.Hospital.Code} denied access to Emergency Intake ({attemptDescription}).");
            return (staff, Forbid());
        }

        return (staff, null);
    }
}
