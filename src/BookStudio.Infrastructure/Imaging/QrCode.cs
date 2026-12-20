using QRCoder;

namespace BookStudio.Infrastructure.Imaging;

/// <summary>A QR code for a web address, as a black-and-white PNG (for the follow box on the back cover).</summary>
public static class QrCode
{
    public static byte[] Png(string link)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(12);
    }
}
