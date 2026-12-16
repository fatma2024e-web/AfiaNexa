using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.AuditLog;

[Authorize(Policy = AppPolicies.CanViewAuditLog)]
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
    public IList<AuditEvent> Events { get; set; } = new List<AuditEvent>();

    [BindProperty(SupportsGet = true)] public string? ActionFilter { get; set; }
    [BindProperty(SupportsGet = true)] public AuditOutcome? OutcomeFilter { get; set; }
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? FromDate { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        if (!staff.IsItSecurityAdmin && !staff.IsHospitalAdmin) return Forbid();
        Staff = staff;

        // IT Security sees system-wide events. A hospital administrator is always
        // scoped to events explicitly belonging to their own hospital.
        var query = _db.AuditEvents.AsQueryable();
        if (staff.IsHospitalAdmin && !staff.IsItSecurityAdmin)
        {
            query = query.Where(a => a.HospitalId == staff.HospitalId);
        }

        if (!string.IsNullOrWhiteSpace(ActionFilter))
        {
            query = query.Where(a => a.Action == ActionFilter.Trim());
        }

        if (OutcomeFilter.HasValue)
        {
            query = query.Where(a => a.Outcome == OutcomeFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim().ToLower();
            query = query.Where(a =>
                a.ActorIdentifier.ToLower().Contains(term) ||
                a.Summary.ToLower().Contains(term) ||
                (a.TargetEntityId != null && a.TargetEntityId.ToLower().Contains(term)));
        }

        if (FromDate.HasValue)
        {
            var start = FromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(a => a.TimestampUtc >= start);
        }

        Events = await query
            .OrderByDescending(a => a.TimestampUtc)
            .Take(200)
            .ToListAsync();

        return Page();
    }
}
