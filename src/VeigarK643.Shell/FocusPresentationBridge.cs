using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Media;

namespace VeigarK643.Shell;

internal abstract class ObservableViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

internal sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Predicate<object?>? _canExecute;
    public RelayCommand(Action<object?> execute, Predicate<object?>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }
    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);
    public event EventHandler? CanExecuteChanged;
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

internal sealed class ShellViewModel : ObservableViewModel
{
    private string _profileName = "Основной";
    private Brush _profileBrush = Brushes.DodgerBlue;
    public string WindowTitle => "Veigar K643 Configurator";
    public string ProfileName { get => _profileName; set => SetProperty(ref _profileName, value); }
    public Brush ProfileBrush { get => _profileBrush; set => SetProperty(ref _profileBrush, value); }
    public ICommand ToggleProfileMenuCommand { get; }
    public ICommand MinimizeCommand { get; }
    public ICommand CloseCommand { get; }

    public ShellViewModel(Action toggleProfiles, Action minimize, Action close)
    {
        ToggleProfileMenuCommand = new RelayCommand(_ => toggleProfiles());
        MinimizeCommand = new RelayCommand(_ => minimize());
        CloseCommand = new RelayCommand(_ => close());
    }
}

internal sealed class RecentColorItemViewModel
{
    public Color Color { get; }
    public Brush Brush { get; }
    public string Hex { get; }
    public RecentColorItemViewModel(Color color)
    {
        Color = color;
        Brush = new SolidColorBrush(color);
        Hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }
}

internal sealed class GroupListItemViewModel
{
    public EditorGroup Group { get; }
    public string Name => Group.Name;
    public string CountLabel => Group.Keys.Count.ToString();
    public Brush Brush { get; }
    public GroupListItemViewModel(EditorGroup group)
    {
        Group = group;
        Brush = AppThemeBrush(group.ColorHex);
    }
    private static Brush AppThemeBrush(string value)
    {
        try { return (Brush)new BrushConverter().ConvertFromString(value)!; }
        catch { return Brushes.DodgerBlue; }
    }
}

internal sealed class InspectorViewModel : ObservableViewModel
{
    private string _toolTitle = "КИСТЬ";
    private string _toolEyebrow = "Инструмент";
    private string _hexText = "#FF0000";
    private Brush _previewBrush = Brushes.Red;
    private object? _colorPickerContent;
    private bool _hasSelection;
    private readonly Action<Color>? _pickRecent;
    private readonly Action<GroupListItemViewModel>? _rowMenu;

    public string ToolTitle { get => _toolTitle; set => SetProperty(ref _toolTitle, value); }
    public string ToolEyebrow { get => _toolEyebrow; set => SetProperty(ref _toolEyebrow, value); }
    public string HexText
    {
        get => _hexText;
        set
        {
            if (!SetProperty(ref _hexText, value)) return;
            HexTextCommitted?.Invoke(value);
        }
    }
    public Brush PreviewBrush { get => _previewBrush; set => SetProperty(ref _previewBrush, value); }
    public object? ColorPickerContent { get => _colorPickerContent; set => SetProperty(ref _colorPickerContent, value); }
    public bool HasSelection { get => _hasSelection; set => SetProperty(ref _hasSelection, value); }
    public ObservableCollection<RecentColorItemViewModel> RecentColors { get; } = new();
    public ObservableCollection<GroupListItemViewModel> Groups { get; } = new();
    public ICommand PickRecentCommand { get; }
    public ICommand RowMenuCommand { get; }
    public ICommand CreateGroupCommand { get; }
    public ICommand UndoCommand { get; }
    public ICommand RedoCommand { get; }
    public ICommand ClearSelectionCommand { get; }
    public Action<string>? HexTextCommitted { get; set; }

    public InspectorViewModel(Action<Color> pickRecent, Action<GroupListItemViewModel> rowMenu,
        Action createGroup, Action undo, Action redo, Action clearSelection)
    {
        _pickRecent = pickRecent;
        _rowMenu = rowMenu;
        PickRecentCommand = new RelayCommand(p => { if (p is RecentColorItemViewModel item) _pickRecent?.Invoke(item.Color); });
        RowMenuCommand = new RelayCommand(p => { if (p is GroupListItemViewModel item) _rowMenu?.Invoke(item); });
        CreateGroupCommand = new RelayCommand(_ => createGroup());
        UndoCommand = new RelayCommand(_ => undo());
        RedoCommand = new RelayCommand(_ => redo());
        ClearSelectionCommand = new RelayCommand(_ => clearSelection(), _ => HasSelection);
    }

    public void SetHexTextFromState(string value)
    {
        _hexText = value;
        OnPropertyChanged(nameof(HexText));
    }

    public void SetColor(Color color)
    {
        PreviewBrush = new SolidColorBrush(color);
        SetHexTextFromState($"#{color.R:X2}{color.G:X2}{color.B:X2}");
    }

    public void SetRecentColors(System.Collections.Generic.IEnumerable<Color> colors)
    {
        RecentColors.Clear();
        foreach (Color color in colors) RecentColors.Add(new RecentColorItemViewModel(color));
    }
}

internal sealed class ColorSwatchItemViewModel : ObservableViewModel
{
    private bool _isSelected;
    public string HexValue { get; }
    public Brush Brush { get; }
    public Color Color { get; }
    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }
    public ColorSwatchItemViewModel(string hex, bool selected)
    {
        HexValue = hex;
        Color = ToColor(hex);
        Brush = new SolidColorBrush(Color);
        _isSelected = selected;
    }
    private static Color ToColor(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex)!; }
        catch { return Colors.DodgerBlue; }
    }
}

internal sealed class GroupEditorViewModel : ObservableViewModel
{
    private string _nameText;
    private string _nameCounter;
    private string _keysCountLabel;

    public string Title { get; }
    public string NameText
    {
        get => _nameText;
        set
        {
            if (!SetProperty(ref _nameText, value)) return;
            NameCounter = $"{value.Length} / 30";
        }
    }
    public int NameMaxLength => 30;
    public string NameCounter { get => _nameCounter; private set => SetProperty(ref _nameCounter, value); }
    public string KeysCountLabel { get => _keysCountLabel; set => SetProperty(ref _keysCountLabel, value); }
    public string SaveText { get; }
    public string CancelText => "Отмена";
    public string SelectedColorHex { get; private set; }
    public ObservableCollection<ColorSwatchItemViewModel> Swatches { get; } = new();
    public ICommand PickSwatchCommand { get; }
    public ICommand ClearKeysCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    public GroupEditorViewModel(string title, string name, string colorHex,
        System.Collections.Generic.IEnumerable<string> palette, int keyCount,
        Action<string, string> save, Action cancel, Action clearKeys)
    {
        Title = title;
        _nameText = name;
        _nameCounter = $"{name.Length} / 30";
        _keysCountLabel = $"Клавиш в группе: {keyCount}";
        SelectedColorHex = colorHex;
        SaveText = title == "Новая группа" ? "Создать" : "Сохранить";
        foreach (string color in palette)
            Swatches.Add(new ColorSwatchItemViewModel(color, string.Equals(color, colorHex, StringComparison.OrdinalIgnoreCase)));
        PickSwatchCommand = new RelayCommand(parameter =>
        {
            if (parameter is not ColorSwatchItemViewModel selected) return;
            foreach (ColorSwatchItemViewModel swatch in Swatches) swatch.IsSelected = ReferenceEquals(swatch, selected);
            SelectedColorHex = selected.HexValue;
        });
        ClearKeysCommand = new RelayCommand(_ => clearKeys());
        SaveCommand = new RelayCommand(_ =>
        {
            string normalized = string.IsNullOrWhiteSpace(NameText) ? "Новая группа" : NameText.Trim();
            save(normalized, SelectedColorHex);
        });
        CancelCommand = new RelayCommand(_ => cancel());
    }
}
