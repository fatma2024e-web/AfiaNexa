using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Portal;

[Authorize(Policy = AppPolicies.CanAccessPatientPortal)]
public class IndexModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;
    private readonly QrCodeService _qrService;

    public IndexModel(MediLinkDbContext db, UserContextService userContext, AuditService audit, QrCodeService qrService)
    {
        _db = db;
        _userContext = userContext;
        _audit = audit;
        _qrService = qrService;
    }

    public CurrentPatientContext PatientContext { get; set; } = default!;
    public Patient PatientRecord { get; set; } = default!;
    public string QrDataUri { get; set; } = string.Empty;
    public string QrLookupUrl { get; set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync()
    {
        var patientCtx = await _userContext.GetCurrentPatientAsync();
        if (patientCtx is null)
        {
            return Forbid();
        }

        var loaded = await _db.Patients
            .Include(p => p.Hospital)
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Allergies.Where(a => !a.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Conditions.Where(c => !c.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Medications.Where(med => !med.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Surgeries.Where(s => !s.IsArchived))
            .Include(p => p.Encounters)
                .ThenInclude(e => e.Hospital)
            .Include(p => p.Referrals)
                .ThenInclude(r => r.ToHospital)
            .FirstOrDefaultAsync(p => p.Id == patientCtx.PatientId && p.LinkedUserId == patientCtx.UserId);

        if (loaded is null)
        {
            return Forbid();
        }

        PatientContext = patientCtx;
        PatientRecord = loaded;
        QrLookupUrl = BuildLookupUrl(loaded.EmergencyToken);
        QrDataUri = $"data:image/png;base64,{Convert.ToBase64String(_qrService.GeneratePngBytes(QrLookupUrl, 10))}";

        await _audit.LogPatientEventAsync(
            patientCtx,
            AuditActions.PatientPortalViewed,
            "Patient",
            loaded.PatientIdentifier,
            AuditOutcome.Success,
            $"Patient viewed read-only portal summary for {loaded.PatientIdentifier}.");

        return Page();
    }

    public async Task<IActionResult> OnGetDownloadQrPngAsync()
    {
        var patientCtx = await _userContext.GetCurrentPatientAsync();
        if (patientCtx is null) return Forbid();

        var patient = await _db.Patients.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == patientCtx.PatientId && p.LinkedUserId == patientCtx.UserId);
        if (patient is null) return Forbid();

        var lookupUrl = BuildLookupUrl(patient.EmergencyToken);
        await _audit.LogPatientEventAsync(patientCtx, AuditActions.PatientQrCardViewed, "Patient", patient.PatientIdentifier,
            AuditOutcome.Success, $"Patient downloaded their own emergency QR card for {patient.PatientIdentifier}.");
        return File(_qrService.GeneratePngBytes(lookupUrl, 12), "image/png", $"MediLink-QR-{patient.PatientIdentifier}.png");
    }

    private string BuildLookupUrl(string token) =>
        Url.Page("/Emergency/Lookup", pageHandler: null, values: new { token }, protocol: Request.Scheme)
        ?? $"/Emergency/Lookup?token={token}";
}
