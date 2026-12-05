# Architecture: separating visuals from behaviour

This document explains how the shell project is organised **after** the
presentation/behaviour split, why it was done, and the rules that keep the two
sides independent. Read this before changing UI or editor logic.

## Why the split exists

Originally every colour, font, corner radius and control template was written
inline inside the functional `MainWindow.*.cs` partial classes, mixed with
editor, HID, storage and input logic. That made two things painful:

- Visual changes touched files that also contain behaviour, so a design edit and
  a logic edit collided in the same lines (merge conflicts, regressions).
- There was no single source of truth for the look, so colours drifted
  (`#FF20232B`, `#FF22252E`, `#FF242730`, ...) with no shared scale.

The split gives each concern its own home:

```
src/VeigarK643.Shell/
├─ Presentation/            ← LOOK ONLY (designer owns)
│  ├─ AppTheme.cs           colours, fonts, radii, Brush()
│  ├─ ControlFactory.cs     reusable control construction (buttons, boxes, menus)
│  └─ Theme.xaml            declarative styles + surface/text brushes
├─ MainWindow.*.cs          ← BEHAVIOUR + WIRING (logic owner)
│  ├─ Editor / ColorEditor / Groups / Profiles / ProfileStorage
│  ├─ PhysicalInput / WindowChrome
│  └─ thin wrappers that delegate to Presentation
└─ VeigarK643HidController.cs  hardware protocol, no UI
```

## The rule

- **`Presentation/` may be read by everyone and edited only for visual reasons.**
  It must never reference editor state, HID, files or commands. It only receives
  plain values and returns visuals.
- **Functional partials own state and behaviour.** They may *call* the factory
  and read theme tokens, but must not invent new colours/templates inline.
- **Wiring stays in the partial class.** A factory method returns a control; the
  partial class attaches the `Click`/`TextChanged` handlers. That keeps
  behaviour identical while the visual is replaceable.

## What is already extracted

- All reusable chrome construction: `RoundedToolbarButtonTemplate`,
  `CreateToolbarButton`, `CreatePanelButton`, `CreateHeadingText`,
  `ApplyTextBlockPresentation`, `CreateRoundedTextBox`,
  `CreatePlaceholderTextBox`, `CreateDarkComboBox`, `CreateDarkContextMenu`,
  `IconFontFor`, `BuildColorSwatches`.
- Typography roles and caption-button styles moved from `MainWindow.xaml` into
  `Theme.xaml`, merged once in `App.xaml`.
- Window surface/text colours exposed as `SolidColorBrush` resources and used by
  `MainWindow.xaml` instead of inline hex.
- Every old private helper still exists as a **one-line delegating wrapper**, so
  all existing call sites and behaviour are untouched. The build is 0 warning /
  0 error and the app boots.

## Compatibility guarantees

- JSON profile schema, file locations and import/export are unchanged.
- HID frames, report ids and reconnect behaviour are unchanged.
- Keyboard shortcuts and tool behaviour are unchanged.
- The refactor is mechanical: same templates, same values, only relocated.

## Remaining work (migration checklist)

The inline-literal migration is **complete**. No `BrushFrom("#...")`,
`new CornerRadius(<number>)` or `new FontFamily("<name>")` literals remain in the
functional partial classes; they all resolve through `AppTheme` tokens or the
`Theme.xaml` brushes. Values were kept identical to the previous ones, so the
rendered result is unchanged.

When adding new UI, take colours from `AppTheme.Colors.*` and radii from
`AppTheme.Radii.*`; never hard-code a hex value in a functional file.
