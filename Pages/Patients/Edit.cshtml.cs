using System.ComponentModel.DataAnnotations;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Patients;

[Authorize(Policy = AppPolicies.CanAccessPatients)]
public class EditModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;

    public EditModel(MediLinkDbContext db, UserContextService userContext, AuditService audit)
    {
        _db = db;
        _userContext = userContext;
        _audit = audit;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string PatientIdentifier { get; set; } = string.Empty;

    public class InputModel
    {
        public Guid Id { get; set; }

        [Required, MaxLength(80), Display(Name = "First Name")]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(80), Display(Name = "Last Name")]
        public string LastName { get; set; } = string.Empty;

        [Required, MaxLength(32), Display(Name = "Synthetic Identity Number (Prototype Only)")]
        public string SyntheticIdentityNumber { get; set; } = string.Empty;

        [Required, DataType(DataType.Date), Display(Name = "Date of Birth")]
        public DateOnly DateOfBirth { get; set; }

        [Required, MaxLength(24)]
        public string Gender { get; set; } = string.Empty;

        [Required, MaxLength(40)]
        public string Phone { get; set; } = string.Empty;

        [EmailAddress, MaxLength(120)]
        public string? Email { get; set; }

        [Required, MaxLength(250)]
        public string Address { get; set; } = string.Empty;

        [Required, MaxLength(120), Display(Name = "Emergency Contact Name")]
        public string EmergencyContactName { get; set; } = string.Empty;

        [Required, MaxLength(40), Display(Name = "Emergency Contact Phone")]
        public string EmergencyContactPhone { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        var patient = await _db.Patients.FirstOrDefaultAsync(p => p.Id == id);
        if (patient is null) return NotFound();

        if (patient.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.PatientUpdated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Denied, $"Cross-hospital edit attempt blocked for patient {patient.PatientIdentifier}.");
            return Forbid();
        }

        PatientIdentifier = patient.PatientIdentifier;
        Input = new InputModel
        {
            Id = patient.Id,
            FirstName = patient.FirstName,
            LastName = patient.LastName,
            SyntheticIdentityNumber = patient.SyntheticIdentityNumber ?? string.Empty,
            DateOfBirth = patient.DateOfBirth,
            Gender = patient.Gender,
            Phone = patient.Phone,
            Email = patient.Email,
            Address = patient.Address,
            EmergencyContactName = patient.EmergencyContactName,
            EmergencyContactPhone = patient.EmergencyContactPhone
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();

        var patient = await _db.Patients.FirstOrDefaultAsync(p => p.Id == Input.Id);
        if (patient is null) return NotFound();

        if (patient.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.PatientUpdated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Denied, $"Cross-hospital update attempt blocked for patient {patient.PatientIdentifier}.");
            return Forbid();
        }

        PatientIdentifier = patient.PatientIdentifier;

        if (Input.DateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow) || Input.DateOfBirth < new DateOnly(1900, 1, 1))
        {
            ModelState.AddModelError("Input.DateOfBirth", "Date of birth must be between 1900-01-01 and today.");
        }

        if (!IdentityMaskingHelper.TryNormalizeSyntheticId(Input.SyntheticIdentityNumber, out var normalizedSyntheticId, out var synErr))
        {
            ModelState.AddModelError("Input.SyntheticIdentityNumber", synErr!);
        }
        else if (await _db.Patients.AnyAsync(p => p.Id != patient.Id && p.SyntheticIdentityNumber == normalizedSyntheticId))
        {
            ModelState.AddModelError("Input.SyntheticIdentityNumber", "Another synthetic patient already uses this Synthetic Identity Number.");
        }

        if (!ModelState.IsValid) return Page();

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            patient.FirstName = Input.FirstName.Trim();
            patient.LastName = Input.LastName.Trim();
            patient.SyntheticIdentityNumber = normalizedSyntheticId;
            patient.DateOfBirth = Input.DateOfBirth;
            patient.Gender = Input.Gender.Trim();
            patient.Phone = Input.Phone.Trim();
            patient.Email = string.IsNullOrWhiteSpace(Input.Email) ? null : Input.Email.Trim();
            patient.Address = Input.Address.Trim();
            patient.EmergencyContactName = Input.EmergencyContactName.Trim();
            patient.EmergencyContactPhone = Input.EmergencyContactPhone.Trim();
            patient.UpdatedAtUtc = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            await _audit.LogAsync(staff, AuditActions.PatientUpdated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Success, $"Updated demographics for patient {patient.PatientIdentifier}.");

            await transaction.CommitAsync();
            TempData["SuccessMessage"] = $"Updated demographics for {patient.FullName} ({patient.PatientIdentifier}).";
            return RedirectToPage("/Patients/Details", new { id = patient.Id });
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "This patient record was modified concurrently by another user. Reload and review before saving.");
            return Page();
        }
    }
}
