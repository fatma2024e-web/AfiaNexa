using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages;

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

    public int FacilityPatientsCount { get; set; }
    public int OutgoingReferralsCount { get; set; }
    public int IncomingPendingReferralsCount { get; set; }
    public int IncomingActiveReferralsCount { get; set; }
    public int RejectedReferralsCount { get; set; }
    public int FacilityUsersCount { get; set; }
    public int SecurityDeniedOrFailedCount { get; set; }
    public int TotalAuditEventsLast7Days { get; set; }

    public IList<Referral> RecentReferrals { get; set; } = new List<Referral>();
    public IList<AuditEvent> RecentAuditEvents { get; set; } = new List<AuditEvent>();

    public async Task<IActionResult> OnGetAsync()
    {
        if (User.IsInRole(AppRoles.Patient))
        {
            return RedirectToPage("/Portal/Index");
        }

        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        FacilityPatientsCount = await _db.Patients.CountAsync(p => p.HospitalId == staff.HospitalId);
        OutgoingReferralsCount = await _db.Referrals.CountAsync(r => r.FromHospitalId == staff.HospitalId);
        IncomingPendingReferralsCount = await _db.Referrals.CountAsync(r => r.ToHospitalId == staff.HospitalId && r.Status == ReferralStatus.Pending);
        IncomingActiveReferralsCount = await _db.Referrals.CountAsync(r => r.ToHospitalId == staff.HospitalId && (r.Status == ReferralStatus.Accepted || r.Status == ReferralStatus.InProgress));
        RejectedReferralsCount = await _db.Referrals.CountAsync(r => r.FromHospitalId == staff.HospitalId && r.Status == ReferralStatus.Rejected);

        if (staff.IsItSecurityAdmin)
        {
            FacilityUsersCount = await _db.Users.CountAsync(u => u.HospitalId == staff.HospitalId && u.IsActive);
            var since = DateTime.UtcNow.AddDays(-7);

            var auditScope = _db.AuditEvents.Where(a =>
                a.HospitalId == staff.HospitalId ||
                a.HospitalId == null);

            TotalAuditEventsLast7Days = await auditScope.CountAsync(a => a.TimestampUtc >= since);
            SecurityDeniedOrFailedCount = await auditScope.CountAsync(a => a.Outcome != AuditOutcome.Success && a.TimestampUtc >= since);

            RecentAuditEvents = await auditScope
                .OrderByDescending(a => a.TimestampUtc)
                .Take(8)
                .ToListAsync();
        }
        else
        {
            if (staff.IsHospitalAdmin)
            {
                FacilityUsersCount = await _db.Users.CountAsync(u => u.HospitalId == staff.HospitalId && u.IsActive);
            }

            var refQuery = _db.Referrals
                .Include(r => r.FromHospital)
                .Include(r => r.ToHospital)
                .Include(r => r.Patient)
                .AsQueryable();

            refQuery = staff.IsReceivingStaff
                ? refQuery.Where(r => r.ToHospitalId == staff.HospitalId)
                : refQuery.Where(r => r.FromHospitalId == staff.HospitalId || r.ToHospitalId == staff.HospitalId);

            RecentReferrals = await refQuery
                .OrderByDescending(r => r.UpdatedAtUtc)
                .Take(6)
                .ToListAsync();
        }

        return Page();
    }
}
