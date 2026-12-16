using System.Security.Claims;
using MediLink.Data;
using MediLink.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Security;

public class UserContextService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly MediLinkDbContext _db;

    public UserContextService(
        IHttpContextAccessor httpContextAccessor,
        UserManager<ApplicationUser> userManager,
        MediLinkDbContext db)
    {
        _httpContextAccessor = httpContextAccessor;
        _userManager = userManager;
        _db = db;
    }

    public async Task<CurrentStaffContext?> GetCurrentStaffAsync()
    {
        var principal = _httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        var user = await _db.Users
            .Include(u => u.Hospital)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null || !user.IsActive)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);
        var primaryRole = roles.FirstOrDefault();
        if (string.IsNullOrEmpty(primaryRole) || primaryRole == AppRoles.Patient || !AppRoles.StaffRoles.Contains(primaryRole))
        {
            return null;
        }

        return new CurrentStaffContext(user, primaryRole, user.Hospital!);
    }

    public async Task<CurrentPatientContext?> GetCurrentPatientAsync()
    {
        var principal = _httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        var user = await _db.Users
            .Include(u => u.Hospital)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null || !user.IsActive)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);
        if (!roles.Contains(AppRoles.Patient))
        {
            return null;
        }

        var patient = await _db.Patients
            .Include(p => p.Hospital)
            .FirstOrDefaultAsync(p => p.LinkedUserId == user.Id);

        if (patient is null)
        {
            return null;
        }

        return new CurrentPatientContext(user, patient);
    }
}

public record CurrentStaffContext(
    ApplicationUser User,
    string Role,
    Hospital Hospital)
{
    public string UserId => User.Id;
    public Guid HospitalId => Hospital.Id;
    public string RoleDisplay => AppRoles.GetDisplayName(Role);

    public bool IsDoctor => Role == AppRoles.Doctor;
    public bool IsNurse => Role == AppRoles.Nurse;
    public bool IsHospitalAdmin => Role == AppRoles.HospitalAdministrator;
    public bool IsReceivingStaff => Role == AppRoles.ReceivingHospitalStaff;
    public bool IsItSecurityAdmin => Role == AppRoles.ITSecurityAdministrator;
}

public record CurrentPatientContext(
    ApplicationUser User,
    Patient Patient)
{
    public string UserId => User.Id;
    public Guid PatientId => Patient.Id;
    public Guid HospitalId => Patient.HospitalId;
    public string RoleDisplay => AppRoles.GetDisplayName(AppRoles.Patient);
}
