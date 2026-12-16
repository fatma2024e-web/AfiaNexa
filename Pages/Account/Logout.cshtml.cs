using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MediLink.Pages.Account;

public class LogoutModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;

    public LogoutModel(
        SignInManager<ApplicationUser> signInManager,
        UserContextService userContext,
        AuditService audit)
    {
        _signInManager = signInManager;
        _userContext = userContext;
        _audit = audit;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        var patient = staff is null ? await _userContext.GetCurrentPatientAsync() : null;
        await _signInManager.SignOutAsync();

        if (staff is not null)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.SignOut,
                "User",
                staff.UserId,
                AuditOutcome.Success,
                $"Staff member signed out from {staff.Hospital.Code}.");
        }
        else if (patient is not null)
        {
            await _audit.LogPatientEventAsync(
                patient,
                AuditActions.SignOut,
                "Patient",
                patient.Patient.PatientIdentifier,
                AuditOutcome.Success,
                $"Patient signed out from portal ({patient.Patient.PatientIdentifier}).");
        }

        return RedirectToPage("/Account/Login");
    }
}
