# Veigar Renderer

Veigar Renderer is an optional developer-oriented rendering workbench for Veigar K643 Configurator. It is developed in isolation on the `feature/veigar-renderer` branch and is not required for normal configurator use.

## Interface modes

- **Compact mode** is the default startup mode. It is intended to remain open beside the main configurator for previewing and making small changes.
- **Full mode** exposes the diagnostics panel, event log, menu and extended workspace controls.
- The window can optionally stay above other windows.

## Current prototype

The standalone WPF workbench does not connect to the keyboard.

Implemented:
- Solid-color source.
- Horizontal, vertical, and diagonal linear gradients.
- HSV color palette with saturation control, matching the color selection approach used in the configurator.
- Quick color swatches.
- Static image loading (PNG, JPEG, BMP, TIFF).
- Image scaling modes: contain, cover, and stretch.
- Fit, fill and original-size preview modes.
- PNG export of the current rendered frame.
- Selectable preview update rate for future animated sources.
- Separate generation and WPF bitmap-upload timings in full-mode diagnostics.
- BGRA32 frame buffer shared by the Core and Workbench projects.

## Rendering behavior

The current solid-color, gradient and static-image sources are time-independent. They render once when their settings change; the application does not continuously regenerate or upload an unchanged frame.

The Core interface exposes `RequiresContinuousRendering`. Future animated sources can opt into the frame loop, while static sources keep the UI thread idle. Static image scaling caches the completed target frame. Gradient sources precompute a color lookup table and coordinate maps rather than interpolating every pixel through floating-point operations on each frame.

## Run locally

Run on Windows with .NET 10 SDK:

```powershell
dotnet run --project src/Veigar.Renderer.Workbench/Veigar.Renderer.Workbench.csproj
```

## Planned frame sources

The source model is designed to be extended with:
- Animated images (GIF/APNG).
- Video files.
- Live desktop capture (experimental), initially as a preview source and later as an optional input to keyboard output.
- Window or region capture, depending on the capture backend and Windows APIs selected.

Desktop capture must remain explicitly user-initiated. Capture, decoding, processing, keyboard mapping, and HID output should be measurable as separate stages.

## Intended pipeline

```text
Frame source
    -> frame processing
    -> optional transforms / effects
    -> keyboard layout sampling
    -> output sink (preview or K643 HID)
```

The current prototype implements frame sources and screen preview only. Keyboard layout sampling and HID output are intentionally absent. This prevents rendering experiments from changing the physical keyboard while the image pipeline is still being developed.

## Architecture constraints

- Keep `Veigar.Renderer.Core` independent from WPF and HID.
- Keep image/video/screen decoding in source adapters, not in the rendering core.
- Treat frame format and dimensions as explicit pipeline metadata.
- Add processing stages independently and test them with deterministic input frames.
- Keep the renderer optional; the main configurator must not depend on it until the standalone pipeline is stable.
