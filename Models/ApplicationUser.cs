using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace MediLink.Models;

public class ApplicationUser : IdentityUser
{
    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string JobTitle { get; set; } = string.Empty;

    public Guid HospitalId { get; set; }
    public Hospital? Hospital { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Patient? LinkedPatient { get; set; }
}
