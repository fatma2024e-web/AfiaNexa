using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Reports;

[Authorize(Policy = AppPolicies.CanViewReports)]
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

    [BindProperty(SupportsGet = true)] public Guid? HospitalFilterId { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? FromDate { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? ToDate { get; set; }

    public int TotalPatients { get; set; }
    public int TotalReferrals { get; set; }
    public Dictionary<Hospital, int> PatientsByHospital { get; set; } = new();
    public Dictionary<ReferralStatus, int> ReferralsByStatus { get; set; } = new();
    public Dictionary<ReferralUrgency, int> ReferralsByUrgency { get; set; } = new();
    public List<HospitalReferralRow> ReferralsByHospital { get; set; } = new();

    public record HospitalReferralRow(string HospitalName, string Code, int OutgoingCount, int IncomingCount);

    public async Task<IActionResult> OnGetAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        Hospitals = staff.IsItSecurityAdmin
            ? await _db.Hospitals.OrderBy(h => h.Code).ToListAsync()
            : await _db.Hospitals.Where(h => h.Id == staff.HospitalId).OrderBy(h => h.Code).ToListAsync();

        var patientQuery = _db.Patients.AsQueryable();
        var referralQuery = _db.Referrals.AsQueryable();

        // Enforce hospital-level data isolation for non-IT-Security staff.
        if (!staff.IsItSecurityAdmin)
        {
            HospitalFilterId = staff.HospitalId;
        }

        if (HospitalFilterId.HasValue)
        {
            patientQuery = patientQuery.Where(p => p.HospitalId == HospitalFilterId.Value);
            referralQuery = referralQuery.Where(r =>
                r.FromHospitalId == HospitalFilterId.Value || r.ToHospitalId == HospitalFilterId.Value);
        }

        if (FromDate.HasValue)
        {
            var start = FromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            patientQuery = patientQuery.Where(p => p.CreatedAtUtc >= start);
            referralQuery = referralQuery.Where(r => r.CreatedAtUtc >= start);
        }

        if (ToDate.HasValue)
        {
            var end = ToDate.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            patientQuery = patientQuery.Where(p => p.CreatedAtUtc <= end);
            referralQuery = referralQuery.Where(r => r.CreatedAtUtc <= end);
        }

        var patients = await patientQuery.ToListAsync();
        var referrals = await referralQuery.ToListAsync();

        TotalPatients = patients.Count;
        TotalReferrals = referrals.Count;

        foreach (var h in Hospitals)
        {
            PatientsByHospital[h] = patients.Count(p => p.HospitalId == h.Id);
            ReferralsByHospital.Add(new HospitalReferralRow(
                h.Name,
                h.Code,
                referrals.Count(r => r.FromHospitalId == h.Id),
                referrals.Count(r => r.ToHospitalId == h.Id)));
        }

        foreach (var s in Enum.GetValues<ReferralStatus>())
        {
            ReferralsByStatus[s] = referrals.Count(r => r.Status == s);
        }

        foreach (var u in Enum.GetValues<ReferralUrgency>())
        {
            ReferralsByUrgency[u] = referrals.Count(r => r.Urgency == u);
        }

        return Page();
    }
}
