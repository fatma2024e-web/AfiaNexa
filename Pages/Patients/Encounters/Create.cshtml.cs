using System.ComponentModel.DataAnnotations;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Patients.Encounters;

[Authorize(Policy = AppPolicies.CanCreateClinicalEntries)]
public class CreateModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;

    public CreateModel(MediLinkDbContext db, UserContextService userContext, AuditService audit)
    {
        _db = db;
        _userContext = userContext;
        _audit = audit;
    }

    public Patient Patient { get; set; } = default!;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        public Guid PatientId { get; set; }

        [Required, Display(Name = "Encounter Date & Time (UTC)")]
        public DateTime EncounterDateUtc { get; set; } = DateTime.UtcNow;

        [Required, MaxLength(200), Display(Name = "Chief Complaint")]
        public string ChiefComplaint { get; set; } = string.Empty;

        [Required, MaxLength(300), Display(Name = "Doctor-Entered Diagnosis")]
        public string Diagnosis { get; set; } = string.Empty;

        [Required, MaxLength(2000), Display(Name = "Treatment or Follow-Up Notes")]
        public string TreatmentOrFollowUpNotes { get; set; } = string.Empty;

        [Display(Name = "Referral Required")]
        public bool ReferralRequired { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(Guid patientId)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        var patient = await _db.Patients.FirstOrDefaultAsync(p => p.Id == patientId);
        if (patient is null) return NotFound();

        if (patient.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.EncounterCreated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Denied, $"Cross-hospital encounter attempt blocked for patient {patient.PatientIdentifier}.");
            return Forbid();
        }

        Patient = patient;
        Input.PatientId = patient.Id;
        Input.EncounterDateUtc = new DateTime(
            DateTime.UtcNow.Year, DateTime.UtcNow.Month, DateTime.UtcNow.Day,
            DateTime.UtcNow.Hour, DateTime.UtcNow.Minute, 0, DateTimeKind.Utc);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        var patient = await _db.Patients.FirstOrDefaultAsync(p => p.Id == Input.PatientId);
        if (patient is null) return NotFound();

        if (patient.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.EncounterCreated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Denied, $"Cross-hospital encounter creation blocked for patient {patient.PatientIdentifier}.");
            return Forbid();
        }

        Patient = patient;
        if (!ModelState.IsValid) return Page();

        var encounter = new Encounter
        {
            PatientId = patient.Id,
            HospitalId = staff.HospitalId,
            DoctorUserId = staff.UserId,
            EncounterDateUtc = DateTime.SpecifyKind(Input.EncounterDateUtc, DateTimeKind.Utc),
            ChiefComplaint = Input.ChiefComplaint.Trim(),
            Diagnosis = Input.Diagnosis.Trim(),
            TreatmentOrFollowUpNotes = Input.TreatmentOrFollowUpNotes.Trim(),
            ReferralRequired = Input.ReferralRequired,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.Encounters.Add(encounter);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(staff, AuditActions.EncounterCreated, "Patient", patient.PatientIdentifier,
            AuditOutcome.Success, $"Doctor recorded clinical encounter for patient {patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = "Clinical encounter saved.";
        if (Input.ReferralRequired)
        {
            return RedirectToPage("/Referrals/Create", new { patientId = patient.Id });
        }

        return RedirectToPage("/Patients/Details", new { id = patient.Id });
    }
}
