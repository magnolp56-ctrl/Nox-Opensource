using ZXing;
using ZXing.QrCode;
using FormatException = System.FormatException;

namespace Nox.Connect;

/// <summary>Der QR-Code enthält nur die öffentliche NOX1-Zeile. Der Code bleibt getrennt.</summary>
public static class ConnectQr
{
    public const int Size = 328;
    public const int MaximumPixels = 12_000_000;

    public static byte[] Render(ConnectAddress local)
    {
        var writer = new BarcodeWriterPixelData
        {
            Format = BarcodeFormat.QR_CODE,
            Options = new QrCodeEncodingOptions { Width = Size, Height = Size, Margin = 4 }
        };
        return writer.Write(local.ToString()).Pixels;
    }

    public static ConnectAddress Read(byte[] bgra, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > MaximumPixels ||
            bgra.Length != width * height * 4)
            throw new FormatException("Größe des QR-Bildes ungültig.");
        var reader = new BarcodeReaderGeneric();
        reader.Options.PossibleFormats = [BarcodeFormat.QR_CODE];
        var result = reader.Decode(bgra, width, height, RGBLuminanceSource.BitmapFormat.BGRA32);
        if (result?.Text is not { Length: > 0 and <= 120 } invitation)
            throw new FormatException("Kein lesbarer Nox-QR-Code gefunden.");
        return ConnectAddress.Parse(invitation);
    }
}
