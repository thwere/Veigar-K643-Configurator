using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using IOPath = System.IO.Path;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using System.Windows.Shapes;
using System.Windows.Threading;

using VeigarK643.Shell.Presentation;
using VeigarK643.Shell.Presentation.Views;
namespace VeigarK643.Shell;

public partial class MainWindow : Window
{
    private void ToggleProfilesFlyout()
{
    if (_profilesPopup?.IsOpen == true)
    {
        CloseProfilesFlyout();
        return;
    }

    SaveCurrentProfile();
    _profilesFlyoutViewModel = new ProfilesFlyoutViewModel(
        rowMenu: ShowProfileRowMenu,
        create: () =>
        {
            CloseProfilesFlyout();
            ShowProfileEditor(null, null);
        },
        import: ImportProfileFromFile,
        export: ExportActiveProfile,
        edit: item =>
        {
            CloseProfilesFlyout();
            ShowProfileEditor(item.Data, item.FilePath);
        },
        delete: DeleteProfile,
        close: CloseProfilesFlyout);

    RefreshProfilesFlyoutItems();
    _profilesFlyoutView = new ProfilesFlyout { DataContext = _profilesFlyoutViewModel };
    _profilesFlyoutView.PreviewMouseLeftButtonDown += ProfilesList_PreviewMouseLeftButtonDown;
    _profilesFlyoutView.PreviewMouseLeftButtonUp += ProfilesList_PreviewMouseLeftButtonUp;
    _profilesFlyoutView.PreviewMouseMove += ProfilesList_PreviewMouseMove;
    _profilesFlyoutView.ProfilesItemsControlControl.AllowDrop = true;
    _profilesFlyoutView.ProfilesItemsControlControl.DragOver += ProfilesList_DragOver;
    _profilesFlyoutView.ProfilesItemsControlControl.Drop += ProfilesList_Drop;

    Popup popup = new()
    {
        PlacementTarget = _profileButton,
        Placement = PlacementMode.Bottom,
        VerticalOffset = 6,
        HorizontalOffset = -54,
        AllowsTransparency = true,
        PopupAnimation = PopupAnimation.Slide,
        StaysOpen = false,
        Child = _profilesFlyoutView
    };
    _profilesPopup = popup;
    popup.Closed += (_, _) =>
    {
        if (!ReferenceEquals(_profilesPopup, popup)) return;
        _profilesPopup = null;
        _profilesFlyoutView = null;
        _profilesFlyoutViewModel = null;
    };
    popup.IsOpen = true;
}

private void CloseProfilesFlyout()
{
    Popup? popup = _profilesPopup;
    _profilesPopup = null;
    _profilesFlyoutView = null;
    _profilesFlyoutViewModel = null;
    if (popup is not null) popup.IsOpen = false;
}

private void RefreshProfilesFlyoutItems()
{
    if (_profilesFlyoutViewModel is null) return;
    _profilesFlyoutViewModel.Profiles.Clear();
    string[] files = GetOrderedProfileFiles();
    foreach (string file in files)
    {
        try
        {
            EditorProfileData data = ReadProfileFile(file);
            _profilesFlyoutViewModel.Profiles.Add(new ProfileItemViewModel(data, file, files.Length > 1));
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Profile flyout: " + ex.Message);
        }
    }
}

private ProfileItemViewModel? FindProfileItem(DependencyObject? source)
{
    while (source is not null)
    {
        if (source is FrameworkElement element && element.DataContext is ProfileItemViewModel item)
            return item;
        source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
    }
    return null;
}

private void ProfilesList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
{
    if (e.OriginalSource is not DependencyObject source || FindVisualParent<Button>(source) is not null)
        return;
    _profileDragSource = FindProfileItem(source);
    _profileDragStartPoint = e.GetPosition(_profilesFlyoutView!.ProfilesItemsControlControl);
    _profileDragWasStarted = false;
}

private void ProfilesList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
{
    if (_profileDragWasStarted)
    {
        _profileDragWasStarted = false;
        _profileDragSource = null;
        return;
    }
    if (e.OriginalSource is not DependencyObject source || FindVisualParent<Button>(source) is not null)
        return;
    ProfileItemViewModel? item = FindProfileItem(source);
    if (item is null) return;
    if (!SaveCurrentProfile()) return;
    LoadProfile(item.FilePath);
    CloseProfilesFlyout();
}

private void ProfilesList_PreviewMouseMove(object sender, MouseEventArgs e)
{
    if (e.LeftButton != MouseButtonState.Pressed || _profileDragSource is null || _profilesFlyoutView is null)
        return;
    Point current = e.GetPosition(_profilesFlyoutView.ProfilesItemsControlControl);
    if (Math.Abs(current.X - _profileDragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
        Math.Abs(current.Y - _profileDragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
        return;
    ProfileItemViewModel source = _profileDragSource;
    _profileDragSource = null;
    _profileDragWasStarted = true;
    DragDrop.DoDragDrop(_profilesFlyoutView.ProfilesItemsControlControl, source, DragDropEffects.Move);
}

private void ProfilesList_DragOver(object sender, DragEventArgs e)
{
    if (!e.Data.GetDataPresent(typeof(ProfileItemViewModel))) return;
    e.Effects = DragDropEffects.Move;
    e.Handled = true;
}

private void ProfilesList_Drop(object sender, DragEventArgs e)
{
    if (_profilesFlyoutViewModel is null ||
        e.Data.GetData(typeof(ProfileItemViewModel)) is not ProfileItemViewModel source ||
        e.OriginalSource is not DependencyObject targetVisual) return;
    ProfileItemViewModel? target = FindProfileItem(targetVisual);
    if (target is null) return;

    string sourceName = IOPath.GetFileNameWithoutExtension(source.FilePath);
    string targetName = IOPath.GetFileNameWithoutExtension(target.FilePath);
    int from = _profileOrder.FindIndex(name => string.Equals(name, sourceName, StringComparison.OrdinalIgnoreCase));
    int to = _profileOrder.FindIndex(name => string.Equals(name, targetName, StringComparison.OrdinalIgnoreCase));
    CommitProfileOrder(from, to);
    RefreshProfilesFlyoutItems();
    e.Handled = true;
}

private void ShowProfileRowMenu(ProfileItemViewModel item)
{
    ContextMenu menu = CreateDarkContextMenu(new Button());
    menu.PlacementTarget = (UIElement?)_profilesFlyoutView ?? _profileButton;
    menu.Placement = PlacementMode.MousePoint;
    MenuItem configure = new()
    {
        Header = "Настроить",
        Command = _profilesFlyoutViewModel?.EditCommand,
        CommandParameter = item
    };
    MenuItem remove = new()
    {
        Header = "Удалить",
        IsEnabled = item.CanDelete,
        Command = _profilesFlyoutViewModel?.DeleteCommand,
        CommandParameter = item
    };
    menu.Items.Add(configure);
    menu.Items.Add(remove);
    menu.IsOpen = true;
}

private void DeleteProfile(ProfileItemViewModel item)
{
    if (!item.CanDelete)
    {
        ToolStatusText.Text = "Последний профиль удалить нельзя.";
        return;
    }

    CloseProfilesFlyout();
    string file = item.FilePath;
    bool active = string.Equals(IOPath.GetFullPath(file), IOPath.GetFullPath(ProfilePath(_activeProfileName)),
        StringComparison.OrdinalIgnoreCase);
    string orderName = IOPath.GetFileNameWithoutExtension(file);
    ShowConfirmDialog("УДАЛИТЬ ПРОФИЛЬ?",
        $"Удалить профиль «{item.Name}»? Это действие нельзя отменить.",
        "Удалить",
        () =>
        {
            try
            {
                if (active)
                {
                    string? next = GetOrderedProfileFiles().FirstOrDefault(path =>
                        !string.Equals(IOPath.GetFullPath(path), IOPath.GetFullPath(file), StringComparison.OrdinalIgnoreCase));
                    if (next is not null) LoadProfile(next);
                }
                File.Delete(file);
                _profileOrder.RemoveAll(name => string.Equals(name, orderName, StringComparison.OrdinalIgnoreCase));
                SaveProfileOrder();
                ToggleProfilesFlyout();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Profile delete failed: " + ex.Message);
                ToolStatusText.Text = "Не удалось удалить профиль.";
            }
        },
        ToggleProfilesFlyout);
}

    private void ImportProfileFromFile()
    {
        Microsoft.Win32.OpenFileDialog dialog = new() { Filter = "JSON profile (*.json)|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            EditorProfileData imported = ReadProfileFile(dialog.FileName, requireName: true);
            string target = ProfilePath(imported.Name);
            if (File.Exists(target)) { ToolStatusText.Text = "Профиль с таким названием уже существует."; return; }
            WriteAllTextAtomically(target, JsonSerializer.Serialize(imported, ProfileJsonOptions));
            string importedName = IOPath.GetFileNameWithoutExtension(target);
            if (!_profileOrder.Contains(importedName, StringComparer.OrdinalIgnoreCase)) _profileOrder.Add(importedName);
            SaveProfileOrder();
            if (_profilesPopup is not null) _profilesPopup.IsOpen = false;
            _profilesPopup = null; ToggleProfilesFlyout();
        }
        catch (Exception ex) { ToolStatusText.Text = "Не удалось импортировать профиль: " + ex.Message; }
    }

    private void ExportActiveProfile()
    {
        Microsoft.Win32.SaveFileDialog dialog = new() { Filter = "JSON profile (*.json)|*.json", FileName = SafeFileName(_activeProfileName) + ".json" };
        if (dialog.ShowDialog(this) == true)
        {
            try
            {
                if (!SaveCurrentProfile())
                {
                    ToolStatusText.Text = "Не удалось сохранить профиль перед экспортом.";
                    return;
                }
                WriteAllTextAtomically(dialog.FileName, File.ReadAllText(ProfilePath(_activeProfileName)));
                ToolStatusText.Text = "Профиль экспортирован.";
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Profile export failed: " + ex.Message);
                ToolStatusText.Text = "Не удалось экспортировать профиль.";
            }
        }
    }

    private void ShowProfileEditor(EditorProfileData? existing, string? oldPath)
{
    string title = existing is null ? "Новый профиль" : "Изменить профиль";
    ProfileEditorViewModel viewModel = new(
        title: title,
        name: existing?.Name ?? string.Empty,
        colorHex: existing?.ColorHex ?? AppTheme.Colors.Accent,
        palette: AppTheme.Colors.SwatchPalette,
        save: (name, color) => CommitProfileEditor(existing, oldPath, name, color),
        cancel: () =>
        {
            CloseModal();
            ToggleProfilesFlyout();
        });

    ModalContentHost.Content = new ProfileEditor { DataContext = viewModel };
    ModalOverlay.Visibility = Visibility.Visible;
}

private void CommitProfileEditor(EditorProfileData? existing, string? oldPath, string profileName, string color)
{
    string newPath = ProfilePath(profileName);
    if (existing is null && File.Exists(newPath))
    {
        ToolStatusText.Text = "Профиль с таким названием уже существует.";
        return;
    }
    if (existing is not null && oldPath is not null &&
        !string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase) && File.Exists(newPath))
    {
        ToolStatusText.Text = "Профиль с таким названием уже существует.";
        return;
    }

    try
    {
        if (existing is null)
        {
            _profileSaveTimer.Stop();
            if (!SaveCurrentProfile())
            {
                ToolStatusText.Text = "Не удалось сохранить текущий профиль.";
                return;
            }

            EditorProfileData newProfile = new()
            {
                Name = profileName,
                ColorHex = color,
                KeyColors = new Dictionary<string, string>(StringComparer.Ordinal),
                Groups = new List<EditorGroupData>()
            };
            WriteAllTextAtomically(newPath, JsonSerializer.Serialize(newProfile, ProfileJsonOptions));

            _keyColors.Clear();
            _groups.Clear();
            _selectedKeys.Clear();
            foreach (string key in _keyGlows.Keys) UpdateKeyVisual(key);
            _activeProfileName = profileName;
            _activeProfileColor = color;
            _lastHardwareFrameSignature = null;
            RenderSelection();
            ScheduleHardwareFrame();
            RenameProfileOrderEntry(null, newPath);
            ShowGroupsManager();
        }
        else
        {
            bool active = oldPath is not null &&
                string.Equals(IOPath.GetFullPath(oldPath), IOPath.GetFullPath(ProfilePath(_activeProfileName)), StringComparison.OrdinalIgnoreCase);
            string previousActiveName = _activeProfileName;
            string previousActiveColor = _activeProfileColor;

            existing.Name = profileName;
            existing.ColorHex = color;

            if (active)
            {
                _activeProfileName = profileName;
                _activeProfileColor = color;
                if (!SaveCurrentProfile())
                {
                    _activeProfileName = previousActiveName;
                    _activeProfileColor = previousActiveColor;
                    ToolStatusText.Text = "Не удалось сохранить изменения профиля.";
                    return;
                }
            }
            else
            {
                WriteAllTextAtomically(newPath, JsonSerializer.Serialize(existing, ProfileJsonOptions));
            }

            if (oldPath is not null &&
                !string.Equals(IOPath.GetFullPath(oldPath), IOPath.GetFullPath(newPath), StringComparison.OrdinalIgnoreCase) &&
                File.Exists(oldPath))
                File.Delete(oldPath);

            RenameProfileOrderEntry(oldPath, newPath);
        }
    }
    catch (Exception ex)
    {
        Debug.WriteLine("Profile create or update failed: " + ex.Message);
        ToolStatusText.Text = "Не удалось сохранить профиль.";
        return;
    }

    UpdateProfileButton();
    CloseModal();
    ToggleProfilesFlyout();
}
}
