using System.Text;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MediLink.Pages.Portal;

[Authorize(Policy = AppPolicies.CanAccessPatientPortal)]
public class QrCardModel : PageModel
{
    private readonly UserContextService _userContext;
    private readonly QrCodeService _qrService;

    public QrCardModel(UserContextService userContext, QrCodeService qrService)
    {
        _userContext = userContext;
        _qrService = qrService;
    }

    public CurrentPatientContext PatientContext { get; set; } = default!;
    public string LookupUrl { get; set; } = string.Empty;
    public string QrDataUri { get; set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync()
    {
        var patientCtx = await _userContext.GetCurrentPatientAsync();
        if (patientCtx is null) return Forbid();

        PatientContext = patientCtx;
        LookupUrl = BuildLookupUrl(patientCtx.Patient.EmergencyToken);
        var png = _qrService.GeneratePngBytes(LookupUrl, 10);
        QrDataUri = $"data:image/png;base64,{Convert.ToBase64String(png)}";
        return Page();
    }

    public async Task<IActionResult> OnGetDownloadPngAsync()
    {
        var patientCtx = await _userContext.GetCurrentPatientAsync();
        if (patientCtx is null) return Forbid();

        var url = BuildLookupUrl(patientCtx.Patient.EmergencyToken);
        var png = _qrService.GeneratePngBytes(url, 12);
        return File(png, "image/png", $"MediLink-QR-{patientCtx.Patient.PatientIdentifier}.png");
    }

    public async Task<IActionResult> OnGetDownloadSvgAsync()
    {
        var patientCtx = await _userContext.GetCurrentPatientAsync();
        if (patientCtx is null) return Forbid();

        var url = BuildLookupUrl(patientCtx.Patient.EmergencyToken);
        var svg = _qrService.GenerateSvg(url, 8);
        return File(Encoding.UTF8.GetBytes(svg), "image/svg+xml", $"MediLink-QR-{patientCtx.Patient.PatientIdentifier}.svg");
    }

    private string BuildLookupUrl(string token) =>
        Url.Page("/Emergency/Lookup", pageHandler: null, values: new { token }, protocol: Request.Scheme)
        ?? $"/Emergency/Lookup?token={token}";
}
