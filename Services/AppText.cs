using MediLink.Models;
using MediLink.Security;

namespace MediLink.Services;

public class AppText
{
    public const string CookieName = "MediLink.Lang";
    private readonly string _lang;

    public AppText(IHttpContextAccessor httpContextAccessor)
    {
        var cookie = httpContextAccessor.HttpContext?.Request.Cookies[CookieName];
        _lang = string.Equals(cookie, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ar";
    }

    public string Lang => _lang;
    public bool IsArabic => _lang == "ar";
    public string Dir => IsArabic ? "rtl" : "ltr";

    public string Pick(string ar, string en) => IsArabic ? ar : en;

    public string RoleName(string role) => role switch
    {
        AppRoles.HospitalAdministrator => Pick("مدير المستشفى", "Hospital Administrator"),
        AppRoles.Nurse => Pick("ممرض / ممرضة", "Nurse"),
        AppRoles.Doctor => Pick("طبيب", "Doctor"),
        AppRoles.ReceivingHospitalStaff => Pick("موظف استقبال التحويلات", "Receiving Hospital Staff"),
        AppRoles.ITSecurityAdministrator => Pick("مسؤول أمن المعلومات", "IT Security Administrator"),
        AppRoles.Patient => Pick("مريض (بوابة القراءة فقط)", "Patient (Read-Only Portal)"),
        _ => role
    };

    public string ReferralStatusLabel(ReferralStatus status) => status switch
    {
        ReferralStatus.Pending => Pick("قيد الانتظار", "Pending"),
        ReferralStatus.Accepted => Pick("مقبول", "Accepted"),
        ReferralStatus.InProgress => Pick("قيد التنفيذ", "In Progress"),
        ReferralStatus.Completed => Pick("مكتمل", "Completed"),
        ReferralStatus.Rejected => Pick("مرفوض", "Rejected"),
        _ => status.ToString()
    };

    public string UrgencyLabel(ReferralUrgency urgency) => urgency switch
    {
        ReferralUrgency.Routine => Pick("عادي", "Routine"),
        ReferralUrgency.Urgent => Pick("عاجل", "Urgent"),
        ReferralUrgency.Emergency => Pick("طارئ حرج", "Emergency"),
        _ => urgency.ToString()
    };

    public string SeverityLabel(AllergySeverity severity) => severity switch
    {
        AllergySeverity.Mild => Pick("خفيفة", "Mild"),
        AllergySeverity.Moderate => Pick("متوسطة", "Moderate"),
        AllergySeverity.Severe => Pick("شديدة", "Severe"),
        AllergySeverity.LifeThreatening => Pick("مهددة للحياة", "Life-Threatening"),
        _ => severity.ToString()
    };

    public string ConditionStatusLabel(ConditionStatus status) => status switch
    {
        ConditionStatus.Active => Pick("نشطة", "Active"),
        ConditionStatus.Managed => Pick("تحت السيطرة", "Managed"),
        ConditionStatus.Resolved => Pick("تم الشفاء", "Resolved"),
        _ => status.ToString()
    };

    public string AuditOutcomeLabel(AuditOutcome outcome) => outcome switch
    {
        AuditOutcome.Success => Pick("ناجح", "Success"),
        AuditOutcome.Denied => Pick("مرفوض أمنياً", "Denied"),
        AuditOutcome.Failed => Pick("فشل", "Failed"),
        _ => outcome.ToString()
    };

    public string GenderLabel(string gender) => gender switch
    {
        "Male" => Pick("ذكر", "Male"),
        "Female" => Pick("أنثى", "Female"),
        "Unknown" => Pick("غير محدد", "Unknown"),
        "Other" => Pick("أخرى", "Other"),
        _ => gender
    };
}
