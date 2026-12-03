# Veigar Renderer

Veigar Renderer is an optional developer-oriented workbench and rendering foundation for Veigar K643 Configurator. It is developed in isolation on the `feature/veigar-renderer` branch.

The workbench is intentionally more technical than the configurator's regular interface. It is meant to expose source selection, rendering parameters, preview controls, diagnostics, and eventually frame-processing and keyboard-output controls.

## Current prototype

The first prototype is a standalone WPF application and does not connect to the keyboard.

Implemented:
- Solid-color frame source.
- Horizontal, vertical, and diagonal linear gradients.
- Static image loading (PNG, JPEG, BMP, TIFF).
- Image scaling modes: stretch, contain, and cover.
- BGRA32 frame buffer shared by the Core and Workbench projects.
- Live preview with selectable target update rate and basic timing diagnostics.

Run it on Windows with .NET 10:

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

The current prototype implements only the frame-source and preview portions. Keyboard layout sampling and HID output are intentionally absent. This prevents rendering experiments from changing the physical keyboard while the image pipeline is still being developed.

## Architecture constraints

- Keep `Veigar.Renderer.Core` independent from WPF and HID.
- Keep image/video/screen decoding in source adapters, not in the rendering core.
- Treat the frame format and dimensions as explicit pipeline metadata.
- Add processing stages independently and test them with deterministic input frames.
- Keep the renderer optional; the main configurator must not depend on it until the standalone pipeline is stable.
