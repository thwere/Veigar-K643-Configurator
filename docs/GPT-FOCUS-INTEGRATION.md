# Сообщение для GPT (ветка `feature/renderer-functional`)

Скопировать целиком в чат GPT. Задача — не «переделать», а **вернуть
дизайн к оригиналу и больше его не трогать**.

---

Ты работаешь над `thwere/Veigar-K643-Configurator`. Дизайнер отдал готовый
огонь (Focus) как набор WPF-файлов, и в твоей ветке он был **переписан**:
перегенерированные строки, изменённые отступы/тексты, добавленные элементы.
С этого момента набор — **неизменяемый вход**, а не пример для вдохновения.

## 1. Источник правды

Есть каталог `design-preview/wpf/` (ветка `feature/renderer-visual`):

| Источник | Куда копировать |
| --- | --- |
| `design-preview/wpf/Views.AppShell.xaml(.cs)` | `src/VeigarK643.Shell/Presentation/Views/AppShell.xaml(.cs)` |
| `design-preview/wpf/Views.Inspector.xaml(.cs)` | `.../Views/Inspector.xaml(.cs)` |
| `design-preview/wpf/Views.ProfilesFlyout.xaml(.cs)` | `.../Views/ProfilesFlyout.xaml(.cs)` |
| `design-preview/wpf/Views.ProfileEditor.xaml(.cs)` | `.../Views/ProfileEditor.xaml(.cs)` |
| `design-preview/wpf/Views.GroupsManager.xaml(.cs)` | `.../Views/GroupsManager.xaml(.cs)` |
| `design-preview/wpf/Views.GroupEditor.xaml(.cs)` | `.../Views/GroupEditor.xaml(.cs)` |
| `design-preview/wpf/Views.ConfirmDialog.xaml(.cs)` | `.../Views/ConfirmDialog.xaml(.cs)` |
| `design-preview/wpf/Theme.Tokens.xaml` | `.../Views/Theme.Tokens.xaml` |
| `design-preview/wpf/Theme.Controls.xaml` | `.../Views/Theme.Controls.xaml` |
| `design-preview/wpf/Components.xaml` | `.../Views/Components.xaml` |

Префикс `Views.` при копировании отбрасывается (кроме `Theme.*` и
`Components.xaml` — они лежат без префикса). Делай это скриптом, не руками:

```powershell
git checkout feature/renderer-visual -- design-preview/wpf scripts
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/sync-focus-views.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-focus-views.ps1
```

Нужен вывод `Design assets are intact.` (код 0). Любая строка `CHANGED`,
`MOJIBAKE`, `MISSING`, `EXTRA` — это подмена дизайна, её надо откатить.

## 2. Что сейчас сломано в твоей ветке и как исправить

Проверка твоей ветки
(`powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-focus-views.ps1 -Ref origin/feature/renderer-functional`)
даёт:

- `MOJIBAKE` в `ProfileEditor.xaml`, `GroupsManager.xaml`, `GroupEditor.xaml`,
  `ConfirmDialog.xaml` — кириллица пересохранена не в UTF-8 (в файле
  `тАФ`/`тХ…`). Исправление: перезаписать файлы из набора (п. 1), не править
  строки.
- `CHANGED` во всех остальных видах и в трёх словарях — перегенерированный
  разметка/тексты. Исправление: те же копии.
- `EXTRA`: `Presentation/Views/WorkspaceView.xaml(.cs)` — такого вида в наборе
  нет. Сцена клавиатуры вставляется в `AppShell.WorkspaceHost`
  (`x:Name="WorkspaceHostControl"`), отдельный вид с собственной рамкой/рейлом
  удалить.

## 3. Что тебе разрешено менять в скопированных видах

Только три вида правок, каждая — отдельным коммитом `functional: ...`:

1. `x:Name="..."` на элементе + геттер в соответствующем `*.xaml.cs`.
2. `shell:WindowChrome.IsHitTestVisibleInChrome="True"` на кнопках заголовка.
3. `Command="{Binding XxxCommand}"` — **только если команда уже объявлена в
   `design-preview/wpf/CONTRACT.md`**. Нет её там — не выдумывай: пришли
   список «экран → элемент → команда», дизайнер добавит в набор.

Всё остальное (`Text`, `Margin`, `Padding`, `Height`, `Width`, `FontSize`,
`Style`, `Background`, `Grid.Row/Column`, новые `Border`/`Grid`/`StackPanel`,
«умные» `IsEnabled`) — редизайн. Пример из прошлой итерации: кнопки
`Импорт`/`Экспорт` в футере флайта профилей. Флайт шириной 216 px, этих
действий в наборе нет, команд `ImportCommand`/`ExportCommand` в контракте
нет — секцию удалить.

## 4. С чего начать работу над функциональностью

1. DataContext / ViewModel / `ICommand` — в `Shell/FocusPresentationBridge.cs`
   или отдельные `*ViewModel.cs`. Виды только биндятся к тому, что объявлено
   в `CONTRACT.md`.
2. `App.xaml` мержит три словаря:
   `Theme.Tokens.xaml`, `Theme.Controls.xaml`, `Components.xaml`
   (в этом порядке, до `Brush`-ключей главного окна).
3. Цвета в контракте — `Brush`, не строки. Палитра — `Color`/`SolidColorBrush`.
4. `Click`-обработчики в видах не добавлять: связка через `ICommand`.

## 5. Чек-лист перед пушем

- `verify-focus-views.ps1` → `Design assets are intact.`
- коммиты раздельные: `functional: ...` содержит только ViewModel/команды и
  три разрешённые правки.
- дизайн-файлы не «просто поправлены на пару пробелов».

Если чего-то не хватает для фичи — **не дописывай разметку**, пришли список
недостающих элементов с нужными свойствами.
