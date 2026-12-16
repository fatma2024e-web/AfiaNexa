using System.ComponentModel.DataAnnotations;

namespace MediLink.Models;

/// <summary>
/// Immutable security and operational audit event. Must never contain sensitive clinical details.
/// </summary>
public class AuditEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

    [MaxLength(450)]
    public string? ActorUserId { get; set; }

    [MaxLength(150)]
    public string ActorIdentifier { get; set; } = "Anonymous";

    [MaxLength(64)]
    public string ActorRole { get; set; } = "Unauthenticated";

    public Guid? HospitalId { get; set; }

    [Required, MaxLength(64)]
    public string Action { get; set; } = string.Empty;

    [Required, MaxLength(64)]
    public string TargetEntityType { get; set; } = string.Empty;

    [MaxLength(128)]
    public string? TargetEntityId { get; set; }

    public AuditOutcome Outcome { get; set; } = AuditOutcome.Success;

    /// <summary>
    /// Non-clinical operational description safe for audit review.
    /// </summary>
    [Required, MaxLength(500)]
    public string Summary { get; set; } = string.Empty;
}
