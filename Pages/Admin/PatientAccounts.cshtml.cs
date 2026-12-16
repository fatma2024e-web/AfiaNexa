using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Admin;

[Authorize(Policy = AppPolicies.CanManageUsers)]
public class PatientAccountsModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;

    public PatientAccountsModel(MediLinkDbContext db, UserContextService userContext)
    {
        _db = db;
        _userContext = userContext;
    }

    public CurrentStaffContext Staff { get; set; } = default!;
    public IList<Patient> Patients { get; set; } = new List<Patient>();

    public async Task<IActionResult> OnGetAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        Patients = await _db.Patients
            .Include(p => p.LinkedUser)
            .Where(p => p.HospitalId == staff.HospitalId)
            .OrderBy(p => p.PatientIdentifier)
            .ToListAsync();

        return Page();
    }
}
