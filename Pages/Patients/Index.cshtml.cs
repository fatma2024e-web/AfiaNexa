using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Patients;

[Authorize(Policy = AppPolicies.CanAccessPatients)]
public class IndexModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;

    public IndexModel(MediLinkDbContext db, UserContextService userContext)
    {
        _db = db;
        _userContext = userContext;
    }

    [BindProperty(SupportsGet = true)]
    public string? Query { get; set; }

    public IList<Patient> Patients { get; set; } = new List<Patient>();
    public CurrentStaffContext? Staff { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        Staff = await _userContext.GetCurrentStaffAsync();
        if (Staff is null) return Challenge();

        var patientsQuery = _db.Patients
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Allergies)
            .Include(p => p.Referrals)
            .Where(p => p.HospitalId == Staff.HospitalId);

        if (!string.IsNullOrWhiteSpace(Query))
        {
            var term = Query.Trim().ToLower();
            patientsQuery = patientsQuery.Where(p =>
                p.PatientIdentifier.ToLower().Contains(term) ||
                p.FirstName.ToLower().Contains(term) ||
                p.LastName.ToLower().Contains(term) ||
                (p.FirstName + " " + p.LastName).ToLower().Contains(term));
        }

        Patients = await patientsQuery
            .OrderBy(p => p.PatientIdentifier)
            .ToListAsync();

        return Page();
    }
}
