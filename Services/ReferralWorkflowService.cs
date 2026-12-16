using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Services;

public record WorkflowResult(bool Succeeded, string Message)
{
    public static WorkflowResult Ok(string message) => new(true, message);
    public static WorkflowResult Fail(string message) => new(false, message);
}

public class ReferralWorkflowService
{
    private readonly MediLinkDbContext _db;
    private readonly AuditService _audit;

    public ReferralWorkflowService(MediLinkDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public bool CanStaffViewReferral(CurrentStaffContext staff, Referral referral)
    {
        if (staff.IsDoctor || staff.IsNurse)
        {
            return referral.FromHospitalId == staff.HospitalId || referral.ToHospitalId == staff.HospitalId;
        }

        if (staff.IsReceivingStaff)
        {
            return referral.ToHospitalId == staff.HospitalId;
        }

        if (staff.IsHospitalAdmin)
        {
            return referral.FromHospitalId == staff.HospitalId || referral.ToHospitalId == staff.HospitalId;
        }

        return false;
    }

    public async Task<WorkflowResult> TransitionStatusAsync(
        Guid referralId,
        ReferralStatus targetStatus,
        string? noteOrReason,
        CurrentStaffContext staff)
    {
        var referral = await _db.Referrals
            .Include(r => r.Patient)
            .FirstOrDefaultAsync(r => r.Id == referralId);

        if (referral is null)
        {
            return WorkflowResult.Fail("Referral was not found.");
        }

        if (!staff.IsReceivingStaff || referral.ToHospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.ReferralStatusChanged,
                "Referral",
                referral.ReferralNumber,
                AuditOutcome.Denied,
                $"Unauthorized status change attempt on referral {referral.ReferralNumber} to {targetStatus}.");

            return WorkflowResult.Fail("Only Receiving Hospital Staff at the destination hospital may update referral status.");
        }

        var isValidTransition = (referral.Status, targetStatus) switch
        {
            (ReferralStatus.Pending, ReferralStatus.Accepted) => true,
            (ReferralStatus.Pending, ReferralStatus.Rejected) => true,
            (ReferralStatus.Accepted, ReferralStatus.InProgress) => true,
            (ReferralStatus.InProgress, ReferralStatus.Completed) => true,
            _ => false
        };

        if (!isValidTransition)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.ReferralStatusChanged,
                "Referral",
                referral.ReferralNumber,
                AuditOutcome.Failed,
                $"Invalid referral transition attempted on {referral.ReferralNumber}: {referral.Status} -> {targetStatus}.");

            return WorkflowResult.Fail($"Transition from {referral.Status} to {targetStatus} is not permitted.");
        }

        var trimmedNote = noteOrReason?.Trim();
        if (targetStatus == ReferralStatus.Rejected && string.IsNullOrWhiteSpace(trimmedNote))
        {
            return WorkflowResult.Fail("A rejection reason is required when rejecting a referral.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var previousStatus = referral.Status;
            referral.Status = targetStatus;
            referral.UpdatedAtUtc = DateTime.UtcNow;
            referral.RejectionReason = targetStatus == ReferralStatus.Rejected ? trimmedNote : null;

            _db.ReferralStatusHistories.Add(new ReferralStatusHistory
            {
                ReferralId = referral.Id,
                FromStatus = previousStatus,
                ToStatus = targetStatus,
                ActorUserId = staff.UserId,
                ActorName = staff.User.FullName,
                ActorRole = staff.RoleDisplay,
                NoteOrReason = trimmedNote,
                AttemptNumber = referral.AttemptNumber,
                ChangedAtUtc = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();

            var action = targetStatus == ReferralStatus.Rejected
                ? AuditActions.ReferralRejected
                : AuditActions.ReferralStatusChanged;

            await _audit.LogAsync(
                staff,
                action,
                "Referral",
                referral.ReferralNumber,
                AuditOutcome.Success,
                $"Referral {referral.ReferralNumber} transitioned from {previousStatus} to {targetStatus} (Attempt #{referral.AttemptNumber}).");

            await transaction.CommitAsync();
            return WorkflowResult.Ok($"Referral {referral.ReferralNumber} updated to {FormatStatus(targetStatus)}.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            return WorkflowResult.Fail("This referral was updated concurrently by another user. Please reload and review the latest status.");
        }
    }

    public async Task<WorkflowResult> ResubmitAsync(
        Guid referralId,
        string requiredSpecialty,
        ReferralUrgency urgency,
        string reason,
        string referralNote,
        ReferralSharedSelection updatedSelections,
        CurrentStaffContext staff)
    {
        var referral = await _db.Referrals
            .Include(r => r.SharedSelection)
            .FirstOrDefaultAsync(r => r.Id == referralId);

        if (referral is null)
        {
            return WorkflowResult.Fail("Referral was not found.");
        }

        if (!staff.IsDoctor || referral.FromHospitalId != staff.HospitalId)
        {
            await _audit.LogAsync(
                staff,
                AuditActions.ReferralResubmitted,
                "Referral",
                referral.ReferralNumber,
                AuditOutcome.Denied,
                $"Unauthorized resubmission attempt on referral {referral.ReferralNumber}.");

            return WorkflowResult.Fail("Only a Doctor at the originating hospital may resubmit this referral.");
        }

        if (referral.Status != ReferralStatus.Rejected)
        {
            return WorkflowResult.Fail("Only rejected referrals can be resubmitted.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var previousStatus = referral.Status;
            referral.RequiredSpecialty = requiredSpecialty.Trim();
            referral.Urgency = urgency;
            referral.Reason = reason.Trim();
            referral.ReferralNote = referralNote.Trim();
            referral.Status = ReferralStatus.Pending;
            referral.RejectionReason = null;
            referral.AttemptNumber += 1;
            referral.UpdatedAtUtc = DateTime.UtcNow;

            if (referral.SharedSelection is null)
            {
                updatedSelections.ReferralId = referral.Id;
                _db.ReferralSharedSelections.Add(updatedSelections);
            }
            else
            {
                referral.SharedSelection.ShareAllergies = updatedSelections.ShareAllergies;
                referral.SharedSelection.ShareConditions = updatedSelections.ShareConditions;
                referral.SharedSelection.ShareMedications = updatedSelections.ShareMedications;
                referral.SharedSelection.ShareSurgeries = updatedSelections.ShareSurgeries;
                referral.SharedSelection.ShareGeneralNotes = updatedSelections.ShareGeneralNotes;
                referral.SharedSelection.ShareRecentEncounters = updatedSelections.ShareRecentEncounters;
            }

            _db.ReferralStatusHistories.Add(new ReferralStatusHistory
            {
                ReferralId = referral.Id,
                FromStatus = previousStatus,
                ToStatus = ReferralStatus.Pending,
                ActorUserId = staff.UserId,
                ActorName = staff.User.FullName,
                ActorRole = staff.RoleDisplay,
                NoteOrReason = $"Resubmitted for review (Attempt #{referral.AttemptNumber}).",
                AttemptNumber = referral.AttemptNumber,
                ChangedAtUtc = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();

            await _audit.LogAsync(
                staff,
                AuditActions.ReferralResubmitted,
                "Referral",
                referral.ReferralNumber,
                AuditOutcome.Success,
                $"Referral {referral.ReferralNumber} resubmitted (Attempt #{referral.AttemptNumber}; Shared=[{FormatSharedCategories(updatedSelections)}]).");

            await transaction.CommitAsync();
            return WorkflowResult.Ok($"Referral {referral.ReferralNumber} resubmitted as Attempt #{referral.AttemptNumber}.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            return WorkflowResult.Fail("This referral changed concurrently during resubmission. Reload and verify its current status.");
        }
    }

    public static string FormatSharedCategories(ReferralSharedSelection sel)
    {
        var list = new List<string>();
        if (sel.ShareAllergies) list.Add("Allergies");
        if (sel.ShareConditions) list.Add("Conditions");
        if (sel.ShareMedications) list.Add("Medications");
        if (sel.ShareSurgeries) list.Add("Surgeries");
        if (sel.ShareGeneralNotes) list.Add("GeneralNotes");
        if (sel.ShareRecentEncounters) list.Add("RecentEncounters");
        return list.Count == 0 ? "None" : string.Join(", ", list);
    }

    public static string FormatStatus(ReferralStatus status) => status switch
    {
        ReferralStatus.InProgress => "In Progress",
        _ => status.ToString()
    };
}
