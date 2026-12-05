using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Veigar.Renderer.Workbench.Controls;

public partial class PaletteColorPicker : UserControl
{
    public static readonly DependencyProperty SelectedColorProperty =
        DependencyProperty.Register(
            nameof(SelectedColor),
            typeof(Color),
            typeof(PaletteColorPicker),
            new FrameworkPropertyMetadata(
                Color.FromRgb(36, 54, 75),
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                OnSelectedColorChanged));

    private double _hue;
    private double _value;
    private bool _synchronizing;

    public PaletteColorPicker()
    {
        InitializeComponent();
        UpdateHueBrush();
        Loaded += (_, _) => SynchronizeFromSelectedColor();
    }

    public event EventHandler? SelectedColorChanged;

    public Color SelectedColor
    {
        get => (Color)GetValue(SelectedColorProperty);
        set => SetValue(SelectedColorProperty, value);
    }

    private static void OnSelectedColorChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        var picker = (PaletteColorPicker)dependencyObject;
        picker.SynchronizeFromSelectedColor();
        picker.SelectedColorChanged?.Invoke(picker, EventArgs.Empty);
    }

    private void SynchronizeFromSelectedColor()
    {
        if (!IsInitialized)
            return;

        _synchronizing = true;

        _hue = ColorToHue(SelectedColor);
        _value = Math.Max(SelectedColor.R, Math.Max(SelectedColor.G, SelectedColor.B)) / 255d;
        SaturationSlider.Value = ColorToSaturation(SelectedColor);

        UpdateHueBrush();
        UpdateThumb();
        SelectedColorPreview.Background = new SolidColorBrush(SelectedColor);

        _synchronizing = false;
    }

    private void ColorField_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ColorFieldCanvas.CaptureMouse();
        UpdateColorFromPoint(e.GetPosition(ColorFieldCanvas));
        e.Handled = true;
    }

    private void ColorField_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && ColorFieldCanvas.IsMouseCaptured)
            UpdateColorFromPoint(e.GetPosition(ColorFieldCanvas));
    }

    private void ColorField_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (ColorFieldCanvas.IsMouseCaptured)
            ColorFieldCanvas.ReleaseMouseCapture();
    }

    private void UpdateColorFromPoint(Point point)
    {
        double x = Math.Clamp(point.X, 0, ColorFieldCanvas.Width);
        double y = Math.Clamp(point.Y, 0, ColorFieldCanvas.Height);

        _hue = x / ColorFieldCanvas.Width * 360d;
        _value = 1d - (y / ColorFieldCanvas.Height);
        UpdateThumb();
        UpdateSelectedColor();
    }

    private void SaturationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_synchronizing || !IsInitialized)
            return;

        UpdateHueBrush();
        UpdateSelectedColor();
    }

    private void UpdateSelectedColor()
    {
        Color color = HsvToColor(_hue, SaturationSlider.Value, _value);
        SetCurrentValue(SelectedColorProperty, color);
    }

    private void UpdateHueBrush()
    {
        double saturation = SaturationSlider?.Value ?? 1d;
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0.5),
            EndPoint = new Point(1, 0.5)
        };

        brush.GradientStops.Add(new GradientStop(HsvToColor(0, saturation, 1), 0));
        brush.GradientStops.Add(new GradientStop(HsvToColor(60, saturation, 1), 1d / 6d));
        brush.GradientStops.Add(new GradientStop(HsvToColor(120, saturation, 1), 2d / 6d));
        brush.GradientStops.Add(new GradientStop(HsvToColor(180, saturation, 1), 3d / 6d));
        brush.GradientStops.Add(new GradientStop(HsvToColor(240, saturation, 1), 4d / 6d));
        brush.GradientStops.Add(new GradientStop(HsvToColor(300, saturation, 1), 5d / 6d));
        brush.GradientStops.Add(new GradientStop(HsvToColor(360, saturation, 1), 1));

        brush.Freeze();
        HueRectangle.Fill = brush;
    }

    private void UpdateThumb()
    {
        if (ColorThumb is null)
            return;

        double x = Math.Clamp(_hue / 360d * ColorFieldCanvas.Width, 0, ColorFieldCanvas.Width);
        double y = Math.Clamp((1d - _value) * ColorFieldCanvas.Height, 0, ColorFieldCanvas.Height);

        Canvas.SetLeft(ColorThumb, Math.Clamp(x - ColorThumb.Width / 2, 0, ColorFieldCanvas.Width - ColorThumb.Width));
        Canvas.SetTop(ColorThumb, Math.Clamp(y - ColorThumb.Height / 2, 0, ColorFieldCanvas.Height - ColorThumb.Height));
    }

    private static Color HsvToColor(double hue, double saturation, double value)
    {
        hue = ((hue % 360d) + 360d) % 360d;
        saturation = Math.Clamp(saturation, 0d, 1d);
        value = Math.Clamp(value, 0d, 1d);

        double chroma = value * saturation;
        double x = chroma * (1d - Math.Abs(((hue / 60d) % 2d) - 1d));
        double m = value - chroma;

        (double red, double green, double blue) = hue switch
        {
            < 60 => (chroma, x, 0d),
            < 120 => (x, chroma, 0d),
            < 180 => (0d, chroma, x),
            < 240 => (0d, x, chroma),
            < 300 => (x, 0d, chroma),
            _ => (chroma, 0d, x)
        };

        return Color.FromRgb(
            ToByte(red + m),
            ToByte(green + m),
            ToByte(blue + m));
    }

    private static byte ToByte(double channel) =>
        (byte)Math.Clamp((int)Math.Round(channel * 255d), byte.MinValue, byte.MaxValue);

    private static double ColorToHue(Color color)
    {
        double red = color.R / 255d;
        double green = color.G / 255d;
        double blue = color.B / 255d;
        double max = Math.Max(red, Math.Max(green, blue));
        double min = Math.Min(red, Math.Min(green, blue));
        double delta = max - min;

        if (delta == 0)
            return 0;

        if (max == red)
            return 60d * (((green - blue) / delta) % 6d);

        if (max == green)
            return 60d * (((blue - red) / delta) + 2d);

        return 60d * (((red - green) / delta) + 4d);
    }

    private static double ColorToSaturation(Color color)
    {
        double maximum = Math.Max(color.R, Math.Max(color.G, color.B)) / 255d;
        double minimum = Math.Min(color.R, Math.Min(color.G, color.B)) / 255d;
        return maximum == 0 ? 0 : (maximum - minimum) / maximum;
    }
}
