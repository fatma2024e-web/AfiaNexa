using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Emergency;

public class LookupModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;
    private readonly AssistiveAiService _aiService;
    private readonly AppText _t;

    public LookupModel(
        MediLinkDbContext db,
        UserContextService userContext,
        AuditService audit,
        AssistiveAiService aiService,
        AppText t)
    {
        _db = db;
        _userContext = userContext;
        _audit = audit;
        _aiService = aiService;
        _t = t;
    }

    public Patient? Patient { get; set; }
    public string? ErrorMessage { get; set; }
    public EmergencyFastSummaryResult? FastAiSummary { get; set; }

    [BindProperty(SupportsGet = true)] public string? Token { get; set; }

    public async Task<IActionResult> OnGetAsync(string? token)
    {
        var (staff, guard) = await AuthorizeLookupAsync();
        if (guard is not null) return guard;

        Token = token;
        if (string.IsNullOrWhiteSpace(token))
        {
            await _audit.LogAsync(
                staff,
                AuditActions.EmergencySummaryDenied,
                "EmergencyLookup",
                "MissingToken",
                AuditOutcome.Failed,
                "Emergency QR lookup attempted without an opaque token.");

            ErrorMessage = _t.Pick("رمز البحث الطارئ غير موجود أو غير صالح.", "Missing or invalid emergency lookup token.");
            return Page();
        }

        var patient = await LoadPatientByTokenAsync(token.Trim());
        if (patient is null)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.EmergencySummaryDenied,
                "EmergencyLookup",
                "UnrecognizedToken",
                AuditOutcome.Failed,
                "Emergency QR lookup failed: unrecognized opaque token.");

            ErrorMessage = _t.Pick("لا يوجد مريض تجريبي مطابق لرمز QR المدخل.", "No synthetic patient record matches the supplied emergency lookup token.");
            return Page();
        }

        if (patient.IsEmergencyTokenRevoked)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.EmergencySummaryDenied,
                "Patient",
                patient.PatientIdentifier,
                AuditOutcome.Denied,
                $"Emergency QR lookup blocked: token revoked for {patient.PatientIdentifier}.");

            ErrorMessage = _t.Pick(
                "تم إبطال رمز QR هذا ولم يعد صالحاً للاستخدام. اطلب من المستشفى التحقق من الهوية أو إصدار بطاقة جديدة.",
                "This emergency QR code has been revoked and is no longer valid.");
            return Page();
        }

        if (patient.EmergencyTokenExpiresAtUtc.HasValue && patient.EmergencyTokenExpiresAtUtc.Value < DateTime.UtcNow)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.EmergencySummaryDenied,
                "Patient",
                patient.PatientIdentifier,
                AuditOutcome.Denied,
                $"Emergency QR lookup blocked: token expired for {patient.PatientIdentifier}.");

            ErrorMessage = _t.Pick(
                "انتهت صلاحية رمز QR هذا. يرجى التحقق من هوية المريض عبر مسار الطوارئ أو إعادة إصدار البطاقة.",
                "This emergency QR code has expired. Verify identity through Emergency Intake or reissue a new QR card.");
            return Page();
        }

        Patient = patient;

        await _audit.LogAsync(
            staff,
            AuditActions.EmergencySummaryViewed,
            "Patient",
            patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Authorized emergency summary lookup for patient {patient.PatientIdentifier} by {staff!.Role} ({staff.Hospital.Code}).");

        return Page();
    }

    public async Task<IActionResult> OnPostEmergencySummaryAsync()
    {
        var (staff, guard) = await AuthorizeLookupAsync();
        if (guard is not null) return guard;

        if (string.IsNullOrWhiteSpace(Token))
        {
            ErrorMessage = _t.Pick("رمز البحث غير متاح.", "Lookup token is missing.");
            return Page();
        }

        var patient = await LoadPatientByTokenAsync(Token.Trim());
        if (patient is null)
        {
            ErrorMessage = _t.Pick("تعذر العثور على المريض.", "Patient record not found.");
            return Page();
        }

        if (patient.IsEmergencyTokenRevoked || (patient.EmergencyTokenExpiresAtUtc.HasValue && patient.EmergencyTokenExpiresAtUtc.Value < DateTime.UtcNow))
        {
            ErrorMessage = _t.Pick("رمز QR غير صالح أو منتهي الصلاحية.", "Emergency QR token is revoked or expired.");
            return Page();
        }

        Patient = patient;
        FastAiSummary = _aiService.SummarizeEmergencyRecord(patient, _t.IsArabic);

        await _audit.LogAsync(
            staff,
            AuditActions.AiAssistUsed,
            "Patient",
            patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Generated fast assistive emergency summary from recorded fields for {patient.PatientIdentifier}.");

        return Page();
    }

    private async Task<Patient?> LoadPatientByTokenAsync(string trimmedToken)
    {
        return await _db.Patients
            .Include(p => p.Hospital)
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Allergies.Where(a => !a.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Conditions.Where(c => !c.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Medications.Where(med => !med.IsArchived && med.IsActive))
            .FirstOrDefaultAsync(p => p.EmergencyToken == trimmedToken);
    }

    private async Task<(CurrentStaffContext? Staff, IActionResult? Guard)> AuthorizeLookupAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null)
        {
            var patientCtx = await _userContext.GetCurrentPatientAsync();
            if (patientCtx is not null)
            {
                await _audit.LogPatientEventAsync(
                    patientCtx,
                    AuditActions.EmergencySummaryDenied,
                    "EmergencyLookup",
                    "ProtectedResource",
                    AuditOutcome.Denied,
                    $"Patient account {patientCtx.Patient.PatientIdentifier} denied access to staff emergency lookup.");
                return (null, Forbid());
            }

            return (null, Challenge());
        }

        if (!staff.IsDoctor && !staff.IsNurse && !staff.IsReceivingStaff)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.EmergencySummaryDenied,
                "EmergencyLookup",
                "ProtectedResource",
                AuditOutcome.Denied,
                $"Role '{staff.Role}' denied access to emergency medical summary lookup.");
            return (staff, Forbid());
        }

        return (staff, null);
    }
}
