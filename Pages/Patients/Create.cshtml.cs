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
public class CreateModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly QrCodeService _qrService;
    private readonly AuditService _audit;

    public CreateModel(
        MediLinkDbContext db,
        UserContextService userContext,
        QrCodeService qrService,
        AuditService audit)
    {
        _db = db;
        _userContext = userContext;
        _qrService = qrService;
        _audit = audit;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty]
    public bool ConfirmNotDuplicate { get; set; }

    public List<Patient> PotentialDuplicates { get; set; } = new();
    public CurrentStaffContext? Staff { get; set; }

    public class InputModel
    {
        [Required, MaxLength(80), Display(Name = "First Name")]
        public string FirstName { get; set; } = string.Empty;

        [Required, MaxLength(80), Display(Name = "Last Name")]
        public string LastName { get; set; } = string.Empty;

        [Required, MaxLength(32), Display(Name = "Synthetic Identity Number (Prototype Only)")]
        public string SyntheticIdentityNumber { get; set; } = string.Empty;

        [Required, DataType(DataType.Date), Display(Name = "Date of Birth")]
        public DateOnly DateOfBirth { get; set; } = new(1985, 1, 1);

        [Required, MaxLength(24)]
        public string Gender { get; set; } = "Female";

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

        [MaxLength(16), Display(Name = "Blood Type (Optional)")]
        public string? BloodType { get; set; }

        [MaxLength(2000), Display(Name = "Initial General Notes (Optional)")]
        public string? GeneralNotes { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        Staff = await _userContext.GetCurrentStaffAsync();
        if (Staff is null) return Challenge();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Staff = await _userContext.GetCurrentStaffAsync();
        if (Staff is null) return Challenge();

        if (Input.DateOfBirth > DateOnly.FromDateTime(DateTime.UtcNow) || Input.DateOfBirth < new DateOnly(1900, 1, 1))
        {
            ModelState.AddModelError("Input.DateOfBirth", "Date of birth must be between 1900-01-01 and today.");
        }

        if (!IdentityMaskingHelper.TryNormalizeSyntheticId(Input.SyntheticIdentityNumber, out var normalizedSyntheticId, out var synErr))
        {
            ModelState.AddModelError("Input.SyntheticIdentityNumber", synErr!);
        }
        else if (await _db.Patients.AnyAsync(p => p.SyntheticIdentityNumber == normalizedSyntheticId))
        {
            ModelState.AddModelError("Input.SyntheticIdentityNumber", "Another synthetic patient already uses this Synthetic Identity Number.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var firstNorm = Input.FirstName.Trim().ToLower();
        var lastNorm = Input.LastName.Trim().ToLower();
        var phoneNorm = Input.Phone.Trim();

        PotentialDuplicates = await _db.Patients
            .AsNoTracking()
            .Include(p => p.Hospital)
            .Where(p =>
                (p.FirstName.ToLower() == firstNorm && p.LastName.ToLower() == lastNorm && p.DateOfBirth == Input.DateOfBirth) ||
                p.Phone == phoneNorm)
            .Take(5)
            .ToListAsync();

        if (PotentialDuplicates.Count > 0 && !ConfirmNotDuplicate)
        {
            ModelState.AddModelError(string.Empty,
                "Possible duplicate patient record(s) found matching name + DOB or phone. Review the matches below and confirm this is a distinct person before creating.");
            return Page();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var nextSequence = await _db.Patients.CountAsync() + 1001;
            string identifier;
            do
            {
                identifier = $"ML-{nextSequence}";
                nextSequence++;
            }
            while (await _db.Patients.AnyAsync(p => p.PatientIdentifier == identifier));

            var now = DateTime.UtcNow;
            var patient = new Patient
            {
                PatientIdentifier = identifier,
                SyntheticIdentityNumber = normalizedSyntheticId,
                FirstName = Input.FirstName.Trim(),
                LastName = Input.LastName.Trim(),
                DateOfBirth = Input.DateOfBirth,
                Gender = Input.Gender.Trim(),
                Phone = phoneNorm,
                Email = string.IsNullOrWhiteSpace(Input.Email) ? null : Input.Email.Trim(),
                Address = Input.Address.Trim(),
                EmergencyContactName = Input.EmergencyContactName.Trim(),
                EmergencyContactPhone = Input.EmergencyContactPhone.Trim(),
                HospitalId = Staff.HospitalId,
                EmergencyToken = _qrService.GenerateOpaqueToken(),
                EmergencyTokenIssuedAtUtc = now,
                EmergencyTokenExpiresAtUtc = now.AddDays(90),
                IsEmergencyTokenRevoked = false,
                CreatedByUserId = Staff.UserId,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            patient.MedicalRecord = new MedicalRecord
            {
                PatientId = patient.Id,
                BloodType = string.IsNullOrWhiteSpace(Input.BloodType) ? null : Input.BloodType.Trim(),
                GeneralNotes = string.IsNullOrWhiteSpace(Input.GeneralNotes) ? null : Input.GeneralNotes.Trim(),
                UpdatedByUserId = Staff.UserId,
                UpdatedAtUtc = now
            };

            _db.Patients.Add(patient);
            await _db.SaveChangesAsync();

            await _audit.LogAsync(
                Staff,
                AuditActions.PatientCreated,
                "Patient",
                patient.PatientIdentifier,
                AuditOutcome.Success,
                $"Registered synthetic patient {patient.PatientIdentifier} at {Staff.Hospital.Code}.");

            await transaction.CommitAsync();
            TempData["SuccessMessage"] = $"Synthetic patient {patient.FullName} ({patient.PatientIdentifier}) registered successfully.";
            return RedirectToPage("/Patients/Details", new { id = patient.Id });
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Could not save patient record due to a database constraint. Please verify details and retry.");
            return Page();
        }
    }
}
