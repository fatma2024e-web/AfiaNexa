namespace MediLink.Models;

public enum AllergySeverity
{
    Mild = 1,
    Moderate = 2,
    Severe = 3,
    LifeThreatening = 4
}

public enum ConditionStatus
{
    Active = 1,
    Managed = 2,
    Resolved = 3
}

public enum ReferralUrgency
{
    Routine = 1,
    Urgent = 2,
    Emergency = 3
}

public enum ReferralStatus
{
    Pending = 1,
    Accepted = 2,
    InProgress = 3,
    Completed = 4,
    Rejected = 5
}

public enum AuditOutcome
{
    Success = 1,
    Denied = 2,
    Failed = 3
}

public enum BreakGlassReviewStatus
{
    PendingReview = 1,
    Approved = 2,
    Flagged = 3
}
