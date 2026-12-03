namespace Veigar.Renderer.Core;

/// <summary>
/// Produces a frame for the renderer preview or a future output stage.
/// Implementations must write the entire destination frame on every call.
/// </summary>
public interface IFrameSource
{
    string DisplayName { get; }

    void Render(PixelFrame destination, TimeSpan elapsed);
}
