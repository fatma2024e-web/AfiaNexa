using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace MediLink.Services;

public record ConfirmedIntakePayload(
    string StaffUserId,
    Guid PatientId,
    string ActiveCareContext,
    DateTime ExpiresAtUtc);

public class EmergencyIntakeProofService
{
    private readonly IDataProtector _protector;

    public EmergencyIntakeProofService(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector("MediLink.EmergencyIntakeConfirmation.v1");
    }

    public string CreateProof(string staffUserId, Guid patientId, string activeCareContext)
    {
        var payload = new ConfirmedIntakePayload(
            staffUserId,
            patientId,
            activeCareContext,
            DateTime.UtcNow.AddMinutes(60));

        var json = JsonSerializer.Serialize(payload);
        return _protector.Protect(json);
    }

    public bool TryValidateProof(string? proof, string staffUserId, Guid patientId, out string activeCareContext)
    {
        activeCareContext = string.Empty;
        if (string.IsNullOrWhiteSpace(proof))
        {
            return false;
        }

        try
        {
            var json = _protector.Unprotect(proof);
            var payload = JsonSerializer.Deserialize<ConfirmedIntakePayload>(json);
            if (payload is null)
            {
                return false;
            }

            if (!string.Equals(payload.StaffUserId, staffUserId, StringComparison.Ordinal) ||
                payload.PatientId != patientId ||
                payload.ExpiresAtUtc < DateTime.UtcNow)
            {
                return false;
            }

            activeCareContext = payload.ActiveCareContext;
            return true;
        }
        catch
        {
            return false;
        }
    }
}
