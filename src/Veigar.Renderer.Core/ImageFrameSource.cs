namespace Veigar.Renderer.Core;

public enum ImageScaleMode
{
    Stretch,
    Contain,
    Cover
}

/// <summary>
/// Draws a decoded static image into the destination frame using bilinear sampling.
/// Image decoding is intentionally kept outside the core so each host can choose its decoder.
/// </summary>
public sealed class ImageFrameSource : IFrameSource
{
    private readonly PixelFrame _image;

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

    public void Render(PixelFrame destination, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear(RendererColor.Black);

        double scaleX;
        double scaleY;
        double drawWidth;
        double drawHeight;
        double offsetX;
        double offsetY;

        if (ScaleMode == ImageScaleMode.Stretch)
        {
            scaleX = destination.Width / (double)_image.Width;
            scaleY = destination.Height / (double)_image.Height;
            drawWidth = destination.Width;
            drawHeight = destination.Height;
            offsetX = 0;
            offsetY = 0;
        }
        else
        {
            double scale = ScaleMode == ImageScaleMode.Contain
                ? Math.Min(destination.Width / (double)_image.Width, destination.Height / (double)_image.Height)
                : Math.Max(destination.Width / (double)_image.Width, destination.Height / (double)_image.Height);

            scaleX = scale;
            scaleY = scale;
            drawWidth = _image.Width * scale;
            drawHeight = _image.Height * scale;
            offsetX = (destination.Width - drawWidth) * 0.5;
            offsetY = (destination.Height - drawHeight) * 0.5;
        }

        byte[] sourcePixels = _image.Buffer;
        byte[] destinationPixels = destination.Buffer;

        for (int y = 0; y < destination.Height; y++)
        {
            double localY = y + 0.5 - offsetY;
            if (localY < 0 || localY >= drawHeight)
                continue;

            double sourceY = (localY / scaleY) - 0.5;

            for (int x = 0; x < destination.Width; x++)
            {
                double localX = x + 0.5 - offsetX;
                if (localX < 0 || localX >= drawWidth)
                    continue;

                double sourceX = (localX / scaleX) - 0.5;
                int destinationOffset = (y * destination.Stride) + (x * 4);

                for (int channel = 0; channel < 4; channel++)
                {
                    destinationPixels[destinationOffset + channel] =
                        SampleBilinear(sourcePixels, _image.Width, _image.Height, _image.Stride, sourceX, sourceY, channel);
                }
            }
        }
    }

    private static byte SampleBilinear(
        byte[] pixels,
        int width,
        int height,
        int stride,
        double x,
        double y,
        int channel)
    {
        double clampedX = Math.Clamp(x, 0, width - 1);
        double clampedY = Math.Clamp(y, 0, height - 1);

        int x0 = (int)Math.Floor(clampedX);
        int y0 = (int)Math.Floor(clampedY);
        int x1 = Math.Min(x0 + 1, width - 1);
        int y1 = Math.Min(y0 + 1, height - 1);

        double fractionX = clampedX - x0;
        double fractionY = clampedY - y0;

        byte topLeft = pixels[(y0 * stride) + (x0 * 4) + channel];
        byte topRight = pixels[(y0 * stride) + (x1 * 4) + channel];
        byte bottomLeft = pixels[(y1 * stride) + (x0 * 4) + channel];
        byte bottomRight = pixels[(y1 * stride) + (x1 * 4) + channel];

        double top = topLeft + ((topRight - topLeft) * fractionX);
        double bottom = bottomLeft + ((bottomRight - bottomLeft) * fractionX);
        double result = top + ((bottom - top) * fractionY);

        return (byte)Math.Clamp((int)Math.Round(result), byte.MinValue, byte.MaxValue);
    }
}
