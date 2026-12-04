namespace Veigar.Renderer.Core;

/// <summary>
/// Describes how a keyboard layer contributes to the final per-key RGB frame.
/// Layers are composed from the lowest priority to the highest priority.
/// </summary>
public enum LayerBlendMode
{
    /// <summary>
    /// The layer owns its entire target area. Missing or transparent samples turn
    /// target keys off, so lower layers cannot show through.
    /// </summary>
    Replace,

    /// <summary>
    /// Adds the source RGB contribution to the accumulated RGB channels.
    /// Source alpha and layer opacity scale the contribution; channels clamp at 255.
    /// Transparent and Off samples contribute no light.
    /// </summary>
    Blend,

    /// <summary>
    /// Non-transparent samples replace the result beneath them. Transparent
    /// samples let lower layers remain visible.
    /// </summary>
    PriorityOverlay
}

/// <summary>
/// Distinguishes an absent contribution from an explicit black/off value.
/// This distinction is essential for Replace and Priority Overlay to behave
/// differently on the same target area.
/// </summary>
public enum LayerPixelKind
{
    Transparent,
    Off,
    Color
}

/// <summary>
/// One layer's sample for a single physical key.
/// </summary>
public readonly record struct LayerPixelSample
{
    private LayerPixelSample(LayerPixelKind kind, RendererColor color)
    {
        Kind = kind;
        Color = color;
    }

    public LayerPixelKind Kind { get; }

    public RendererColor Color { get; }

    public static LayerPixelSample Transparent { get; } =
        new(LayerPixelKind.Transparent, RendererColor.Black);

    public static LayerPixelSample Off { get; } =
        new(LayerPixelKind.Off, RendererColor.Black);

    public static LayerPixelSample FromColor(RendererColor color) =>
        new(LayerPixelKind.Color, color);
}

/// <summary>
/// A single evaluated layer at one point in time.
/// TargetKeys defines the layer's mask; Samples may omit keys within that mask.
/// </summary>
public sealed class KeyboardLayerFrame
{
    public KeyboardLayerFrame(
        string id,
        int priority,
        LayerBlendMode blendMode,
        IEnumerable<string> targetKeys,
        IReadOnlyDictionary<string, LayerPixelSample> samples,
        double opacity = 1.0)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Layer id cannot be empty.", nameof(id));

        ArgumentNullException.ThrowIfNull(targetKeys);
        ArgumentNullException.ThrowIfNull(samples);

        if (!double.IsFinite(opacity) || opacity < 0.0 || opacity > 1.0)
            throw new ArgumentOutOfRangeException(nameof(opacity), "Opacity must be between 0 and 1.");

        Id = id;
        Priority = priority;
        BlendMode = blendMode;
        TargetKeys = new HashSet<string>(targetKeys, StringComparer.Ordinal);
        Samples = new Dictionary<string, LayerPixelSample>(samples, StringComparer.Ordinal);
        Opacity = opacity;
    }

    public string Id { get; }

    /// <summary>
    /// Higher values are composed later and therefore have higher priority.
    /// </summary>
    public int Priority { get; }

    public LayerBlendMode BlendMode { get; }

    public IReadOnlySet<string> TargetKeys { get; }

    public IReadOnlyDictionary<string, LayerPixelSample> Samples { get; }

    /// <summary>
    /// Scales the color contribution in Blend mode. Replace and Priority Overlay
    /// retain their non-blending ownership/override semantics.
    /// </summary>
    public double Opacity { get; }
}
