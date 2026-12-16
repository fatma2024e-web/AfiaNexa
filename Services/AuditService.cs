using MediLink.Data;
using MediLink.Models;
using MediLink.Security;

namespace MediLink.Services;

public static class AuditActions
{
    public const string SignInSuccess = "SignInSuccess";
    public const string SignInFailed = "SignInFailed";
    public const string SignOut = "SignOut";
    public const string PatientCreated = "PatientCreated";
    public const string PatientViewed = "PatientViewed";
    public const string PatientUpdated = "PatientUpdated";
    public const string MedicalRecordUpdated = "MedicalRecordUpdated";
    public const string EncounterCreated = "EncounterCreated";
    public const string EmergencySummaryViewed = "EmergencySummaryViewed";
    public const string EmergencySummaryDenied = "EmergencySummaryDenied";
    public const string ReferralCreated = "ReferralCreated";
    public const string ReferralViewed = "ReferralViewed";
    public const string ReferralStatusChanged = "ReferralStatusChanged";
    public const string ReferralRejected = "ReferralRejected";
    public const string ReferralResubmitted = "ReferralResubmitted";
    public const string UserCreated = "UserCreated";
    public const string UserUpdated = "UserUpdated";
    public const string UserRoleChanged = "UserRoleChanged";
    public const string AiAssistUsed = "AiAssistUsed";
    public const string PatientAccountActivated = "PatientAccountActivated";
    public const string PatientAccountStatusChanged = "PatientAccountStatusChanged";
    public const string PatientPortalViewed = "PatientPortalViewed";
    public const string PatientQrCardViewed = "PatientQrCardViewed";
    public const string PatientCredentialsUpdated = "PatientCredentialsUpdated";
    public const string PartnerLookupMatched = "PartnerLookupMatched";
    public const string PartnerLookupNoMatch = "PartnerLookupNoMatch";
    public const string PartnerLookupDenied = "PartnerLookupDenied";
    public const string PartnerLookupFailed = "PartnerLookupFailed";
    public const string PartnerSummaryConfirmed = "PartnerSummaryConfirmed";
    public const string TemporaryEmergencyCaseCreated = "TemporaryEmergencyCaseCreated";
    public const string TemporaryEmergencyCaseMerged = "TemporaryEmergencyCaseMerged";
    public const string TemporaryEmergencyCaseDuplicateLinked = "TemporaryEmergencyCaseDuplicateLinked";
    public const string TemporaryEmergencyCaseClosed = "TemporaryEmergencyCaseClosed";
    public const string QrTokenRotated = "QrTokenRotated";
    public const string QrTokenRevoked = "QrTokenRevoked";
    public const string BreakGlassRequested = "BreakGlassRequested";
    public const string BreakGlassViewed = "BreakGlassViewed";
    public const string BreakGlassDenied = "BreakGlassDenied";
    public const string BreakGlassReviewed = "BreakGlassReviewed";
    public const string OperationalAiQueried = "OperationalAiQueried";
    public const string OperationalAiDenied = "OperationalAiDenied";
    public const string PatientInviteIssued = "PatientInviteIssued";
}

public class AuditService
{
    private readonly MediLinkDbContext _db;

    public AuditService(MediLinkDbContext db)
    {
        _db = db;
    }

    public async Task LogAsync(
        CurrentStaffContext? staff,
        string action,
        string targetEntityType,
        string? targetEntityId,
        AuditOutcome outcome,
        string summary,
        Guid? overrideHospitalId = null,
        string? overrideActorIdentifier = null)
    {
        var audit = new AuditEvent
        {
            TimestampUtc = DateTime.UtcNow,
            ActorUserId = staff?.UserId,
            ActorIdentifier = overrideActorIdentifier ?? staff?.User.Email ?? "Anonymous",
            ActorRole = staff?.Role ?? "Unauthenticated",
            HospitalId = overrideHospitalId ?? staff?.HospitalId,
            Action = action,
            TargetEntityType = targetEntityType,
            TargetEntityId = targetEntityId,
            Outcome = outcome,
            Summary = Truncate(summary, 490)
        };

        _db.AuditEvents.Add(audit);
        await _db.SaveChangesAsync();
    }

    public async Task LogPatientEventAsync(
        CurrentPatientContext patient,
        string action,
        string targetEntityType,
        string? targetEntityId,
        AuditOutcome outcome,
        string summary)
    {
        var audit = new AuditEvent
        {
            TimestampUtc = DateTime.UtcNow,
            ActorUserId = patient.UserId,
            ActorIdentifier = patient.User.Email ?? patient.Patient.PatientIdentifier,
            ActorRole = AppRoles.Patient,
            HospitalId = patient.HospitalId,
            Action = action,
            TargetEntityType = targetEntityType,
            TargetEntityId = targetEntityId,
            Outcome = outcome,
            Summary = Truncate(summary, 490)
        };

        _db.AuditEvents.Add(audit);
        await _db.SaveChangesAsync();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
