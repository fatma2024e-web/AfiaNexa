using System.ComponentModel.DataAnnotations;

namespace MediLink.Models;

public class Patient
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Internal synthetic patient identifier (e.g. ML-1001). Never contains clinical details.
    /// </summary>
    [Required, MaxLength(32)]
    public string PatientIdentifier { get; set; } = string.Empty;

    /// <summary>
    /// Clearly labeled synthetic identity number for academic prototype lookup (never a real national ID).
    /// Must never appear in QR codes, URLs, or audit log summaries.
    /// </summary>
    [MaxLength(32)]
    public string? SyntheticIdentityNumber { get; set; }

    [Required, MaxLength(80)]
    public string FirstName { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string LastName { get; set; } = string.Empty;

    [Required]
    public DateOnly DateOfBirth { get; set; }

    [Required, MaxLength(24)]
    public string Gender { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(120)]
    public string? Email { get; set; }

    [Required, MaxLength(250)]
    public string Address { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string EmergencyContactName { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string EmergencyContactPhone { get; set; } = string.Empty;

    public Guid HospitalId { get; set; }
    public Hospital? Hospital { get; set; }

    /// <summary>
    /// Strictly 1:1 link to the patient's Identity user account (activated by authorized staff).
    /// </summary>
    [MaxLength(450)]
    public string? LinkedUserId { get; set; }
    public ApplicationUser? LinkedUser { get; set; }

    public DateTime? AccountActivatedAtUtc { get; set; }

    [MaxLength(450)]
    public string? AccountActivatedByUserId { get; set; }

    /// <summary>
    /// Cryptographically random opaque lookup token encoded in the patient's QR URL.
    /// </summary>
    [Required, MaxLength(64)]
    public string EmergencyToken { get; set; } = string.Empty;

    public DateTime? EmergencyTokenIssuedAtUtc { get; set; }

    public DateTime? EmergencyTokenExpiresAtUtc { get; set; }

    public bool IsEmergencyTokenRevoked { get; set; }

    [MaxLength(200)]
    public string? EmergencyTokenRevokedReason { get; set; }

    [MaxLength(450)]
    public string? CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    [ConcurrencyCheck]
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    public MedicalRecord? MedicalRecord { get; set; }
    public ICollection<Encounter> Encounters { get; set; } = new List<Encounter>();
    public ICollection<Referral> Referrals { get; set; } = new List<Referral>();

    public string FullName => $"{FirstName} {LastName}".Trim();
}
