using System.Runtime.InteropServices;

namespace Veigar.Renderer.Core;

public enum GradientDirection
{
    Horizontal,
    Vertical,
    Diagonal
}

/// <summary>
/// A static gradient source. The color ramp is built once, then each pixel is a table lookup.
/// </summary>
public sealed class LinearGradientFrameSource(
    RendererColor startColor,
    RendererColor endColor,
    GradientDirection direction) : IFrameSource
{
    private const int LookupSize = ushort.MaxValue + 1;

    private readonly uint[] _colorLookup = BuildColorLookup(startColor, endColor);
    private int[]? _horizontalProgress;
    private int[]? _verticalProgress;

    public RendererColor StartColor { get; } = startColor;

    public RendererColor EndColor { get; } = endColor;

    public GradientDirection Direction { get; } = direction;

    public string DisplayName => $"Линейный градиент ({GetDirectionName(Direction)})";

    public bool RequiresContinuousRendering => false;

    public void Render(PixelFrame destination, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(destination);

        int width = destination.Width;
        int height = destination.Height;
        int stride = destination.Stride / sizeof(uint);
        Span<uint> pixels = MemoryMarshal.Cast<byte, uint>(destination.Buffer.AsSpan());

        switch (Direction)
        {
            case GradientDirection.Horizontal:
            {
                int[] xProgress = GetProgressMap(ref _horizontalProgress, width);
                for (int y = 0; y < height; y++)
                {
                    int rowOffset = y * stride;
                    for (int x = 0; x < width; x++)
                        pixels[rowOffset + x] = _colorLookup[xProgress[x]];
                }
                break;
            }

            case GradientDirection.Vertical:
            {
                int[] yProgress = GetProgressMap(ref _verticalProgress, height);
                for (int y = 0; y < height; y++)
                {
                    uint color = _colorLookup[yProgress[y]];
                    pixels.Slice(y * stride, width).Fill(color);
                }
                break;
            }

            case GradientDirection.Diagonal:
            {
                int[] xProgress = GetProgressMap(ref _horizontalProgress, width);
                int[] yProgress = GetProgressMap(ref _verticalProgress, height);

                for (int y = 0; y < height; y++)
                {
                    int rowOffset = y * stride;
                    int verticalProgress = yProgress[y];

                    for (int x = 0; x < width; x++)
                    {
                        int progress = (xProgress[x] + verticalProgress + 1) >> 1;
                        pixels[rowOffset + x] = _colorLookup[progress];
                    }
                }
                break;
            }

            default:
                destination.Clear(StartColor);
                break;
        }
    }

    private static int[] GetProgressMap(ref int[]? cachedMap, int length)
    {
        if (cachedMap is not null && cachedMap.Length == length)
            return cachedMap;

        int[] map = new int[length];
        if (length > 1)
        {
            long denominator = length - 1L;
            for (int index = 0; index < length; index++)
                map[index] = (int)((index * 65535L + (denominator / 2)) / denominator);
        }

        cachedMap = map;
        return map;
    }

    private static uint[] BuildColorLookup(RendererColor start, RendererColor end)
    {
        var lookup = new uint[LookupSize];

        for (int amount = 0; amount < LookupSize; amount++)
        {
            int inverse = ushort.MaxValue - amount;
            byte blue = BlendChannel(start.B, end.B, amount, inverse);
            byte green = BlendChannel(start.G, end.G, amount, inverse);
            byte red = BlendChannel(start.R, end.R, amount, inverse);
            byte alpha = BlendChannel(start.A, end.A, amount, inverse);

            lookup[amount] =
                ((uint)alpha << 24) |
                ((uint)red << 16) |
                ((uint)green << 8) |
                blue;
        }

        return lookup;
    }

    private static byte BlendChannel(byte start, byte end, int amount, int inverse)
    {
        int value = (start * inverse) + (end * amount) + 32767;
        return (byte)(value / ushort.MaxValue);
    }

    private static string GetDirectionName(GradientDirection direction) => direction switch
    {
        GradientDirection.Horizontal => "горизонтальный",
        GradientDirection.Vertical => "вертикальный",
        GradientDirection.Diagonal => "диагональный",
        _ => "горизонтальный"
    };
}
