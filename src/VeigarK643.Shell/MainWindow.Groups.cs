using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using VeigarK643.Shell.Presentation;
using VeigarK643.Shell.Presentation.Views;

namespace VeigarK643.Shell;

public partial class MainWindow : Window
{
    private Point _groupDragStartPoint;
    private GroupListItemViewModel? _groupDragSource;

    private bool IsGroupRemappingSessionActive =>
        _isGroupRemapping &&
        _groupEditorView is not null &&
        ReferenceEquals(Workspace.InspectorHostControl.Content, _groupEditorView);

    private void CommitGroupOrder(int sourceIndex, int targetIndex)
    {
        if (sourceIndex < 0 || targetIndex < 0 || sourceIndex >= _groups.Count || targetIndex >= _groups.Count ||
            sourceIndex == targetIndex) return;
        EditorGroup moved = _groups[sourceIndex];
        _groups.RemoveAt(sourceIndex);
        _groups.Insert(targetIndex, moved);
        RenderSelection();
        ScheduleProfileSave();
        RefreshInspectorGroups();
        ToolStatusText.Text = $"Приоритет группы «{moved.Name}» обновлён. Верхние группы главнее нижних.";
    }

    private void RefreshInspectorGroups()
    {
        if (_inspectorViewModel is null) return;
        _inspectorViewModel.Groups.Clear();
        foreach (EditorGroup group in _groups)
            _inspectorViewModel.Groups.Add(new GroupListItemViewModel(group));
        _inspectorViewModel.HasSelection = _selectedKeys.Count > 0;
    }

    private void ShowGroupsManager()
    {
        if (_groupEditorView is not null)
        {
            ResetGroupRemapping(restoreGroupSelection: true);
            Workspace.InspectorHostControl.Content = Workspace.InspectorViewControl;
            _groupEditorView = null;
        }
        RefreshInspectorGroups();
    }

    private void GroupsList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source) return;
        if (FindVisualParent<Button>(source) is not null) return;
        _groupDragSource = FindGroupItem(source);
        _groupDragStartPoint = e.GetPosition(_inspectorView!.GroupsItemsControlControl);
    }

    private void GroupsList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source || FindVisualParent<Button>(source) is not null)
            return;
        GroupListItemViewModel? item = FindGroupItem(source);
        if (item is null || item.Group.Keys.Count == 0) return;
        _selectedKeys.Clear();
        _selectedKeys.UnionWith(item.Group.Keys);
        RenderSelection();
        ToolStatusText.Text = $"Выделена группа «{item.Group.Name}» ({item.Group.Keys.Count} клавиш).";
    }

    private void GroupsList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _groupDragSource is null || _inspectorView is null)
            return;
        Point current = e.GetPosition(_inspectorView.GroupsItemsControlControl);
        if (Math.Abs(current.X - _groupDragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(current.Y - _groupDragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        GroupListItemViewModel source = _groupDragSource;
        _groupDragSource = null;
        DragDrop.DoDragDrop(_inspectorView.GroupsItemsControlControl, source, DragDropEffects.Move);
    }

    private void GroupsList_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(typeof(GroupListItemViewModel)))
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }
    }

    private void GroupsList_Drop(object sender, DragEventArgs e)
    {
        if (_inspectorViewModel is null || e.Data.GetData(typeof(GroupListItemViewModel)) is not GroupListItemViewModel source ||
            e.OriginalSource is not DependencyObject targetVisual) return;
        GroupListItemViewModel? target = FindGroupItem(targetVisual);
        if (target is null) return;
        int from = _inspectorViewModel.Groups.IndexOf(source);
        int to = _inspectorViewModel.Groups.IndexOf(target);
        CommitGroupOrder(from, to);
        e.Handled = true;
    }

    private static T? FindVisualParent<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source is not null)
        {
            if (source is T match) return match;
            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
        return null;
    }

    private static GroupListItemViewModel? FindGroupItem(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is FrameworkElement element && element.DataContext is GroupListItemViewModel item)
                return item;
            source = VisualTreeHelper.GetParent(source);
        }
        return null;
    }

    private void ShowGroupContextMenu(GroupListItemViewModel item)
    {
        ContextMenu menu = CreateDarkContextMenu(new Button());
        menu.PlacementTarget = Workspace.InspectorViewControl;
        menu.Placement = PlacementMode.MousePoint;

        MenuItem edit = new() { Header = "Настроить" };
        edit.Click += (_, _) => ShowInlineGroupEditor(item.Group);
        MenuItem remap = new() { Header = "Переназначить клавиши" };
        remap.Click += (_, _) => ShowInlineGroupEditor(item.Group);
        MenuItem delete = new() { Header = "Удалить" };
        delete.Click += (_, _) =>
        {
            ShowModal("УДАЛИТЬ ГРУППУ?",
                new TextBlock
                {
                    Text = $"Удалить группу «{item.Group.Name}»? Клавиши останутся с текущими цветами.",
                    Foreground = BrushFrom(AppTheme.Colors.TextPrimary),
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center
                },
                ("Удалить", () =>
                {
                    PushUndoSnapshot();
                    _groups.Remove(item.Group);
                    RenderSelection();
                    ScheduleProfileSave();
                    CloseModal();
                    ShowGroupsManager();
                }),
                ("Отмена", CloseModal));
        };
        menu.Items.Add(edit);
        menu.Items.Add(remap);
        menu.Items.Add(delete);
        menu.IsOpen = true;
    }

    private static ContextMenu CreateDarkContextMenu(Button target) =>
        Presentation.ControlFactory.CreateDarkContextMenu(target);

    private static TextBox CreatePlaceholderTextBox(string placeholder, string value = "") =>
        Presentation.ControlFactory.CreatePlaceholderTextBox(placeholder, value);

    private static void AttachAnimatedLocalReorder(
        StackPanel listHost,
        Grid row,
        TextBlock handle,
        Func<List<Grid>> getRows,
        Action<int, int> commitOrder)
    {
        Point pointerStart = default;
        double startRowTop = 0;
        double firstRowTop = 0;
        double lastRowTop = 0;
        double rowStep = 0;
        int sourceIndex = -1;
        int targetIndex = -1;
        bool dragging = false;
        TranslateTransform rowTransform = new();
        row.RenderTransform = rowTransform;

        handle.PreviewMouseLeftButtonDown += (_, e) =>
        {
            pointerStart = e.GetPosition(listHost);
            dragging = false;
            sourceIndex = -1;
            targetIndex = -1;
            // Capture immediately so the pointer can leave the narrow grip while dragging.
            Mouse.Capture(handle, CaptureMode.Element);
            e.Handled = true;
        };

        handle.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            List<Grid> rows = getRows();
            if (rows.Count < 2) return;

            Point pointer = e.GetPosition(listHost);
            if (!dragging)
            {
                if (Math.Abs(pointer.X - pointerStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(pointer.Y - pointerStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;

                sourceIndex = rows.IndexOf(row);
                if (sourceIndex < 0) return;
                targetIndex = sourceIndex;
                startRowTop = row.TranslatePoint(new Point(0, 0), listHost).Y;
                firstRowTop = rows[0].TranslatePoint(new Point(0, 0), listHost).Y;
                lastRowTop = rows[^1].TranslatePoint(new Point(0, 0), listHost).Y;
                rowStep = rows.Count > 1
                    ? rows[1].TranslatePoint(new Point(0, 0), listHost).Y - firstRowTop
                    : row.ActualHeight + row.Margin.Top + row.Margin.Bottom;
                if (rowStep <= 0) return;

                dragging = true;
                listHost.ClipToBounds = true;
                row.Opacity = 0.94;
                Panel.SetZIndex(row, 20);
                row.Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 13,
                    ShadowDepth = 3,
                    Opacity = 0.35
                };
                Mouse.Capture(handle, CaptureMode.Element);
            }

            // The dragged row is clamped to the list's first and last slots.
            double desiredTop = Math.Clamp(startRowTop + pointer.Y - pointerStart.Y, firstRowTop, lastRowTop);
            rowTransform.Y = desiredTop - startRowTop;
            int nextIndex = Math.Clamp(
                (int)Math.Round((desiredTop - firstRowTop) / rowStep, MidpointRounding.AwayFromZero),
                0,
                rows.Count - 1);

            if (nextIndex != targetIndex)
            {
                targetIndex = nextIndex;
                for (int i = 0; i < rows.Count; i++)
                {
                    if (i == sourceIndex) continue;
                    double offset = targetIndex > sourceIndex && i > sourceIndex && i <= targetIndex
                        ? -rowStep
                        : targetIndex < sourceIndex && i >= targetIndex && i < sourceIndex
                            ? rowStep
                            : 0;
                    if (rows[i].RenderTransform is not TranslateTransform siblingTransform)
                    {
                        siblingTransform = new TranslateTransform();
                        rows[i].RenderTransform = siblingTransform;
                    }
                    siblingTransform.BeginAnimation(
                        TranslateTransform.YProperty,
                        new System.Windows.Media.Animation.DoubleAnimation(offset, TimeSpan.FromMilliseconds(135))
                        {
                            EasingFunction = new System.Windows.Media.Animation.CubicEase
                            {
                                EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut
                            }
                        });
                }
            }
            e.Handled = true;
        };

        handle.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (!dragging)
            {
                Mouse.Capture(null);
                return;
            }
            dragging = false;
            double currentOffset = rowTransform.Y;
            int finalIndex = targetIndex;
            Mouse.Capture(null);

            List<Grid> rows = getRows();
            if (finalIndex >= 0 && finalIndex != sourceIndex && sourceIndex < rows.Count)
            {
                // Reorder the existing row controls; no system-wide drag image is created.
                MoveVisualRow(listHost, rows, row, finalIndex);
                commitOrder(sourceIndex, finalIndex);
                currentOffset -= (finalIndex - sourceIndex) * rowStep;
            }

            foreach (Grid sibling in getRows())
            {
                if (ReferenceEquals(sibling, row)) continue;
                if (sibling.RenderTransform is TranslateTransform siblingTransform)
                {
                    siblingTransform.BeginAnimation(TranslateTransform.YProperty, null);
                    siblingTransform.Y = 0;
                }
            }

            row.Opacity = 1;
            row.Effect = null;
            Panel.SetZIndex(row, 0);
            rowTransform.BeginAnimation(
                TranslateTransform.YProperty,
                new System.Windows.Media.Animation.DoubleAnimation(currentOffset, 0, TimeSpan.FromMilliseconds(145))
                {
                    EasingFunction = new System.Windows.Media.Animation.CubicEase
                    {
                        EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut
                    }
                });
            e.Handled = true;
        };

        handle.LostMouseCapture += (_, _) =>
        {
            if (!dragging) return;
            dragging = false;
            row.Opacity = 1;
            row.Effect = null;
            Panel.SetZIndex(row, 0);
            rowTransform.BeginAnimation(
                TranslateTransform.YProperty,
                new System.Windows.Media.Animation.DoubleAnimation(rowTransform.Y, 0, TimeSpan.FromMilliseconds(120)));
            foreach (Grid sibling in getRows())
            {
                if (ReferenceEquals(sibling, row)) continue;
                if (sibling.RenderTransform is TranslateTransform siblingTransform)
                    siblingTransform.BeginAnimation(
                        TranslateTransform.YProperty,
                        new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(120)));
            }
        };
    }

    private static void MoveVisualRow(StackPanel host, List<Grid> rows, Grid movingRow, int targetIndex)
    {
        host.Children.Remove(movingRow);
        List<Grid> remaining = rows.Where(item => !ReferenceEquals(item, movingRow)).ToList();
        int insertAt = targetIndex >= remaining.Count
            ? host.Children.IndexOf(remaining[^1]) + 1
            : host.Children.IndexOf(remaining[targetIndex]);
        host.Children.Insert(insertAt, movingRow);
    }

    private void ShowGroupEditor(EditorGroup? existing)
    {
        if (existing is null && _groups.Count >= MaxGroupsPerProfile)
        {
            ToolStatusText.Text = "Достигнут максимум: 15 групп клавиш в одном профиле.";
            return;
        }
        if (existing is null && _selectedKeys.Count == 0)
        {
            ToolStatusText.Text = "Сначала выделите клавиши, которые нужно объединить в группу.";
            return;
        }

        if (existing is not null)
        {
            _selectedKeys.Clear();
            _selectedKeys.UnionWith(existing.Keys);
            RenderSelection();
        }

        GroupEditorViewModel viewModel = new(
            title: existing is null ? "Новая группа" : "Настройки группы",
            name: existing?.Name ?? "Новая группа",
            colorHex: existing?.ColorHex ?? AppTheme.Colors.Accent,
            palette: AppTheme.Colors.SwatchPalette,
            keyCount: _selectedKeys.Count,
            save: (name, color) =>
            {
                if (_selectedKeys.Count == 0)
                {
                    ToolStatusText.Text = "Выберите хотя бы одну клавишу.";
                    return;
                }
                PushUndoSnapshot();
                if (existing is null)
                {
                    _groups.Add(new EditorGroup
                    {
                        Name = name,
                        ColorHex = color,
                        Keys = new System.Collections.Generic.HashSet<string>(_selectedKeys, StringComparer.Ordinal)
                    });
                }
                else
                {
                    existing.Name = name;
                    existing.ColorHex = color;
                    existing.Keys = new System.Collections.Generic.HashSet<string>(_selectedKeys, StringComparer.Ordinal);
                }
                ResetGroupRemapping(restoreGroupSelection: false);
                Workspace.InspectorHostControl.Content = Workspace.InspectorViewControl;
                _groupEditorView = null;
                RenderSelection();
                ScheduleProfileSave();
                ShowGroupsManager();
            },
            cancel: () =>
            {
                ResetGroupRemapping(restoreGroupSelection: true);
                Workspace.InspectorHostControl.Content = Workspace.InspectorViewControl;
                _groupEditorView = null;
                ShowGroupsManager();
            },
            clearKeys: () =>
            {
                _selectedKeys.Clear();
                RenderSelection();
                UpdateGroupEditorKeyCount();
            });

        _groupEditorView = new GroupEditor
        {
            DataContext = viewModel,
            Width = 264,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        _isGroupRemapping = true;
        _remappingGroup = existing;
        Workspace.InspectorHostControl.Content = _groupEditorView;
        UpdateGroupEditorKeyCount();
    }

    private void UpdateGroupEditorKeyCount()
    {
        if (_groupEditorView?.DataContext is GroupEditorViewModel viewModel)
            viewModel.KeysCountLabel = $"Клавиш в группе: {_selectedKeys.Count}";
    }

    private void ShowInlineGroupEditor(EditorGroup group) => ShowGroupEditor(group);

    private void ResetGroupRemapping(bool restoreGroupSelection)
    {
        EditorGroup? group = _remappingGroup;
        bool wasRemapping = _isGroupRemapping || group is not null;
        _isGroupRemapping = false;
        _remappingGroup = null;
        _isPointerDown = false;
        _isMarquee = false;
        _lastPaintedKey = null;
        _strokeUndoPushed = false;
        if (_marquee is not null) SelectionOverlayCanvas.Children.Remove(_marquee);
        _marquee = null;
        if (Mouse.Captured == KeyHitboxCanvas) Mouse.Capture(null);

        if (wasRemapping && restoreGroupSelection && group is not null && _groups.Contains(group))
        {
            _selectedKeys.Clear();
            _selectedKeys.UnionWith(group.Keys);
            RenderSelection();
        }
    }
}