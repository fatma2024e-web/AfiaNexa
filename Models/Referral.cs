using System.ComponentModel.DataAnnotations;

namespace MediLink.Models;

public class Referral
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(32)]
    public string ReferralNumber { get; set; } = string.Empty;

    public Guid PatientId { get; set; }
    public Patient? Patient { get; set; }

    public Guid FromHospitalId { get; set; }
    public Hospital? FromHospital { get; set; }

    public Guid ToHospitalId { get; set; }
    public Hospital? ToHospital { get; set; }

    [Required, MaxLength(450)]
    public string ReferringDoctorId { get; set; } = string.Empty;
    public ApplicationUser? ReferringDoctor { get; set; }

    [Required, MaxLength(120)]
    public string RequiredSpecialty { get; set; } = string.Empty;

    public ReferralUrgency Urgency { get; set; } = ReferralUrgency.Urgent;

    [Required, MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    [Required, MaxLength(2000)]
    public string ReferralNote { get; set; } = string.Empty;

    public ReferralStatus Status { get; set; } = ReferralStatus.Pending;

    [MaxLength(1000)]
    public string? RejectionReason { get; set; }

    public int AttemptNumber { get; set; } = 1;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    [ConcurrencyCheck]
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    public ReferralSharedSelection? SharedSelection { get; set; }
    public ICollection<ReferralStatusHistory> StatusHistory { get; set; } = new List<ReferralStatusHistory>();
}

public class ReferralSharedSelection
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ReferralId { get; set; }
    public Referral? Referral { get; set; }

    public bool ShareAllergies { get; set; } = true;
    public bool ShareConditions { get; set; } = true;
    public bool ShareMedications { get; set; } = true;
    public bool ShareSurgeries { get; set; }
    public bool ShareGeneralNotes { get; set; }
    public bool ShareRecentEncounters { get; set; }
}

public class ReferralStatusHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ReferralId { get; set; }
    public Referral? Referral { get; set; }

    public ReferralStatus? FromStatus { get; set; }
    public ReferralStatus ToStatus { get; set; }

    [Required, MaxLength(450)]
    public string ActorUserId { get; set; } = string.Empty;
    public ApplicationUser? ActorUser { get; set; }

    [Required, MaxLength(120)]
    public string ActorName { get; set; } = string.Empty;

    [Required, MaxLength(64)]
    public string ActorRole { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? NoteOrReason { get; set; }

    public int AttemptNumber { get; set; } = 1;

    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
}
