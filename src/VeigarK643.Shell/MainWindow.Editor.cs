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
namespace VeigarK643.Shell;

public partial class MainWindow : Window
{
    private void CreateKeyVisuals()
    {
        Uri layoutUri = new("pack://application:,,,/assets/layout/veigar-k643-layout.json", UriKind.Absolute);
        var resource = Application.GetResourceStream(layoutUri);
        if (resource is null) throw new InvalidOperationException("Keyboard layout resource was not found.");
        using Stream stream = resource.Stream;
        KeyboardLayoutConfig? layout = JsonSerializer.Deserialize<KeyboardLayoutConfig>(stream, LayoutJsonOptions);
        if (layout is null) throw new InvalidOperationException("Keyboard layout resource is empty or invalid.");

        foreach (KeyboardKeyConfig keyConfig in layout.Keys)
        foreach (KeyboardKeyArea area in keyConfig.Areas)
        {
            if (area.Width <= 0 || area.Height <= 0) continue;
            AddKeyVisuals(keyConfig.Key, area.X, area.Y, area.Width, area.Height);
        }

        KeyHitboxCanvas.PreviewMouseLeftButtonDown += Keyboard_MouseLeftButtonDown;
        KeyHitboxCanvas.PreviewMouseMove += Keyboard_MouseMove;
        KeyHitboxCanvas.PreviewMouseLeftButtonUp += Keyboard_MouseLeftButtonUp;
    }

    private void AddKeyVisuals(string keyName, double left, double top, double width, double height)
    {
        if (!_keyGlows.TryGetValue(keyName, out List<Border>? glows))
        {
            glows = new List<Border>();
            _keyGlows.Add(keyName, glows);
            _keyBounds.Add(keyName, new List<Rect>());
        }

        Border glow = new()
        {
            Width = width, Height = height, Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(AppTheme.Radii.Small), Opacity = 0, IsHitTestVisible = false
        };
        Canvas.SetLeft(glow, left);
        Canvas.SetTop(glow, top);
        KeyGlowCanvas.Children.Add(glow);
        _keyGlows[keyName].Add(glow);

        const double hitboxScale = 1.08;
        double hitboxWidth = width * hitboxScale;
        double hitboxHeight = height * hitboxScale;
        double hitboxLeft = left - (hitboxWidth - width) / 2;
        double hitboxTop = top - (hitboxHeight - height) / 2;
        _keyBounds[keyName].Add(new Rect(hitboxLeft, hitboxTop, hitboxWidth, hitboxHeight));
        AddPhysicalInputKeyOverlay(keyName, left, top, width, height);

        Border hitbox = new()
        {
            Width = hitboxWidth, Height = hitboxHeight, Tag = keyName,
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(AppTheme.Radii.Micro),
            Cursor = Cursors.Hand, Focusable = false
        };
        Canvas.SetLeft(hitbox, hitboxLeft);
        Canvas.SetTop(hitbox, hitboxTop);
        KeyHitboxCanvas.Children.Add(hitbox);
    }

    private void BuildToolbar()
{
    ToolbarHost.Children.Clear();
    _toolButtons.Clear();
    AddToolButton(ToolbarHost, "\uE70F", "Кисть (B)", EditorTool.Brush);
    AddToolButton(ToolbarHost, "💧︎", "Заливка (G)", EditorTool.Fill);
    AddToolButton(ToolbarHost, "⌖", "Выделение (V)", EditorTool.Select);
    AddToolButton(ToolbarHost, "\uE75C", "Ластик (E)", EditorTool.Eraser);
    AddToolButton(ToolbarHost, "\uE76D", "Пипетка (I)", EditorTool.Eyedropper);
    ToolbarHost.Children.Add(new Border
    {
        Width = 24, Height = 1, Margin = new Thickness(0, 5, 0, 5),
        Background = BrushFrom(AppTheme.Colors.Separator)
    });
    AddToolButton(ToolbarHost, "⌨", "Физический ввод Veigar K643", EditorTool.ExperimentalInput);
}

    private void AddToolButton(Panel host, string glyph, string tooltip, EditorTool tool)
{
    ToggleButton button = new()
    {
        Content = new TextBlock
        {
            Text = glyph,
            Tag = "Icon",
            FontFamily = IconFontFor(glyph),
            FontSize = 17,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        },
        Tag = tool,
        Margin = new Thickness(0, 2, 0, 2),
        Padding = new Thickness(0),
        ToolTip = tooltip,
        Style = (Style)FindResource("Focus.RailButton"),
        Cursor = Cursors.Hand,
        Focusable = false
    };
    button.Click += (_, _) => SetActiveTool(tool);
    _toolButtons.Add(button);
    host.Children.Add(button);
}

    // Visual construction delegated to Presentation/ControlFactory.cs.
    private static FontFamily IconFontFor(string glyph) =>
        Presentation.ControlFactory.IconFontFor(glyph);

    private static Button CreateToolbarButton(string glyph, string tooltip, Action action) =>
        Presentation.ControlFactory.CreateToolbarButton(glyph, tooltip, action);

    private void BuildToolsPanel()
    {
        _inspectorViewModel = new InspectorViewModel(
            pickRecent: SetCurrentColor,
            rowMenu: ShowGroupContextMenu,
            createGroup: () => ShowGroupEditor(null),
            undo: Undo,
            redo: Redo,
            clearSelection: () =>
            {
                _selectedKeys.Clear();
                RenderSelection();
                ToolStatusText.Text = "Выделение снято.";
            });
        _inspectorViewModel.HexTextCommitted = ApplyHexColorInput;
        InspectorView.DataContext = _inspectorViewModel;

        Grid paletteGrid = new()
        {
            Width = 230,
            Height = 132,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        paletteGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        paletteGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        paletteGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });

        _colorField = new Canvas
        {
            Width = 200,
            Height = 132,
            Background = Brushes.Transparent,
            ClipToBounds = true,
            Clip = new RectangleGeometry(new Rect(0, 0, 200, 132), 11, 11)
        };
        Rectangle hue = new()
        {
            Width = 200,
            Height = 132,
            Fill = new SolidColorBrush(HsvToColor(_selectedHue, 1, 1))
        };
        Rectangle saturation = new()
        {
            Width = 200,
            Height = 132,
            Fill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Colors.White, 0),
                    new GradientStop(Color.FromArgb(0, 255, 255, 255), 1)
                }
            }
        };
        Rectangle value = new()
        {
            Width = 200,
            Height = 132,
            Fill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(0, 0, 0, 0), 0),
                    new GradientStop(Colors.Black, 1)
                }
            }
        };
        _colorField.Children.Add(hue);
        _colorField.Children.Add(saturation);
        _colorField.Children.Add(value);

        _colorThumb = new Ellipse
        {
            Width = 14,
            Height = 14,
            Stroke = Brushes.White,
            StrokeThickness = 2,
            Fill = Brushes.Transparent,
            IsHitTestVisible = false,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 4,
                ShadowDepth = 0,
                Opacity = 0.85,
                Color = Colors.Black
            }
        };
        _colorField.Children.Add(_colorThumb);
        _colorField.MouseLeftButtonDown += ColorField_MouseDown;
        _colorField.MouseMove += ColorField_MouseMove;
        _colorField.MouseLeftButtonUp += ColorField_MouseUp;
        Grid.SetColumn(_colorField, 0);
        paletteGrid.Children.Add(_colorField);

        _hueBar = new Canvas
        {
            Width = 20,
            Height = 132,
            Background = Brushes.Transparent,
            ClipToBounds = true,
            Clip = new RectangleGeometry(new Rect(0, 0, 20, 132), 9, 9),
            ToolTip = "Оттенок"
        };
        Rectangle hueSpectrum = new()
        {
            Width = 20,
            Height = 132,
            Fill = CreateHueSpectrumBrush(),
            IsHitTestVisible = false
        };
        _hueThumb = new Border
        {
            Width = 22,
            Height = 8,
            Background = new SolidColorBrush(Color.FromRgb(244, 245, 248)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(89, 97, 112)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            IsHitTestVisible = false,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 3,
                ShadowDepth = 0,
                Opacity = 0.55,
                Color = Colors.Black
            }
        };
        _hueBar.Children.Add(hueSpectrum);
        _hueBar.Children.Add(_hueThumb);
        _hueBar.MouseLeftButtonDown += HueBar_MouseDown;
        _hueBar.MouseMove += HueBar_MouseMove;
        _hueBar.MouseLeftButtonUp += HueBar_MouseUp;
        Grid.SetColumn(_hueBar, 2);
        paletteGrid.Children.Add(_hueBar);

        _inspectorViewModel.ColorPickerContent = paletteGrid;
        GroupsItemsControl.AllowDrop = true;
        GroupsItemsControl.PreviewMouseLeftButtonDown += GroupsList_PreviewMouseLeftButtonDown;
        GroupsItemsControl.PreviewMouseLeftButtonUp += GroupsList_PreviewMouseLeftButtonUp;
        GroupsItemsControl.PreviewMouseMove += GroupsList_PreviewMouseMove;
        GroupsItemsControl.DragOver += GroupsList_DragOver;
        GroupsItemsControl.Drop += GroupsList_Drop;

        SetCurrentColor(_currentColor);
        _inspectorViewModel.SetRecentColors(_recentColors);
        RefreshInspectorGroups();
    }

    private void ClearHighlighting()
    {
        if (_keyColors.Count == 0)
        {
            ToolStatusText.Text = "Подсветка уже очищена.";
            return;
        }

        PushUndoSnapshot();
        _keyColors.Clear();
        foreach (string key in _keyGlows.Keys)
            UpdateKeyVisual(key);

        ScheduleHardwareFrame();
        ScheduleProfileSave();
        ToolStatusText.Text = "Подсветка очищена.";
    }

    private static Button CreatePanelButton(string text) =>
        Presentation.ControlFactory.CreatePanelButton(text);

    private static Brush BrushFrom(string color) => Presentation.AppTheme.Brush(color);

    private void SetActiveTool(EditorTool tool)
{
    if (_isGroupRemapping || _remappingGroup is not null)
        ShowGroupsManager();

    if (_activeTool == EditorTool.ExperimentalInput && tool != EditorTool.ExperimentalInput)
        StopPhysicalKeyboardCapture();

    _activeTool = tool;
    foreach (ToggleButton button in _toolButtons)
        button.IsChecked = button.Tag is EditorTool candidate && candidate == tool;

    if (_inspectorViewModel is not null)
    {
        _inspectorViewModel.ToolTitle = tool switch
        {
            EditorTool.Brush => "КИСТЬ",
            EditorTool.Fill => "ЗАЛИВКА",
            EditorTool.Select => "ВЫДЕЛЕНИЕ",
            EditorTool.Eraser => "ЛАСТИК",
            EditorTool.Eyedropper => "ПИПЕТКА",
            EditorTool.ExperimentalInput => "ФИЗИЧЕСКИЙ ВВОД",
            _ => "ИНСТРУМЕНТ"
        };
        _inspectorViewModel.ToolEyebrow = "Инструмент";
    }

    ToolStatusText.Text = tool switch
    {
        EditorTool.Brush => "Режим: кисть  Клик или протяжка по клавишам — закрасить",
        EditorTool.Fill => "Режим: заливка  Клик по клавише — применить цвет",
        EditorTool.Select => "Режим: выделение  Клик или рамка — выбрать клавиши",
        EditorTool.Eraser => "Режим: ластик  Клик или протяжка — стереть цвет",
        EditorTool.ExperimentalInput => "Режим: физический ввод  Нажмите клавишу на Veigar K643",
        _ => "Режим: пипетка  Клик по клавише — взять цвет"
    };

    if (tool == EditorTool.ExperimentalInput)
        StartPhysicalKeyboardCapture();

    SetToolsPanelOpen(true);
}

    private void Keyboard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // This tool is driven only by physical keyboard events; mouse clicks must not select or paint keys.
        if (_activeTool == EditorTool.ExperimentalInput)
        {
            e.Handled = true;
            return;
        }
        // Recover from a stale remapping flag if its editor panel was removed unexpectedly.
        if (_isGroupRemapping && !IsGroupRemappingSessionActive) ShowGroupsManager();
        Point point = e.GetPosition(KeyHitboxCanvas);
        _isPointerDown = true;
        _strokeUndoPushed = false;
        _dragStart = point;
        _shiftAtStart = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        _lastPaintedKey = null;
        Mouse.Capture(KeyHitboxCanvas, CaptureMode.Element);

        string? key = FindKeyAt(point);
        if (IsGroupRemappingSessionActive)
        {
            if (key is not null)
            {
                if (!_selectedKeys.Add(key)) _selectedKeys.Remove(key);
                RenderSelection();
                UpdateGroupEditorKeyCount();
                ToolStatusText.Text = _remappingGroup is null
                    ? $"Новая группа: {_selectedKeys.Count} клавиш."
                    : $"Переназначение «{_remappingGroup.Name}»: {_selectedKeys.Count} клавиш.";
            }
        }
        else if (_activeTool == EditorTool.Eyedropper)
        {
            if (key is not null && _keyColors.TryGetValue(key, out Color sampled)) { SetCurrentColor(sampled); ToolStatusText.Text=$"Цвет взят с клавиши {key}."; }
            else ToolStatusText.Text="На этой клавише нет назначенного цвета.";
        }
        else if (_activeTool == EditorTool.Brush) PaintKey(key, _currentColor);
        else if (_activeTool == EditorTool.Eraser) EraseKey(key);
        else if (_activeTool == EditorTool.Fill) ApplyFill(FindKeyAt(point));
        else
        {
            _isMarquee = false;
            if (!_shiftAtStart || key is null)
            {
                _selectedKeys.Clear();
                if (key is not null)
                {
                    EditorGroup? group = GetPriorityGroupForKey(key);
                    if (group is null) _selectedKeys.Add(key);
                    else _selectedKeys.UnionWith(group.Keys);
                }
                RenderSelection();
            }
        }
        e.Handled = true;
    }

    private void Keyboard_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPointerDown) return;
        if (IsGroupRemappingSessionActive) return;
        Point point = e.GetPosition(KeyHitboxCanvas);
        if (_activeTool == EditorTool.Brush)
        {
            PaintKey(FindKeyAt(point), _currentColor);
        }
        else if (_activeTool == EditorTool.Eraser)
        {
            EraseKey(FindKeyAt(point));
        }
        else if (_activeTool == EditorTool.Select)
        {
            if (!_isMarquee && (Math.Abs(point.X - _dragStart.X) > 5 || Math.Abs(point.Y - _dragStart.Y) > 5))
            {
                _isMarquee = true;
                _marquee = new Rectangle { Stroke = BrushFrom(AppTheme.Colors.SelectionAccent), StrokeThickness = 1, Fill = new SolidColorBrush(Color.FromArgb(35,100,145,255)), IsHitTestVisible = false };
                SelectionOverlayCanvas.Children.Add(_marquee);
            }
            if (_isMarquee && _marquee is not null)
            {
                double x = Math.Min(point.X, _dragStart.X), y = Math.Min(point.Y, _dragStart.Y);
                _marquee.Width = Math.Abs(point.X - _dragStart.X);
                _marquee.Height = Math.Abs(point.Y - _dragStart.Y);
                Canvas.SetLeft(_marquee, x);
                Canvas.SetTop(_marquee, y);
            }
        }
    }

    private void Keyboard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPointerDown) return;
        Point point = e.GetPosition(KeyHitboxCanvas);
        if (IsGroupRemappingSessionActive) { _isPointerDown=false; _lastPaintedKey=null; _strokeUndoPushed=false; Mouse.Capture(null); e.Handled=true; return; }
        if (_activeTool == EditorTool.Select)
        {
            if (_isMarquee)
            {
                Rect area = new(_dragStart, point);
                if (area.Width < 1) area.Inflate(1, 0);
                if (area.Height < 1) area.Inflate(0, 1);
                if (!_shiftAtStart) _selectedKeys.Clear();
                foreach (KeyValuePair<string, List<Rect>> entry in _keyBounds)
                    if (entry.Value.Any(bounds => area.IntersectsWith(bounds)))
                    {
                        if (_shiftAtStart && !_selectedKeys.Add(entry.Key)) _selectedKeys.Remove(entry.Key);
                        else if (!_shiftAtStart) _selectedKeys.Add(entry.Key);
                    }
            }
            else
            {
                string? key = FindKeyAt(_dragStart);
                if (key is not null && _shiftAtStart)
                {
                    EditorGroup? group = GetPriorityGroupForKey(key);
                    IEnumerable<string> targets = group?.Keys ?? new HashSet<string>(new[] { key }, StringComparer.Ordinal);
                    bool remove = targets.All(_selectedKeys.Contains);
                    foreach (string target in targets)
                    {
                        if (remove) _selectedKeys.Remove(target);
                        else _selectedKeys.Add(target);
                    }
                }
            }
            RenderSelection();
        }
        _isPointerDown = false;
        _isMarquee = false;
        _lastPaintedKey = null;
        _strokeUndoPushed = false;
        if (_marquee is not null) SelectionOverlayCanvas.Children.Remove(_marquee);
        _marquee = null;
        Mouse.Capture(null);
        e.Handled = true;
    }

    private void PaintKey(string? key, Color color)
    {
        if (key is null || key == _lastPaintedKey) return;
        _lastPaintedKey = key;
        if (!_keyColors.TryGetValue(key, out Color oldColor) || oldColor != color)
        {
            PushStrokeUndoSnapshot();
            AddRecentColor(color);
            _keyColors[key] = color;
        }
        else return;
        UpdateKeyVisual(key);
        ScheduleHardwareFrame();
        ScheduleProfileSave();
    }

    private void EraseKey(string? key)
    {
        if (key is null || key == _lastPaintedKey) return;
        _lastPaintedKey = key;
        if (!_keyColors.ContainsKey(key)) return;
        PushStrokeUndoSnapshot();
        _keyColors.Remove(key);
        UpdateKeyVisual(key);
        ScheduleHardwareFrame();
        ScheduleProfileSave();
    }

    private void UpdateKeyVisual(string key)
    {
        if (!_keyGlows.TryGetValue(key, out List<Border>? glows)) return;
        bool hasColor = _keyColors.TryGetValue(key, out Color color);
        foreach (Border glow in glows)
        {
            glow.Background = hasColor ? CreateRgbGlow(color) : Brushes.Transparent;
            glow.Opacity = hasColor ? 1 : 0;
        }
    }

    private static RadialGradientBrush CreateRgbGlow(Color color)
    {
        RadialGradientBrush brush = new()
        {
            Center = new Point(0.5,0.5), GradientOrigin = new Point(0.5,0.5),
            RadiusX = 0.9, RadiusY = 0.9
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(235,color.R,color.G,color.B),0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(165,color.R,color.G,color.B),0.55));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0,color.R,color.G,color.B),1));
        brush.Freeze();
        return brush;
    }

    private void ApplyFill(string? clickedKey)
    {
        HashSet<string> groupedKeys = _groups.SelectMany(group => group.Keys).ToHashSet(StringComparer.Ordinal);
        EditorGroup? clickedGroup = clickedKey is null ? null : _groups.FirstOrDefault(group => group.Keys.Contains(clickedKey));
        IEnumerable<string> targets;
        if (clickedGroup is not null)
            targets = clickedGroup.Keys;
        else if (_selectedKeys.Count > 0 && clickedKey is not null && _selectedKeys.Contains(clickedKey))
            targets = _selectedKeys;
        else if (groupedKeys.Count > 0 || _selectedKeys.Count > 0)
        {
            HashSet<string> excluded = new(groupedKeys, StringComparer.Ordinal);
            excluded.UnionWith(_selectedKeys);
            targets = _keyGlows.Keys.Where(key => !excluded.Contains(key));
        }
        else
            targets = _keyGlows.Keys;

        string[] targetArray = targets.Distinct(StringComparer.Ordinal).ToArray();
        if (targetArray.Length == 0 || targetArray.All(key => _keyColors.TryGetValue(key, out Color existing) && existing == _currentColor)) return;
        PushUndoSnapshot();
        AddRecentColor(_currentColor);
        foreach (string key in targetArray)
        {
            _keyColors[key] = _currentColor;
            UpdateKeyVisual(key);
        }
        ScheduleHardwareFrame();
        ScheduleProfileSave();
    }

    private void PushStrokeUndoSnapshot()
    {
        if (_strokeUndoPushed) return;
        PushUndoSnapshot();
        _strokeUndoPushed = true;
    }

    private void PushUndoSnapshot()
    {
        _undoHistory.Push(CaptureSnapshot());
        if (_undoHistory.Count > HistoryLimit)
        {
            EditorSnapshot[] keep = _undoHistory.Take(HistoryLimit).Reverse().ToArray();
            _undoHistory.Clear();
            foreach (EditorSnapshot snapshot in keep) _undoHistory.Push(snapshot);
        }
        _redoHistory.Clear();
    }

    private EditorSnapshot CaptureSnapshot() => new()
    {
        KeyColors = new Dictionary<string, Color>(_keyColors, StringComparer.Ordinal),
        Groups = _groups.Select(g => new EditorGroupData { Name = g.Name, ColorHex = g.ColorHex, State = g.State, Keys = g.Keys.ToList() }).ToList()
    };

    private void RestoreSnapshot(EditorSnapshot snapshot)
    {
        _keyColors.Clear();
        foreach (var pair in snapshot.KeyColors) _keyColors[pair.Key] = pair.Value;
        _groups.Clear();
        foreach (EditorGroupData g in snapshot.Groups)
            _groups.Add(new EditorGroup { Name = g.Name, ColorHex = g.ColorHex, State = g.State, Keys = new HashSet<string>(g.Keys, StringComparer.Ordinal) });
        foreach (string key in _keyGlows.Keys) UpdateKeyVisual(key);
        RenderSelection();
        ScheduleHardwareFrame();
        ScheduleProfileSave();
        ShowGroupsManager();
    }

    private void Undo()
    {
        if (_undoHistory.Count == 0) return;
        _redoHistory.Push(CaptureSnapshot());
        RestoreSnapshot(_undoHistory.Pop());
    }

    private void Redo()
    {
        if (_redoHistory.Count == 0) return;
        _undoHistory.Push(CaptureSnapshot());
        RestoreSnapshot(_redoHistory.Pop());
    }

    private void ScheduleHardwareFrame(bool force = false)
    {
        _forceHardwareFrameOnNextTick |= force;
        _hardwareUpdateTimer.Stop();
        _hardwareUpdateTimer.Start();
    }

    private async Task<bool> SendHardwareFrameAsync(bool force = false)
    {
        Dictionary<string, Color> frame = new(_keyColors, StringComparer.Ordinal);
        string signature = string.Join("|", frame.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{pair.Key}:{pair.Value.R:X2}{pair.Value.G:X2}{pair.Value.B:X2}"));
        if (!force && string.Equals(signature, _lastHardwareFrameSignature, StringComparison.Ordinal)) return true;
        try
        {
            await VeigarK643HidController.SendColorsAsync(frame);
            _lastHardwareFrameSignature = signature;
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Veigar K643 HID: " + ex.Message);
            if (!_continueReconnectAttempts)
                ToolStatusText.Text = "Не удалось применить подсветку: " + ex.Message;
            return false;
        }
    }

    private string? FindKeyAt(Point point)
    {
        foreach (KeyValuePair<string, List<Rect>> entry in _keyBounds)
            if (entry.Value.Any(rect => rect.Contains(point))) return entry.Key;
        return null;
    }

    private void RenderSelection()
    {
        SelectionOverlayCanvas.Children.Clear();
        // Draw lower-priority groups first so the highest-priority group remains visible on overlaps.
        for (int i = _groups.Count - 1; i >= 0; i--)
            AddOutline(_groups[i].Keys, _groups[i].ColorHex, 1.4, 30);
        if (_selectedKeys.Count > 0)
            AddOutline(_selectedKeys, AppTheme.Colors.SelectionAccent, 1.6, 24);
        if (_inspectorViewModel is not null)
            _inspectorViewModel.HasSelection = _selectedKeys.Count > 0;
        UpdateGroupEditorKeyCount();
    }

    private EditorGroup? GetPriorityGroupForKey(string key) =>
        _groups.FirstOrDefault(group => group.Keys.Contains(key));

    private void AddOutline(IEnumerable<string> keys, string stroke, double thickness, byte fillAlpha)
    {
        Geometry? combined = null;
        foreach (string key in keys)
        {
            if (!_keyBounds.TryGetValue(key, out List<Rect>? bounds)) continue;
            foreach (Rect rect in bounds)
            {
                Rect expanded = rect;
                expanded.Inflate(2.2, 2.2);
                Geometry next = new RectangleGeometry(expanded, 4, 4);
                combined = combined is null ? next : Geometry.Combine(combined, next, GeometryCombineMode.Union, null);
            }
        }
        if (combined is null) return;
        Color outlineColor = ((SolidColorBrush)BrushFrom(stroke)).Color;
        System.Windows.Shapes.Path outline = new()
        {
            Data = combined,
            Stroke = new SolidColorBrush(outlineColor),
            StrokeThickness = thickness,
            Fill = new SolidColorBrush(Color.FromArgb(fillAlpha, outlineColor.R, outlineColor.G, outlineColor.B)),
            IsHitTestVisible = false
        };
        SelectionOverlayCanvas.Children.Add(outline);
    }


    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (ModalOverlay.Visibility == Visibility.Visible) CloseModal();
            else if (_activeTool == EditorTool.ExperimentalInput) { e.Handled = true; return; }
            else if (_isGroupRemapping) ShowGroupsManager();
            else { _selectedKeys.Clear(); RenderSelection(); }
            e.Handled = true;
            return;
        }
        if (ModalOverlay.Visibility == Visibility.Visible) return;
        if (_activeTool == EditorTool.ExperimentalInput) return;
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Z) { Undo(); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Y) { Redo(); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.None)
        {
            if (e.Key == Key.B) SetActiveTool(EditorTool.Brush);
            else if (e.Key == Key.G) SetActiveTool(EditorTool.Fill);
            else if (e.Key == Key.V) SetActiveTool(EditorTool.Select);
            else if (e.Key == Key.E) SetActiveTool(EditorTool.Eraser);
        }
    }

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        DisableRoundedCorners();
        HwndSource? source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        source?.AddHook(WindowMessageHook);
        RegisterHidNotifications();
        InitializePhysicalInputMonitoring();
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmInput && _rawInputRegistered)
            return HandlePhysicalRawInput(hwnd, wParam, lParam, ref handled);
        if (message == WmInputDeviceChange && _rawInputRegistered)
        {
            HandlePhysicalInputDeviceChange(wParam, lParam);
            handled = true;
            return IntPtr.Zero;
        }
        if (message == 0x0219)
        {
            uint deviceChange = unchecked((uint)wParam.ToInt64());
            if (deviceChange == 0x8000 && IsVeigarDeviceBroadcast(lParam))
                BeginHardwareReconnect();
        }
        return IntPtr.Zero;
    }

    private static bool IsVeigarDeviceBroadcast(IntPtr notification)
    {
        if (notification == IntPtr.Zero) return false;
        // DEV_BROADCAST_DEVICEINTERFACE: dbch_devicetype is at offset 4;
        // the Unicode device path starts immediately after the fixed header.
        if (Marshal.ReadInt32(notification, sizeof(int)) != 5) return false;
        int nameOffset = Marshal.OffsetOf<DeviceBroadcastInterface>(nameof(DeviceBroadcastInterface.Name)).ToInt32();
        string devicePath = Marshal.PtrToStringUni(IntPtr.Add(notification, nameOffset)) ?? string.Empty;
        return devicePath.Contains("VID_258A", StringComparison.OrdinalIgnoreCase) &&
               devicePath.Contains("PID_0049", StringComparison.OrdinalIgnoreCase);
    }

    private void RegisterHidNotifications()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        DeviceBroadcastInterface filter = new()
        {
            Size = Marshal.SizeOf<DeviceBroadcastInterface>(),
            DeviceType = 5,
            ClassGuid = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030")
        };
        IntPtr memory = Marshal.AllocHGlobal(filter.Size);
        try
        {
            Marshal.StructureToPtr(filter, memory, false);
            _deviceNotification = RegisterDeviceNotification(hwnd, memory, 0);
        }
        finally { Marshal.FreeHGlobal(memory); }
    }
}
