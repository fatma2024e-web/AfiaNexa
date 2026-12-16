using System.ComponentModel.DataAnnotations;

namespace MediLink.Models;

/// <summary>
/// Clearly separated temporary/unidentified emergency case for academic simulation.
/// Never creates a Patient Portal account or automatically merges with existing patient records.
/// </summary>
public class TemporaryEmergencyCase
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(32)]
    public string TempCaseNumber { get; set; } = string.Empty;

    public Guid HospitalId { get; set; }
    public Hospital? Hospital { get; set; }

    [Required, MaxLength(450)]
    public string CreatedByUserId { get; set; } = string.Empty;
    public ApplicationUser? CreatedByUser { get; set; }

    [Required, MaxLength(64)]
    public string CreatedByRole { get; set; } = string.Empty;

    /// <summary>
    /// Explicitly kept Unverified until staff confirm or register a separate patient record.
    /// </summary>
    [Required, MaxLength(32)]
    public string IdentityStatus { get; set; } = "Unverified";

    [Required, MaxLength(120)]
    public string ApproximateLabel { get; set; } = string.Empty;

    [MaxLength(64)]
    public string? EstimatedAgeOrDobNote { get; set; }

    [Required, MaxLength(24)]
    public string Gender { get; set; } = "Unknown";

    [Required, MaxLength(300)]
    public string TriageChiefComplaint { get; set; } = string.Empty;

    [Required, MaxLength(300)]
    public string ActiveCareContext { get; set; } = string.Empty;

    [MaxLength(1500)]
    public string? InitialCareNotes { get; set; }

    /// <summary>Verified patient linked by authorized staff; temporary-case notes remain preserved.</summary>
    public Guid? LinkedPatientId { get; set; }
    public Patient? LinkedPatient { get; set; }

    [MaxLength(450)]
    public string? LinkedByUserId { get; set; }
    public ApplicationUser? LinkedByUser { get; set; }

    public DateTime? LinkedAtUtc { get; set; }

    [MaxLength(400)]
    public string? LinkVerificationNotes { get; set; }

    /// <summary>Points to the primary TemporaryEmergencyCase when a duplicate temporary case is safely merged.</summary>
    public Guid? DuplicateOfCaseId { get; set; }
    public TemporaryEmergencyCase? DuplicateOfCase { get; set; }

    public bool IsResolved { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    [ConcurrencyCheck]
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
