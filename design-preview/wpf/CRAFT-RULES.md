# Focus UI — craft rules for the designer

Written after diffing a functional branch that carried the Focus views:
the geometry was copied correctly, then "improved" in ~100 lines. Everything
below is a rule distilled from a real failure. Follow it and a copy of
`design-preview/wpf/` can be shipped as-is.

## 1. Copy first, judge never

The asset set in `design-preview/wpf/` is not a sketch to be reinterpreted.
It is the deliverable. When a view is created or changed:

- take the file from `design-preview/wpf/`, keep every tag, attribute and line;
- do not "clean" comments, do not re-wrap, do not translate strings;
- if a value looks wrong, fix it **once** in `Theme.Tokens.xaml` — both sides
  pick it up, nothing is duplicated.

## 2. Tokens are the only place for values

Views must read visuals exclusively through `{StaticResource Focus.*}`.

| Allowed in a view | Not allowed in a view |
| --- | --- |
| `Style="{StaticResource Focus.Text.Eyebrow}"` | `FontSize="11" FontWeight="SemiBold"` |
| `Background="{StaticResource Focus.Surface.Raised}"` | `Background="#14FFFFFF"` |
| `Height="30"` (control sizing from the composition) | a new `Margin` / `Padding` "to breathe" |
| `Grid.Row` / `Grid.Column` matching the reference render | a new `Border`, `Grid`, `DockPanel` |

If a new value is needed, add `Focus.*` to `Theme.Tokens.xaml` and use it.
Inline literals are a review blocker.

## 3. Every glyph and Cyrillic string stays verbatim

`⋯`, `↶`, `↷`, `+  Новая группа`, `Профилей ещё нет.`, `Снять выделение` —
these are part of the design. Do not substitute ASCII `...`, do not retype
the strings by hand (mangled `╨Э╨╛╨▓╨░╤П` is exactly how a file gets
re-saved in the wrong encoding).

Rule: after editing, every `Views.*.xaml` and dictionary must be **UTF-8
with BOM** and contain two-byte Cyrillic literally.

## 4. Functionality plugs into slots, it does not replace screens

The seven views expose named slots; bind to them, don't build parallel ones.

| View | Slot | Purpose |
| --- | --- | --- |
| `AppShell` | `WorkspaceHost` | the scene (keyboard canvas) goes here |
| `AppShell` | `ProfileButton` | anchor for `ProfilesFlyout` |
| `Inspector` | `ColorPickerContent` | SV + hue control |
| `Inspector` | `GroupsItemsControl` | scroll-to-row for group actions |
| `ProfilesFlyout` | `ProfilesItemsControl` | keeps the ⋯ menu popup alive on reorder |

A new `WorkspaceView.xaml` that draws its own scene chrome is a rejected
change: the shell already owns the frame, the rail and the backdrop.

## 5. Commands come from the contract

`Command="{Binding X}"` is legal only if `X` is listed in `CONTRACT.md`.
Wanted a new button hint (`Импорт` / `Экспорт` strip, extra ✕ in a dialog)?
The designer adds both the markup and the contract row in one commit; the
functional side implements it.

## 6. Code-behind stays boring

`InitializeComponent()` plus read-only getters. No `Click=` handlers, no
`Dispatcher` calls, no ViewModel types referenced. Interactivity = `Command`,
state = `Binding`, transition = `Trigger` on a DP in `Theme.Controls.xaml`.

## 7. The composition is a measurement, not a mood

Sizes come from the approved workload (1080×620 shell, 140 / * / 98 titlebar,
28 px pills, 8 px inset scrollbar). When only part of the content fits, it
scrolls — this is intended. Do not shrink type or padding to "make it fit":
that silently breaks the keyboard render alignment against the JSON hitboxes.

## 8. Self-check before handing a branch over

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-focus-views.ps1
```

`Design assets are intact.` is the only acceptable output. A `CHANGED` line
is the exact sentence to explain in the PR: either revert it, or update
`design-preview/wpf/` and re-copy — never leave `src/` ahead of the source.
