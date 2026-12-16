using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace MediLink.Services;

public record PatientInvitePayload(
    Guid PatientId,
    string Email,
    Guid HospitalId,
    DateTime ExpiresAtUtc);

public class PatientInviteService
{
    private readonly IDataProtector _protector;

    public PatientInviteService(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("MediLink.PatientPortalInvite.v1");
    }

    public string CreateInviteToken(Guid patientId, string email, Guid hospitalId)
    {
        var payload = new PatientInvitePayload(
            patientId,
            email.Trim(),
            hospitalId,
            DateTime.UtcNow.AddHours(24));

        return _protector.Protect(JsonSerializer.Serialize(payload));
    }

    public bool TryValidateInviteToken(string? token, out PatientInvitePayload? payload)
    {
        payload = null;
        if (string.IsNullOrWhiteSpace(token)) return false;

        try
        {
            var json = _protector.Unprotect(token);
            var parsed = JsonSerializer.Deserialize<PatientInvitePayload>(json);
            if (parsed is null || parsed.ExpiresAtUtc < DateTime.UtcNow)
            {
                return false;
            }

            payload = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
