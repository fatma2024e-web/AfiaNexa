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
using Microsoft.EntityFrameworkCore.Storage;

namespace MediLink.Pages.Patients;

[Authorize(Policy = AppPolicies.CanManagePatientAccounts)]
public class ActivateAccountModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;
    private readonly AppText _text;
    private readonly ILogger<ActivateAccountModel> _logger;

    public ActivateAccountModel(
        MediLinkDbContext db,
        UserManager<ApplicationUser> userManager,
        UserContextService userContext,
        AuditService audit,
        AppText text,
        ILogger<ActivateAccountModel> logger)
    {
        _db = db;
        _userManager = userManager;
        _userContext = userContext;
        _audit = audit;
        _text = text;
        _logger = logger;
    }

    public CurrentStaffContext Staff { get; set; } = default!;
    public Patient Patient { get; set; } = default!;

    [BindProperty] public ActivateInputModel ActivateInput { get; set; } = new();
    [BindProperty] public string? NewTemporaryPassword { get; set; }

    public class ActivateInputModel
    {
        [Required, EmailAddress, MaxLength(150), Display(Name = "Patient Portal Sign-In Email")]
        public string Email { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), MinLength(10), Display(Name = "Initial Temporary Password")]
        public string TemporaryPassword { get; set; } = string.Empty;

        [Display(Name = "I confirm this patient's identity has been verified in person / per facility protocol.")]
        public bool IdentityVerified { get; set; }

        public bool TemporaryPasswordHandedToPatient { get; set; }

        [Required, MaxLength(150), Display(Name = "Verification Method")]
        public string VerificationMethod { get; set; } = "In-person DOB and synthetic ID check";
    }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var (staff, patient, error) = await LoadAuthorizedPatientAsync(id);
        if (error is not null) return error;

        Staff = staff!;
        Patient = patient!;
        ActivateInput.Email = patient!.Email ?? $"{patient.PatientIdentifier.ToLowerInvariant()}@patient.medilink.demo";
        return Page();
    }

    public async Task<IActionResult> OnPostActivateAsync(Guid id)
    {
        var (staff, patient, error) = await LoadAuthorizedPatientAsync(id);
        if (error is not null) return error;

        Staff = staff!;
        Patient = patient!;

        if (patient!.LinkedUserId is not null)
        {
            TempData["ErrorMessage"] = _text.Pick("هذا المريض لديه حساب بوابة مرتبط بالفعل.", "This patient record already has a linked portal account.");
            return RedirectToPage(new { id });
        }

        if (!ActivateInput.IdentityVerified)
        {
            ModelState.AddModelError("ActivateInput.IdentityVerified", _text.Pick(
                "يجب تأكيد التحقق من هوية المريض قبل تفعيل الحساب.",
                "Confirm the patient's identity before activating the account."));
        }

        if (!ActivateInput.TemporaryPasswordHandedToPatient)
        {
            ModelState.AddModelError("ActivateInput.TemporaryPasswordHandedToPatient", _text.Pick(
                "يجب تسليم كلمة المرور المؤقتة للمريض بطريقة آمنة ليتمكن من الدخول وتغييرها.",
                "Confirm that the temporary password was securely handed to the patient so they can sign in and change it."));
        }

        var email = ActivateInput.Email.Trim();
        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            ModelState.AddModelError("ActivateInput.Email", _text.Pick("هذا البريد مستخدم بالفعل. اختاري بريد دخول آخر.", "This email is already in use. Choose another sign-in email."));
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        IDbContextTransaction? transaction = null;
        try
        {
            // Keep account creation, Patient-role assignment, record linking, and audit entry atomic.
            transaction = await _db.Database.BeginTransactionAsync();
            var portalUser = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = patient.FullName,
                JobTitle = "Patient Portal User",
                HospitalId = patient.HospitalId,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };

            var createResult = await _userManager.CreateAsync(portalUser, ActivateInput.TemporaryPassword);
            if (!createResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(createResult.Errors);
                return Page();
            }

            var roleResult = await _userManager.AddToRoleAsync(portalUser, AppRoles.Patient);
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(roleResult.Errors);
                return Page();
            }

            patient.LinkedUserId = portalUser.Id;
            patient.AccountActivatedAtUtc = DateTime.UtcNow;
            patient.AccountActivatedByUserId = staff!.UserId;
            await _db.SaveChangesAsync();

            await _audit.LogAsync(
                staff,
                AuditActions.PatientAccountActivated,
                "Patient",
                patient.PatientIdentifier,
                AuditOutcome.Success,
                $"Staff activated linked Patient Portal account '{portalUser.Email}' for {patient.PatientIdentifier} after identity verification.");

            await transaction.CommitAsync();
            TempData["SuccessMessage"] = _text.Pick(
                $"تم تفعيل حساب بوابة المريض {portalUser.Email} وربطه بالملف {patient.PatientIdentifier}.",
                $"Patient portal account '{portalUser.Email}' activated and linked to {patient.PatientIdentifier}.");
            return RedirectToPage(new { id });
        }
        catch (DbUpdateConcurrencyException ex)
        {
            if (transaction is not null) await transaction.RollbackAsync();
            _logger.LogWarning(ex, "Patient portal activation concurrency conflict for patient {PatientIdentifier}.", patient.PatientIdentifier);
            TempData["ErrorMessage"] = _text.Pick(
                "تعذر التفعيل لأن ملف المريض تغيّر أثناء العملية. أعيدي تحميل الصفحة وتحققي من حالة الحساب.",
                "Activation could not finish because the patient record changed during the operation. Reload and check the account status.");
            return RedirectToPage(new { id });
        }
        catch (DbUpdateException ex)
        {
            if (transaction is not null) await transaction.RollbackAsync();
            _logger.LogError(ex, "Database error while activating patient portal account for {PatientIdentifier}.", patient.PatientIdentifier);
            ModelState.AddModelError(string.Empty, _text.Pick(
                "لم يتم حفظ التفعيل. راجعي البريد الإلكتروني وحالة الحساب، ثم حاولي مرة أخرى.",
                "The activation was not saved. Check the email and account status, then try again."));
            return Page();
        }
        catch (Exception ex)
        {
            if (transaction is not null) await transaction.RollbackAsync();
            _logger.LogError(ex, "Unexpected patient portal activation failure for {PatientIdentifier}.", patient.PatientIdentifier);
            ModelState.AddModelError(string.Empty, _text.Pick(
                "حدث خطأ أثناء التفعيل ولم يتم تأكيد إنشاء الحساب. راجعي سجل التشغيل قبل إعادة المحاولة.",
                "An error interrupted activation. The account was not confirmed. Check the application log before retrying."));
            return Page();
        }
        finally
        {
            if (transaction is not null) await transaction.DisposeAsync();
        }
    }

    private void AddIdentityErrors(IEnumerable<IdentityError> errors)
    {
        foreach (var error in errors)
        {
            var message = error.Code switch
            {
                "DuplicateUserName" or "DuplicateEmail" => _text.Pick("هذا البريد مستخدم بالفعل. اختاري بريدًا آخر.", "This email is already in use. Choose another."),
                "PasswordTooShort" => _text.Pick("كلمة المرور يجب أن تتكون من ١٠ أحرف على الأقل.", "The password must contain at least 10 characters."),
                "PasswordRequiresDigit" => _text.Pick("كلمة المرور يجب أن تحتوي على رقم.", "The password must include a number."),
                "PasswordRequiresUpper" => _text.Pick("كلمة المرور يجب أن تحتوي على حرف كبير.", "The password must include an uppercase letter."),
                "PasswordRequiresLower" => _text.Pick("كلمة المرور يجب أن تحتوي على حرف صغير.", "The password must include a lowercase letter."),
                "PasswordRequiresNonAlphanumeric" => _text.Pick("كلمة المرور يجب أن تحتوي على رمز مثل ! أو #.", "The password must include a symbol such as ! or #."),
                _ => _text.Pick("تعذر إنشاء الحساب بهذه البيانات. راجعي البريد وكلمة المرور.", "The account could not be created with these details. Check the email and password.")
            };
            ModelState.AddModelError(string.Empty, message);
        }
    }

    public async Task<IActionResult> OnPostToggleStatusAsync(Guid id)
    {
        var (staff, patient, error) = await LoadAuthorizedPatientAsync(id);
        if (error is not null) return error;

        if (patient!.LinkedUser is null)
        {
            TempData["ErrorMessage"] = "No linked patient portal account exists yet.";
            return RedirectToPage(new { id });
        }

        patient.LinkedUser.IsActive = !patient.LinkedUser.IsActive;
        await _userManager.UpdateAsync(patient.LinkedUser);

        var statusLabel = patient.LinkedUser.IsActive ? "Activated" : "Deactivated";
        await _audit.LogAsync(
            staff,
            AuditActions.PatientAccountStatusChanged,
            "Patient",
            patient.PatientIdentifier,
            AuditOutcome.Success,
            $"{statusLabel} patient portal access for {patient.PatientIdentifier} ({patient.LinkedUser.Email}).");

        TempData["SuccessMessage"] = $"Patient portal account is now {statusLabel.ToLowerInvariant()}.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostResetPasswordAsync(Guid id)
    {
        var (staff, patient, error) = await LoadAuthorizedPatientAsync(id);
        if (error is not null) return error;
        Staff = staff!;
        Patient = patient!;

        if (patient!.LinkedUser is null)
        {
            TempData["ErrorMessage"] = "No linked patient portal account exists yet.";
            return RedirectToPage(new { id });
        }

        if (string.IsNullOrWhiteSpace(NewTemporaryPassword) || NewTemporaryPassword.Length < 10)
        {
            TempData["ErrorMessage"] = "Temporary password must be at least 10 characters and meet complexity rules.";
            return RedirectToPage(new { id });
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(patient.LinkedUser);
        var result = await _userManager.ResetPasswordAsync(patient.LinkedUser, token, NewTemporaryPassword);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = string.Join(" ", result.Errors.Select(e => e.Description));
            return RedirectToPage(new { id });
        }

        await _audit.LogAsync(
            staff,
            AuditActions.PatientAccountStatusChanged,
            "Patient",
            patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Staff issued temporary password reset for patient portal account {patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = "Temporary password updated for the patient portal account.";
        return RedirectToPage(new { id });
    }

    private async Task<(CurrentStaffContext? Staff, Patient? Patient, IActionResult? Error)> LoadAuthorizedPatientAsync(Guid id)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return (null, null, Challenge());

        var patient = await _db.Patients
            .Include(p => p.Hospital)
            .Include(p => p.LinkedUser)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (patient is null) return (staff, null, NotFound());

        if (patient.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.PatientAccountActivated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Denied, $"Cross-hospital patient account activation attempt blocked for {patient.PatientIdentifier}.");
            return (staff, null, Forbid());
        }

        return (staff, patient, null);
    }
}
