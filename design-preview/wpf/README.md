# Focus UI — авторский исходник (зона дизайнера)

Этот каталог — **единственный источник правды** для визуала окна приложения.
В `src/VeigarK643.Shell/Presentation/Views/` эти файлы лежат только как
копия для сборки; править их «на месте» нельзя.

## Что здесь лежит

| Файл | Роль | Можно ли менять |
| --- | --- | --- |
| `Theme.Tokens.xaml` | цвета, радиусы, шрифты, отступы, эффекты | **только здесь** правят визуал |
| `Theme.Controls.xaml` | варианты Button / TextBox / ComboBox / ScrollBar / ContextMenu | только дизайнер |
| `Components.xaml` | строки профилей/групп, чипы, свотчи, кнопки рейла | только дизайнер |
| `Views.*.xaml` | 7 экранов (shell, inspector, flyout, 4 диалога) | только дизайнер |
| `Views.*.xaml.cs` | `InitializeComponent` + геттеры на именованных элементах | только дизайнер |
| `CONTRACT.md` | контракты DataContext и правила интеграции | читает разработчик |
| `screens/*.png` | эталонные рендеры | справочно |

## Как проверить, что дизайн не подменён

Любая копия обязана совпадать с оригиналом байт-в-байт. Проверка одной командой:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-focus-views.ps1
```

Скрипт сравнивает `design-preview/wpf/*` с
`src/VeigarK643.Shell/Presentation/Views/*` и падает с кодом 1, если:

- файла нет;
- содержимое отличается (это и есть «переписал по-своему»);
- в аннотации `x:Class` стоит чужой namespace;
- в `src/` появился вид, которого нет в наборе.

Отдельный статус `MOJIBAKE` — файл вроде бы тот же (ASCII-скелет совпадает),
но кириллица или глифы `⋯`, `↶`, `—`, `═` погибли при пересохранении.
Лечится не правкой строк, а повторным `sync-focus-views.ps1`.

Для проверки конкретной ветки без checkout:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-focus-views.ps1 -Ref origin/feature/renderer-functional
```

Вывод — таблица `OK / CHANGED / MISSING / EXTRA` по каждому файлу, затем
`Design assets are intact.` или `DESIGN DIVERGED` с перечнем расхождений.

## Какие доработки разработчика допустимы

Только три вида, и каждая — отдельным коммитом с префиксом `functional:`:

1. `x:Name` на элементе, к которому нужен доступ из кода
   (`x:Name="LayerListHost"`).
2. `shell:WindowChrome.IsHitTestVisibleInChrome="True"` на кнопках, лежащих в
   области перетаскивания заголовка.
3. `Command="{Binding XxxCommand}"` — **и только если команда объявлена в
   `CONTRACT.md`**. Нет её там — значит, её сначала добавляет дизайнер
   (или просит дизайнера), а не разработчик.

Всё остальное (цвета, отступы, шрифты, Grid.Column, Border, Grid, Margin,
Height, Text, шаблоны) — повторное изобретение. Это не доработка, это подмена.

## Как менять визуал

1. Правите файл здесь, в `design-preview/wpf/`.
2. Прогоняете проверку:
   `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/sync-focus-views.ps1`
   (копирует набор в `src/.../Views/`).
3. `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-focus-views.ps1`
   — должно быть `intact`.
4. Один коммит `visual: ...`.

## Что запрещено

- Создавать «свой» `WorkspaceView.xaml` вместо `AppShell.WorkspaceHost`.
- Добавлять `Click`-обработчики в `Views.*.xaml.cs` — связка через `ICommand`.
- Хардкодить в видах цвета/шрифты вместо `{StaticResource Focus.*}`.
- Переносить логику (HID, профили, undo) в каталог видов.
