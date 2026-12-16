using System.ComponentModel.DataAnnotations;

namespace MediLink.Models;

public class MedicalRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid PatientId { get; set; }
    public Patient? Patient { get; set; }

    [MaxLength(16)]
    public string? BloodType { get; set; }

    [MaxLength(2000)]
    public string? GeneralNotes { get; set; }

    [MaxLength(450)]
    public string? UpdatedByUserId { get; set; }

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<PatientAllergy> Allergies { get; set; } = new List<PatientAllergy>();
    public ICollection<ChronicCondition> Conditions { get; set; } = new List<ChronicCondition>();
    public ICollection<CurrentMedication> Medications { get; set; } = new List<CurrentMedication>();
    public ICollection<PreviousSurgery> Surgeries { get; set; } = new List<PreviousSurgery>();
}

public class PatientAllergy
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid MedicalRecordId { get; set; }
    public MedicalRecord? MedicalRecord { get; set; }

    [Required, MaxLength(120)]
    public string Allergen { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Reaction { get; set; }

    public AllergySeverity Severity { get; set; } = AllergySeverity.Moderate;

    public bool IsVerified { get; set; } = true;

    public bool IsArchived { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }
    [MaxLength(450)]
    public string? ArchivedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ChronicCondition
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid MedicalRecordId { get; set; }
    public MedicalRecord? MedicalRecord { get; set; }

    [Required, MaxLength(150)]
    public string ConditionName { get; set; } = string.Empty;

    public DateOnly? DiagnosedDate { get; set; }

    public ConditionStatus Status { get; set; } = ConditionStatus.Active;

    [MaxLength(400)]
    public string? Notes { get; set; }

    public bool IsVerified { get; set; } = true;
    public bool IsArchived { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }
    [MaxLength(450)]
    public string? ArchivedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CurrentMedication
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid MedicalRecordId { get; set; }
    public MedicalRecord? MedicalRecord { get; set; }

    [Required, MaxLength(150)]
    public string MedicationName { get; set; } = string.Empty;

    [MaxLength(80)]
    public string? Dosage { get; set; }

    [MaxLength(80)]
    public string? Frequency { get; set; }

    [MaxLength(60)]
    public string? Route { get; set; }

    [MaxLength(120)]
    public string? PrescribedBy { get; set; }

    public bool IsActive { get; set; } = true;
    public bool IsVerified { get; set; } = true;
    public bool IsArchived { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }
    [MaxLength(450)]
    public string? ArchivedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class PreviousSurgery
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid MedicalRecordId { get; set; }
    public MedicalRecord? MedicalRecord { get; set; }

    [Required, MaxLength(160)]
    public string ProcedureName { get; set; } = string.Empty;

    public int? SurgeryYear { get; set; }

    [MaxLength(150)]
    public string? FacilityName { get; set; }

    [MaxLength(400)]
    public string? Notes { get; set; }

    public bool IsVerified { get; set; } = true;
    public bool IsArchived { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }
    [MaxLength(450)]
    public string? ArchivedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
