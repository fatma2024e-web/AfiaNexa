using System.Text;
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
public class QrCardModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly QrCodeService _qrService;
    private readonly AuditService _audit;
    private readonly AppText _t;

    public QrCardModel(
        MediLinkDbContext db,
        UserContextService userContext,
        QrCodeService qrService,
        AuditService audit,
        AppText t)
    {
        _db = db;
        _userContext = userContext;
        _qrService = qrService;
        _audit = audit;
        _t = t;
    }

    public Patient Patient { get; set; } = default!;
    public string LookupUrl { get; set; } = string.Empty;
    public string QrDataUri { get; set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var (_, patient, error) = await LoadAuthorizedPatientAsync(id);
        if (error is not null) return error;

        Patient = patient!;
        LookupUrl = BuildLookupUrl(patient!.EmergencyToken);
        var png = _qrService.GeneratePngBytes(LookupUrl, 10);
        QrDataUri = $"data:image/png;base64,{Convert.ToBase64String(png)}";
        return Page();
    }

    public async Task<IActionResult> OnPostRegenerateQrAsync(Guid id)
    {
        var (staff, patient, error) = await LoadAuthorizedPatientAsync(id);
        if (error is not null) return error;

        var now = DateTime.UtcNow;
        patient!.EmergencyToken = _qrService.GenerateOpaqueToken();
        patient.EmergencyTokenIssuedAtUtc = now;
        patient.EmergencyTokenExpiresAtUtc = now.AddDays(90);
        patient.IsEmergencyTokenRevoked = false;
        patient.EmergencyTokenRevokedReason = null;
        patient.UpdatedAtUtc = now;
        await _db.SaveChangesAsync();

        await _audit.LogAsync(
            staff,
            AuditActions.QrTokenRotated,
            "Patient",
            patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Revoked previous emergency QR token and issued a replacement 90-day opaque token for {patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = _t.Pick(
            "تم إبطال رمز QR السابق وإصدار رمز جديد مبهم لمدة ٩٠ يوماً بنجاح.",
            "Previous QR token revoked and a new 90-day opaque QR token was issued.");

        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRevokeQrAsync(Guid id, string? revokeReason)
    {
        var (staff, patient, error) = await LoadAuthorizedPatientAsync(id);
        if (error is not null) return error;

        patient!.IsEmergencyTokenRevoked = true;
        patient.EmergencyTokenRevokedReason = string.IsNullOrWhiteSpace(revokeReason)
            ? "Revoked by hospital staff"
            : revokeReason.Trim();
        patient.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _audit.LogAsync(
            staff,
            AuditActions.QrTokenRevoked,
            "Patient",
            patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Revoked emergency QR token for {patient.PatientIdentifier} (Reason: {patient.EmergencyTokenRevokedReason}).");

        TempData["SuccessMessage"] = _t.Pick(
            "تم إبطال رمز QR للطوارئ فوراً. لن يعمل هذا الرمز عند المسح.",
            "Emergency QR token revoked immediately. Existing QR cards will now be rejected.");

        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnGetDownloadPngAsync(Guid id)
    {
        var (_, patient, error) = await LoadAuthorizedPatientAsync(id);
        if (error is not null) return error;

        var url = BuildLookupUrl(patient!.EmergencyToken);
        var png = _qrService.GeneratePngBytes(url, 12);
        return File(png, "image/png", $"MediLink-QR-{patient.PatientIdentifier}.png");
    }

    public async Task<IActionResult> OnGetDownloadSvgAsync(Guid id)
    {
        var (_, patient, error) = await LoadAuthorizedPatientAsync(id);
        if (error is not null) return error;

        var url = BuildLookupUrl(patient!.EmergencyToken);
        var svg = _qrService.GenerateSvg(url, 8);
        return File(Encoding.UTF8.GetBytes(svg), "image/svg+xml", $"MediLink-QR-{patient.PatientIdentifier}.svg");
    }

    private string BuildLookupUrl(string token) =>
        Url.Page("/Emergency/Lookup", pageHandler: null, values: new { token }, protocol: Request.Scheme)
        ?? $"/Emergency/Lookup?token={token}";

    private async Task<(CurrentStaffContext? Staff, Patient? Patient, IActionResult? ErrorResult)> LoadAuthorizedPatientAsync(Guid id)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return (null, null, Challenge());

        var patient = await _db.Patients
            .Include(p => p.Hospital)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (patient is null) return (staff, null, NotFound());

        if (patient.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.PatientViewed, "Patient", patient.PatientIdentifier,
                AuditOutcome.Denied, $"Cross-hospital QR card access denied for {patient.PatientIdentifier}.");
            return (staff, null, Forbid());
        }

        return (staff, patient, null);
    }
}
