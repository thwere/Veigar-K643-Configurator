using System.Runtime.InteropServices;

namespace Veigar.Renderer.Core;

public enum ImageScaleMode
{
    Stretch,
    Contain,
    Cover
}

/// <summary>
/// Scales a decoded static image using bilinear sampling.
/// Coordinate maps and the final resized frame are cached for repeated preview/output use.
/// </summary>
public sealed class ImageFrameSource : IFrameSource
{
    private readonly PixelFrame _image;
    private PixelFrame? _cachedFrame;

    public ImageFrameSource(PixelFrame image, ImageScaleMode scaleMode = ImageScaleMode.Contain)
    {
        ArgumentNullException.ThrowIfNull(image);
        _image = image.Clone();
        ScaleMode = scaleMode;
    }

    public ImageScaleMode ScaleMode { get; }

    public string DisplayName => ScaleMode switch
    {
        ImageScaleMode.Stretch => "Изображение (растянуть)",
        ImageScaleMode.Contain => "Изображение (вписать)",
        ImageScaleMode.Cover => "Изображение (заполнить)",
        _ => "Изображение"
    };

    public bool RequiresContinuousRendering => false;

    public void Render(PixelFrame destination, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(destination);

        if (_cachedFrame is not null &&
            _cachedFrame.Width == destination.Width &&
            _cachedFrame.Height == destination.Height)
        {
            _cachedFrame.Buffer.AsSpan().CopyTo(destination.Buffer);
            return;
        }

        PixelFrame scaled = BuildScaledFrame(destination.Width, destination.Height);
        _cachedFrame = scaled;
        scaled.Buffer.AsSpan().CopyTo(destination.Buffer);
    }

    private PixelFrame BuildScaledFrame(int targetWidth, int targetHeight)
    {
        var result = new PixelFrame(targetWidth, targetHeight);
        result.Clear(RendererColor.Black);

        double scaleX;
        double scaleY;
        double drawWidth;
        double drawHeight;
        double offsetX;
        double offsetY;

        if (ScaleMode == ImageScaleMode.Stretch)
        {
            scaleX = targetWidth / (double)_image.Width;
            scaleY = targetHeight / (double)_image.Height;
            drawWidth = targetWidth;
            drawHeight = targetHeight;
            offsetX = 0;
            offsetY = 0;
        }
        else
        {
            double scale = ScaleMode == ImageScaleMode.Contain
                ? Math.Min(targetWidth / (double)_image.Width, targetHeight / (double)_image.Height)
                : Math.Max(targetWidth / (double)_image.Width, targetHeight / (double)_image.Height);

            scaleX = scale;
            scaleY = scale;
            drawWidth = _image.Width * scale;
            drawHeight = _image.Height * scale;
            offsetX = (targetWidth - drawWidth) * 0.5;
            offsetY = (targetHeight - drawHeight) * 0.5;
        }

        AxisSample[] xMap = BuildAxisMap(
            targetWidth, _image.Width, scaleX, offsetX, drawWidth);
        AxisSample[] yMap = BuildAxisMap(
            targetHeight, _image.Height, scaleY, offsetY, drawHeight);

        ReadOnlySpan<uint> sourcePixels = MemoryMarshal.Cast<byte, uint>(_image.Buffer.AsSpan());
        Span<uint> destinationPixels = MemoryMarshal.Cast<byte, uint>(result.Buffer.AsSpan());

        for (int y = 0; y < targetHeight; y++)
        {
            AxisSample ySample = yMap[y];
            if (!ySample.IsValid)
                continue;

            int topRow = ySample.FirstIndex * _image.Width;
            int bottomRow = ySample.SecondIndex * _image.Width;
            int destinationRow = y * targetWidth;

            for (int x = 0; x < targetWidth; x++)
            {
                AxisSample xSample = xMap[x];
                if (!xSample.IsValid)
                    continue;

                uint topLeft = sourcePixels[topRow + xSample.FirstIndex];
                uint topRight = sourcePixels[topRow + xSample.SecondIndex];
                uint bottomLeft = sourcePixels[bottomRow + xSample.FirstIndex];
                uint bottomRight = sourcePixels[bottomRow + xSample.SecondIndex];

                uint top = BlendBgra(topLeft, topRight, xSample.Weight);
                uint bottom = BlendBgra(bottomLeft, bottomRight, xSample.Weight);
                destinationPixels[destinationRow + x] = BlendBgra(top, bottom, ySample.Weight);
            }
        }

        return result;
    }

    private static AxisSample[] BuildAxisMap(
        int targetLength,
        int sourceLength,
        double scale,
        double offset,
        double drawLength)
    {
        var samples = new AxisSample[targetLength];

        for (int index = 0; index < targetLength; index++)
        {
            double localPosition = index + 0.5 - offset;
            if (localPosition < 0 || localPosition >= drawLength)
            {
                samples[index] = AxisSample.Invalid;
                continue;
            }

            double sourcePosition = Math.Clamp((localPosition / scale) - 0.5, 0, sourceLength - 1);
            int first = (int)sourcePosition;
            int second = Math.Min(first + 1, sourceLength - 1);
            int weight = (int)Math.Round((sourcePosition - first) * 256d);

            samples[index] = new AxisSample(first, second, Math.Clamp(weight, 0, 256), true);
        }

        return samples;
    }

    private static uint BlendBgra(uint first, uint second, int weight)
    {
        uint inverse = (uint)(256 - weight);
        uint amount = (uint)weight;

        uint blue = (((first & 0x000000FFu) * inverse) +
                     ((second & 0x000000FFu) * amount) + 128u) >> 8;
        uint green = ((((first >> 8) & 0x000000FFu) * inverse) +
                      (((second >> 8) & 0x000000FFu) * amount) + 128u) >> 8;
        uint red = ((((first >> 16) & 0x000000FFu) * inverse) +
                    (((second >> 16) & 0x000000FFu) * amount) + 128u) >> 8;
        uint alpha = ((((first >> 24) & 0x000000FFu) * inverse) +
                      (((second >> 24) & 0x000000FFu) * amount) + 128u) >> 8;

        return (alpha << 24) | (red << 16) | (green << 8) | blue;
    }

    private readonly record struct AxisSample(
        int FirstIndex,
        int SecondIndex,
        int Weight,
        bool IsValid)
    {
        public static AxisSample Invalid => new(0, 0, 0, false);
    }
}
