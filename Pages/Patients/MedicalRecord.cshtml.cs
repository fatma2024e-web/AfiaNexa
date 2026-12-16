using System.ComponentModel.DataAnnotations;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace MediLink.Pages.Patients;

[Authorize(Policy = AppPolicies.CanEditMedicalRecords)]
public class MedicalRecordModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;
    private readonly AssistiveAiService _aiService;
    private readonly AppText _t;
    private readonly IMemoryCache _cache;

    private static readonly object NonceLock = new();

    public MedicalRecordModel(
        MediLinkDbContext db,
        UserContextService userContext,
        AuditService audit,
        AssistiveAiService aiService,
        AppText t,
        IMemoryCache cache)
    {
        _db = db;
        _userContext = userContext;
        _audit = audit;
        _aiService = aiService;
        _t = t;
        _cache = cache;
    }

    public Patient Patient { get; set; } = default!;

    [BindProperty] public string? BloodType { get; set; }
    [BindProperty] public string? GeneralNotes { get; set; }

    [BindProperty] public AllergyInput NewAllergy { get; set; } = new();
    [BindProperty] public ConditionInput NewCondition { get; set; } = new();
    [BindProperty] public MedicationInput NewMedication { get; set; } = new();
    [BindProperty] public SurgeryInput NewSurgery { get; set; } = new();

    [BindProperty] public string? FreeTextNotes { get; set; }
    [BindProperty] public string? AiSubmissionNonce { get; set; }
    public ClinicalEntryParseResult? ParseResult { get; set; }

    [BindProperty] public List<AiAllergyRow> AiAllergies { get; set; } = new();
    [BindProperty] public List<AiConditionRow> AiConditions { get; set; } = new();
    [BindProperty] public List<AiMedicationRow> AiMedications { get; set; } = new();
    [BindProperty] public List<AiSurgeryRow> AiSurgeries { get; set; } = new();

    public class AllergyInput
    {
        [MaxLength(120)] public string Allergen { get; set; } = string.Empty;
        [MaxLength(200)] public string? Reaction { get; set; }
        public AllergySeverity Severity { get; set; } = AllergySeverity.Moderate;
    }

    public class ConditionInput
    {
        [MaxLength(150)] public string ConditionName { get; set; } = string.Empty;
        public ConditionStatus Status { get; set; } = ConditionStatus.Active;
        public DateOnly? DiagnosedDate { get; set; }
        [MaxLength(400)] public string? Notes { get; set; }
    }

    public class MedicationInput
    {
        [MaxLength(150)] public string MedicationName { get; set; } = string.Empty;
        [MaxLength(80)] public string? Dosage { get; set; }
        [MaxLength(80)] public string? Frequency { get; set; }
        [MaxLength(60)] public string? Route { get; set; }
    }

    public class SurgeryInput
    {
        [MaxLength(160)] public string ProcedureName { get; set; } = string.Empty;
        public int? SurgeryYear { get; set; }
        [MaxLength(150)] public string? FacilityName { get; set; }
        [MaxLength(400)] public string? Notes { get; set; }
    }

    public class AiAllergyRow
    {
        public bool Selected { get; set; }
        public string Allergen { get; set; } = string.Empty;
        public string? Reaction { get; set; }
        public AllergySeverity Severity { get; set; }
    }

    public class AiConditionRow
    {
        public bool Selected { get; set; }
        public string ConditionName { get; set; } = string.Empty;
        public ConditionStatus Status { get; set; }
        public string? Notes { get; set; }
    }

    public class AiMedicationRow
    {
        public bool Selected { get; set; }
        public string MedicationName { get; set; } = string.Empty;
        public string? Dosage { get; set; }
        public string? Frequency { get; set; }
    }

    public class AiSurgeryRow
    {
        public bool Selected { get; set; }
        public string ProcedureName { get; set; } = string.Empty;
        public int? SurgeryYear { get; set; }
        public string? Notes { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        Patient = patient!;
        BloodType = patient!.MedicalRecord?.BloodType;
        GeneralNotes = patient.MedicalRecord?.GeneralNotes;
        return Page();
    }

    public async Task<IActionResult> OnPostUpdateHeaderAsync(Guid id)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        var record = EnsureMedicalRecord(patient!, staff!.UserId);
        record.BloodType = string.IsNullOrWhiteSpace(BloodType) ? null : BloodType.Trim();
        record.GeneralNotes = string.IsNullOrWhiteSpace(GeneralNotes) ? null : GeneralNotes.Trim();
        record.UpdatedByUserId = staff.UserId;
        record.UpdatedAtUtc = DateTime.UtcNow;
        patient!.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient.PatientIdentifier,
            AuditOutcome.Success, $"Updated general medical record notes for patient {patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = "Medical record summary fields updated.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAddAllergyAsync(Guid id)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;
        Patient = patient!;

        if (string.IsNullOrWhiteSpace(NewAllergy.Allergen))
        {
            TempData["ErrorMessage"] = "Allergen name is required.";
            return RedirectToPage(new { id });
        }

        var record = EnsureMedicalRecord(patient!, staff!.UserId);
        var allergy = new PatientAllergy
        {
            MedicalRecordId = record.Id,
            Allergen = NewAllergy.Allergen.Trim(),
            Reaction = string.IsNullOrWhiteSpace(NewAllergy.Reaction) ? null : NewAllergy.Reaction.Trim(),
            Severity = NewAllergy.Severity,
            IsVerified = true
        };
        _db.PatientAllergies.Add(allergy);
        record.UpdatedAtUtc = DateTime.UtcNow;
        record.UpdatedByUserId = staff.UserId;

        await _db.SaveChangesAsync();
        await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient!.PatientIdentifier,
            AuditOutcome.Success, $"Added allergy entry to patient {patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = "Allergy added to medical record.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteAllergyAsync(Guid id, Guid itemId)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        var item = patient!.MedicalRecord?.Allergies.FirstOrDefault(a => a.Id == itemId && !a.IsArchived);
        if (item is not null)
        {
            item.IsArchived = true;
            item.ArchivedAtUtc = DateTime.UtcNow;
            item.ArchivedByUserId = staff!.UserId;
            await _db.SaveChangesAsync();
            await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Success, $"Archived allergy entry for patient {patient.PatientIdentifier} (historical record preserved).");
            TempData["SuccessMessage"] = "Allergy entry archived (history preserved).";
        }

        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAddConditionAsync(Guid id)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        if (string.IsNullOrWhiteSpace(NewCondition.ConditionName))
        {
            TempData["ErrorMessage"] = "Condition name is required.";
            return RedirectToPage(new { id });
        }

        var record = EnsureMedicalRecord(patient!, staff!.UserId);
        var condition = new ChronicCondition
        {
            MedicalRecordId = record.Id,
            ConditionName = NewCondition.ConditionName.Trim(),
            Status = NewCondition.Status,
            DiagnosedDate = NewCondition.DiagnosedDate,
            Notes = string.IsNullOrWhiteSpace(NewCondition.Notes) ? null : NewCondition.Notes.Trim()
        };
        _db.ChronicConditions.Add(condition);
        record.UpdatedAtUtc = DateTime.UtcNow;
        record.UpdatedByUserId = staff.UserId;

        await _db.SaveChangesAsync();
        await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient!.PatientIdentifier,
            AuditOutcome.Success, $"Added chronic condition entry to patient {patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = "Chronic condition added.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteConditionAsync(Guid id, Guid itemId)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        var item = patient!.MedicalRecord?.Conditions.FirstOrDefault(c => c.Id == itemId && !c.IsArchived);
        if (item is not null)
        {
            item.IsArchived = true;
            item.ArchivedAtUtc = DateTime.UtcNow;
            item.ArchivedByUserId = staff!.UserId;
            await _db.SaveChangesAsync();
            await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Success, $"Archived chronic condition entry for patient {patient.PatientIdentifier} (historical record preserved).");
            TempData["SuccessMessage"] = "Chronic condition archived (history preserved).";
        }

        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAddMedicationAsync(Guid id)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        if (string.IsNullOrWhiteSpace(NewMedication.MedicationName))
        {
            TempData["ErrorMessage"] = "Medication name is required.";
            return RedirectToPage(new { id });
        }

        var record = EnsureMedicalRecord(patient!, staff!.UserId);
        var med = new CurrentMedication
        {
            MedicalRecordId = record.Id,
            MedicationName = NewMedication.MedicationName.Trim(),
            Dosage = string.IsNullOrWhiteSpace(NewMedication.Dosage) ? null : NewMedication.Dosage.Trim(),
            Frequency = string.IsNullOrWhiteSpace(NewMedication.Frequency) ? null : NewMedication.Frequency.Trim(),
            Route = string.IsNullOrWhiteSpace(NewMedication.Route) ? null : NewMedication.Route.Trim(),
            PrescribedBy = staff.User.FullName,
            IsActive = true
        };
        _db.CurrentMedications.Add(med);
        record.UpdatedAtUtc = DateTime.UtcNow;
        record.UpdatedByUserId = staff.UserId;

        await _db.SaveChangesAsync();
        await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient!.PatientIdentifier,
            AuditOutcome.Success, $"Added medication entry to patient {patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = "Medication added.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteMedicationAsync(Guid id, Guid itemId)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        var item = patient!.MedicalRecord?.Medications.FirstOrDefault(m => m.Id == itemId && !m.IsArchived);
        if (item is not null)
        {
            item.IsArchived = true;
            item.IsActive = false;
            item.ArchivedAtUtc = DateTime.UtcNow;
            item.ArchivedByUserId = staff!.UserId;
            await _db.SaveChangesAsync();
            await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Success, $"Archived medication entry for patient {patient.PatientIdentifier} (historical record preserved).");
            TempData["SuccessMessage"] = "Medication archived (history preserved).";
        }

        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAddSurgeryAsync(Guid id)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        if (string.IsNullOrWhiteSpace(NewSurgery.ProcedureName))
        {
            TempData["ErrorMessage"] = "Procedure name is required.";
            return RedirectToPage(new { id });
        }

        if (NewSurgery.SurgeryYear is < 1900 or > 2035)
        {
            TempData["ErrorMessage"] = "Surgery year must be between 1900 and 2035.";
            return RedirectToPage(new { id });
        }

        var record = EnsureMedicalRecord(patient!, staff!.UserId);
        var surgery = new PreviousSurgery
        {
            MedicalRecordId = record.Id,
            ProcedureName = NewSurgery.ProcedureName.Trim(),
            SurgeryYear = NewSurgery.SurgeryYear,
            FacilityName = string.IsNullOrWhiteSpace(NewSurgery.FacilityName) ? null : NewSurgery.FacilityName.Trim(),
            Notes = string.IsNullOrWhiteSpace(NewSurgery.Notes) ? null : NewSurgery.Notes.Trim()
        };
        _db.PreviousSurgeries.Add(surgery);
        record.UpdatedAtUtc = DateTime.UtcNow;
        record.UpdatedByUserId = staff.UserId;

        await _db.SaveChangesAsync();
        await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient!.PatientIdentifier,
            AuditOutcome.Success, $"Added previous surgery entry to patient {patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = "Previous surgery added.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteSurgeryAsync(Guid id, Guid itemId)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        var item = patient!.MedicalRecord?.Surgeries.FirstOrDefault(s => s.Id == itemId && !s.IsArchived);
        if (item is not null)
        {
            item.IsArchived = true;
            item.ArchivedAtUtc = DateTime.UtcNow;
            item.ArchivedByUserId = staff!.UserId;
            await _db.SaveChangesAsync();
            await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Success, $"Archived surgery entry for patient {patient.PatientIdentifier} (historical record preserved).");
            TempData["SuccessMessage"] = "Previous surgery archived (history preserved).";
        }

        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostParseNotesAsync(Guid id)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        Patient = patient!;
        BloodType = patient!.MedicalRecord?.BloodType;
        GeneralNotes = patient.MedicalRecord?.GeneralNotes;

        ParseResult = _aiService.ParseClinicalNotes(FreeTextNotes ?? string.Empty, _t.IsArabic);

        AiAllergies = ParseResult.Allergies.Select(a => new AiAllergyRow
        {
            Selected = true,
            Allergen = a.Allergen,
            Reaction = a.Reaction,
            Severity = a.Severity
        }).ToList();

        AiConditions = ParseResult.Conditions.Select(c => new AiConditionRow
        {
            Selected = true,
            ConditionName = c.ConditionName,
            Status = c.Status,
            Notes = c.Notes
        }).ToList();

        AiMedications = ParseResult.Medications.Select(m => new AiMedicationRow
        {
            Selected = true,
            MedicationName = m.MedicationName,
            Dosage = m.Dosage,
            Frequency = m.Frequency
        }).ToList();

        AiSurgeries = ParseResult.Surgeries.Select(s => new AiSurgeryRow
        {
            Selected = true,
            ProcedureName = s.ProcedureName,
            SurgeryYear = s.SurgeryYear,
            Notes = s.Notes
        }).ToList();

        AiSubmissionNonce = Guid.NewGuid().ToString("N");
        _cache.Set($"ai-sub:{staff!.UserId}:{patient.Id}:{AiSubmissionNonce}", true, TimeSpan.FromMinutes(30));

        await _audit.LogAsync(staff, AuditActions.AiAssistUsed, "Patient", patient.PatientIdentifier,
            AuditOutcome.Success, $"AI-assisted data entry parsed structured suggestions for patient {patient.PatientIdentifier} (awaiting clinician approval).");

        return Page();
    }

    public async Task<IActionResult> OnPostApproveAiSuggestionsAsync(Guid id)
    {
        var (staff, patient, errorResult) = await LoadAuthorizedPatientAsync(id);
        if (errorResult is not null) return errorResult;

        if (!string.IsNullOrWhiteSpace(AiSubmissionNonce))
        {
            var cacheKey = $"ai-sub:{staff!.UserId}:{patient!.Id}:{AiSubmissionNonce.Trim()}";
            bool consumed;
            lock (NonceLock)
            {
                consumed = _cache.TryGetValue(cacheKey, out _);
                if (consumed)
                {
                    _cache.Remove(cacheKey);
                }
            }

            if (!consumed)
            {
                TempData["ErrorMessage"] = _t.Pick(
                    "تم إرسال هذه المقترحات مسبقاً أو انتهت صلاحية النموذج. تم عرض أحدث بيانات السجل الطبي.",
                    "These suggestions were already submitted or the form expired. Reloaded latest record.");
                return RedirectToPage(new { id });
            }
        }

        var record = EnsureMedicalRecord(patient!, staff!.UserId);
        var addedCount = 0;
        var skippedDuplicateCount = 0;

        foreach (var a in AiAllergies.Where(x => x.Selected && !string.IsNullOrWhiteSpace(x.Allergen)))
        {
            var allergen = a.Allergen.Trim();
            var reaction = string.IsNullOrWhiteSpace(a.Reaction) ? null : a.Reaction.Trim();
            var exists = record.Allergies.Any(existing =>
                string.Equals(existing.Allergen, allergen, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(existing.Reaction ?? string.Empty, reaction ?? string.Empty, StringComparison.OrdinalIgnoreCase) &&
                existing.Severity == a.Severity);

            if (exists)
            {
                skippedDuplicateCount++;
                continue;
            }

            var entity = new PatientAllergy
            {
                MedicalRecordId = record.Id,
                Allergen = allergen,
                Reaction = reaction,
                Severity = a.Severity,
                IsVerified = true
            };
            _db.PatientAllergies.Add(entity);
            addedCount++;
        }

        foreach (var c in AiConditions.Where(x => x.Selected && !string.IsNullOrWhiteSpace(x.ConditionName)))
        {
            var conditionName = c.ConditionName.Trim();
            var exists = record.Conditions.Any(existing =>
                string.Equals(existing.ConditionName, conditionName, StringComparison.OrdinalIgnoreCase) &&
                existing.Status == c.Status);

            if (exists)
            {
                skippedDuplicateCount++;
                continue;
            }

            var entity = new ChronicCondition
            {
                MedicalRecordId = record.Id,
                ConditionName = conditionName,
                Status = c.Status,
                Notes = string.IsNullOrWhiteSpace(c.Notes) ? null : c.Notes.Trim()
            };
            _db.ChronicConditions.Add(entity);
            addedCount++;
        }

        foreach (var m in AiMedications.Where(x => x.Selected && !string.IsNullOrWhiteSpace(x.MedicationName)))
        {
            var medName = m.MedicationName.Trim();
            var dosage = string.IsNullOrWhiteSpace(m.Dosage) ? null : m.Dosage.Trim();
            var freq = string.IsNullOrWhiteSpace(m.Frequency) ? null : m.Frequency.Trim();
            var exists = record.Medications.Any(existing =>
                string.Equals(existing.MedicationName, medName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(existing.Dosage ?? string.Empty, dosage ?? string.Empty, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(existing.Frequency ?? string.Empty, freq ?? string.Empty, StringComparison.OrdinalIgnoreCase));

            if (exists)
            {
                skippedDuplicateCount++;
                continue;
            }

            var entity = new CurrentMedication
            {
                MedicalRecordId = record.Id,
                MedicationName = medName,
                Dosage = dosage,
                Frequency = freq,
                PrescribedBy = staff.User.FullName,
                IsActive = true
            };
            _db.CurrentMedications.Add(entity);
            addedCount++;
        }

        foreach (var s in AiSurgeries.Where(x => x.Selected && !string.IsNullOrWhiteSpace(x.ProcedureName)))
        {
            var procName = s.ProcedureName.Trim();
            var exists = record.Surgeries.Any(existing =>
                string.Equals(existing.ProcedureName, procName, StringComparison.OrdinalIgnoreCase) &&
                existing.SurgeryYear == s.SurgeryYear);

            if (exists)
            {
                skippedDuplicateCount++;
                continue;
            }

            var entity = new PreviousSurgery
            {
                MedicalRecordId = record.Id,
                ProcedureName = procName,
                SurgeryYear = s.SurgeryYear,
                Notes = string.IsNullOrWhiteSpace(s.Notes) ? null : s.Notes.Trim()
            };
            _db.PreviousSurgeries.Add(entity);
            addedCount++;
        }

        if (addedCount == 0)
        {
            TempData["ErrorMessage"] = skippedDuplicateCount > 0
                ? _t.Pick("العناصر المحددة موجودة بالفعل في السجل الطبي ولم يتم تكرارها.", "Selected items are already present in the medical record; no duplicates were added.")
                : _t.Pick("لم يتم تحديد أي عناصر للحفظ.", "No suggested items were selected for saving.");
            return RedirectToPage(new { id });
        }

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            _db.ChangeTracker.Clear();
            await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient!.PatientIdentifier,
                AuditOutcome.Failed, $"Concurrency conflict while saving AI-approved record items for patient {patient.PatientIdentifier}.");

            TempData["ErrorMessage"] = _t.Pick(
                "تعذر حفظ التغييرات لأن السجل الطبي تم تعديله أو حذفه من مستخدم آخر. تم إعادة تحميل أحدث نسخة من السجل.",
                "Could not save changes because the medical record was modified or deleted concurrently. Reloaded latest state.");
            return RedirectToPage(new { id });
        }

        await _audit.LogAsync(staff, AuditActions.AiAssistUsed, "Patient", patient!.PatientIdentifier,
            AuditOutcome.Success, $"Clinician approved and saved {addedCount} AI-suggested record item(s) for patient {patient.PatientIdentifier}.");

        TempData["SuccessMessage"] = _t.Pick(
            $"تم اعتماد وحفظ {addedCount} عنصر(عناصر) بنجاح في السجل الطبي.",
            $"Approved and saved {addedCount} structured item(s) to the medical record.");
        return RedirectToPage(new { id });
    }

    private MedicalRecord EnsureMedicalRecord(Patient patient, string userId)
    {
        if (patient.MedicalRecord is not null) return patient.MedicalRecord;

        var record = new MedicalRecord
        {
            PatientId = patient.Id,
            UpdatedByUserId = userId,
            UpdatedAtUtc = DateTime.UtcNow
        };
        patient.MedicalRecord = record;
        _db.MedicalRecords.Add(record);
        return record;
    }

    private async Task<(CurrentStaffContext? Staff, Patient? Patient, IActionResult? ErrorResult)> LoadAuthorizedPatientAsync(Guid id)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return (null, null, Challenge());

        var patient = await _db.Patients
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Allergies.Where(a => !a.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Conditions.Where(c => !c.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Medications.Where(med => !med.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Surgeries.Where(s => !s.IsArchived))
            .FirstOrDefaultAsync(p => p.Id == id);

        if (patient is null) return (staff, null, NotFound());

        if (patient.HospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.MedicalRecordUpdated, "Patient", patient.PatientIdentifier,
                AuditOutcome.Denied, $"Cross-hospital medical record edit blocked for {patient.PatientIdentifier}.");
            return (staff, null, Forbid());
        }

        return (staff, patient, null);
    }
}
