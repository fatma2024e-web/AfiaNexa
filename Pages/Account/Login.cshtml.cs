using System.ComponentModel.DataAnnotations;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Account;

[AllowAnonymous]
public class LoginModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly MediLinkDbContext _db;
    private readonly AuditService _audit;
    private readonly AppText _t;

    public LoginModel(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        MediLinkDbContext db,
        AuditService audit,
        AppText t)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _db = db;
        _audit = audit;
        _t = t;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required, DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return User.IsInRole(AppRoles.Patient)
                ? RedirectToPage("/Portal/Index")
                : RedirectToPage("/Index");
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var email = Input.Email.Trim();
        var user = await _db.Users
            .Include(u => u.Hospital)
            .FirstOrDefaultAsync(u => u.NormalizedEmail == email.ToUpperInvariant());

        if (user is null)
        {
            await _audit.LogAsync(
                null,
                AuditActions.SignInFailed,
                "System",
                "Auth",
                AuditOutcome.Failed,
                $"Failed sign-in attempt for unrecognized account '{email}'.",
                overrideActorIdentifier: email);

            ModelState.AddModelError(string.Empty, _t.Pick("بيانات الدخول غير صحيحة أو الحساب غير نشط.", "Invalid credentials or account inactive."));
            return Page();
        }

        if (!user.IsActive)
        {
            await _audit.LogAsync(
                null,
                AuditActions.SignInFailed,
                "User",
                user.Id,
                AuditOutcome.Denied,
                $"Blocked sign-in attempt for deactivated account '{email}'.",
                overrideHospitalId: user.HospitalId,
                overrideActorIdentifier: email);

            ModelState.AddModelError(string.Empty, _t.Pick("هذا الحساب معطّل. تواصل مع مدير المستشفى.", "This account is deactivated. Contact your Hospital Administrator."));
            return Page();
        }

        var result = await _signInManager.PasswordSignInAsync(
            user.UserName!,
            Input.Password,
            isPersistent: false,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "Unassigned";

            if (role == AppRoles.Patient)
            {
                var linkedPatient = await _db.Patients.FirstOrDefaultAsync(p => p.LinkedUserId == user.Id);
                if (linkedPatient is null)
                {
                    await _signInManager.SignOutAsync();
                    await _audit.LogAsync(
                        null,
                        AuditActions.SignInFailed,
                        "User",
                        user.Id,
                        AuditOutcome.Denied,
                        $"Blocked sign-in for unlinked patient account '{email}'.",
                        overrideHospitalId: user.HospitalId,
                        overrideActorIdentifier: email);

                    ModelState.AddModelError(string.Empty, _t.Pick("حساب المريض غير مرتبط بملف موثق. يرجى مراجعة طاقم المستشفى.", "Patient account is not linked to a verified patient record. Contact hospital staff."));
                    return Page();
                }

                await _audit.LogPatientEventAsync(
                    new CurrentPatientContext(user, linkedPatient),
                    AuditActions.SignInSuccess,
                    "Patient",
                    linkedPatient.PatientIdentifier,
                    AuditOutcome.Success,
                    $"Patient signed in to portal for {linkedPatient.PatientIdentifier}.");

                if (!string.IsNullOrWhiteSpace(ReturnUrl) && Url.IsLocalUrl(ReturnUrl) && ReturnUrl.StartsWith("/Portal", StringComparison.OrdinalIgnoreCase))
                {
                    return LocalRedirect(ReturnUrl);
                }

                return RedirectToPage("/Portal/Index");
            }

            var staffCtx = new CurrentStaffContext(user, role, user.Hospital!);

            await _audit.LogAsync(
                staffCtx,
                AuditActions.SignInSuccess,
                "User",
                user.Id,
                AuditOutcome.Success,
                $"Staff member signed in to {user.Hospital?.Code ?? "facility"}.");

            if (!string.IsNullOrWhiteSpace(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
            {
                return LocalRedirect(ReturnUrl);
            }

            return RedirectToPage("/Index");
        }

        var reason = result.IsLockedOut
            ? "Account temporarily locked due to repeated failed attempts."
            : "Invalid credentials.";

        await _audit.LogAsync(
            null,
            AuditActions.SignInFailed,
            "User",
            user.Id,
            AuditOutcome.Failed,
            $"Failed sign-in attempt for '{email}': {reason}",
            overrideHospitalId: user.HospitalId,
            overrideActorIdentifier: email);

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? _t.Pick("تم قفل الحساب مؤقتاً بسبب محاولات دخول متكررة فاشلة. حاول بعد 5 دقائق.", "Account temporarily locked after multiple failed attempts. Try again in 5 minutes.")
            : _t.Pick("البريد الإلكتروني أو كلمة المرور غير صحيحة.", "Invalid email or password."));

        return Page();
    }
}
