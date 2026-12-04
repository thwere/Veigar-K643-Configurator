namespace Veigar.Renderer.Core;

/// <summary>
/// Composes time-evaluated keyboard layers into one RGB color per physical key.
/// The compositor has no WPF, HID, or device-specific dependencies.
/// </summary>
public static class KeyboardLayerCompositor
{
    public static IReadOnlyDictionary<string, RendererColor> Compose(
        IEnumerable<string> keyboardKeys,
        IEnumerable<KeyboardLayerFrame> layers)
    {
        ArgumentNullException.ThrowIfNull(keyboardKeys);
        ArgumentNullException.ThrowIfNull(layers);

        Dictionary<string, RendererColor> result = new(StringComparer.Ordinal);
        foreach (string key in keyboardKeys)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("Keyboard key identifiers cannot be empty.", nameof(keyboardKeys));

            result.TryAdd(key, RendererColor.Black);
        }

        KeyboardLayerFrame[] orderedLayers = layers
            .OrderBy(layer => layer.Priority)
            .ToArray();

        foreach (KeyboardLayerFrame layer in orderedLayers)
        {
            ArgumentNullException.ThrowIfNull(layer);

            foreach (string key in layer.TargetKeys)
            {
                if (!result.TryGetValue(key, out RendererColor current))
                    continue;

                LayerPixelSample sample = layer.Samples.TryGetValue(key, out LayerPixelSample value)
                    ? value
                    : LayerPixelSample.Transparent;

                result[key] = ApplySample(current, sample, layer.BlendMode, layer.Opacity);
            }
        }

        return result;
    }

    private static RendererColor ApplySample(
        RendererColor current,
        LayerPixelSample sample,
        LayerBlendMode blendMode,
        double opacity)
    {
        return blendMode switch
        {
            LayerBlendMode.Replace => ApplyReplace(sample),
            LayerBlendMode.Blend => ApplyBlend(current, sample, opacity),
            LayerBlendMode.PriorityOverlay => ApplyPriorityOverlay(current, sample),
            _ => throw new ArgumentOutOfRangeException(nameof(blendMode))
        };
    }

    private static RendererColor ApplyReplace(LayerPixelSample sample)
    {
        return sample.Kind == LayerPixelKind.Color
            ? Opaque(sample.Color)
            : RendererColor.Black;
    }

    private static RendererColor ApplyBlend(
        RendererColor current,
        LayerPixelSample sample,
        double opacity)
    {
        if (sample.Kind == LayerPixelKind.Transparent || opacity <= 0.0)
            return current;

        RendererColor source = sample.Kind == LayerPixelKind.Off
            ? RendererColor.Black
            : sample.Color;

        double amount = opacity * (source.A / 255.0);
        return new RendererColor(
            Lerp(current.R, source.R, amount),
            Lerp(current.G, source.G, amount),
            Lerp(current.B, source.B, amount));
    }

    private static RendererColor ApplyPriorityOverlay(
        RendererColor current,
        LayerPixelSample sample)
    {
        return sample.Kind switch
        {
            LayerPixelKind.Transparent => current,
            LayerPixelKind.Off => RendererColor.Black,
            LayerPixelKind.Color => Opaque(sample.Color),
            _ => current
        };
    }

    private static RendererColor Opaque(RendererColor color) =>
        new(color.R, color.G, color.B);

    private static byte Lerp(byte from, byte to, double amount)
    {
        double value = from + ((to - from) * Math.Clamp(amount, 0.0, 1.0));
        return (byte)Math.Clamp((int)Math.Round(value), byte.MinValue, byte.MaxValue);
    }
}
