namespace Veigar.Renderer.Core;

public sealed class SolidColorFrameSource(RendererColor color) : IFrameSource
{
    public RendererColor Color { get; } = color;

    public string DisplayName => "Однотонный цвет";

    public bool RequiresContinuousRendering => false;

    public void Render(PixelFrame destination, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear(Color);
    }
}
