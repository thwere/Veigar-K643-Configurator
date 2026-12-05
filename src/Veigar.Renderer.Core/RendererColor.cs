using System.Globalization;

namespace Veigar.Renderer.Core;

/// <summary>
/// A color value used by the renderer. PixelFrame stores pixels in BGRA32 order.
/// </summary>
public readonly record struct RendererColor(byte R, byte G, byte B, byte A = byte.MaxValue)
{
    public static RendererColor Black { get; } = new(0, 0, 0);

    public static bool TryParseHex(string? value, out RendererColor color)
    {
        color = Black;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        string hex = value.Trim();
        if (hex.StartsWith('#'))
            hex = hex[1..];

        if (hex.Length == 6)
        {
            if (!byte.TryParse(hex.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte red) ||
                !byte.TryParse(hex.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte green) ||
                !byte.TryParse(hex.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte blue))
            {
                return false;
            }

            color = new RendererColor(red, green, blue);
            return true;
        }

        if (hex.Length == 8)
        {
            if (!byte.TryParse(hex.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte alpha) ||
                !byte.TryParse(hex.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte red) ||
                !byte.TryParse(hex.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte green) ||
                !byte.TryParse(hex.AsSpan(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte blue))
            {
                return false;
            }

            color = new RendererColor(red, green, blue, alpha);
            return true;
        }

        return false;
    }

    public static RendererColor Lerp(RendererColor start, RendererColor end, double amount)
    {
        double t = Math.Clamp(amount, 0.0, 1.0);

        return new RendererColor(
            Blend(start.R, end.R, t),
            Blend(start.G, end.G, t),
            Blend(start.B, end.B, t),
            Blend(start.A, end.A, t));
    }

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

    private static byte Blend(byte start, byte end, double amount)
    {
        double value = start + ((end - start) * amount);
        return (byte)Math.Clamp((int)Math.Round(value), byte.MinValue, byte.MaxValue);
    }
}
