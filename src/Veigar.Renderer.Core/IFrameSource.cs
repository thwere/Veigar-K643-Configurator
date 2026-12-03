namespace Veigar.Renderer.Core;

/// <summary>
/// Produces a frame for the renderer preview or a future output stage.
/// Implementations must write the entire destination frame on every call.
/// </summary>
public interface IFrameSource
{
    string DisplayName { get; }

    /// <summary>
    /// True only when the source needs repeated rendering as elapsed time changes.
    /// Static sources should return false so the host can render them only when their inputs change.
    /// </summary>
    bool RequiresContinuousRendering { get; }

    void Render(PixelFrame destination, TimeSpan elapsed);
}
