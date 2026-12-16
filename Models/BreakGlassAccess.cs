using System.ComponentModel.DataAnnotations;

namespace MediLink.Models;

/// <summary>
/// Controlled, time-bounded emergency Break-Glass access record.
/// Restricted to authorized Doctors with a documented clinical justification and security review.
/// </summary>
public class BreakGlassAccess
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(32)]
    public string AccessNumber { get; set; } = string.Empty;

    public Guid PatientId { get; set; }
    public Patient? Patient { get; set; }

    public Guid? TemporaryEmergencyCaseId { get; set; }
    public TemporaryEmergencyCase? TemporaryEmergencyCase { get; set; }

    public Guid HospitalId { get; set; }
    public Hospital? Hospital { get; set; }

    [Required, MaxLength(450)]
    public string RequestedByUserId { get; set; } = string.Empty;
    public ApplicationUser? RequestedByUser { get; set; }

    [Required, MaxLength(64)]
    public string RequestedByRole { get; set; } = string.Empty;

    [Required, MaxLength(400)]
    public string Reason { get; set; } = string.Empty;

    [Required, MaxLength(64)]
    public string Scope { get; set; } = "EmergencyMinimumSummary";

    [MaxLength(300)]
    public string AccessedCategoriesSummary { get; set; } = "Allergies, ChronicConditions, ActiveMedications";

    public DateTime GrantedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAtUtc { get; set; } = DateTime.UtcNow.AddMinutes(30);

    public BreakGlassReviewStatus ReviewStatus { get; set; } = BreakGlassReviewStatus.PendingReview;

    [MaxLength(450)]
    public string? ReviewedByUserId { get; set; }
    public ApplicationUser? ReviewedByUser { get; set; }

    public DateTime? ReviewedAtUtc { get; set; }

    [MaxLength(500)]
    public string? ReviewNotes { get; set; }
}
