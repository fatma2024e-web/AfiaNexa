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
public class CreateModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AssistiveAiService _aiService;
    private readonly AuditService _audit;
    private readonly AppText _t;

    public CreateModel(
        MediLinkDbContext db,
        UserContextService userContext,
        AssistiveAiService aiService,
        AuditService audit,
        AppText t)
    {
        _db = db;
        _userContext = userContext;
        _aiService = aiService;
        _audit = audit;
        _t = t;
    }

    public CurrentStaffContext Staff { get; set; } = default!;
    public IList<Patient> FacilityPatients { get; set; } = new List<Patient>();
    public IList<Hospital> DestinationHospitals { get; set; } = new List<Hospital>();
    public ReferralSuggestionResult? Suggestion { get; set; }
    public SharePreviewData? SharePreview { get; set; }

    public sealed record SharePreviewData(
        string PatientReference,
        string DestinationHospitalName,
        IReadOnlyList<string> SelectedCategories,
        string AllergiesPreview,
        string ConditionsPreview,
        string MedicationsPreview,
        string SurgeriesPreview,
        string GeneralNotesPreview,
        string EncountersPreview,
        string ClinicalNotesDisclosure);

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required, Display(Name = "Patient")]
        public Guid PatientId { get; set; }

        [Required, Display(Name = "Destination Virtual Hospital")]
        public Guid ToHospitalId { get; set; }

        [Required, MaxLength(120), Display(Name = "Required Specialty")]
        public string RequiredSpecialty { get; set; } = string.Empty;

        [Required]
        public ReferralUrgency Urgency { get; set; } = ReferralUrgency.Urgent;

        [Required, MaxLength(500), Display(Name = "Referral Reason")]
        public string Reason { get; set; } = string.Empty;

        [Required, MaxLength(2000), Display(Name = "Clinical Referral Note")]
        public string ReferralNote { get; set; } = string.Empty;

        // Do not share optional medical categories by default without an explicit clinician decision.
        public bool ShareAllergies { get; set; }
        public bool ShareConditions { get; set; }
        public bool ShareMedications { get; set; }
        public bool ShareSurgeries { get; set; }
        public bool ShareGeneralNotes { get; set; }
        public bool ShareRecentEncounters { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(Guid? patientId)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        await LoadLookupsAsync(staff);

        if (patientId.HasValue && FacilityPatients.Any(p => p.Id == patientId.Value))
        {
            Input.PatientId = patientId.Value;
        }
        else if (FacilityPatients.Count > 0)
        {
            Input.PatientId = FacilityPatients[0].Id;
        }

        if (DestinationHospitals.Count > 0)
        {
            Input.ToHospitalId = DestinationHospitals[0].Id;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostSuggestAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        await LoadLookupsAsync(staff);
        ModelState.Clear();

        Suggestion = _aiService.SuggestReferralDestination(
            Input.Reason,
            Input.RequiredSpecialty,
            DestinationHospitals.ToList(),
            _t.IsArabic);

        await _audit.LogAsync(
            staff,
            AuditActions.AiAssistUsed,
            "Referral",
            "DraftSuggestion",
            AuditOutcome.Success,
            $"Doctor requested assistive smart referral suggestion from {staff.Hospital.Code}.");

        return Page();
    }

    public async Task<IActionResult> OnPostPreviewAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        await LoadLookupsAsync(staff);
        ModelState.Clear();

        var patient = await _db.Patients
            .AsNoTracking()
            .Include(p => p.MedicalRecord).ThenInclude(m => m!.Allergies.Where(a => !a.IsArchived))
            .Include(p => p.MedicalRecord).ThenInclude(m => m!.Conditions.Where(c => !c.IsArchived))
            .Include(p => p.MedicalRecord).ThenInclude(m => m!.Medications.Where(m => !m.IsArchived && m.IsActive))
            .Include(p => p.MedicalRecord).ThenInclude(m => m!.Surgeries.Where(s => !s.IsArchived))
            .Include(p => p.Encounters)
            .FirstOrDefaultAsync(p => p.Id == Input.PatientId && p.HospitalId == staff.HospitalId);

        if (patient is null) return Page();

        var dest = DestinationHospitals.FirstOrDefault(h => h.Id == Input.ToHospitalId);
        var selection = new ReferralSharedSelection
        {
            ShareAllergies = Input.ShareAllergies,
            ShareConditions = Input.ShareConditions,
            ShareMedications = Input.ShareMedications,
            ShareSurgeries = Input.ShareSurgeries,
            ShareGeneralNotes = Input.ShareGeneralNotes,
            ShareRecentEncounters = Input.ShareRecentEncounters
        };

        var categories = ReferralWorkflowService.FormatSharedCategories(selection).Split(", ", StringSplitOptions.RemoveEmptyEntries).ToList();
        var rec = patient.MedicalRecord;

        SharePreview = new SharePreviewData(
            $"{patient.PatientIdentifier} — {patient.FullName}",
            dest is null ? "Destination Hospital" : $"{dest.Name} ({dest.Code})",
            categories,
            Input.ShareAllergies
                ? (rec?.Allergies.Count > 0 ? string.Join(", ", rec.Allergies.Select(a => $"{a.Allergen} ({a.Severity})")) : _t.Pick("لا توجد حساسيات مسجلة", "None recorded"))
                : _t.Pick("غير محدد للمشاركة", "Not shared"),
            Input.ShareConditions
                ? (rec?.Conditions.Count > 0 ? string.Join(", ", rec.Conditions.Select(c => c.ConditionName)) : _t.Pick("لا توجد أمراض مزمنة مسجلة", "None recorded"))
                : _t.Pick("غير محدد للمشاركة", "Not shared"),
            Input.ShareMedications
                ? (rec?.Medications.Count > 0 ? string.Join(", ", rec.Medications.Select(m => $"{m.MedicationName} {m.Dosage}".Trim())) : _t.Pick("لا توجد أدوية حالية مسجلة", "None recorded"))
                : _t.Pick("غير محدد للمشاركة", "Not shared"),
            Input.ShareSurgeries
                ? (rec?.Surgeries.Count > 0 ? string.Join(", ", rec.Surgeries.Select(s => s.ProcedureName)) : _t.Pick("لا توجد عمليات مسجلة", "None recorded"))
                : _t.Pick("غير محدد للمشاركة", "Not shared"),
            Input.ShareGeneralNotes
                ? (string.IsNullOrWhiteSpace(rec?.GeneralNotes) ? _t.Pick("لا توجد ملاحظات عامة", "None recorded") : rec.GeneralNotes)
                : _t.Pick("غير محدد للمشاركة", "Not shared"),
            Input.ShareRecentEncounters
                ? (patient.Encounters.Count > 0 ? string.Join(" | ", patient.Encounters.OrderByDescending(e => e.EncounterDateUtc).Take(3).Select(e => $"{e.EncounterDateUtc:yyyy-MM-dd}: {e.ChiefComplaint}")) : _t.Pick("لا توجد زيارات", "None recorded"))
                : _t.Pick("غير محدد للمشاركة", "Not shared"),
            string.IsNullOrWhiteSpace(Input.ReferralNote)
                ? _t.Pick("ملاحظة التحويل السريرية (فارغة حالياً) وسبب التحويل سيُشاركان مباشرة مع المستشفى المستقبل.", "Referral Reason and Clinical Referral Note will be shared directly with the receiving hospital.")
                : _t.Pick($"سيتم إرسال سبب التحويل وملاحظة التحويل السريرية كما هي إلى المستشفى المستقبل ({Input.ReferralNote.Trim().Length} حرف).", $"Referral Reason and Clinical Referral Note ({Input.ReferralNote.Trim().Length} chars) will be shared directly with the receiving hospital."));

        return Page();
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        Staff = staff;

        await LoadLookupsAsync(staff);

        var patient = await _db.Patients.FirstOrDefaultAsync(p => p.Id == Input.PatientId);
        if (patient is null || patient.HospitalId != staff.HospitalId)
        {
            ModelState.AddModelError("Input.PatientId", "Selected patient does not belong to your facility.");
        }

        var destination = await _db.Hospitals.FirstOrDefaultAsync(h => h.Id == Input.ToHospitalId);
        if (destination is null || destination.Id == staff.HospitalId)
        {
            ModelState.AddModelError("Input.ToHospitalId", "Referrals must target the other virtual hospital.");
        }

        if (patient is not null && destination is not null && !string.IsNullOrWhiteSpace(Input.RequiredSpecialty))
        {
            var specialtyLower = Input.RequiredSpecialty.Trim().ToLower();
            var activeDuplicate = await _db.Referrals.FirstOrDefaultAsync(r =>
                r.PatientId == patient.Id &&
                r.ToHospitalId == destination.Id &&
                r.RequiredSpecialty.ToLower() == specialtyLower &&
                (r.Status == ReferralStatus.Pending || r.Status == ReferralStatus.Accepted || r.Status == ReferralStatus.InProgress));

            if (activeDuplicate is not null)
            {
                ModelState.AddModelError(string.Empty, _t.Pick(
                    $"يوجد بالفعل تحويل نشط ({activeDuplicate.ReferralNumber}) لنفس المريض والتخصص والمستشفى بحالة {activeDuplicate.Status}.",
                    $"An active referral ({activeDuplicate.ReferralNumber}, status: {activeDuplicate.Status}) already exists for this patient, specialty, and destination hospital."));
            }
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var count = await _db.Referrals.CountAsync() + 1;
            string referralNumber;
            do
            {
                referralNumber = $"REF-2026-{count:D4}";
                count++;
            }
            while (await _db.Referrals.AnyAsync(r => r.ReferralNumber == referralNumber));

            var now = DateTime.UtcNow;
            var selection = new ReferralSharedSelection
            {
                ShareAllergies = Input.ShareAllergies,
                ShareConditions = Input.ShareConditions,
                ShareMedications = Input.ShareMedications,
                ShareSurgeries = Input.ShareSurgeries,
                ShareGeneralNotes = Input.ShareGeneralNotes,
                ShareRecentEncounters = Input.ShareRecentEncounters
            };

            var referral = new Referral
            {
                ReferralNumber = referralNumber,
                PatientId = patient!.Id,
                FromHospitalId = staff.HospitalId,
                ToHospitalId = destination!.Id,
                ReferringDoctorId = staff.UserId,
                RequiredSpecialty = Input.RequiredSpecialty.Trim(),
                Urgency = Input.Urgency,
                Reason = Input.Reason.Trim(),
                ReferralNote = Input.ReferralNote.Trim(),
                Status = ReferralStatus.Pending,
                AttemptNumber = 1,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
                SharedSelection = selection,
                StatusHistory =
                [
                    new ReferralStatusHistory
                    {
                        FromStatus = null,
                        ToStatus = ReferralStatus.Pending,
                        ActorUserId = staff.UserId,
                        ActorName = staff.User.FullName,
                        ActorRole = staff.RoleDisplay,
                        NoteOrReason = "Referral submitted by referring physician.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now
                    }
                ]
            };

            _db.Referrals.Add(referral);
            await _db.SaveChangesAsync();

            await _audit.LogAsync(
                staff,
                AuditActions.ReferralCreated,
                "Referral",
                referral.ReferralNumber,
                AuditOutcome.Success,
                $"Created referral {referral.ReferralNumber} for {patient.PatientIdentifier} from {staff.Hospital.Code} to {destination.Code} (Shared=[{ReferralWorkflowService.FormatSharedCategories(selection)}]).");

            await transaction.CommitAsync();
            TempData["SuccessMessage"] = $"Referral {referral.ReferralNumber} submitted to {destination.Name} (in-app status: Pending).";
            return RedirectToPage("/Referrals/Details", new { id = referral.Id });
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, _t.Pick(
                "تعذر إرسال التحويل بسبب خطأ في الحفظ. يرجى المحاولة مرة أخرى.",
                "Could not submit the referral due to a database error. Please try again."));
            return Page();
        }
    }

    private async Task LoadLookupsAsync(CurrentStaffContext staff)
    {
        FacilityPatients = await _db.Patients
            .Where(p => p.HospitalId == staff.HospitalId)
            .OrderBy(p => p.PatientIdentifier)
            .ToListAsync();

        DestinationHospitals = await _db.Hospitals
            .Where(h => h.Id != staff.HospitalId)
            .OrderBy(h => h.Name)
            .ToListAsync();
    }
}
