using Veigar.Renderer.Core;

static void AssertColor(
    string scenario,
    string key,
    RendererColor actual,
    RendererColor expected)
{
    if (actual != expected)
    {
        throw new InvalidOperationException(
            $"{scenario}: {key} expected {expected}, received {actual}.");
    }
}

static KeyboardLayerFrame Layer(
    string id,
    int priority,
    LayerBlendMode mode,
    IEnumerable<string> keys,
    IReadOnlyDictionary<string, LayerPixelSample> samples,
    double opacity = 1.0) =>
    new(id, priority, mode, keys, samples, opacity);

string[] allKeys =
{
    "NumPad7", "NumPad8", "NumPad9",
    "NumPad4", "NumPad5", "NumPad6",
    "NumPad1", "NumPad2", "NumPad3"
};

HashSet<string> numpad = new(allKeys, StringComparer.Ordinal);
RendererColor white = new(255, 255, 255);
RendererColor dimWhite = new(128, 128, 128);
RendererColor red = new(255, 0, 0);
Dictionary<string, LayerPixelSample> whiteSamples = allKeys.ToDictionary(
    key => key,
    _ => LayerPixelSample.FromColor(white),
    StringComparer.Ordinal);

// Scenario 1: Replace makes empty positions inside the top layer's target area off.
IReadOnlyDictionary<string, RendererColor> replaceResult = KeyboardLayerCompositor.Compose(
    allKeys,
    new[]
    {
        Layer("background", 0, LayerBlendMode.Replace, allKeys, whiteSamples),
        Layer(
            "numpad",
            10,
            LayerBlendMode.Replace,
            numpad,
            new Dictionary<string, LayerPixelSample>
            {
                ["NumPad5"] = LayerPixelSample.FromColor(red)
            })
    });

AssertColor("Replace", "NumPad5", replaceResult["NumPad5"], red);
AssertColor("Replace", "NumPad8", replaceResult["NumPad8"], RendererColor.Black);

// Scenario 2: Blend adds color contribution to the lower layer and clamps RGB channels.
Dictionary<string, LayerPixelSample> dimWhiteSamples = allKeys.ToDictionary(
    key => key,
    _ => LayerPixelSample.FromColor(dimWhite),
    StringComparer.Ordinal);
IReadOnlyDictionary<string, RendererColor> blendResult = KeyboardLayerCompositor.Compose(
    allKeys,
    new[]
    {
        Layer("background", 0, LayerBlendMode.Replace, allKeys, dimWhiteSamples),
        Layer(
            "numpad",
            10,
            LayerBlendMode.Blend,
            numpad,
            new Dictionary<string, LayerPixelSample>
            {
                ["NumPad5"] = LayerPixelSample.FromColor(red)
            })
    });

AssertColor("Blend", "NumPad5", blendResult["NumPad5"], new RendererColor(255, 128, 128));
AssertColor("Blend", "NumPad8", blendResult["NumPad8"], dimWhite);

// As the lower white light fades to black, the additive red contribution remains full.
Dictionary<string, LayerPixelSample> blackSamples = allKeys.ToDictionary(
    key => key,
    _ => LayerPixelSample.FromColor(RendererColor.Black),
    StringComparer.Ordinal);
IReadOnlyDictionary<string, RendererColor> fadedBlendResult = KeyboardLayerCompositor.Compose(
    allKeys,
    new[]
    {
        Layer("background", 0, LayerBlendMode.Replace, allKeys, blackSamples),
        Layer(
            "numpad",
            10,
            LayerBlendMode.Blend,
            numpad,
            new Dictionary<string, LayerPixelSample>
            {
                ["NumPad5"] = LayerPixelSample.FromColor(red)
            })
    });
AssertColor("Blend after background fades", "NumPad5", fadedBlendResult["NumPad5"], red);

// Scenario 3: Priority Overlay replaces colored samples and lets transparent samples through.
IReadOnlyDictionary<string, RendererColor> overlayResult = KeyboardLayerCompositor.Compose(
    allKeys,
    new[]
    {
        Layer("background", 0, LayerBlendMode.Replace, allKeys, whiteSamples),
        Layer(
            "numpad",
            10,
            LayerBlendMode.PriorityOverlay,
            numpad,
            new Dictionary<string, LayerPixelSample>
            {
                ["NumPad5"] = LayerPixelSample.FromColor(red)
            })
    });

AssertColor("Priority Overlay", "NumPad5", overlayResult["NumPad5"], red);
AssertColor("Priority Overlay", "NumPad8", overlayResult["NumPad8"], white);

// Explicit Off is different from Transparent for Priority Overlay.
IReadOnlyDictionary<string, RendererColor> offResult = KeyboardLayerCompositor.Compose(
    allKeys,
    new[]
    {
        Layer("background", 0, LayerBlendMode.Replace, allKeys, whiteSamples),
        Layer(
            "blackout",
            10,
            LayerBlendMode.PriorityOverlay,
            numpad,
            new Dictionary<string, LayerPixelSample>
            {
                ["NumPad8"] = LayerPixelSample.Off
            })
    });

AssertColor("Priority Overlay Off", "NumPad8", offResult["NumPad8"], RendererColor.Black);

Console.WriteLine("Layer compositor smoke tests passed (Replace, additive Blend, Priority Overlay, explicit Off).");
