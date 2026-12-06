# Focus WPF asset set — contract for the GPT that owns functionality

This folder is a **drop-in visual layer**. Copy the `.xaml` files into
`src/VeigarK643.Shell/Presentation/Views/`, merge two dictionaries, and bind
a DataContext. **You do not write any visual code, and you do not rewrite the
markup.** You only supply ViewModels and commands.

> If you find yourself editing a `Views.*.xaml` to change a colour, a radius or
> a font — stop. That value belongs in `Theme.Tokens.xaml`.
>
> Before you start, read `CRAFT-RULES.md`. The short version: a copy of this
> folder must stay byte-identical to it, and
> `scripts/verify-focus-views.ps1` proves it.

## Files

| File | What it is | Do you edit it? |
|---|---|---|
| `Theme.Tokens.xaml` | colours, radii, spacing, type, shadows | yes, to retheme |
| `Theme.Controls.xaml` | Button / TextBox / ComboBox / ScrollBar / Menu styles | rarely |
| `Components.xaml` | rows, chips, swatches, rail button templates | rarely |
| `Views.AppShell.xaml` | title bar + workspace frame | no |
| `Views.Inspector.xaml` | right tool panel | no |
| `Views.ProfilesFlyout.xaml` | profile list | no |
| `Views.ProfileEditor.xaml` | create/edit profile | no |
| `Views.GroupsManager.xaml` | groups list | no |
| `Views.GroupEditor.xaml` | create/edit group | no |
| `Views.ConfirmDialog.xaml` | generic confirm / delete | no |
| `Views.*.xaml.cs` | `InitializeComponent()` + slot getters | no |
| `screens/*.png` | reference renders (192–200 % scale) | — |

Every `Views.*.xaml` is a `UserControl` with a code-behind that is **only**
`InitializeComponent()` plus read-only getters on named slots. There are no
event handlers, no ViewModel types and no converters anywhere.

### Named slots (code-behind getters)

| View | Getter | Element |
| --- | --- | --- |
| `AppShell` | `WorkspaceHostControl` | scene host (`ContentControl`) |
| `AppShell` | `ProfileButtonControl` | anchor for the flyout |
| `Inspector` | `GroupsItemsControlControl` | group list |
| `ProfilesFlyout` | `ProfilesItemsControlControl` | profile list |

## Files that must not exist

`src/VeigarK643.Shell/Presentation/Views/WorkspaceView.xaml` is **not** part of
this set and is not an acceptable substitute for `AppShell.WorkspaceHost`.
A "workspace view" that draws its own frame, rail or backdrop duplicates the
shell and is rejected by `scripts/verify-focus-views.ps1` (`EXTRA`).

## Install

1. Copy the folder to `src/VeigarK643.Shell/Presentation/Views/`, renaming
   `Views.AppShell.*` → `AppShell.*` and so on, keeping `.xaml.cs` next to the
   `.xaml`. Do not retype the files — copy them, or run
   `scripts/sync-focus-views.ps1`.
2. In `App.xaml`, after `Presentation/Theme.xaml`:

```xml
<ResourceDictionary Source="Presentation/Views/Theme.Tokens.xaml" />
<ResourceDictionary Source="Presentation/Views/Theme.Controls.xaml" />
<ResourceDictionary Source="Presentation/Views/Components.xaml" />
```

3. Drop a view on the right surface:

```xml
<!-- modal -->
<Grid>
    <Border Style="{StaticResource Focus.Scrim}" />
    <views:ConfirmDialog DataContext="{Binding Confirm}" />
</Grid>
```

`Theme.Tokens.xaml` keys are all prefixed `Focus.` and do not collide with the
existing `Theme.xaml` keys.

---

## Data contexts

Every list item is a plain object with the exact property names below. Colours
are **`Brush`**, not strings — convert hex in the ViewModel so XAML stays free
of converters.

### `ShellModel` → `Views.AppShell.xaml`

| Property | Type | Notes |
|---|---|---|
| `WindowTitle` | `string` | falls back to "Veigar K643 Configurator" |
| `ProfileName` | `string` | pill text |
| `ProfileBrush` | `Brush` | pill dot |
| `ToggleProfileMenuCommand` | `ICommand` | opens `ProfilesFlyout` |
| `MinimizeCommand` | `ICommand` | |
| `CloseCommand` | `ICommand` | |

The `WorkspaceHost` **ContentControl** is where you place the existing scene
(keyboard + glow + ambient). The shell does not touch it.

### `InspectorModel` → `Views.Inspector.xaml`

| Property | Type | Notes |
|---|---|---|
| `ToolTitle` / `ToolEyebrow` | `string` | "Кисть" / "Инструмент" |
| `HexText` | `string` | two-way, applied on lost focus |
| `PreviewBrush` | `Brush` | swatch left of the hex field |
| `ColorPickerContent` | `object` | your SV/hue control; shown stretched, `null` → gradient placeholder |
| `RecentColors` | `IEnumerable` | items: `Brush`, `Hex` |
| `PickRecentCommand` | `ICommand` | parameter = item |
| `Groups` | `IEnumerable` | items: `Name`, `CountLabel` |
| `RowMenuCommand` | `ICommand` | parameter = group |
| `CreateGroupCommand` | `ICommand` | |
| `UndoCommand` / `RedoCommand` | `ICommand` | |
| `ClearSelectionCommand` | `ICommand` | |
| `HasSelection` | `bool` | `false` dims + disables the clear button |

The body scrolls; the footer (undo/redo + clear) is pinned. Scrolling is
**intended** — content is not required to fit 620 px.

### `ProfilesModel` → `Views.ProfilesFlyout.xaml`

| Property | Type | Notes |
|---|---|---|
| `Profiles` | `IEnumerable` | items: `Name`, `Brush`, `CanDelete` |
| `ProfileCountLabel` | `string` | e.g. "2 профиля" |
| `RowMenuCommand` | `ICommand` | parameter = item → open ⋯ menu |
| `CreateCommand` | `ICommand` | |
| `EditCommand` / `DeleteCommand` | `ICommand` | parameter = item |
| *(optional)* `PickProfileCommand` | `ICommand` | not bound here — the host selects via list click |

The flyout ships **compact**: rows, `+ Новый профиль`. `Импорт` / `Экспорт`
live elsewhere (the existing import/export entry points). Do not add a button
strip to this view; it does not fit 216 px and it is not in the approved
composition. If the actions need a home in the flyout, request it — the
designer adds the markup **and** the `ImportCommand` / `ExportCommand` rows
here in the same commit.

Menu items are the existing per-profile actions (**Настроить** / **Удалить**).
`Удалить` must be **disabled** when the item's `CanDelete` is `false` (the rule
lives in the ViewModel; the view only renders `CanDelete` if you add a binding —
see "Per-row menu" below).

### `ProfileEditorModel` → `Views.ProfileEditor.xaml`

| Property | Type | Notes |
|---|---|---|
| `Title` | `string` | "Новый профиль" / "Изменить профиль" |
| `NameText` | `string` | two-way, `PropertyChanged` |
| `NameMaxLength` | `int` | 30 |
| `NameCounter` | `string` | "12 / 30" |
| `ShowLimitWarning` | `bool` | |
| `Swatches` | `IEnumerable` | items: `Brush`, `HexValue`, `IsSelected` |
| `PickSwatchCommand` | `ICommand` | parameter = item |
| `SaveText` | `string` | "Создать" / "Сохранить" |
| `SaveCommand` / `CancelCommand` | `ICommand` | |

### `GroupsModel` → `Views.GroupsManager.xaml`

| Property | Type | Notes |
|---|---|---|
| `Groups` | `IEnumerable` | items: `Name`, `CountLabel` |
| `SelectionHint` | `string` | "Выбрано клавиш: 12" |
| `RowMenuCommand` / `CreateCommand` / `EditCommand` / `DeleteCommand` / `RemapCommand` | `ICommand` | |

### `GroupEditorModel` → `Views.GroupEditor.xaml`

Same as `ProfileEditorModel`, plus:

| Property | Type | Notes |
|---|---|---|
| `KeysCountLabel` | `string` | "Клавиш в группе: 12" |
| `ClearKeysCommand` | `ICommand` | "Снять" |

### `ConfirmDialogModel` → `Views.ConfirmDialog.xaml`

| Property | Type | Notes |
|---|---|---|
| `Title` / `Message` | `string` | |
| `ConfirmText` / `CancelText` | `string` | |
| `IsDestructive` | `bool` | `true` → red confirm |
| `ConfirmCommand` / `CancelCommand` | `ICommand` | bind `Cancel` to Esc yourself |

---

## Per-row ⋯ menu

`Focus.Row.Profile` and `Focus.Row.Group` raise `RowMenuCommand` with the row
item. Two supported wirings:

**A — one menu in the host (recommended).** Handle `RowMenuCommand` in the
ViewModel: build the existing `CreateDarkContextMenu` (or a Focus-styled
`ContextMenu` with `Style="{StaticResource Focus.ContextMenu}"`), set
`PlacementTarget` to the row, `IsOpen = true`.

**B — a ContextMenu per row.** Replace the `Button` in `Components.xaml` with:

```xml
<Button Grid.Column="3" Style="{StaticResource Focus.Button.Ghost}"
        Width="24" Height="24" FontSize="14" Content="&#xE712;">
    <Button.ContextMenu>
        <ContextMenu Style="{StaticResource Focus.ContextMenu}">
            <MenuItem Header="Настроить"
                      Command="{Binding DataContext.EditCommand,
                                RelativeSource={RelativeSource AncestorType=ContextMenu}}"
                      CommandParameter="{Binding}" />
            <MenuItem Header="Удалить"
                      Style="{StaticResource Focus.MenuItem.Danger}"
                      IsEnabled="{Binding CanDelete}"
                      Command="{Binding DataContext.DeleteCommand,
                                RelativeSource={RelativeSource AncestorType=ContextMenu}}"
                      CommandParameter="{Binding}" />
        </ContextMenu>
    </Button.ContextMenu>
</Button>
```

Both use the same commands; pick one and delete the other path.

---

## Extending without breaking the design

- **New colour / size** → add a `Focus.*` token, then bind it. Do not inline.
- **New button** → pick a variant (`Focus.Button`, `.Primary`, `.Danger`,
  `.Ghost`). Need a new look? Add a variant to `Theme.Controls.xaml`, not in a
  view.
- **New list** → `ItemsControl` + `ItemTemplate`. Never build rows in C#.
- **New screen** → copy a `Views.*.xaml` skeleton, keep XAML-only + Binding.
- **Changing the palette** → edit `Theme.Tokens.xaml` only; every screen and
  the HTML previews share these values.

### The three edits functionality may make to a copied view

Each one is a **functional** concern, so it goes in its own `functional:`
commit, and it may only be one of these three:

1. `x:Name="..."` on an element the host must reach (and a getter in the
   matching `Views.*.xaml.cs`). Example: `x:Name="ProfilesItemsControl"` so
   the flyout can scroll the renamed profile into view.
2. `shell:WindowChrome.IsHitTestVisibleInChrome="True"` on buttons that sit
   inside the `WindowChrome` caption area.
3. `Command="{Binding XxxCommand}"` where `XxxCommand` **already exists in
   this document**. A command that is not documented here is not a valid
   `Command` binding — request it instead.

Everything else — `Text`, `Content`, `Style`, `Margin`, `Padding`, `Height`,
`Width`, `FontSize`, `Background`, `BorderBrush`, `Grid.Row`, `Grid.Column`,
new `Border`/`Grid`/`StackPanel`/`UniformGrid`, `IsEnabled` shortcuts — is a
redesign. `scripts/verify-focus-views.ps1` will report it as `CHANGED`.

**Known, deliberate encodings.** These look odd and are correct:

| Where | Value | Why |
| --- | --- | --- |
| `Components.xaml`, `Views.*` | `⋯` `↶` `↷` `✕` literal | design glyphs, not ASCII `...` |
| `Views.AppShell.xaml` | titlebar `Grid.ColumnDefinitions` = 140 / * / 98 | matches `focus.html` |
| all views | `Focus.Radius.Pill` = 15 | WPF does not clamp `CornerRadius` |
| `Theme.Controls.xaml` | scrollbar `Margin="0,10,3,10"`, `Width="8"` | inset thumb, not overlay |

## Verification

The set was compiled and rendered from a throwaway WPF host:

- all three dictionaries load,
- all 7 views instantiate against fake ViewModels with zero binding errors,
- `screens/*.png` are the actual renders (2× for the small components).

Any change that stops a view from instantiating is a regression in this layer.

The copy in `src/` is checked mechanically:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-focus-views.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-focus-views.ps1 -Ref origin/feature/renderer-functional
```

Exit code `0` means every file matches the source byte-for-byte (after
normalising the file-name prefix). Exit code `1` lists `MISSING` / `CHANGED` /
`EXTRA` / `BADNAMESPACE` with the exact files — that list is the corrective
diff to apply before a visual PR is accepted.
