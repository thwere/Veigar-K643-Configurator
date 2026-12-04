using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Veigar.Renderer.Core;

namespace VeigarK643.Shell.Views;

public partial class AdvancedWorkspaceView : UserControl
{
    private const double TimelineDurationSeconds = 10.0;
    private readonly ObservableCollection<LayerEditorItem> _layers = new();
    private readonly Dictionary<LayerEditorItem, Canvas> _trackCanvases = new();
    private readonly DispatcherTimer _playbackTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(33)
    };
    private DateTime _lastPlaybackTick;
    private bool _updatingInspector;
    private bool _isPlaying;

    public event EventHandler? ReturnToSimpleRequested;

    public AdvancedWorkspaceView()
    {
        InitializeComponent();

        LayerList.ItemsSource = _layers;
        _layers.CollectionChanged += (_, _) => RebuildTimelineTracks();

        _layers.Add(new LayerEditorItem(1, "Основная подсветка", "Вся клавиатура", "#FF536FCB"));
        _layers.Add(new LayerEditorItem(2, "Слой Numpad", "Выбранная область", "#FFB36DE8"));
        LayerList.SelectedIndex = 0;

        _playbackTimer.Tick += PlaybackTimer_Tick;
        Loaded += (_, _) => RebuildTimelineTracks();
        Unloaded += (_, _) => StopPlayback();
        BuildKeyboardPreview();
    }

    private void ReturnToSimple_Click(object sender, RoutedEventArgs e) =>
        ReturnToSimpleRequested?.Invoke(this, EventArgs.Empty);

    private void AddLayer_Click(object sender, RoutedEventArgs e)
    {
        int nextIndex = _layers.Count == 0 ? 1 : _layers.Max(layer => layer.Index) + 1;
        LayerEditorItem item = new(nextIndex, $"Новый слой {nextIndex}", "Пустой слой", "#FF4EA7A1");
        _layers.Add(item);
        LayerList.SelectedItem = item;
        AddKeyframeToLayer(item, PlayheadSlider.Value);
    }

    private void DuplicateLayer_Click(object sender, RoutedEventArgs e)
    {
        if (LayerList.SelectedItem is not LayerEditorItem selected)
            return;

        int nextIndex = _layers.Max(layer => layer.Index) + 1;
        LayerEditorItem copy = selected.Clone(nextIndex);
        copy.Name += " — копия";
        _layers.Add(copy);
        LayerList.SelectedItem = copy;
    }

    private void DeleteLayer_Click(object sender, RoutedEventArgs e)
    {
        if (LayerList.SelectedItem is not LayerEditorItem selected || _layers.Count <= 1)
            return;

        int oldIndex = LayerList.SelectedIndex;
        _layers.Remove(selected);
        LayerList.SelectedIndex = Math.Clamp(oldIndex, 0, _layers.Count - 1);
    }

    private void LayerList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LayerList.SelectedItem is not LayerEditorItem selected)
        {
            SelectedLayerName.Text = "Слой не выбран";
            LayerPriorityText.Text = "Приоритет: —";
            return;
        }

        _updatingInspector = true;
        SelectedLayerName.Text = selected.Name;
        LayerPriorityText.Text = $"Приоритет: {selected.Index}";
        OpacitySlider.Value = selected.Opacity;
        OpacityValueText.Text = $"{selected.Opacity:P0}";
        BlendModeSelector.SelectedIndex = selected.BlendMode switch
        {
            LayerBlendMode.Replace => 0,
            LayerBlendMode.Blend => 1,
            LayerBlendMode.PriorityOverlay => 2,
            _ => 0
        };
        _updatingInspector = false;
    }

    private void BlendModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingInspector || LayerList.SelectedItem is not LayerEditorItem selected ||
            BlendModeSelector.SelectedItem is not ComboBoxItem item ||
            !Enum.TryParse(item.Tag?.ToString(), out LayerBlendMode mode))
            return;

        selected.BlendMode = mode;
        RebuildTimelineTracks();
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (OpacityValueText is null)
            return;

        OpacityValueText.Text = $"{OpacitySlider.Value:P0}";
        if (!_updatingInspector && LayerList.SelectedItem is LayerEditorItem selected)
            selected.Opacity = OpacitySlider.Value;
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (_isPlaying)
        {
            StopPlayback();
            return;
        }

        _isPlaying = true;
        PlayButton.Content = "Ⅱ";
        _lastPlaybackTick = DateTime.UtcNow;
        _playbackTimer.Start();
    }

    private void StopPlayback_Click(object sender, RoutedEventArgs e)
    {
        StopPlayback();
        PlayheadSlider.Value = 0;
    }

    private void StopPlayback()
    {
        _isPlaying = false;
        _playbackTimer.Stop();
        if (PlayButton is not null)
            PlayButton.Content = "▶";
    }

    private void PlaybackTimer_Tick(object? sender, EventArgs e)
    {
        DateTime now = DateTime.UtcNow;
        double elapsed = (now - _lastPlaybackTick).TotalSeconds;
        _lastPlaybackTick = now;
        double next = PlayheadSlider.Value + elapsed;

        if (next >= TimelineDurationSeconds)
            next = 0;

        PlayheadSlider.Value = next;
    }

    private void PlayheadSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (CurrentTimeText is null)
            return;

        TimeSpan time = TimeSpan.FromSeconds(PlayheadSlider.Value);
        CurrentTimeText.Text = $"{(int)time.TotalMinutes:00}:{time.Seconds:00}.{time.Milliseconds / 100:0}";
        UpdatePlayheads();
    }

    private void AddKeyframe_Click(object sender, RoutedEventArgs e)
    {
        if (LayerList.SelectedItem is not LayerEditorItem selected)
            return;

        AddKeyframeToLayer(selected, PlayheadSlider.Value);
    }

    private void AddKeyframeToLayer(LayerEditorItem layer, double time)
    {
        if (layer.Keyframes.Any(existing => Math.Abs(existing - time) < 0.04))
            return;

        layer.Keyframes.Add(time);
        RebuildTimelineTracks();
    }

    private void RebuildTimelineTracks()
    {
        if (TimelineTracksPanel is null)
            return;

        TimelineTracksPanel.Children.Clear();
        _trackCanvases.Clear();

        foreach (LayerEditorItem layer in _layers)
        {
            Grid row = new()
            {
                Height = 32,
                Margin = new Thickness(0, 1, 0, 1)
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border label = new()
            {
                Background = new SolidColorBrush(Color.FromRgb(40, 46, 58)),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(9, 0, 7, 0),
                Margin = new Thickness(0, 0, 8, 0)
            };
            TextBlock labelText = new()
            {
                Text = layer.Name,
                Foreground = new SolidColorBrush(Color.FromRgb(190, 199, 215)),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            label.Child = labelText;
            row.Children.Add(label);

            Canvas track = new()
            {
                Height = 30,
                Background = new SolidColorBrush(Color.FromRgb(25, 30, 40)),
                ClipToBounds = true
            };
            Grid.SetColumn(track, 1);
            row.Children.Add(track);
            TimelineTracksPanel.Children.Add(row);
            _trackCanvases[layer] = track;

            track.SizeChanged += (_, _) => RenderTrack(layer, track);
            RenderTrack(layer, track);
        }

        UpdatePlayheads();
    }

    private void RenderTrack(LayerEditorItem layer, Canvas track)
    {
        track.Children.Clear();
        double width = track.ActualWidth;
        if (width <= 0)
            return;

        Border span = new()
        {
            Width = width,
            Height = 4,
            Background = new SolidColorBrush(Color.FromRgb(48, 57, 75)),
            CornerRadius = new CornerRadius(2),
            VerticalAlignment = VerticalAlignment.Center
        };
        Canvas.SetTop(span, 13);
        track.Children.Add(span);

        foreach (double time in layer.Keyframes)
        {
            double x = Math.Clamp(time / TimelineDurationSeconds, 0, 1) * width;
            Ellipse marker = new()
            {
                Width = 8,
                Height = 8,
                Fill = new SolidColorBrush(Color.FromRgb(126, 158, 255)),
                Stroke = new SolidColorBrush(Color.FromRgb(218, 227, 255)),
                StrokeThickness = 1
            };
            Canvas.SetLeft(marker, Math.Clamp(x - 4, 0, Math.Max(0, width - 8)));
            Canvas.SetTop(marker, 11);
            track.Children.Add(marker);
        }

        Line playhead = new()
        {
            X1 = 0,
            X2 = 0,
            Y1 = 0,
            Y2 = 30,
            Stroke = new SolidColorBrush(Color.FromRgb(255, 116, 116)),
            StrokeThickness = 1.5
        };
        track.Children.Add(playhead);
        track.Tag = playhead;
        UpdatePlayhead(track);
    }

    private void UpdatePlayheads()
    {
        foreach (Canvas track in _trackCanvases.Values)
            UpdatePlayhead(track);
    }

    private void UpdatePlayhead(Canvas track)
    {
        if (track.Tag is not Line playhead || track.ActualWidth <= 0)
            return;

        double x = Math.Clamp(PlayheadSlider.Value / TimelineDurationSeconds, 0, 1) * track.ActualWidth;
        playhead.X1 = x;
        playhead.X2 = x;
    }

    private void BuildKeyboardPreview()
    {
        Uri layoutUri = new("pack://application:,,,/assets/layout/veigar-k643-layout.json", UriKind.Absolute);
        var resource = Application.GetResourceStream(layoutUri);
        if (resource is null)
            return;

        using Stream stream = resource.Stream;
        using JsonDocument document = JsonDocument.Parse(stream);
        if (!document.RootElement.TryGetProperty("Keys", out JsonElement keys) ||
            keys.ValueKind != JsonValueKind.Array)
            return;

        HashSet<string> highlighted = new(StringComparer.Ordinal)
        {
            "W", "A", "S", "D", "NumPad5"
        };

        foreach (JsonElement key in keys.EnumerateArray())
        {
            string keyName = key.TryGetProperty("Key", out JsonElement name)
                ? name.GetString() ?? string.Empty
                : string.Empty;
            if (!key.TryGetProperty("Areas", out JsonElement areas) ||
                areas.ValueKind != JsonValueKind.Array)
                continue;

            foreach (JsonElement area in areas.EnumerateArray())
            {
                double x = area.GetProperty("X").GetDouble();
                double y = area.GetProperty("Y").GetDouble();
                double width = area.GetProperty("Width").GetDouble();
                double height = area.GetProperty("Height").GetDouble();

                Border glow = new()
                {
                    Width = width,
                    Height = height,
                    CornerRadius = new CornerRadius(4),
                    Background = highlighted.Contains(keyName)
                        ? new SolidColorBrush(Color.FromArgb(130, 91, 128, 255))
                        : Brushes.Transparent,
                    BorderBrush = highlighted.Contains(keyName)
                        ? new SolidColorBrush(Color.FromArgb(165, 151, 174, 255))
                        : Brushes.Transparent,
                    BorderThickness = highlighted.Contains(keyName) ? new Thickness(1) : new Thickness(0),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(glow, x);
                Canvas.SetTop(glow, y);
                KeyboardGlowCanvas.Children.Add(glow);
            }
        }
    }

    private sealed class LayerEditorItem
    {
        public LayerEditorItem(int index, string name, string description, string accentHex)
        {
            Index = index;
            Name = name;
            Description = description;
            AccentBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(accentHex));
            StatusBrush = new SolidColorBrush(Color.FromRgb(111, 190, 151));
        }

        public int Index { get; }

        public string IndexLabel => Index.ToString("00", CultureInfo.InvariantCulture);

        public string Name { get; set; }

        public string Description { get; }

        public Brush AccentBrush { get; }

        public Brush StatusBrush { get; }

        public LayerBlendMode BlendMode { get; set; } = LayerBlendMode.PriorityOverlay;

        public double Opacity { get; set; } = 1.0;

        public List<double> Keyframes { get; } = new();

        public LayerEditorItem Clone(int index)
        {
            LayerEditorItem clone = new(index, Name, Description, "#FF4EA7A1")
            {
                BlendMode = BlendMode,
                Opacity = Opacity
            };
            clone.Keyframes.AddRange(Keyframes);
            return clone;
        }
    }
}
