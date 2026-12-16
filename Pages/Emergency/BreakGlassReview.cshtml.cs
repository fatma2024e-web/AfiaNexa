using System.ComponentModel.DataAnnotations;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Pages.Emergency;

[Authorize(Policy = AppPolicies.CanViewAuditLog)]
public class BreakGlassReviewModel : PageModel
{
    private readonly MediLinkDbContext _db;
    private readonly UserContextService _userContext;
    private readonly AuditService _audit;
    private readonly AppText _t;

    public BreakGlassReviewModel(
        MediLinkDbContext db,
        UserContextService userContext,
        AuditService audit,
        AppText t)
    {
        _db = db;
        _userContext = userContext;
        _audit = audit;
        _t = t;
    }

    public CurrentStaffContext Staff { get; set; } = default!;
    public IList<BreakGlassAccess> Grants { get; set; } = new List<BreakGlassAccess>();

    [BindProperty(SupportsGet = true)] public BreakGlassReviewStatus? StatusFilter { get; set; }
    [BindProperty, MaxLength(500)] public string? ReviewNotes { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        if (!staff.IsItSecurityAdmin)
        {
            await _audit.LogAsync(staff, AuditActions.BreakGlassDenied, "BreakGlassReview", "SystemWide",
                AuditOutcome.Denied, $"Role '{staff.Role}' denied retrospective Break-Glass review access.");
            return Forbid();
        }
        Staff = staff;

        var query = _db.BreakGlassAccesses
            .AsNoTracking()
            .Include(b => b.Hospital)
            .Include(b => b.Patient)
            .Include(b => b.RequestedByUser)
            .Include(b => b.ReviewedByUser)
            .Include(b => b.TemporaryEmergencyCase)
            .AsQueryable();

        if (StatusFilter.HasValue)
        {
            query = query.Where(b => b.ReviewStatus == StatusFilter.Value);
        }

        Grants = await query
            .OrderBy(b => b.ReviewStatus)
            .ThenByDescending(b => b.GrantedAtUtc)
            .ToListAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostReviewAsync(Guid id, BreakGlassReviewStatus decision)
    {
        var staff = await _userContext.GetCurrentStaffAsync();
        if (staff is null) return Challenge();
        if (!staff.IsItSecurityAdmin)
        {
            await _audit.LogAsync(staff, AuditActions.BreakGlassDenied, "BreakGlassReview", id.ToString(),
                AuditOutcome.Denied, $"Role '{staff.Role}' attempted unauthorized Break-Glass review decision.");
            return Forbid();
        }

        if (decision != BreakGlassReviewStatus.Approved && decision != BreakGlassReviewStatus.Flagged)
        {
            return BadRequest();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var grant = await _db.BreakGlassAccesses.FirstOrDefaultAsync(b => b.Id == id);
        if (grant is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        grant.ReviewStatus = decision;
        grant.ReviewedByUserId = staff.UserId;
        grant.ReviewedAtUtc = DateTime.UtcNow;
        grant.ReviewNotes = string.IsNullOrWhiteSpace(ReviewNotes) ? null : ReviewNotes.Trim();

        await _db.SaveChangesAsync();

        await _audit.LogAsync(
            staff,
            AuditActions.BreakGlassReviewed,
            "BreakGlassAccess",
            grant.AccessNumber,
            AuditOutcome.Success,
            $"IT Security Admin {staff.User.Email} marked Break-Glass {grant.AccessNumber} as {decision}.");

        await transaction.CommitAsync();
        TempData["SuccessMessage"] = _t.Pick(
            $"تم تحديث مراجعة طلب Break-Glass ({grant.AccessNumber}) إلى {decision}.",
            $"Break-Glass request {grant.AccessNumber} marked as {decision}.");
        return RedirectToPage(new { statusFilter = StatusFilter });
    }
}
