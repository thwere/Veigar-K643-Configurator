using Microsoft.Win32;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Veigar.Renderer.Core;
using Veigar.Renderer.Workbench.Controls;

namespace Veigar.Renderer.Workbench;

public partial class MainWindow : Window
{
    private const int PreviewWidth = 960;
    private const int PreviewHeight = 540;

    private static readonly string[] QuickColors =
    [
        "#E85D5D", "#FFA94D", "#FFD166", "#65C18C", "#4DB6AC",
        "#5B9BFF", "#9B7BFF", "#E879B9", "#B8BEC9"
    ];

    private readonly PixelFrame _frame = new(PreviewWidth, PreviewHeight);
    private readonly DispatcherTimer _renderTimer = new();
    private readonly Stopwatch _elapsed = Stopwatch.StartNew();
    private readonly Stopwatch _fpsWindow = Stopwatch.StartNew();

    private WriteableBitmap _previewBitmap = null!;
    private IFrameSource _source = new SolidColorFrameSource(new RendererColor(36, 54, 75));
    private PixelFrame? _loadedImage;

    private RendererColor _solidColor = new(36, 54, 75);
    private RendererColor _gradientStartColor = new(0, 168, 255);
    private RendererColor _gradientEndColor = new(180, 82, 255);

    private int _targetFps = 30;
    private int _framesInWindow;
    private bool _previewRunning = true;
    private bool _fullMode;
    private bool _editingGradientStart = true;
    private bool _initializing;
    private long _lastDiagnosticsUpdateTimestamp;
    private double _lastSourceRenderMilliseconds;
    private double _lastBitmapUploadMilliseconds;
    private double _lastTotalRenderMilliseconds;

    public MainWindow()
    {
        InitializeComponent();
        _initializing = true;

        _previewBitmap = new WriteableBitmap(
            PreviewWidth,
            PreviewHeight,
            96,
            96,
            PixelFormats.Bgra32,
            null);
        PreviewImage.Source = _previewBitmap;
        OriginalPreviewImage.Source = _previewBitmap;

        ColorPicker.SelectedColorChanged += ColorPicker_SelectedColorChanged;

        ColorPicker.SelectedColor = ToMediaColor(_solidColor);
        GradientDirectionSelector.SelectedIndex = 0;
        ImageScaleModeSelector.SelectedIndex = 0;
        PreviewScaleSelector.SelectedIndex = 0;
        TargetFpsSelector.SelectedIndex = 1;

        BuildQuickColors();

        SourceSelector.SelectedIndex = 0;
        _initializing = false;

        _renderTimer.Tick += RenderTimer_Tick;
        UpdateTimerInterval();

        // All initial sources are static. Render once and leave the UI thread idle.
        RenderFrame(forceDiagnostics: true);
        UpdateSourceSummary(_source.DisplayName);
        UpdateRenderTimerState();

        AppendLog("Renderer Workbench initialized.");
        AppendLog("Static sources are rendered on change; no continuous frame loop is running.");
        AppendLog("Preview-only mode. HID output is not available.");
        SetStatus("Готово.");
        SetFullMode(false, resizeWindow: false);
    }

    private void BuildQuickColors()
    {
        foreach (string hex in QuickColors)
        {
            if (!RendererColor.TryParseHex(hex, out RendererColor rendererColor))
                continue;

            Color color = ToMediaColor(rendererColor);
            var swatch = new Button
            {
                Width = 22,
                Height = 22,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 5, 5),
                Background = new SolidColorBrush(color),
                BorderBrush = new SolidColorBrush(Color.FromRgb(125, 125, 125)),
                BorderThickness = new Thickness(1),
                ToolTip = hex,
                MinHeight = 22
            };
            swatch.Click += (_, _) => ColorPicker.SelectedColor = color;
            QuickColorsPanel.Children.Add(swatch);
        }
    }

    private void SourceSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || SourceSelector.SelectedItem is not ComboBoxItem item || item.Tag is not string sourceTag)
            return;

        bool isSolid = sourceTag == "Solid";
        bool isGradient = sourceTag == "Gradient";
        bool isImage = sourceTag == "Image";

        GradientStopsPanel.Visibility = isGradient ? Visibility.Visible : Visibility.Collapsed;
        GradientDirectionPanel.Visibility = isGradient ? Visibility.Visible : Visibility.Collapsed;
        ImageSettingsPanel.Visibility = isImage ? Visibility.Visible : Visibility.Collapsed;
        PaletteTitle.Visibility = isImage ? Visibility.Collapsed : Visibility.Visible;
        ColorPicker.Visibility = isImage ? Visibility.Collapsed : Visibility.Visible;
        QuickColorsPanel.Visibility = isImage ? Visibility.Collapsed : Visibility.Visible;

        if (isImage)
        {
            if (_loadedImage is null)
            {
                SetStatus("Выбери изображение.");
                UpdateSourceSummary("Изображение не загружено");
                return;
            }

            ApplyImageSource();
            return;
        }

        PaletteTitle.Text = isGradient
            ? _editingGradientStart ? "Начальный цвет" : "Конечный цвет"
            : "Цвет заливки";

        if (isGradient)
        {
            ColorPicker.SelectedColor = ToMediaColor(_editingGradientStart ? _gradientStartColor : _gradientEndColor);
            UpdateGradientSwatches();
            ApplyGradient(logEvent: true);
        }
        else
        {
            ColorPicker.SelectedColor = ToMediaColor(_solidColor);
            ApplySolid(logEvent: true);
        }

        if (isSolid)
            UpdateSourceSummary("Однотонная заливка");
    }

    private void ColorPicker_SelectedColorChanged(object? sender, EventArgs e)
    {
        if (_initializing)
            return;

        RendererColor color = FromMediaColor(ColorPicker.SelectedColor);

        if (IsGradientSource)
        {
            if (_editingGradientStart)
                _gradientStartColor = color;
            else
                _gradientEndColor = color;

            UpdateGradientSwatches();
            ApplyGradient(logEvent: false);
        }
        else
        {
            _solidColor = color;
            ApplySolid(logEvent: false);
        }
    }

    private bool IsGradientSource =>
        SourceSelector.SelectedItem is ComboBoxItem item &&
        string.Equals(item.Tag as string, "Gradient", StringComparison.Ordinal);

    private void ApplySolid_Click(object sender, RoutedEventArgs e) => ApplySolid(logEvent: true);

    private void ApplySolid(bool logEvent)
    {
        SetSource(new SolidColorFrameSource(_solidColor));

        if (logEvent)
        {
            AppendLog($"Источник: {_source.DisplayName} ({ToMediaColor(_solidColor)}).");
            SetStatus("Цвет заливки применён.");
        }
    }

    private void ApplyGradient_Click(object sender, RoutedEventArgs e) => ApplyGradient(logEvent: true);

    private void ApplyGradient(bool logEvent)
    {
        GradientDirection direction = GradientDirection.Horizontal;
        if (GradientDirectionSelector.SelectedItem is ComboBoxItem directionItem &&
            directionItem.Tag is string directionTag &&
            Enum.TryParse(directionTag, ignoreCase: true, out GradientDirection parsedDirection))
        {
            direction = parsedDirection;
        }

        SetSource(new LinearGradientFrameSource(_gradientStartColor, _gradientEndColor, direction));
        UpdateGradientSwatches();

        if (logEvent)
        {
            AppendLog($"Источник: {_source.DisplayName}.");
            SetStatus("Параметры градиента применены.");
        }
    }

    private void GradientDirectionSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || !IsGradientSource)
            return;

        ApplyGradient(logEvent: true);
    }

    private void GradientStart_Click(object sender, RoutedEventArgs e)
    {
        _editingGradientStart = true;
        PaletteTitle.Text = "Начальный цвет";
        ColorPicker.SelectedColor = ToMediaColor(_gradientStartColor);
        UpdateGradientSwatches();
    }

    private void GradientEnd_Click(object sender, RoutedEventArgs e)
    {
        _editingGradientStart = false;
        PaletteTitle.Text = "Конечный цвет";
        ColorPicker.SelectedColor = ToMediaColor(_gradientEndColor);
        UpdateGradientSwatches();
    }

    private void UpdateGradientSwatches()
    {
        GradientStartSwatch.Background = new SolidColorBrush(ToMediaColor(_gradientStartColor));
        GradientEndSwatch.Background = new SolidColorBrush(ToMediaColor(_gradientEndColor));
        GradientStartButton.BorderBrush = _editingGradientStart ? Brushes.DodgerBlue : Brushes.Gray;
        GradientEndButton.BorderBrush = _editingGradientStart ? Brushes.Gray : Brushes.DodgerBlue;
        GradientStartButton.BorderThickness = new Thickness(_editingGradientStart ? 2 : 1);
        GradientEndButton.BorderThickness = new Thickness(_editingGradientStart ? 1 : 2);
    }

    private void LoadImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выбрать изображение для Renderer",
            Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|Все файлы|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            using FileStream stream = File.OpenRead(dialog.FileName);
            BitmapDecoder decoder = BitmapDecoder.Create(
                stream,
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);

            if (decoder.Frames.Count == 0)
                throw new InvalidDataException("В файле не найдено изображение.");

            BitmapSource bitmap = decoder.Frames[0];
            const int maximumDimension = 4096;
            int largestDimension = Math.Max(bitmap.PixelWidth, bitmap.PixelHeight);

            if (largestDimension > maximumDimension)
            {
                double scale = maximumDimension / (double)largestDimension;
                bitmap = new TransformedBitmap(bitmap, new ScaleTransform(scale, scale));
            }

            var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
            int stride = checked(converted.PixelWidth * 4);
            byte[] pixels = new byte[checked(stride * converted.PixelHeight)];
            converted.CopyPixels(pixels, stride, 0);

            _loadedImage = new PixelFrame(converted.PixelWidth, converted.PixelHeight, pixels);
            ImageFileText.Text = $"{Path.GetFileName(dialog.FileName)} · {_loadedImage.Width} × {_loadedImage.Height}";

            if (SourceSelector.SelectedIndex != 2)
                SourceSelector.SelectedIndex = 2;
            else
                ApplyImageSource();

            AppendLog($"Изображение загружено: {dialog.FileName} ({_loadedImage.Width}×{_loadedImage.Height}).");
            SetStatus("Изображение загружено.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException or FormatException)
        {
            AppendLog($"Image load failed: {exception.Message}");
            SetStatus("Не удалось загрузить изображение.");
            MessageBox.Show(
                $"Не удалось загрузить изображение.\n\n{exception.Message}",
                "Veigar Renderer",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ImageScaleModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || _loadedImage is null || SourceSelector.SelectedIndex != 2)
            return;

        ApplyImageSource();
    }

    private void ApplyImageSource()
    {
        if (_loadedImage is null)
        {
            SetStatus("Сначала выбери изображение.");
            return;
        }

        ImageScaleMode scaleMode = ImageScaleMode.Contain;
        if (ImageScaleModeSelector.SelectedItem is ComboBoxItem scaleItem &&
            scaleItem.Tag is string scaleTag &&
            Enum.TryParse(scaleTag, ignoreCase: true, out ImageScaleMode parsedMode))
        {
            scaleMode = parsedMode;
        }

        SetSource(new ImageFrameSource(_loadedImage, scaleMode));
        AppendLog($"Источник: {_source.DisplayName}.");
        SetStatus("Источник изображения применён.");
    }

    private void PreviewScaleSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PreviewScaleSelector.SelectedItem is not ComboBoxItem item || item.Tag is not string tag)
            return;

        switch (tag)
        {
            case "Fit":
                PreviewViewbox.Visibility = Visibility.Visible;
                PreviewScrollViewer.Visibility = Visibility.Collapsed;
                PreviewViewbox.Stretch = Stretch.Uniform;
                break;

            case "Fill":
                PreviewViewbox.Visibility = Visibility.Visible;
                PreviewScrollViewer.Visibility = Visibility.Collapsed;
                PreviewViewbox.Stretch = Stretch.UniformToFill;
                break;

            case "Original":
                PreviewViewbox.Visibility = Visibility.Collapsed;
                PreviewScrollViewer.Visibility = Visibility.Visible;
                break;
        }
    }

    private void TargetFpsSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TargetFpsSelector.SelectedItem is not ComboBoxItem item ||
            item.Tag is not string value ||
            !int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fps))
        {
            return;
        }

        _targetFps = Math.Clamp(fps, 1, 120);
        UpdateTimerInterval();
        AppendLog($"Частота предпросмотра: {_targetFps} кадров/с.");
    }

    private void PreviewToggle_Click(object sender, RoutedEventArgs e)
    {
        if (!_source.RequiresContinuousRendering)
            return;

        _previewRunning = !_previewRunning;
        UpdateRenderTimerState();

        SetStatus(_previewRunning ? "Предпросмотр запущен." : "Предпросмотр приостановлен.");
    }

    private void SaveFrame_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Сохранить текущий кадр",
            FileName = "veigar-renderer-frame.png",
            Filter = "PNG image (*.png)|*.png",
            DefaultExt = ".png",
            AddExtension = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(_previewBitmap));
            using FileStream stream = File.Create(dialog.FileName);
            encoder.Save(stream);

            AppendLog($"Кадр сохранён: {dialog.FileName}.");
            SetStatus("Кадр сохранён в PNG.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            AppendLog($"Frame export failed: {exception.Message}");
            SetStatus("Не удалось сохранить кадр.");
            MessageBox.Show(exception.Message, "Veigar Renderer", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        _solidColor = new RendererColor(36, 54, 75);
        _gradientStartColor = new RendererColor(0, 168, 255);
        _gradientEndColor = new RendererColor(180, 82, 255);
        _editingGradientStart = true;

        GradientDirectionSelector.SelectedIndex = 0;
        ColorPicker.SelectedColor = ToMediaColor(_solidColor);
        SourceSelector.SelectedIndex = 0;

        UpdateGradientSwatches();
        SetStatus("Параметры сброшены.");
    }

    private void RenderTimer_Tick(object? sender, EventArgs e)
    {
        try
        {
            RenderFrame();
            _framesInWindow++;

            if (_fpsWindow.Elapsed >= TimeSpan.FromSeconds(1))
            {
                if (_fullMode)
                {
                    double actualFps = _framesInWindow / _fpsWindow.Elapsed.TotalSeconds;
                    DiagnosticActualFpsText.Text = $"{actualFps:0.0} кадров/с";
                }

                _framesInWindow = 0;
                _fpsWindow.Restart();
            }
        }
        catch (Exception exception)
        {
            _renderTimer.Stop();
            _previewRunning = false;
            PreviewToggleButton.Content = "Продолжить";
            AppendLog($"Render loop stopped: {exception}");
            SetStatus("Ошибка рендеринга. Предпросмотр остановлен.");
        }
    }

    private void SetSource(IFrameSource source)
    {
        IFrameSource previousSource = _source;
        _source = source;

        try
        {
            RenderFrame(forceDiagnostics: true);
        }
        catch (Exception exception)
        {
            _source = previousSource;
            AppendLog($"Render failed: {exception}");
            SetStatus("Не удалось построить кадр. Предыдущий источник сохранён.");
            return;
        }

        UpdateSourceSummary(_source.DisplayName);
        UpdateRenderTimerState();
    }

    private void UpdateRenderTimerState()
    {
        bool requiresContinuousRendering = _source.RequiresContinuousRendering;
        bool shouldRun = requiresContinuousRendering && _previewRunning;

        PreviewToggleButton.IsEnabled = requiresContinuousRendering;
        TargetFpsSelector.IsEnabled = requiresContinuousRendering;
        PreviewToggleButton.Content = _previewRunning ? "Пауза" : "Продолжить";

        if (shouldRun)
        {
            if (!_renderTimer.IsEnabled)
            {
                _framesInWindow = 0;
                _fpsWindow.Restart();
                _lastDiagnosticsUpdateTimestamp = 0;
            }

            _renderTimer.Start();
            DiagnosticActualFpsText.Text = "Измеряется…";
        }
        else
        {
            _renderTimer.Stop();
            DiagnosticActualFpsText.Text = requiresContinuousRendering ? "Пауза" : "Статичный кадр";
        }
    }

    private void RenderFrame(bool forceDiagnostics = false)
    {
        var sourceStopwatch = Stopwatch.StartNew();
        _source.Render(_frame, _elapsed.Elapsed);
        sourceStopwatch.Stop();

        var uploadStopwatch = Stopwatch.StartNew();
        _previewBitmap.WritePixels(
            new Int32Rect(0, 0, PreviewWidth, PreviewHeight),
            _frame.Buffer,
            _frame.Stride,
            0);
        uploadStopwatch.Stop();

        _lastSourceRenderMilliseconds = sourceStopwatch.Elapsed.TotalMilliseconds;
        _lastBitmapUploadMilliseconds = uploadStopwatch.Elapsed.TotalMilliseconds;
        _lastTotalRenderMilliseconds = _lastSourceRenderMilliseconds + _lastBitmapUploadMilliseconds;

        bool updateDiagnostics = forceDiagnostics;
        if (_fullMode && !updateDiagnostics)
        {
            long now = Stopwatch.GetTimestamp();
            long throttleTicks = Stopwatch.Frequency / 4;

            if (_lastDiagnosticsUpdateTimestamp == 0 ||
                now - _lastDiagnosticsUpdateTimestamp >= throttleTicks)
            {
                updateDiagnostics = true;
                _lastDiagnosticsUpdateTimestamp = now;
            }
        }

        if (updateDiagnostics)
        {
            DiagnosticSourceRenderTimeText.Text = $"{_lastSourceRenderMilliseconds:0.00} мс";
            DiagnosticBitmapUploadTimeText.Text = $"{_lastBitmapUploadMilliseconds:0.00} мс";
            DiagnosticRenderTimeText.Text = $"{_lastTotalRenderMilliseconds:0.00} мс";
            DiagnosticMemoryText.Text = $"{_frame.Buffer.Length / 1024d / 1024d:0.00} МиБ";
        }
    }

    private void UpdateSourceSummary(string sourceName)
    {
        DiagnosticSourceText.Text = sourceName;
        PreviewTitleText.Text = sourceName;
        PreviewSourceBadge.Text = sourceName.ToUpperInvariant();
    }

    private void SetFullMode(bool fullMode, bool resizeWindow = true)
    {
        _fullMode = fullMode;
        MainMenu.Visibility = fullMode ? Visibility.Visible : Visibility.Collapsed;
        DiagnosticsPanel.Visibility = fullMode ? Visibility.Visible : Visibility.Collapsed;
        EventLogPanel.Visibility = fullMode ? Visibility.Visible : Visibility.Collapsed;
        DiagnosticsColumn.Width = fullMode ? new GridLength(276) : new GridLength(0);
        EventLogRow.Height = fullMode ? new GridLength(130) : new GridLength(0);
        ModeToggleButton.Content = fullMode ? "Компактный режим" : "Полный режим";
        ModeStatusText.Text = fullMode ? "Полный режим" : "Компактный режим";

        if (resizeWindow)
        {
            WindowState = WindowState.Normal;
            Width = fullMode ? 1400 : 900;
            Height = fullMode ? 850 : 650;
            MinWidth = fullMode ? 1050 : 760;
            MinHeight = fullMode ? 700 : 540;
        }

        WorkspaceGrid.UpdateLayout();

        if (fullMode)
            RenderFrame(forceDiagnostics: true);
    }

    private void ModeToggle_Click(object sender, RoutedEventArgs e) => SetFullMode(!_fullMode);

    private void AlwaysOnTop_Click(object sender, RoutedEventArgs e)
    {
        Topmost = AlwaysOnTopCheck.IsChecked == true;
        SetStatus(Topmost ? "Окно закреплено поверх остальных." : "Окно работает в обычном режиме.");
    }

    private void CompactMode_Click(object sender, RoutedEventArgs e) => SetFullMode(false);

    private void FullMode_Click(object sender, RoutedEventArgs e) => SetFullMode(true);

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void About_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Veigar Renderer — автономный инструмент для разработки и проверки кадров подсветки.\n\nТекущая версия показывает локальный предпросмотр и не отправляет данные на клавиатуру.",
            "О Veigar Renderer",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void SetStatus(string message) => StatusText.Text = message;

    private void UpdateTimerInterval() =>
        _renderTimer.Interval = TimeSpan.FromSeconds(1d / _targetFps);

    private void AppendLog(string message)
    {
        string timestamp = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        LogTextBox.AppendText($"[{timestamp}] {message}{Environment.NewLine}");
        LogTextBox.ScrollToEnd();
    }

    private static Color ToMediaColor(RendererColor color) =>
        Color.FromArgb(color.A, color.R, color.G, color.B);

    private static RendererColor FromMediaColor(Color color) =>
        new(color.R, color.G, color.B, color.A);
}
