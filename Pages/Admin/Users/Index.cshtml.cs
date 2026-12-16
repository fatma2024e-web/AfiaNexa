using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Admin.Users;

[Authorize(Policy = AppPolicies.CanManageUsers)]
public class IndexModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly UserContextService _userContext;

    public IndexModel(
        MediLinkDbContext db,
        UserManager<ApplicationUser> userManager,
        UserContextService userContext)
    {
        _db = db;
        _userManager = userManager;
        _userContext = userContext;
    }

    public CurrentStaffContext Staff { get; set; } = default!;
    public IList<UserRow> Users { get; set; } = new List<UserRow>();

    public record UserRow(string Id, string FullName, string Email, string JobTitle, string Role, string HospitalCode, bool IsActive);

    public async Task<IActionResult> OnGetAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        var facilityUsers = await _db.Users
            .Include(u => u.Hospital)
            .Where(u => u.HospitalId == staff.HospitalId)
            .OrderBy(u => u.FullName)
            .ToListAsync();

        foreach (var u in facilityUsers)
        {
            var roles = await _userManager.GetRolesAsync(u);
            var role = roles.FirstOrDefault() ?? "Unassigned";
            if (role == AppRoles.Patient) continue;

            Users.Add(new UserRow(
                u.Id,
                u.FullName,
                u.Email ?? string.Empty,
                u.JobTitle,
                AppRoles.GetDisplayName(role),
                u.Hospital?.Code ?? string.Empty,
                u.IsActive));
        }

        return Page();
    }
}
