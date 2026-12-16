using System.Security.Cryptography;
using QRCoder;

namespace MediLink.Services;

public class QrCodeService
{
    public string GenerateOpaqueToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(24);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public byte[] GeneratePngBytes(string lookupUrl, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(lookupUrl, QRCodeGenerator.ECCLevel.M);
        var qrCode = new PngByteQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule);
    }

    public string GenerateSvg(string lookupUrl, int pixelsPerModule = 8)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(lookupUrl, QRCodeGenerator.ECCLevel.M);
        var qrCode = new SvgQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule);
    }
}
