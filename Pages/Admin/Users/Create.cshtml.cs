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
public class CreateModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;

    public CreateModel(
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

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required, MaxLength(120), Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [Required, EmailAddress, MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(100), Display(Name = "Job Title")]
        public string JobTitle { get; set; } = string.Empty;

        [Required]
        public string Role { get; set; } = AppRoles.Nurse;

        [Required, Display(Name = "Assigned Virtual Hospital")]
        public Guid HospitalId { get; set; }

        [Required, DataType(DataType.Password), MinLength(10)]
        public string Password { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        Hospitals = await _db.Hospitals.OrderBy(h => h.Name).ToListAsync();
        Input.HospitalId = staff.HospitalId;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        Hospitals = await _db.Hospitals.OrderBy(h => h.Name).ToListAsync();

        if (!AppRoles.StaffRoles.Contains(Input.Role))
        {
            ModelState.AddModelError("Input.Role", "Selected staff role is invalid.");
        }

        var hospital = Hospitals.FirstOrDefault(h => h.Id == Input.HospitalId);
        if (hospital is null)
        {
            ModelState.AddModelError("Input.HospitalId", "Selected virtual hospital does not exist.");
        }

        if (!ModelState.IsValid) return Page();

        var email = Input.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = Input.FullName.Trim(),
            JobTitle = Input.JobTitle.Trim(),
            HospitalId = hospital!.Id,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, Input.Password);
        if (!result.Succeeded)
        {
            foreach (var err in result.Errors)
            {
                ModelState.AddModelError(string.Empty, err.Description);
            }
            return Page();
        }

        await _userManager.AddToRoleAsync(user, Input.Role);

        await _audit.LogAsync(
            staff,
            AuditActions.UserCreated,
            "User",
            user.Email,
            AuditOutcome.Success,
            $"Created staff user '{user.Email}' with role {AppRoles.GetDisplayName(Input.Role)} at {hospital.Code}.");

        TempData["SuccessMessage"] = $"Staff user {user.FullName} created and assigned to {hospital.Name}.";
        return RedirectToPage("/Admin/Users/Index");
    }
}
