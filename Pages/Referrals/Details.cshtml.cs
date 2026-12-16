using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Referrals;

[Authorize(Policy = AppPolicies.CanAccessReferrals)]
public class DetailsModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly ReferralWorkflowService _workflow;
    private readonly AuditService _audit;

    public DetailsModel(
        MediLinkDbContext db,
        UserContextService userContext,
        ReferralWorkflowService workflow,
        AuditService audit)
    {
        _db = db;
        _userContext = userContext;
        _workflow = workflow;
        _audit = audit;
    }

    public CurrentStaffContext Staff { get; set; } = default!;
    public Referral Referral { get; set; } = default!;

    [BindProperty] public string? StatusNote { get; set; }
    [BindProperty] public string? RejectionReasonInput { get; set; }

    public bool CanUpdateIncoming =>
        Staff.IsReceivingStaff && Referral.ToHospitalId == Staff.HospitalId;

    public bool CanResubmit =>
        Staff.IsDoctor && Referral.FromHospitalId == Staff.HospitalId && Referral.Status == ReferralStatus.Rejected;

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        var referral = await LoadReferralAsync(id);
        if (referral is null) return NotFound();

        if (!_workflow.CanStaffViewReferral(staff, referral))
        {
            await _audit.LogAsync(staff, AuditActions.ReferralViewed, "Referral", referral.ReferralNumber,
                AuditOutcome.Denied, $"Unauthorized referral access blocked for {referral.ReferralNumber}.");
            return Forbid();
        }

        Referral = referral;

        await _audit.LogAsync(staff, AuditActions.ReferralViewed, "Referral", referral.ReferralNumber,
            AuditOutcome.Success, $"Viewed referral {referral.ReferralNumber}.");

        return Page();
    }

    public async Task<IActionResult> OnPostTransitionAsync(Guid id, ReferralStatus targetStatus)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        var note = targetStatus == ReferralStatus.Rejected ? RejectionReasonInput : StatusNote;
        var result = await _workflow.TransitionStatusAsync(id, targetStatus, note, staff);

        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Message;
        }

        return RedirectToPage(new { id });
    }

    private async Task<Referral?> LoadReferralAsync(Guid id)
    {
        return await _db.Referrals
            .Include(r => r.FromHospital)
            .Include(r => r.ToHospital)
            .Include(r => r.ReferringDoctor)
            .Include(r => r.SharedSelection)
            .Include(r => r.StatusHistory)
            .Include(r => r.Patient)
                .ThenInclude(p => p!.MedicalRecord)
                    .ThenInclude(m => m!.Allergies)
            .Include(r => r.Patient)
                .ThenInclude(p => p!.MedicalRecord)
                    .ThenInclude(m => m!.Conditions)
            .Include(r => r.Patient)
                .ThenInclude(p => p!.MedicalRecord)
                    .ThenInclude(m => m!.Medications)
            .Include(r => r.Patient)
                .ThenInclude(p => p!.MedicalRecord)
                    .ThenInclude(m => m!.Surgeries)
            .Include(r => r.Patient)
                .ThenInclude(p => p!.Encounters)
                    .ThenInclude(e => e.DoctorUser)
            .FirstOrDefaultAsync(r => r.Id == id);
    }
}
