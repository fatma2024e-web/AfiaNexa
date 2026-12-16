using System.ComponentModel.DataAnnotations;

namespace MediLink.Models;

public class Hospital
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(16)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string FacilityType { get; set; } = string.Empty;

    [Required, MaxLength(250)]
    public string Address { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string Phone { get; set; } = string.Empty;

    /// <summary>
    /// Comma-separated list of configured clinical specialties/services offered by this virtual hospital.
    /// </summary>
    [Required, MaxLength(500)]
    public string ConfiguredServices { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<ApplicationUser> Staff { get; set; } = new List<ApplicationUser>();
    public ICollection<Patient> Patients { get; set; } = new List<Patient>();

    public IReadOnlyList<string> GetServiceList() =>
        ConfiguredServices
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
}
