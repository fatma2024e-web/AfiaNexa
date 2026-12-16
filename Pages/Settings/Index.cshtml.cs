using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Settings;

[Authorize(Policy = AppPolicies.CanViewReports)]
public class IndexModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly IConfiguration _config;

    public IndexModel(MediLinkDbContext db, UserContextService userContext, IConfiguration config)
    {
        _db = db;
        _userContext = userContext;
        _config = config;
    }

    public CurrentStaffContext Staff { get; set; } = default!;
    public IList<Hospital> Hospitals { get; set; } = new List<Hospital>();
    public string ActiveDbProvider { get; set; } = "Sqlite";

    public async Task<IActionResult> OnGetAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        Hospitals = await _db.Hospitals.OrderBy(h => h.Code).ToListAsync();
        ActiveDbProvider = _config["Database:Provider"] ?? "Sqlite";
        return Page();
    }
}
