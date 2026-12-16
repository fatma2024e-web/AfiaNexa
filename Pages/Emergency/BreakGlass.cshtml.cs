using System.ComponentModel.DataAnnotations;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Emergency;

public class BreakGlassModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;
    private readonly AppText _t;
    private readonly ILogger<BreakGlassModel> _logger;

    public BreakGlassModel(
        MediLinkDbContext db,
        UserContextService userContext,
        AuditService audit,
        AppText t,
        ILogger<BreakGlassModel> logger)
    {
        _db = db;
        _userContext = userContext;
        _audit = audit;
        _t = t;
        _logger = logger;
    }

    public CurrentStaffContext Staff { get; set; } = default!;

    [BindProperty(SupportsGet = true)] public string? Query { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? AccessId { get; set; }

    [BindProperty] public RequestInputModel RequestInput { get; set; } = new();

    public List<CandidateRow> SearchResults { get; set; } = new();
    public List<TemporaryEmergencyCase> OpenTempCases { get; set; } = new();
    public BreakGlassAccess? ActiveGrant { get; set; }
    public Patient? MinimumSummaryPatient { get; set; }
    public List<BreakGlassAccess> MyRecentGrants { get; set; } = new();

    public record CandidateRow(
        Guid PatientId,
        string PatientIdentifier,
        string FullName,
        DateOnly DateOfBirth,
        string Gender,
        string HospitalCode,
        string HospitalName,
        string MaskedSyntheticId);

    public class RequestInputModel
    {
        [Required]
        public Guid PatientId { get; set; }

        public Guid? TemporaryEmergencyCaseId { get; set; }

        [Required, MinLength(10), MaxLength(400)]
        public string Reason { get; set; } = string.Empty;

        public bool ConfirmEmergencyNeed { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var (staff, guard) = await AuthorizeDoctorAsync("Opened Break-Glass emergency access page.");
        if (guard is not null) return guard;
        Staff = staff!;

        await LoadDoctorContextAsync(staff!);

        if (AccessId.HasValue)
        {
            var grant = await _db.BreakGlassAccesses
                .Include(b => b.Hospital)
                .FirstOrDefaultAsync(b => b.Id == AccessId.Value);

            if (grant is null) return NotFound();

            if (grant.RequestedByUserId != staff!.UserId || grant.ExpiresAtUtc <= DateTime.UtcNow)
            {
                await _audit.LogAsync(
                    staff,
                    AuditActions.BreakGlassDenied,
                    "BreakGlassAccess",
                    grant.AccessNumber,
                    AuditOutcome.Denied,
                    $"Break-Glass session {grant.AccessNumber} denied (expired or non-owner access attempt).");
                TempData["ErrorMessage"] = _t.Pick(
                    "انتهت صلاحية جلسة الوصول الاستثنائي أو غير مصرح لك بعرضها. يرجى تقديم مبرر جديد إذا استمرت الحالة الطارئة.",
                    "This Break-Glass access window has expired or belongs to another clinician. Submit a new justified request if emergency care continues.");
                return RedirectToPage();
            }

            var patient = await LoadMinimumSummaryPatientAsync(grant.PatientId);
            if (patient is null) return NotFound();

            ActiveGrant = grant;
            MinimumSummaryPatient = patient;

            await _audit.LogAsync(
                staff,
                AuditActions.BreakGlassViewed,
                "Patient",
                patient.PatientIdentifier,
                AuditOutcome.Success,
                $"Doctor viewed minimum emergency summary under Break-Glass {grant.AccessNumber} (Reason: {grant.Reason}).");
        }

        if (!string.IsNullOrWhiteSpace(Query))
        {
            await RunCandidateSearchAsync(Query.Trim());
        }

        return Page();
    }

    public async Task<IActionResult> OnPostSearchAsync()
    {
        var (staff, guard) = await AuthorizeDoctorAsync("Searched patients for Break-Glass emergency access.");
        if (guard is not null) return guard;
        Staff = staff!;

        ModelState.Clear();
        await LoadDoctorContextAsync(staff!);

        var q = Query?.Trim() ?? string.Empty;
        if (q.Length < 2)
        {
            ModelState.AddModelError(nameof(Query), _t.Pick("أدخلي حرفين على الأقل للبحث.", "Enter at least 2 characters to search."));
            return Page();
        }

        if (IdentityMaskingHelper.LooksLikeNationalId(q))
        {
            ModelState.AddModelError(nameof(Query), _t.Pick("ممنوع إدخال رقم قومي حقيقي. استخدمي المعرف أو الرمز التجريبي.", "Real national IDs are prohibited. Use synthetic demo identifiers or names."));
            return Page();
        }

        await RunCandidateSearchAsync(q);
        return Page();
    }

    public async Task<IActionResult> OnPostRequestAccessAsync()
    {
        var (staff, guard) = await AuthorizeDoctorAsync("Submitted Break-Glass emergency access request.");
        if (guard is not null) return guard;
        Staff = staff!;

        foreach (var key in ModelState.Keys.Where(k => !k.StartsWith("RequestInput.", StringComparison.Ordinal)).ToList())
        {
            ModelState.Remove(key);
        }

        if (!RequestInput.ConfirmEmergencyNeed)
        {
            ModelState.AddModelError("RequestInput.ConfirmEmergencyNeed", _t.Pick(
                "يجب تأكيد وجود حالة طوارئ سريرية فعلية تستدعي الوصول الاستثنائي.",
                "You must confirm an active clinical emergency requiring Break-Glass access."));
        }

        if (!ModelState.IsValid)
        {
            await LoadDoctorContextAsync(staff!);
            if (!string.IsNullOrWhiteSpace(Query))
            {
                await RunCandidateSearchAsync(Query.Trim());
            }
            return Page();
        }

        var patient = await _db.Patients
            .Include(p => p.Hospital)
            .FirstOrDefaultAsync(p => p.Id == RequestInput.PatientId);
        if (patient is null)
        {
            return NotFound();
        }

        TemporaryEmergencyCase? tempCase = null;
        if (RequestInput.TemporaryEmergencyCaseId.HasValue)
        {
            tempCase = await _db.TemporaryEmergencyCases
                .FirstOrDefaultAsync(t => t.Id == RequestInput.TemporaryEmergencyCaseId.Value && t.HospitalId == staff!.HospitalId);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var seq = await _db.BreakGlassAccesses.CountAsync() + 1;
            string accessNumber;
            do
            {
                accessNumber = $"BG-2026-{seq:D4}";
                seq++;
            }
            while (await _db.BreakGlassAccesses.AnyAsync(b => b.AccessNumber == accessNumber));

            var now = DateTime.UtcNow;
            var grant = new BreakGlassAccess
            {
                AccessNumber = accessNumber,
                PatientId = patient.Id,
                TemporaryEmergencyCaseId = tempCase?.Id,
                HospitalId = staff!.HospitalId,
                RequestedByUserId = staff.UserId,
                RequestedByRole = staff.Role,
                Reason = RequestInput.Reason.Trim(),
                Scope = "EmergencyMinimumSummary",
                AccessedCategoriesSummary = "BloodType, Allergies, ChronicConditions, ActiveMedications",
                GrantedAtUtc = now,
                ExpiresAtUtc = now.AddMinutes(30),
                ReviewStatus = BreakGlassReviewStatus.PendingReview
            };

            _db.BreakGlassAccesses.Add(grant);
            await _db.SaveChangesAsync();

            var caseSuffix = tempCase is not null ? $", TempCase={tempCase.TempCaseNumber}" : string.Empty;
            await _audit.LogAsync(
                staff,
                AuditActions.BreakGlassRequested,
                "BreakGlassAccess",
                grant.AccessNumber,
                AuditOutcome.Success,
                $"Break-Glass {grant.AccessNumber} granted to Dr. {staff.User.Email} ({staff.Hospital.Code}) for {patient.PatientIdentifier} (Source: {patient.Hospital?.Code}{caseSuffix}). Reason: {grant.Reason}");

            await transaction.CommitAsync();
            return RedirectToPage(new { accessId = grant.Id });
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Database error while recording Break-Glass access request.");
            ModelState.AddModelError(string.Empty, _t.Pick(
                "تعذر تسجيل طلب الوصول الاستثنائي في قاعدة البيانات.",
                "Could not record the Break-Glass access request due to a database error."));
            await LoadDoctorContextAsync(staff!);
            return Page();
        }
    }

    private async Task LoadDoctorContextAsync(CurrentStaffContext staff)
    {
        OpenTempCases = await _db.TemporaryEmergencyCases
            .AsNoTracking()
            .Where(t => t.HospitalId == staff.HospitalId && !t.IsResolved)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Take(15)
            .ToListAsync();

        MyRecentGrants = await _db.BreakGlassAccesses
            .AsNoTracking()
            .Include(b => b.Patient)
            .Where(b => b.RequestedByUserId == staff.UserId)
            .OrderByDescending(b => b.GrantedAtUtc)
            .Take(8)
            .ToListAsync();
    }

    private async Task RunCandidateSearchAsync(string queryText)
    {
        IQueryable<Patient> q = _db.Patients
            .AsNoTracking()
            .Include(p => p.Hospital);

        if (IdentityMaskingHelper.TryNormalizeSyntheticId(queryText, out var synId, out _))
        {
            q = q.Where(p => p.SyntheticIdentityNumber == synId || p.PatientIdentifier.ToUpper() == synId);
        }
        else
        {
            var term = queryText.ToLower();
            q = q.Where(p =>
                p.PatientIdentifier.ToLower().Contains(term) ||
                p.FirstName.ToLower().Contains(term) ||
                p.LastName.ToLower().Contains(term) ||
                (p.FirstName + " " + p.LastName).ToLower().Contains(term));
        }

        var items = await q.OrderBy(p => p.PatientIdentifier).Take(10).ToListAsync();
        SearchResults = items.Select(p => new CandidateRow(
            p.Id,
            p.PatientIdentifier,
            p.FullName,
            p.DateOfBirth,
            p.Gender,
            p.Hospital?.Code ?? string.Empty,
            p.Hospital?.Name ?? "Virtual Hospital",
            IdentityMaskingHelper.Mask(p.SyntheticIdentityNumber))).ToList();
    }

    private async Task<Patient?> LoadMinimumSummaryPatientAsync(Guid patientId)
    {
        return await _db.Patients
            .AsNoTracking()
            .Include(p => p.Hospital)
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Allergies.Where(a => !a.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Conditions.Where(c => !c.IsArchived))
            .Include(p => p.MedicalRecord)
                .ThenInclude(m => m!.Medications.Where(med => !med.IsArchived && med.IsActive))
            .FirstOrDefaultAsync(p => p.Id == patientId);
    }

    private async Task<(CurrentStaffContext? Staff, IActionResult? Guard)> AuthorizeDoctorAsync(string attemptDescription)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null)
        {
            var patientCtx = await _userContext.GetCurrentPatientAsync();
            if (patientCtx is not null)
            {
                await _audit.LogPatientEventAsync(
                    patientCtx,
                    AuditActions.BreakGlassDenied,
                    "BreakGlassAccess",
                    "ProtectedResource",
                    AuditOutcome.Denied,
                    $"Patient account {patientCtx.Patient.PatientIdentifier} denied Break-Glass emergency access ({attemptDescription}).");
                return (null, Forbid());
            }

            return (null, Challenge());
        }

        if (!staff.IsDoctor)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.BreakGlassDenied,
                "BreakGlassAccess",
                "ProtectedResource",
                AuditOutcome.Denied,
                $"Non-doctor role '{staff.Role}' at {staff.Hospital.Code} denied Break-Glass emergency access ({attemptDescription}).");
            return (staff, Forbid());
        }

        return (staff, null);
    }
}
