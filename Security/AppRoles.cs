namespace MediLink.Security;

public static class AppRoles
{
    public const string HospitalAdministrator = "HospitalAdministrator";
    public const string Nurse = "Nurse";
    public const string Doctor = "Doctor";
    public const string ReceivingHospitalStaff = "ReceivingHospitalStaff";
    public const string ITSecurityAdministrator = "ITSecurityAdministrator";
    public const string Patient = "Patient";

    public static readonly IReadOnlyList<string> StaffRoles =
    [
        HospitalAdministrator,
        Nurse,
        Doctor,
        ReceivingHospitalStaff,
        ITSecurityAdministrator
    ];

    public static readonly IReadOnlyList<string> All =
    [
        HospitalAdministrator,
        Nurse,
        Doctor,
        ReceivingHospitalStaff,
        ITSecurityAdministrator,
        Patient
    ];

    public static string GetDisplayName(string role) => role switch
    {
        HospitalAdministrator => "Hospital Administrator",
        Nurse => "Nurse",
        Doctor => "Doctor",
        ReceivingHospitalStaff => "Receiving Hospital Staff",
        ITSecurityAdministrator => "IT Security Administrator",
        Patient => "Patient",
        _ => role
    };
}

public static class AppPolicies
{
    public const string CanManageUsers = "CanManageUsers";
    public const string CanManagePatientAccounts = "CanManagePatientAccounts";
    public const string CanViewAuditLog = "CanViewAuditLog";
    public const string CanAccessPatients = "CanAccessPatients";
    public const string CanEditMedicalRecords = "CanEditMedicalRecords";
    public const string CanCreateClinicalEntries = "CanCreateClinicalEntries";
    public const string CanAccessReferrals = "CanAccessReferrals";
    public const string CanManageIncomingReferrals = "CanManageIncomingReferrals";
    public const string CanViewEmergencySummary = "CanViewEmergencySummary";
    public const string CanAccessEmergencyIntake = "CanAccessEmergencyIntake";
    public const string CanViewReports = "CanViewReports";
    public const string CanAccessPatientPortal = "CanAccessPatientPortal";
}
