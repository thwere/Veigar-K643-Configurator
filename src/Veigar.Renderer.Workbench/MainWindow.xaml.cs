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

namespace Veigar.Renderer.Workbench;

public partial class MainWindow : Window
{
    private const int PreviewWidth = 960;
    private const int PreviewHeight = 540;

    private readonly PixelFrame _frame = new(PreviewWidth, PreviewHeight);
    private readonly DispatcherTimer _renderTimer = new();
    private readonly Stopwatch _elapsed = Stopwatch.StartNew();
    private readonly Stopwatch _fpsWindow = Stopwatch.StartNew();

    private WriteableBitmap _previewBitmap = null!;
    private IFrameSource _source = new SolidColorFrameSource(new RendererColor(36, 54, 75));
    private PixelFrame? _loadedImage;
    private int _targetFps = 30;
    private int _framesInWindow;
    private bool _previewRunning = true;

    public MainWindow()
    {
        InitializeComponent();

        _previewBitmap = new WriteableBitmap(
            PreviewWidth,
            PreviewHeight,
            96,
            96,
            PixelFormats.Bgra32,
            null);
        PreviewImage.Source = _previewBitmap;

        SourceSelector.SelectedIndex = 0;
        TargetFpsSelector.SelectedIndex = 1;
        GradientDirectionSelector.SelectedIndex = 0;
        ImageScaleModeSelector.SelectedIndex = 1;

        _renderTimer.Tick += RenderTimer_Tick;
        UpdateTimerInterval();
        _renderTimer.Start();

        RenderFrame();
        AppendLog("Renderer Workbench initialized.");
        AppendLog("Output is preview-only. No HID device is opened.");
        SetStatus("Готово. Выбери источник кадра.");
    }

    private void SourceSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SourceSelector.SelectedItem is not ComboBoxItem item || item.Tag is not string sourceTag)
            return;

        SolidPanel.Visibility = sourceTag == "Solid" ? Visibility.Visible : Visibility.Collapsed;
        GradientPanel.Visibility = sourceTag == "Gradient" ? Visibility.Visible : Visibility.Collapsed;
        ImagePanel.Visibility = sourceTag == "Image" ? Visibility.Visible : Visibility.Collapsed;

        switch (sourceTag)
        {
            case "Solid":
                ApplySolid();
                break;

            case "Gradient":
                ApplyGradient();
                break;

            case "Image":
                if (_loadedImage is null)
                    SetStatus("Загрузи изображение для предпросмотра.");
                else
                    ApplyImageSource();
                break;
        }
    }

    private void ApplySolid_Click(object sender, RoutedEventArgs e) => ApplySolid();

    private void ApplySolid()
    {
        if (!RendererColor.TryParseHex(SolidColorBox.Text, out RendererColor color))
        {
            SetStatus("Некорректный HEX. Используй формат #RRGGBB.");
            return;
        }

        SetSource(new SolidColorFrameSource(color), "Однотонная заливка применена.");
    }

    private void ApplyGradient_Click(object sender, RoutedEventArgs e) => ApplyGradient();

    private void ApplyGradient()
    {
        if (!RendererColor.TryParseHex(GradientStartBox.Text, out RendererColor startColor) ||
            !RendererColor.TryParseHex(GradientEndBox.Text, out RendererColor endColor))
        {
            SetStatus("Проверь HEX-коды начального и конечного цветов.");
            return;
        }

        GradientDirection direction = GradientDirection.Horizontal;
        if (GradientDirectionSelector.SelectedItem is ComboBoxItem directionItem &&
            directionItem.Tag is string directionTag &&
            Enum.TryParse(directionTag, ignoreCase: true, out GradientDirection parsedDirection))
        {
            direction = parsedDirection;
        }

        SetSource(
            new LinearGradientFrameSource(startColor, endColor, direction),
            $"Градиент пересчитан: {direction}.");
    }

    private void LoadImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Загрузить изображение в Veigar Renderer",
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
            ImageFileText.Text = $"{Path.GetFileName(dialog.FileName)}  ·  {_loadedImage.Width} × {_loadedImage.Height}";

            if (SourceSelector.SelectedIndex != 2)
                SourceSelector.SelectedIndex = 2;
            else
                ApplyImageSource();

            AppendLog($"Loaded image: {dialog.FileName} ({_loadedImage.Width}×{_loadedImage.Height}).");
            SetStatus("Изображение загружено и преобразовано в BGRA32.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException or FormatException)
        {
            AppendLog($"Image load failed: {exception.Message}");
            SetStatus("Не удалось загрузить изображение. Подробности записаны в журнал.");
            MessageBox.Show(
                $"Не удалось загрузить изображение.\n\n{exception.Message}",
                "Veigar Renderer",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ImageScaleModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadedImage is not null && SourceSelector.SelectedIndex == 2)
            ApplyImageSource();
    }

    private void ApplyImageSource()
    {
        if (_loadedImage is null)
        {
            SetStatus("Сначала загрузи файл изображения.");
            return;
        }

        ImageScaleMode scaleMode = ImageScaleMode.Contain;
        if (ImageScaleModeSelector.SelectedItem is ComboBoxItem scaleItem &&
            scaleItem.Tag is string scaleTag &&
            Enum.TryParse(scaleTag, ignoreCase: true, out ImageScaleMode parsedMode))
        {
            scaleMode = parsedMode;
        }

        SetSource(new ImageFrameSource(_loadedImage, scaleMode), $"Изображение подготовлено: {scaleMode}.");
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
        DiagnosticTargetFpsText.Text = $"{_targetFps} кадров/с";
        AppendLog($"Preview target rate changed to {_targetFps} FPS.");
    }

    private void PreviewToggle_Click(object sender, RoutedEventArgs e)
    {
        _previewRunning = !_previewRunning;

        if (_previewRunning)
        {
            _renderTimer.Start();
            PreviewToggleButton.Content = "Пауза предпросмотра";
            SetStatus("Предпросмотр запущен.");
        }
        else
        {
            _renderTimer.Stop();
            PreviewToggleButton.Content = "Продолжить предпросмотр";
            SetStatus("Предпросмотр приостановлен.");
        }
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        SolidColorBox.Text = "#24364B";
        GradientStartBox.Text = "#00A8FF";
        GradientEndBox.Text = "#B452FF";
        GradientDirectionSelector.SelectedIndex = 0;
        SourceSelector.SelectedIndex = 0;
        ApplySolid();
        AppendLog("Scene reset to default solid color.");
    }

    private void RenderTimer_Tick(object? sender, EventArgs e)
    {
        try
        {
            RenderFrame();
            _framesInWindow++;

            if (_fpsWindow.Elapsed >= TimeSpan.FromSeconds(1))
            {
                double actualFps = _framesInWindow / _fpsWindow.Elapsed.TotalSeconds;
                DiagnosticActualFpsText.Text = $"{actualFps:0.0} FPS";
                _framesInWindow = 0;
                _fpsWindow.Restart();
            }
        }
        catch (Exception exception)
        {
            _renderTimer.Stop();
            _previewRunning = false;
            PreviewToggleButton.Content = "Продолжить предпросмотр";
            AppendLog($"Render loop stopped: {exception}");
            SetStatus("Ошибка рендеринга. Цикл предпросмотра остановлен.");
        }
    }

    private void RenderFrame()
    {
        var stopwatch = Stopwatch.StartNew();
        _source.Render(_frame, _elapsed.Elapsed);
        _previewBitmap.WritePixels(
            new Int32Rect(0, 0, PreviewWidth, PreviewHeight),
            _frame.Buffer,
            _frame.Stride,
            0);
        stopwatch.Stop();

        DiagnosticRenderTimeText.Text = $"{stopwatch.Elapsed.TotalMilliseconds:0.00} ms";
        DiagnosticMemoryText.Text = $"{_frame.Buffer.Length / 1024d / 1024d:0.00} МиБ";
        DiagnosticSourceText.Text = _source.DisplayName;
        PreviewTitleText.Text = _source.DisplayName;
        PreviewSourceBadge.Text = _source.DisplayName.ToUpperInvariant();
    }

    private void SetSource(IFrameSource source, string status)
    {
        _source = source;
        RenderFrame();
        AppendLog($"Source changed: {_source.DisplayName}.");
        SetStatus(status);
    }

    private void UpdateTimerInterval()
    {
        _renderTimer.Interval = TimeSpan.FromSeconds(1.0 / _targetFps);
    }

    private void AppendLog(string message)
    {
        string timestamp = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        LogTextBox.AppendText($"[{timestamp}] {message}{Environment.NewLine}");
        LogTextBox.ScrollToEnd();
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void About_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Veigar Renderer — автономная рабочая среда для разработки и проверки кадров подсветки.\n\nТекущая версия показывает только локальный предпросмотр и не отправляет данные на клавиатуру.",
            "О Veigar Renderer",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void SetStatus(string message) => StatusText.Text = message;
}
