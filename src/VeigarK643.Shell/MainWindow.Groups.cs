using System;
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
            source = VisualTreeHelper.GetParent(source);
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