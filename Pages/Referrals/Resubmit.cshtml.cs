using System.ComponentModel.DataAnnotations;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Referrals;

[Authorize(Policy = AppPolicies.CanCreateClinicalEntries)]
public class ResubmitModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly ReferralWorkflowService _workflow;

    public ResubmitModel(
        MediLinkDbContext db,
        UserContextService userContext,
        ReferralWorkflowService workflow)
    {
        _db = db;
        _userContext = userContext;
        _workflow = workflow;
    }

    public Referral Referral { get; set; } = default!;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        public Guid Id { get; set; }

        [Required, MaxLength(120), Display(Name = "Required Specialty")]
        public string RequiredSpecialty { get; set; } = string.Empty;

        [Required]
        public ReferralUrgency Urgency { get; set; }

        [Required, MaxLength(500), Display(Name = "Referral Reason")]
        public string Reason { get; set; } = string.Empty;

        [Required, MaxLength(2000), Display(Name = "Updated Clinical Referral Note")]
        public string ReferralNote { get; set; } = string.Empty;

        public bool ShareAllergies { get; set; }
        public bool ShareConditions { get; set; }
        public bool ShareMedications { get; set; }
        public bool ShareSurgeries { get; set; }
        public bool ShareGeneralNotes { get; set; }
        public bool ShareRecentEncounters { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        var referral = await _db.Referrals
            .Include(r => r.Patient)
            .Include(r => r.ToHospital)
            .Include(r => r.SharedSelection)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (referral is null) return NotFound();
        if (referral.FromHospitalId != staff.HospitalId) return Forbid();
        if (referral.Status != ReferralStatus.Rejected)
        {
            TempData["ErrorMessage"] = "Only rejected referrals can be resubmitted.";
            return RedirectToPage("/Referrals/Details", new { id });
        }

        Referral = referral;
        var sel = referral.SharedSelection ?? new ReferralSharedSelection();
        Input = new InputModel
        {
            Id = referral.Id,
            RequiredSpecialty = referral.RequiredSpecialty,
            Urgency = referral.Urgency,
            Reason = referral.Reason,
            ReferralNote = referral.ReferralNote,
            ShareAllergies = sel.ShareAllergies,
            ShareConditions = sel.ShareConditions,
            ShareMedications = sel.ShareMedications,
            ShareSurgeries = sel.ShareSurgeries,
            ShareGeneralNotes = sel.ShareGeneralNotes,
            ShareRecentEncounters = sel.ShareRecentEncounters
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        var referral = await _db.Referrals
            .Include(r => r.Patient)
            .Include(r => r.ToHospital)
            .FirstOrDefaultAsync(r => r.Id == Input.Id);

        if (referral is null) return NotFound();
        Referral = referral;

        if (!ModelState.IsValid) return Page();

        var selections = new ReferralSharedSelection
        {
            ShareAllergies = Input.ShareAllergies,
            ShareConditions = Input.ShareConditions,
            ShareMedications = Input.ShareMedications,
            ShareSurgeries = Input.ShareSurgeries,
            ShareGeneralNotes = Input.ShareGeneralNotes,
            ShareRecentEncounters = Input.ShareRecentEncounters
        };

        var result = await _workflow.ResubmitAsync(
            Input.Id,
            Input.RequiredSpecialty,
            Input.Urgency,
            Input.Reason,
            Input.ReferralNote,
            selections,
            staff);

        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.Message;
            return RedirectToPage("/Referrals/Details", new { id = Input.Id });
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToPage("/Referrals/Details", new { id = Input.Id });
    }
}
