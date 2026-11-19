using QRCoder;
using ProjectTrust.App.Styles;

namespace ProjectTrust.App.Views.Common;

/// <summary>QR codes in the case-file palette (ink on paper), rendered to PNG without System.Drawing.</summary>
public static class QrCode
{
    public static ImageSource Image(string text, int pixelsPerModule = 12)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(pixelsPerModule, Rgba(Theme.Ink), Rgba(Theme.Paper), drawQuietZones: true);
        return ImageSource.FromStream(() => new MemoryStream(png));
    }

    static byte[] Rgba(Color c) =>
        [(byte)(c.Red * 255), (byte)(c.Green * 255), (byte)(c.Blue * 255), 255];
}
