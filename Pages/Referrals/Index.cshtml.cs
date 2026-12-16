using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Referrals;

[Authorize(Policy = AppPolicies.CanAccessReferrals)]
public class IndexModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;

    public IndexModel(MediLinkDbContext db, UserContextService userContext)
    {
        _db = db;
        _userContext = userContext;
    }

    public CurrentStaffContext Staff { get; set; } = default!;
    public IList<Hospital> Hospitals { get; set; } = new List<Hospital>();
    public IList<Referral> Referrals { get; set; } = new List<Referral>();

    [BindProperty(SupportsGet = true)] public ReferralStatus? Status { get; set; }
    [BindProperty(SupportsGet = true)] public ReferralUrgency? Urgency { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? HospitalFilterId { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? FromDate { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? ToDate { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        Hospitals = await _db.Hospitals.OrderBy(h => h.Code).ToListAsync();

        var query = _db.Referrals
            .Include(r => r.Patient)
            .Include(r => r.FromHospital)
            .Include(r => r.ToHospital)
            .Include(r => r.ReferringDoctor)
            .AsQueryable();

        if (staff.IsReceivingStaff)
        {
            query = query.Where(r => r.ToHospitalId == staff.HospitalId);
        }
        else
        {
            query = query.Where(r => r.FromHospitalId == staff.HospitalId || r.ToHospitalId == staff.HospitalId);
        }

        if (Status.HasValue)
        {
            query = query.Where(r => r.Status == Status.Value);
        }

        if (Urgency.HasValue)
        {
            query = query.Where(r => r.Urgency == Urgency.Value);
        }

        if (HospitalFilterId.HasValue)
        {
            query = query.Where(r => r.FromHospitalId == HospitalFilterId.Value || r.ToHospitalId == HospitalFilterId.Value);
        }

        if (FromDate.HasValue)
        {
            var start = FromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(r => r.CreatedAtUtc >= start);
        }

        if (ToDate.HasValue)
        {
            var end = ToDate.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            query = query.Where(r => r.CreatedAtUtc <= end);
        }

        Referrals = await query
            .OrderByDescending(r => r.UpdatedAtUtc)
            .ToListAsync();

        return Page();
    }
}
