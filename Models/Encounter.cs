using System.ComponentModel.DataAnnotations;

namespace MediLink.Models;

public class Encounter
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid PatientId { get; set; }
    public Patient? Patient { get; set; }

    public Guid HospitalId { get; set; }
    public Hospital? Hospital { get; set; }

    [Required, MaxLength(450)]
    public string DoctorUserId { get; set; } = string.Empty;
    public ApplicationUser? DoctorUser { get; set; }

    [MaxLength(64)]
    public string RecordedByRole { get; set; } = "Doctor";

    public bool IsEmergencyIntake { get; set; }

    [MaxLength(300)]
    public string? IntakeContext { get; set; }

    [Required]
    public DateTime EncounterDateUtc { get; set; } = DateTime.UtcNow;

    [Required, MaxLength(200)]
    public string ChiefComplaint { get; set; } = string.Empty;

    [Required, MaxLength(300)]
    public string Diagnosis { get; set; } = string.Empty;

    [Required, MaxLength(2000)]
    public string TreatmentOrFollowUpNotes { get; set; } = string.Empty;

    public bool ReferralRequired { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
