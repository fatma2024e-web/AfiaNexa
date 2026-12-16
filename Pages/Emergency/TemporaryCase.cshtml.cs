using System.ComponentModel.DataAnnotations;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Emergency;

public class TemporaryCaseModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;
    private readonly AppText _text;
    private readonly ILogger<TemporaryCaseModel> _logger;

    public TemporaryCaseModel(
        MediLinkDbContext db,
        UserContextService userContext,
        AuditService audit,
        AppText text,
        ILogger<TemporaryCaseModel> logger)
    {
        _db = db;
        _userContext = userContext;
        _audit = audit;
        _text = text;
        _logger = logger;
    }

    public CurrentStaffContext Staff { get; set; } = default!;
    public IList<TemporaryEmergencyCase> Cases { get; set; } = new List<TemporaryEmergencyCase>();
    public IList<TemporaryEmergencyCase> OpenDuplicateTargets { get; set; } = new List<TemporaryEmergencyCase>();

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty] public string? MergeSearchQuery { get; set; }
    [BindProperty] public Guid? MergePatientId { get; set; }
    [BindProperty] public Guid? MergeCaseId { get; set; }
    [BindProperty] public bool ConfirmIdentity { get; set; }
    [BindProperty, MaxLength(400)] public string? LinkVerificationNotes { get; set; }

    [BindProperty] public Guid? DuplicatePrimaryCaseId { get; set; }

    public List<CandidatePatientPreview> MergeCandidates { get; set; } = new();
    public string? MergeError { get; set; }
    public string? DuplicateWarning { get; set; }

    public record CandidatePatientPreview(
        Guid PatientId,
        string PatientIdentifier,
        string FullName,
        DateOnly DateOfBirth,
        string Gender,
        string HospitalName,
        string HospitalCode,
        bool IsPartnerHospital,
        string MaskedSyntheticId,
        int ExistingLinkedCasesCount);

    public class InputModel
    {
        [Required, MaxLength(120), Display(Name = "Temporary Synthetic Label")]
        public string ApproximateLabel { get; set; } = string.Empty;

        [MaxLength(64), Display(Name = "Estimated Age / DOB Note (Optional)")]
        public string? EstimatedAgeOrDobNote { get; set; }

        [Required, MaxLength(24)]
        public string Gender { get; set; } = "Unknown";

        [Required, MaxLength(300), Display(Name = "Triage Chief Complaint")]
        public string TriageChiefComplaint { get; set; } = string.Empty;

        [Required, MaxLength(300), Display(Name = "Active-Care Context / Reason")]
        public string ActiveCareContext { get; set; } = string.Empty;

        [MaxLength(1500), Display(Name = "Initial Stabilization Notes (Optional)")]
        public string? InitialCareNotes { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(string? context)
    {
        var (staff, guard) = await AuthorizeIntakeStaffAsync("Opened Temporary Emergency Cases page.");
        if (guard is not null) return guard;
        Staff = staff!;

        if (!string.IsNullOrWhiteSpace(context))
        {
            Input.ActiveCareContext = context.Trim();
        }

        await LoadCasesAsync(staff!.HospitalId);
        return Page();
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        var (staff, guard) = await AuthorizeIntakeStaffAsync("Attempted to create Temporary Emergency Case.");
        if (guard is not null) return guard;
        Staff = staff!;

        foreach (var key in ModelState.Keys.Where(k => !k.StartsWith("Input.", StringComparison.Ordinal)).ToList())
        {
            ModelState.Remove(key);
        }

        if (!ModelState.IsValid)
        {
            await LoadCasesAsync(staff!.HospitalId);
            return Page();
        }

        var cleanLabel = Input.ApproximateLabel.Trim();
        var cleanGender = Input.Gender.Trim();
        var cleanComplaint = Input.TriageChiefComplaint.Trim();

        // Check for possible open duplicate cases at the same facility without blocking emergency registration.
        var recentThreshold = DateTime.UtcNow.AddHours(-12);
        var possibleDuplicateCount = await _db.TemporaryEmergencyCases.CountAsync(t =>
            t.HospitalId == staff!.HospitalId &&
            !t.IsResolved &&
            t.CreatedAtUtc >= recentThreshold &&
            t.Gender == cleanGender &&
            (t.ApproximateLabel.ToLower() == cleanLabel.ToLower() ||
             t.TriageChiefComplaint.ToLower() == cleanComplaint.ToLower()));

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var seq = await _db.TemporaryEmergencyCases.CountAsync() + 1;
            string caseNumber;
            do
            {
                caseNumber = $"TEMP-2026-{seq:D4}";
                seq++;
            }
            while (await _db.TemporaryEmergencyCases.AnyAsync(t => t.TempCaseNumber == caseNumber));

            var tempCase = new TemporaryEmergencyCase
            {
                TempCaseNumber = caseNumber,
                HospitalId = staff!.HospitalId,
                CreatedByUserId = staff.UserId,
                CreatedByRole = staff.RoleDisplay,
                IdentityStatus = "Unverified",
                ApproximateLabel = cleanLabel,
                EstimatedAgeOrDobNote = string.IsNullOrWhiteSpace(Input.EstimatedAgeOrDobNote) ? null : Input.EstimatedAgeOrDobNote.Trim(),
                Gender = cleanGender,
                TriageChiefComplaint = cleanComplaint,
                ActiveCareContext = Input.ActiveCareContext.Trim(),
                InitialCareNotes = string.IsNullOrWhiteSpace(Input.InitialCareNotes) ? null : Input.InitialCareNotes.Trim(),
                IsResolved = false,
                CreatedAtUtc = DateTime.UtcNow
            };

            _db.TemporaryEmergencyCases.Add(tempCase);
            await _db.SaveChangesAsync();

            await _audit.LogAsync(
                staff,
                AuditActions.TemporaryEmergencyCaseCreated,
                "TemporaryEmergencyCase",
                tempCase.TempCaseNumber,
                AuditOutcome.Success,
                $"Created unverified temporary emergency case {tempCase.TempCaseNumber} at {staff.Hospital.Code} (IdentityStatus=Unverified).");

            await transaction.CommitAsync();

            if (possibleDuplicateCount > 0)
            {
                TempData["SuccessMessage"] = _text.Pick(
                    $"تم إنشاء الحالة الطارئة المؤقتة {tempCase.TempCaseNumber} (الهوية غير مؤكدة). تنبيه: توجد {possibleDuplicateCount} حالة مفتوحة مشابهة حديثاً — راجعي التكرار المحتمل عند التحقق من الهوية.",
                    $"Temporary emergency case {tempCase.TempCaseNumber} created (Unverified). Note: {possibleDuplicateCount} similar open case(s) exist from the last 12h — review for possible duplicates.");
            }
            else
            {
                TempData["SuccessMessage"] = _text.Pick(
                    $"تم إنشاء الحالة الطارئة المؤقتة {tempCase.TempCaseNumber} بحالة (الهوية غير مؤكدة).",
                    $"Temporary emergency case {tempCase.TempCaseNumber} created with status Unverified.");
            }

            return RedirectToPage();
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Database error while creating TemporaryEmergencyCase at {HospitalCode}.", staff!.Hospital.Code);
            ModelState.AddModelError(string.Empty, _text.Pick(
                "تعذر حفظ الحالة المؤقتة بسبب خطأ في قاعدة البيانات. يرجى المحاولة مرة أخرى.",
                "Could not save the temporary emergency case due to a database error. Please try again."));
            await LoadCasesAsync(staff.HospitalId);
            return Page();
        }
    }

    public async Task<IActionResult> OnPostResolveAsync(Guid id)
    {
        var (staff, guard) = await AuthorizeIntakeStaffAsync("Attempted to resolve Temporary Emergency Case.");
        if (guard is not null) return guard;
        Staff = staff!;

        var item = await _db.TemporaryEmergencyCases.FirstOrDefaultAsync(t => t.Id == id);
        if (item is null) return NotFound();

        if (item.HospitalId != staff!.HospitalId)
        {
            await _audit.LogAsync(staff, AuditActions.PartnerLookupDenied, "TemporaryEmergencyCase", item.TempCaseNumber,
                AuditOutcome.Denied, $"Cross-hospital modification blocked for temporary case {item.TempCaseNumber}.");
            return Forbid();
        }

        if (item.IsResolved)
        {
            TempData["ErrorMessage"] = _text.Pick("هذه الحالة مغلقة بالفعل.", "This temporary case is already closed.");
            return RedirectToPage();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            item.IsResolved = true;
            if (item.IdentityStatus == "Unverified")
            {
                item.IdentityStatus = "ClosedUnverified";
            }
            await _db.SaveChangesAsync();

            await _audit.LogAsync(
                staff,
                AuditActions.TemporaryEmergencyCaseClosed,
                "TemporaryEmergencyCase",
                item.TempCaseNumber,
                AuditOutcome.Success,
                $"Closed temporary emergency case {item.TempCaseNumber} without permanent patient link at {staff.Hospital.Code}.");

            await transaction.CommitAsync();
            TempData["SuccessMessage"] = _text.Pick(
                $"تم إغلاق الحالة المؤقتة {item.TempCaseNumber} بدون ربط.",
                $"Marked temporary case {item.TempCaseNumber} as closed without linking.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = _text.Pick(
                "تغيرت بيانات الحالة أثناء العملية. يرجى إعادة تحميل الصفحة.",
                "This case was updated concurrently. Please reload and check its status.");
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostFindPatientForMergeAsync(Guid id)
    {
        var (staff, guard) = await AuthorizeIntakeStaffAsync("Attempted to search patient candidates for temporary-case verification.");
        if (guard is not null) return guard;
        Staff = staff!;
        if (!staff!.IsDoctor)
        {
            await _audit.LogAsync(staff, AuditActions.PartnerLookupDenied, "TemporaryEmergencyCase", id.ToString(),
                AuditOutcome.Denied, $"Non-doctor role '{staff.Role}' denied temporary-case identity linking search.");
            return Forbid();
        }

        MergeCaseId = id;
        var tempCase = await _db.TemporaryEmergencyCases
            .FirstOrDefaultAsync(t => t.Id == id && t.HospitalId == staff.HospitalId && !t.IsResolved);
        if (tempCase is null) return NotFound();

        var queryText = MergeSearchQuery?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(queryText) || queryText.Length < 2)
        {
            MergeError = _text.Pick(
                "أدخلي الرمز التعريفي التجريبي (مثل SJ-1001) أو الاسم/المعرف (حرفان على الأقل) للبحث الآمن.",
                "Enter a synthetic demo ID (e.g. SJ-1001) or at least 2 characters of the patient name or identifier.");
        }
        else if (IdentityMaskingHelper.LooksLikeNationalId(queryText))
        {
            MergeError = _text.Pick(
                "ممنوع استخدام الرقم القومي الحقيقي. استخدمي الرمز التجريبي أو الاسم التجريبي فقط.",
                "Real national IDs are prohibited. Search using synthetic demo ID or synthetic patient name only.");
        }
        else
        {
            IQueryable<Patient> candidatesQuery = _db.Patients
                .AsNoTracking()
                .Include(p => p.Hospital);

            if (IdentityMaskingHelper.TryNormalizeSyntheticId(queryText, out var normalizedSynId, out _))
            {
                candidatesQuery = candidatesQuery.Where(p =>
                    p.SyntheticIdentityNumber == normalizedSynId ||
                    p.PatientIdentifier.ToUpper() == normalizedSynId);
            }
            else
            {
                var term = queryText.ToLower();
                candidatesQuery = candidatesQuery.Where(p =>
                    p.PatientIdentifier.ToLower().Contains(term) ||
                    p.FirstName.ToLower().Contains(term) ||
                    p.LastName.ToLower().Contains(term) ||
                    (p.FirstName + " " + p.LastName).ToLower().Contains(term));
            }

            var matchedPatients = await candidatesQuery
                .OrderBy(p => p.HospitalId == staff.HospitalId ? 0 : 1)
                .ThenBy(p => p.PatientIdentifier)
                .Take(10)
                .ToListAsync();

            if (matchedPatients.Count == 0)
            {
                MergeError = _text.Pick(
                    "لم يتم العثور على سجلات مطابقة. تبقى الحالة غير مؤكدة الهوية ويمكن تسجيل مريض جديد بعد التحقق.",
                    "No matching patient records found. The temporary case stays Unverified; you may register a new patient once confirmed.");
            }
            else
            {
                var matchedIds = matchedPatients.Select(p => p.Id).ToList();
                var linkedCounts = await _db.TemporaryEmergencyCases
                    .Where(t => t.LinkedPatientId.HasValue && matchedIds.Contains(t.LinkedPatientId.Value))
                    .GroupBy(t => t.LinkedPatientId!.Value)
                    .Select(g => new { PatientId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.PatientId, x => x.Count);

                MergeCandidates = matchedPatients.Select(p => new CandidatePatientPreview(
                    p.Id,
                    p.PatientIdentifier,
                    p.FullName,
                    p.DateOfBirth,
                    p.Gender,
                    p.Hospital?.Name ?? "Virtual Hospital",
                    p.Hospital?.Code ?? string.Empty,
                    p.HospitalId != staff.HospitalId,
                    IdentityMaskingHelper.Mask(p.SyntheticIdentityNumber),
                    linkedCounts.GetValueOrDefault(p.Id, 0))).ToList();
            }
        }

        ModelState.Clear();
        await LoadCasesAsync(staff.HospitalId);
        return Page();
    }

    public async Task<IActionResult> OnPostMergeAsync()
    {
        var (staff, guard) = await AuthorizeIntakeStaffAsync("Attempted to link a verified temporary emergency case.");
        if (guard is not null) return guard;
        Staff = staff!;
        if (!staff!.IsDoctor)
        {
            await _audit.LogAsync(staff, AuditActions.PartnerLookupDenied, "TemporaryEmergencyCase", MergeCaseId?.ToString() ?? "Unknown",
                AuditOutcome.Denied, $"Non-doctor role '{staff.Role}' denied permanent patient linking.");
            return Forbid();
        }

        if (!ConfirmIdentity || !MergeCaseId.HasValue || !MergePatientId.HasValue)
        {
            TempData["ErrorMessage"] = _text.Pick(
                "يجب اختيار المريض المطابق وتأكيد التحقق من الهوية قبل الربط الدائم.",
                "Select a verified patient candidate and confirm identity verification before linking.");
            return RedirectToPage();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var tempCase = await _db.TemporaryEmergencyCases
                .FirstOrDefaultAsync(t => t.Id == MergeCaseId.Value && t.HospitalId == staff.HospitalId);
            if (tempCase is null) return NotFound();

            if (tempCase.IsResolved || tempCase.LinkedPatientId.HasValue)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = _text.Pick(
                    "هذه الحالة مغلقة أو مرتبطة بالفعل بسجل مريض.",
                    "This case is already closed or linked to a patient record.");
                return RedirectToPage();
            }

            var patient = await _db.Patients
                .Include(p => p.Hospital)
                .FirstOrDefaultAsync(p => p.Id == MergePatientId.Value);
            if (patient is null)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = _text.Pick(
                    "تعذر العثور على سجل المريض المحدد. أعيدي البحث قبل الربط.",
                    "The selected patient record could not be found. Search again before linking.");
                return RedirectToPage();
            }

            var priorLinkedCasesCount = await _db.TemporaryEmergencyCases
                .CountAsync(t => t.LinkedPatientId == patient.Id && t.Id != tempCase.Id);

            // Preserve all original temporary case details; never overwrite or delete temporary notes.
            tempCase.LinkedPatientId = patient.Id;
            tempCase.LinkedByUserId = staff.UserId;
            tempCase.LinkedAtUtc = DateTime.UtcNow;
            tempCase.LinkVerificationNotes = string.IsNullOrWhiteSpace(LinkVerificationNotes)
                ? $"Identity verified by {staff.User.FullName}"
                : LinkVerificationNotes.Trim();
            tempCase.IdentityStatus = "VerifiedAndLinked";
            tempCase.IsResolved = true;

            await _db.SaveChangesAsync();

            var duplicateNote = priorLinkedCasesCount > 0
                ? $" (Duplicate alert: patient already has {priorLinkedCasesCount} previously linked temporary case(s))."
                : string.Empty;

            await _audit.LogAsync(
                staff,
                AuditActions.TemporaryEmergencyCaseMerged,
                "TemporaryEmergencyCase",
                tempCase.TempCaseNumber,
                AuditOutcome.Success,
                $"Doctor {staff.User.Email} verified identity and linked {tempCase.TempCaseNumber} to patient {patient.PatientIdentifier} ({patient.Hospital?.Code}){duplicateNote}");

            await transaction.CommitAsync();

            TempData["SuccessMessage"] = priorLinkedCasesCount > 0
                ? _text.Pick(
                    $"تم ربط الحالة {tempCase.TempCaseNumber} بسجل المريض {patient.PatientIdentifier}. تنبيه: يوجد {priorLinkedCasesCount} حالة طوارئ سابقة مرتبطة بنفس المريض — تحققي من الحالات المكررة.",
                    $"Case {tempCase.TempCaseNumber} linked to {patient.PatientIdentifier}. Notice: {priorLinkedCasesCount} other temporary case(s) are already linked to this patient.")
                : _text.Pick(
                    $"تم ربط الحالة {tempCase.TempCaseNumber} بسجل المريض {patient.PatientIdentifier} بعد تأكيد الهوية. تفاصيل الحالة الأصلية محفوظة.",
                    $"Case {tempCase.TempCaseNumber} was linked to patient {patient.PatientIdentifier} after identity confirmation. Original case details were preserved.");

            return RedirectToPage();
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = _text.Pick(
                "تم تعديل هذه الحالة في وقت متزامن. يرجى إعادة التحميل والتحقق.",
                "This temporary case was modified concurrently. Please reload and verify.");
            return RedirectToPage();
        }
    }

    public async Task<IActionResult> OnPostMarkDuplicateAsync(Guid id)
    {
        var (staff, guard) = await AuthorizeIntakeStaffAsync("Attempted to resolve duplicate temporary emergency cases.");
        if (guard is not null) return guard;
        Staff = staff!;

        if (!DuplicatePrimaryCaseId.HasValue || DuplicatePrimaryCaseId.Value == id)
        {
            TempData["ErrorMessage"] = _text.Pick(
                "يرجى اختيار الحالة الأساسية الصحيحة لربط التكرار.",
                "Select a different primary temporary case to resolve this duplicate.");
            return RedirectToPage();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var duplicateCase = await _db.TemporaryEmergencyCases
                .FirstOrDefaultAsync(t => t.Id == id && t.HospitalId == staff!.HospitalId);
            var primaryCase = await _db.TemporaryEmergencyCases
                .FirstOrDefaultAsync(t => t.Id == DuplicatePrimaryCaseId.Value && t.HospitalId == staff!.HospitalId);

            if (duplicateCase is null || primaryCase is null)
            {
                await transaction.RollbackAsync();
                return NotFound();
            }

            if (duplicateCase.IsResolved)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = _text.Pick("الحالة المكررة مغلقة بالفعل.", "This temporary case is already closed.");
                return RedirectToPage();
            }

            // Follow chain if primaryCase itself was marked as duplicate of another case
            if (primaryCase.DuplicateOfCaseId.HasValue)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = _text.Pick(
                    "لا يمكن الربط بحالة مصنفة كمكررة؛ اختاري الحالة الأساسية الأصلية.",
                    "Cannot link to a case that is already marked as a duplicate. Select the primary case instead.");
                return RedirectToPage();
            }

            duplicateCase.DuplicateOfCaseId = primaryCase.Id;
            duplicateCase.LinkedPatientId = primaryCase.LinkedPatientId;
            duplicateCase.LinkedByUserId = staff!.UserId;
            duplicateCase.LinkedAtUtc = DateTime.UtcNow;
            duplicateCase.LinkVerificationNotes = string.IsNullOrWhiteSpace(LinkVerificationNotes)
                ? $"Resolved as duplicate of {primaryCase.TempCaseNumber}"
                : LinkVerificationNotes.Trim();
            duplicateCase.IdentityStatus = "DuplicateMerged";
            duplicateCase.IsResolved = true;

            await _db.SaveChangesAsync();

            await _audit.LogAsync(
                staff,
                AuditActions.TemporaryEmergencyCaseDuplicateLinked,
                "TemporaryEmergencyCase",
                duplicateCase.TempCaseNumber,
                AuditOutcome.Success,
                $"Resolved duplicate temporary case {duplicateCase.TempCaseNumber} as duplicate of {primaryCase.TempCaseNumber} at {staff.Hospital.Code} (both records preserved).");

            await transaction.CommitAsync();
            TempData["SuccessMessage"] = _text.Pick(
                $"تم ربط الحالة المكررة {duplicateCase.TempCaseNumber} بالحالة الأساسية {primaryCase.TempCaseNumber} مع حفظ جميع الملاحظات الأصلية.",
                $"Resolved {duplicateCase.TempCaseNumber} as duplicate of {primaryCase.TempCaseNumber}. Both records remain preserved.");
            return RedirectToPage();
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = _text.Pick(
                "تغيرت بيانات الحالة أثناء الدمج. أعيدي التحميل والمحاولة.",
                "Case data changed concurrently during duplicate resolution. Please reload and retry.");
            return RedirectToPage();
        }
    }

    private async Task LoadCasesAsync(Guid hospitalId)
    {
        Cases = await _db.TemporaryEmergencyCases
            .Include(t => t.CreatedByUser)
            .Include(t => t.LinkedPatient)
            .Include(t => t.LinkedByUser)
            .Include(t => t.DuplicateOfCase)
            .Where(t => t.HospitalId == hospitalId)
            .OrderBy(t => t.IsResolved)
            .ThenByDescending(t => t.CreatedAtUtc)
            .ToListAsync();

        OpenDuplicateTargets = Cases
            .Where(c => c.DuplicateOfCaseId == null)
            .ToList();

        var openCount = Cases.Count(c => !c.IsResolved);
        if (openCount > 1)
        {
            DuplicateWarning = _text.Pick(
                $"يوجد {openCount} حالات طوارئ مؤقتة مفتوحة في المستشفى. تحققي من عدم وجود تكرار لنفس المريض ويمكنك دمج التكرار بأمان دون حذف السجل.",
                $"There are {openCount} open temporary emergency cases at this facility. Review for accidental duplicates and merge safely without deleting history.");
        }
    }

    private async Task<(CurrentStaffContext? Staff, IActionResult? Guard)> AuthorizeIntakeStaffAsync(string attemptDescription)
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
                    "TemporaryEmergencyCase",
                    "ProtectedResource",
                    AuditOutcome.Denied,
                    $"Patient account {patientCtx.Patient.PatientIdentifier} denied access to Temporary Emergency Cases ({attemptDescription}).");
                return (null, Forbid());
            }

            return (null, Challenge());
        }

        if (!staff.IsDoctor && !staff.IsNurse)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.PartnerLookupDenied,
                "TemporaryEmergencyCase",
                "ProtectedResource",
                AuditOutcome.Denied,
                $"Role '{staff.RoleDisplay}' at {staff.Hospital.Code} denied access to Temporary Emergency Cases ({attemptDescription}).");
            return (staff, Forbid());
        }

        return (staff, null);
    }
}
