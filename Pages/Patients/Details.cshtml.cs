using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Patients;

[Authorize(Policy = AppPolicies.CanAccessPatients)]
public class DetailsModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly QrCodeService _qrService;
    private readonly AuditService _audit;
    private readonly AssistiveAiService _aiService;
    private readonly AppText _t;

    public DetailsModel(
        MediLinkDbContext db,
        UserContextService userContext,
        QrCodeService qrService,
        AuditService audit,
        AssistiveAiService aiService,
        AppText t)
    {
        _db = db;
        _userContext = userContext;
        _qrService = qrService;
        _audit = audit;
        _aiService = aiService;
        _t = t;
    }

    public Patient Patient { get; set; } = default!;
    public CurrentStaffContext Staff { get; set; } = default!;
    public string QrDataUri { get; set; } = string.Empty;
    public string EmergencyLookupUrl { get; set; } = string.Empty;
    public MedicalHistorySummaryResult? HistorySummary { get; set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        var patient = await LoadPatientAsync(id);
        if (patient is null) return NotFound();

        if (patient.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.PatientViewed, "Patient", patient.PatientIdentifier,
                AuditOutcome.Denied, $"Cross-hospital patient profile access blocked for {patient.PatientIdentifier}.");
            return Forbid();
        }

        Patient = patient;
        BuildQrAssets(patient);

        await _audit.LogAsync(staff, AuditActions.PatientViewed, "Patient", patient.PatientIdentifier,
            AuditOutcome.Success, $"Viewed patient profile {patient.PatientIdentifier}.");

        return Page();
    }

    public async Task<IActionResult> OnPostSummarizeAsync(Guid id)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        var patient = await LoadPatientAsync(id);
        if (patient is null) return NotFound();

        if (patient.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.AiAssistUsed, "Patient", patient.PatientIdentifier,
                AuditOutcome.Denied, $"Cross-hospital AI summary attempt blocked for {patient.PatientIdentifier}.");
            return Forbid();
        }

        Patient = patient;
        BuildQrAssets(patient);
        HistorySummary = _aiService.SummarizeMedicalHistory(patient, _t.IsArabic);

        await _audit.LogAsync(staff, AuditActions.AiAssistUsed, "Patient", patient.PatientIdentifier,
            AuditOutcome.Success, $"Generated assistive medical history summary for patient {patient.PatientIdentifier}.");

        return Page();
    }

    private async Task<Patient?> LoadPatientAsync(Guid id)
    {
        return await _db.Patients
            .Include(p => p.Hospital)
            .Include(p => p.LinkedUser)
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Allergies.Where(a => !a.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Conditions.Where(c => !c.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Medications.Where(med => !med.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Surgeries.Where(s => !s.IsArchived))
            .Include(p => p.Encounters)
                .ThenInclude(e => e.DoctorUser)
            .Include(p => p.Encounters)
                .ThenInclude(e => e.Hospital)
            .Include(p => p.Referrals)
                .ThenInclude(r => r.ToHospital)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    private void BuildQrAssets(Patient patient)
    {
        EmergencyLookupUrl = Url.Page(
            "/Emergency/Lookup",
            pageHandler: null,
            values: new { token = patient.EmergencyToken },
            protocol: Request.Scheme) ?? $"/Emergency/Lookup?token={patient.EmergencyToken}";

        var png = _qrService.GeneratePngBytes(EmergencyLookupUrl, 6);
        QrDataUri = $"data:image/png;base64,{Convert.ToBase64String(png)}";
    }
}
