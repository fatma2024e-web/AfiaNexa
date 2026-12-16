using System.ComponentModel.DataAnnotations;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MediLink.Pages.Portal;

[Authorize(Policy = AppPolicies.CanAccessPatientPortal)]
public class CredentialsModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;

    public CredentialsModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        UserContextService userContext,
        AuditService audit)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _userContext = userContext;
        _audit = audit;
    }

    public CurrentPatientContext PatientContext { get; set; } = default!;

    [BindProperty] public PasswordInputModel PasswordInput { get; set; } = new();
    [BindProperty] public EmailInputModel EmailInput { get; set; } = new();

    public class PasswordInputModel
    {
        [Required, DataType(DataType.Password), Display(Name = "Current Password")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), MinLength(10), Display(Name = "New Password")]
        public string NewPassword { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), Compare(nameof(NewPassword)), Display(Name = "Confirm New Password")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class EmailInputModel
    {
        [Required, EmailAddress, MaxLength(150), Display(Name = "New Sign-In Email")]
        public string NewEmail { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), Display(Name = "Confirm Current Password")]
        public string CurrentPassword { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var patientCtx = await _userContext.GetCurrentPatientAsync();
        if (patientCtx is null) return Forbid();

        PatientContext = patientCtx;
        EmailInput.NewEmail = patientCtx.User.Email ?? string.Empty;
        return Page();
    }

    public async Task<IActionResult> OnPostChangePasswordAsync()
    {
        var patientCtx = await _userContext.GetCurrentPatientAsync();
        if (patientCtx is null) return Forbid();
        PatientContext = patientCtx;
        EmailInput.NewEmail = patientCtx.User.Email ?? string.Empty;

        // Clear validation errors belonging to the sibling email form
        foreach (var key in ModelState.Keys.Where(k => k.StartsWith("EmailInput.", StringComparison.Ordinal)).ToList())
        {
            ModelState.Remove(key);
        }

        if (!ModelState.IsValid) return Page();

        var result = await _userManager.ChangePasswordAsync(
            patientCtx.User,
            PasswordInput.CurrentPassword,
            PasswordInput.NewPassword);

        if (!result.Succeeded)
        {
            foreach (var err in result.Errors)
            {
                ModelState.AddModelError(string.Empty, err.Description);
            }
            return Page();
        }

        await _signInManager.RefreshSignInAsync(patientCtx.User);
        await _audit.LogPatientEventAsync(
            patientCtx,
            AuditActions.PatientCredentialsUpdated,
            "Patient",
            patientCtx.Patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Patient updated portal password for {patientCtx.Patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = "Your portal password has been updated.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostChangeEmailAsync()
    {
        var patientCtx = await _userContext.GetCurrentPatientAsync();
        if (patientCtx is null) return Forbid();
        PatientContext = patientCtx;

        foreach (var key in ModelState.Keys.Where(k => k.StartsWith("PasswordInput.", StringComparison.Ordinal)).ToList())
        {
            ModelState.Remove(key);
        }

        if (!ModelState.IsValid) return Page();

        var passwordValid = await _userManager.CheckPasswordAsync(patientCtx.User, EmailInput.CurrentPassword);
        if (!passwordValid)
        {
            ModelState.AddModelError("EmailInput.CurrentPassword", "Current password is incorrect.");
            return Page();
        }

        var trimmedEmail = EmailInput.NewEmail.Trim();
        var existing = await _userManager.FindByEmailAsync(trimmedEmail);
        if (existing is not null && existing.Id != patientCtx.UserId)
        {
            ModelState.AddModelError("EmailInput.NewEmail", "This email address is already in use.");
            return Page();
        }

        var setEmailResult = await _userManager.SetEmailAsync(patientCtx.User, trimmedEmail);
        var setUserResult = setEmailResult.Succeeded
            ? await _userManager.SetUserNameAsync(patientCtx.User, trimmedEmail)
            : IdentityResult.Failed();

        if (!setEmailResult.Succeeded || !setUserResult.Succeeded)
        {
            foreach (var err in setEmailResult.Errors.Concat(setUserResult.Errors))
            {
                ModelState.AddModelError(string.Empty, err.Description);
            }
            return Page();
        }

        patientCtx.User.EmailConfirmed = true;
        await _userManager.UpdateAsync(patientCtx.User);
        await _signInManager.RefreshSignInAsync(patientCtx.User);

        await _audit.LogPatientEventAsync(
            patientCtx,
            AuditActions.PatientCredentialsUpdated,
            "Patient",
            patientCtx.Patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Patient updated portal sign-in email for {patientCtx.Patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = $"Your sign-in email has been updated to {trimmedEmail}.";
        return RedirectToPage();
    }
}
