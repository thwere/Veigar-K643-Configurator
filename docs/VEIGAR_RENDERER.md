# Veigar Renderer Core

Veigar Renderer is the internal frame-processing engine used by Veigar K643 Configurator. It is not intended to be a separate user-facing application.

The Configurator owns projects, profiles, presets, editor state, the timeline and the user interface. Renderer Core receives evaluated sources or frames, performs visual processing and returns frame data. It does not own the user's library and does not communicate with the keyboard directly.

## Current implementation

Renderer Core currently contains:

- PixelFrame: owned BGRA32 frame buffer.
- RendererColor: RGBA color value and basic color helpers.
- Static solid-color, linear-gradient and image frame sources.
- RequiresContinuousRendering, allowing static sources to render only when their inputs change.
- LayerBlendMode: Replace, Blend and Priority Overlay.
- LayerPixelSample: explicit Color, Off and Transparent states.
- KeyboardLayerCompositor: deterministic layer composition into one RGB value per physical key.

The former standalone WPF Workbench remains in the repository as a development prototype for inspecting frame sources and renderer performance. It is not the product architecture and is not launched by the Configurator.

## Layer composition contract

Layers are evaluated from the lowest priority to the highest priority.

| Mode | Missing / transparent sample inside the target mask | Color sample |
|---|---|---|
| Replace | Turns the key off; lower layers are hidden | Replaces the accumulated color |
| Blend | Adds no contribution and leaves the accumulated color unchanged | Adds the source RGB contribution to the accumulated RGB channels, using source alpha and layer opacity; channels are clamped at 255 |
| Priority Overlay | Passes the lower layer through | Replaces the accumulated color without blending |

An explicit Off sample is distinct from Transparent:

- Off forces black in Replace and Priority Overlay.
- Off contributes no light in additive Blend mode, leaving the lower layer unchanged.
- Transparent is treated as off by Replace, ignored by Blend and passed through by Priority Overlay.

This allows the same target mask to produce the three discussed behaviors. A layer's TargetKeys is its coverage mask; omitted samples inside that mask are interpreted according to the selected blend mode.

## Automated checks

The dependency-free smoke-test runner verifies the three Numpad scenarios, explicit Off behavior and expected color output:

```powershell
dotnet run --project tools/Veigar.Renderer.Core.SmokeTests/Veigar.Renderer.Core.SmokeTests.csproj
```

The Windows CI workflow runs these checks and builds the WPF applications.

## Architecture constraints

- Keep Renderer Core independent from WPF, HID and operating-system capture APIs.
- Keep project storage and preset libraries in Configurator services, not in Renderer Core.
- Keep frame format, dimensions and color semantics explicit.
- Keep layer composition deterministic and testable without a physical keyboard.
- Keep expensive work demand-driven. A loaded core must not continuously render when no changing source requires it.
- Treat imported project and media files as data. Do not execute user-supplied scripts.

## Planned stages

1. Integrated Advanced Studio shell and persisted window behavior.
2. Project document model and editable layer stack.
3. Timeline, keyframes, interpolation and transition envelopes.
4. Interactive Logic Editor and event runtime.
5. Audio analysis and audio-driven values.
6. Asset sources, renderer processing and keyboard-layout sampling.
7. Test-on-device workflow, preset publishing and the Simple Mode animation library.

Only the items listed under Current implementation are implemented. The planned stages are not yet product functionality.
