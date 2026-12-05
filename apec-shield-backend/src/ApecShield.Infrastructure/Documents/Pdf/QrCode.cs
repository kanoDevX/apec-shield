using QRCoder;

namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>A PNG QR code (error correction M) for the verification link.</summary>
internal static class QrCode
{
    public static byte[] Png(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(8);
    }
}
