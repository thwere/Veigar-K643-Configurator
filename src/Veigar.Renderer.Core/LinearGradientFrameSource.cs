namespace Veigar.Renderer.Core;

public enum GradientDirection
{
    Horizontal,
    Vertical,
    Diagonal
}

public sealed class LinearGradientFrameSource(
    RendererColor startColor,
    RendererColor endColor,
    GradientDirection direction) : IFrameSource
{
    public RendererColor StartColor { get; } = startColor;

    public RendererColor EndColor { get; } = endColor;

    public GradientDirection Direction { get; } = direction;

    public string DisplayName => $"Линейный градиент ({GetDirectionName(Direction)})";

    public void Render(PixelFrame destination, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(destination);

        int width = destination.Width;
        int height = destination.Height;
        byte[] pixels = destination.Buffer;

        double horizontalDenominator = Math.Max(1, width - 1);
        double verticalDenominator = Math.Max(1, height - 1);

        for (int y = 0; y < height; y++)
        {
            double normalizedY = y / verticalDenominator;

            for (int x = 0; x < width; x++)
            {
                double normalizedX = x / horizontalDenominator;
                double amount = Direction switch
                {
                    GradientDirection.Horizontal => normalizedX,
                    GradientDirection.Vertical => normalizedY,
                    GradientDirection.Diagonal => (normalizedX + normalizedY) * 0.5,
                    _ => normalizedX
                };

                RendererColor color = RendererColor.Lerp(StartColor, EndColor, amount);
                int offset = (y * destination.Stride) + (x * 4);
                pixels[offset] = color.B;
                pixels[offset + 1] = color.G;
                pixels[offset + 2] = color.R;
                pixels[offset + 3] = color.A;
            }
        }
    }

    private static string GetDirectionName(GradientDirection direction) => direction switch
    {
        GradientDirection.Horizontal => "горизонтальный",
        GradientDirection.Vertical => "вертикальный",
        GradientDirection.Diagonal => "диагональный",
        _ => "горизонтальный"
    };
}
