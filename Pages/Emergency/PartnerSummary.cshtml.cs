using System.ComponentModel.DataAnnotations;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Emergency;

public class PartnerSummaryModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;
    private readonly EmergencyIntakeProofService _proofService;
    private readonly AssistiveAiService _aiService;
    private readonly AppText _t;

    public PartnerSummaryModel(
        MediLinkDbContext db,
        UserContextService userContext,
        AuditService audit,
        EmergencyIntakeProofService proofService,
        AssistiveAiService aiService,
        AppText t)
    {
        _db = db;
        _userContext = userContext;
        _audit = audit;
        _proofService = proofService;
        _aiService = aiService;
        _t = t;
    }

    public CurrentStaffContext Staff { get; set; } = default!;
    public Patient Patient { get; set; } = default!;
    public string ActiveCareContext { get; set; } = string.Empty;
    public EmergencyFastSummaryResult? FastAiSummary { get; set; }

    [BindProperty(SupportsGet = true)] public string? Proof { get; set; }
    [BindProperty] public LocalEncounterInput EncounterInput { get; set; } = new();

    public IList<Encounter> LocalEncountersToday { get; set; } = new List<Encounter>();

    public class LocalEncounterInput
    {
        [Required, MaxLength(200)]
        public string ChiefComplaint { get; set; } = string.Empty;

        [Required, MaxLength(300)]
        public string AssessmentOrDiagnosis { get; set; } = string.Empty;

        [Required, MaxLength(2000)]
        public string TreatmentOrFollowUpNotes { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync(Guid patientId)
    {
        var (staff, patient, context, guard) = await ValidateAccessAsync(patientId);
        if (guard is not null) return guard;

        Staff = staff!;
        Patient = patient!;
        ActiveCareContext = context;
        await LoadLocalEncountersAsync(patient!.Id, staff!.HospitalId);
        return Page();
    }

    public async Task<IActionResult> OnPostEmergencySummaryAsync(Guid patientId)
    {
        var (staff, patient, context, guard) = await ValidateAccessAsync(patientId);
        if (guard is not null) return guard;

        Staff = staff!;
        Patient = patient!;
        ActiveCareContext = context;
        ModelState.Clear();
        FastAiSummary = _aiService.SummarizeEmergencyRecord(patient!, _t.IsArabic);
        await LoadLocalEncountersAsync(patient!.Id, staff!.HospitalId);

        await _audit.LogAsync(
            staff,
            AuditActions.AiAssistUsed,
            "Patient",
            patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Generated fast assistive emergency summary for partner patient {patient.PatientIdentifier}.");

        return Page();
    }

    public async Task<IActionResult> OnPostRecordEncounterAsync(Guid patientId)
    {
        var (staff, patient, context, guard) = await ValidateAccessAsync(patientId);
        if (guard is not null) return guard;

        Staff = staff!;
        Patient = patient!;
        ActiveCareContext = context;

        if (!ModelState.IsValid)
        {
            await LoadLocalEncountersAsync(patient!.Id, staff!.HospitalId);
            return Page();
        }

        var encounter = new Encounter
        {
            PatientId = patient!.Id,
            HospitalId = staff!.HospitalId,
            DoctorUserId = staff.UserId,
            RecordedByRole = _t.RoleName(staff.Role),
            IsEmergencyIntake = true,
            IntakeContext = context,
            EncounterDateUtc = DateTime.UtcNow,
            ChiefComplaint = EncounterInput.ChiefComplaint.Trim(),
            Diagnosis = staff.IsDoctor
                ? EncounterInput.AssessmentOrDiagnosis.Trim()
                : $"[تقييم تمريضي غير تشخيصي] {EncounterInput.AssessmentOrDiagnosis.Trim()}",
            TreatmentOrFollowUpNotes = EncounterInput.TreatmentOrFollowUpNotes.Trim(),
            ReferralRequired = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.Encounters.Add(encounter);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(
            staff,
            AuditActions.EncounterCreated,
            "Patient",
            patient.PatientIdentifier,
            AuditOutcome.Success,
            $"Recorded local emergency intake encounter for {patient.PatientIdentifier} at {staff.Hospital.Code} (Source hospital preserved: {patient.Hospital?.Code}).");

        TempData["SuccessMessage"] = _t.Pick(
            $"تم حفظ الزيارة المحلية في {staff.Hospital.Name} وربطها بسجل المريض {patient.PatientIdentifier} دون تكرار الملف.",
            $"Local encounter saved at {staff.Hospital.Name} and linked to {patient.PatientIdentifier} without duplicating the record.");

        return RedirectToPage(new { patientId, proof = Proof });
    }

    private async Task LoadLocalEncountersAsync(Guid patientId, Guid hospitalId)
    {
        LocalEncountersToday = await _db.Encounters
            .Include(e => e.DoctorUser)
            .Include(e => e.Hospital)
            .Where(e => e.PatientId == patientId && e.HospitalId == hospitalId && e.IsEmergencyIntake)
            .OrderByDescending(e => e.EncounterDateUtc)
            .Take(5)
            .ToListAsync();
    }

    private async Task<(CurrentStaffContext? Staff, Patient? Patient, string Context, IActionResult? Guard)> ValidateAccessAsync(Guid patientId)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null)
        {
            var patientCtx = await _userContext.GetCurrentPatientAsync();
            if (patientCtx is not null)
            {
                await _audit.LogPatientEventAsync(
                    patientCtx,
                    AuditActions.PartnerLookupDenied,
                    "EmergencyIntake",
                    "PartnerSummary",
                    AuditOutcome.Denied,
                    $"Patient account {patientCtx.Patient.PatientIdentifier} denied access to partner emergency summary.");
                return (null, null, string.Empty, Forbid());
            }

            return (null, null, string.Empty, Challenge());
        }

        if (!staff.IsDoctor && !staff.IsNurse)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.PartnerLookupDenied,
                "EmergencyIntake",
                "PartnerSummary",
                AuditOutcome.Denied,
                $"Role '{staff.Role}' denied access to partner emergency summary.");
            return (staff, null, string.Empty, Forbid());
        }

        if (!_proofService.TryValidateProof(Proof, staff.UserId, patientId, out var context))
        {
            await _audit.LogAsync(
                staff,
                AuditActions.PartnerLookupDenied,
                "EmergencyIntake",
                "UnconfirmedPartnerSummary",
                AuditOutcome.Denied,
                $"Blocked direct/unconfirmed access attempt to partner emergency summary at {staff.Hospital.Code}.");
            return (staff, null, string.Empty, Forbid());
        }

        var patient = await _db.Patients
            .Include(p => p.Hospital)
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Allergies)
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Conditions)
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Medications)
            .FirstOrDefaultAsync(p => p.Id == patientId);

        if (patient is null)
        {
            return (staff, null, string.Empty, NotFound());
        }

        return (staff, patient, context, null);
    }
}
