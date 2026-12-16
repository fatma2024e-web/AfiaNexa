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

namespace MediLink.Pages.Admin.Users;

[Authorize(Policy = AppPolicies.CanManageUsers)]
public class EditModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;

    public EditModel(
        MediLinkDbContext db,
        UserManager<ApplicationUser> userManager,
        UserContextService userContext,
        AuditService audit)
    {
        _db = db;
        _userManager = userManager;
        _userContext = userContext;
        _audit = audit;
    }

    public IList<Hospital> Hospitals { get; set; } = new List<Hospital>();
    public string UserEmail { get; set; } = string.Empty;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        public string Id { get; set; } = string.Empty;

        [Required, MaxLength(120), Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [Required, MaxLength(100), Display(Name = "Job Title")]
        public string JobTitle { get; set; } = string.Empty;

        [Required]
        public string Role { get; set; } = string.Empty;

        [Required, Display(Name = "Assigned Virtual Hospital")]
        public Guid HospitalId { get; set; }

        [Display(Name = "Account Active")]
        public bool IsActive { get; set; } = true;
    }

    public async Task<IActionResult> OnGetAsync(string id)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        var targetUser = await _db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (targetUser is null) return NotFound();

        if (targetUser.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.UserUpdated, "User", targetUser.Email,
                AuditOutcome.Denied, $"Cross-hospital user management attempt blocked for '{targetUser.Email}'.");
            return Forbid();
        }

        Hospitals = await _db.Hospitals.OrderBy(h => h.Name).ToListAsync();
        UserEmail = targetUser.Email ?? string.Empty;

        var roles = await _userManager.GetRolesAsync(targetUser);
        if (roles.Contains(AppRoles.Patient))
        {
            return Forbid();
        }

        Input = new InputModel
        {
            Id = targetUser.Id,
            FullName = targetUser.FullName,
            JobTitle = targetUser.JobTitle,
            Role = roles.FirstOrDefault() ?? AppRoles.Nurse,
            HospitalId = targetUser.HospitalId,
            IsActive = targetUser.IsActive
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        Hospitals = await _db.Hospitals.OrderBy(h => h.Name).ToListAsync();

        var targetUser = await _db.Users.FirstOrDefaultAsync(u => u.Id == Input.Id);
        if (targetUser is null) return NotFound();

        if (targetUser.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.UserUpdated, "User", targetUser.Email,
                AuditOutcome.Denied, $"Cross-hospital user update blocked for '{targetUser.Email}'.");
            return Forbid();
        }

        UserEmail = targetUser.Email ?? string.Empty;

        if (!AppRoles.StaffRoles.Contains(Input.Role))
        {
            ModelState.AddModelError("Input.Role", "Selected staff role is invalid.");
        }

        var hospital = Hospitals.FirstOrDefault(h => h.Id == Input.HospitalId);
        if (hospital is null)
        {
            ModelState.AddModelError("Input.HospitalId", "Selected virtual hospital does not exist.");
        }

        if (targetUser.Id == staff.UserId && !Input.IsActive)
        {
            ModelState.AddModelError("Input.IsActive", "You cannot deactivate your own active administrator account.");
        }

        if (!ModelState.IsValid) return Page();

        var currentRoles = await _userManager.GetRolesAsync(targetUser);
        if (currentRoles.Contains(AppRoles.Patient))
        {
            return Forbid();
        }
        var previousRole = currentRoles.FirstOrDefault() ?? "Unassigned";

        targetUser.FullName = Input.FullName.Trim();
        targetUser.JobTitle = Input.JobTitle.Trim();
        targetUser.HospitalId = hospital!.Id;
        targetUser.IsActive = Input.IsActive;

        await _userManager.UpdateAsync(targetUser);

        if (previousRole != Input.Role)
        {
            if (currentRoles.Count > 0)
            {
                await _userManager.RemoveFromRolesAsync(targetUser, currentRoles);
            }
            await _userManager.AddToRoleAsync(targetUser, Input.Role);

            await _audit.LogAsync(
                staff,
                AuditActions.UserRoleChanged,
                "User",
                targetUser.Email,
                AuditOutcome.Success,
                $"Changed role for '{targetUser.Email}' from {AppRoles.GetDisplayName(previousRole)} to {AppRoles.GetDisplayName(Input.Role)}.");
        }
        else
        {
            await _audit.LogAsync(
                staff,
                AuditActions.UserUpdated,
                "User",
                targetUser.Email,
                AuditOutcome.Success,
                $"Updated account details/status for '{targetUser.Email}' (Hospital: {hospital.Code}, Active: {targetUser.IsActive}).");
        }

        TempData["SuccessMessage"] = $"Updated staff account for {targetUser.FullName}.";
        return RedirectToPage("/Admin/Users/Index");
    }
}
