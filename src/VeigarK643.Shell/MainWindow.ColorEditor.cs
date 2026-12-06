using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VeigarK643.Shell;

public partial class MainWindow : Window
{
    private void ColorField_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_colorField is null) return;
        _colorField.CaptureMouse();
        UpdateColorFromPoint(e.GetPosition(_colorField));
    }

    private void ColorField_MouseMove(object sender, MouseEventArgs e)
    {
        if (_colorField is not null && e.LeftButton == MouseButtonState.Pressed)
            UpdateColorFromPoint(e.GetPosition(_colorField));
    }

    private void ColorField_MouseUp(object sender, MouseButtonEventArgs e) =>
        _colorField?.ReleaseMouseCapture();

    private void UpdateColorFromPoint(Point point)
    {
        if (_colorField is null || _colorThumb is null) return;

        double x = Math.Clamp(point.X, 0, _colorField.Width);
        double y = Math.Clamp(point.Y, 0, _colorField.Height);

        _selectedSaturation = x / _colorField.Width;
        _selectedValue = 1 - y / _colorField.Height;

        SyncColorThumbPosition();
        UpdateColorFromControls();
    }

    private void HueBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_hueBar is null) return;
        _hueBar.CaptureMouse();
        UpdateHueFromPoint(e.GetPosition(_hueBar));
        e.Handled = true;
    }

    private void HueBar_MouseMove(object sender, MouseEventArgs e)
    {
        if (_hueBar is not null && e.LeftButton == MouseButtonState.Pressed)
            UpdateHueFromPoint(e.GetPosition(_hueBar));
    }

    private void HueBar_MouseUp(object sender, MouseButtonEventArgs e) =>
        _hueBar?.ReleaseMouseCapture();

    private void UpdateHueFromPoint(Point point)
    {
        if (_hueBar is null) return;

        double y = Math.Clamp(point.Y, 0, _hueBar.Height);
        _selectedHue = Math.Clamp(y / _hueBar.Height * 360d, 0, 359.9);

        UpdateHueBrush();
        UpdateColorFromControls();
    }

    private void UpdateColorFromControls()
    {
        SetCurrentColor(HsvToColor(_selectedHue, _selectedSaturation, _selectedValue));
    }

    private void UpdateHueBrush()
    {
        if (_colorField is not null && _colorField.Children.Count > 0 &&
            _colorField.Children[0] is Rectangle hue)
        {
            hue.Fill = new SolidColorBrush(HsvToColor(_selectedHue, 1, 1));
        }

        SyncHueThumbPosition();
    }

    private void SetCurrentColor(Color color)
    {
        _currentColor = color;

        double saturation = ColorToSaturation(color);
        double value = Math.Max(color.R, Math.Max(color.G, color.B)) / 255d;
        if (saturation > 0.0001 && value > 0.0001)
        {
            _selectedHue = ColorToHue(color);
            if (_selectedHue < 0) _selectedHue += 360;
        }

        _selectedValue = value;
        _selectedSaturation = saturation;

        UpdateHueBrush();
        SyncColorThumbPosition();
        _inspectorViewModel?.SetColor(color);
    }

    private void SyncColorThumbPosition()
    {
        if (_colorField is null || _colorThumb is null) return;

        double x = Math.Clamp(_selectedSaturation * _colorField.Width, 0, _colorField.Width);
        double y = Math.Clamp((1 - _selectedValue) * _colorField.Height, 0, _colorField.Height);
        Canvas.SetLeft(_colorThumb, Math.Clamp(x - _colorThumb.Width / 2, 0, _colorField.Width - _colorThumb.Width));
        Canvas.SetTop(_colorThumb, Math.Clamp(y - _colorThumb.Height / 2, 0, _colorField.Height - _colorThumb.Height));
    }

    private void SyncHueThumbPosition()
    {
        if (_hueBar is null || _hueThumb is null) return;

        double trackHeight = Math.Max(0, _hueBar.Height - _hueThumb.Height);
        double y = Math.Clamp(_selectedHue / 360d * trackHeight, 0, trackHeight);
        Canvas.SetLeft(_hueThumb, (_hueBar.Width - _hueThumb.Width) / 2);
        Canvas.SetTop(_hueThumb, y);
    }

    private static LinearGradientBrush CreateHueSpectrumBrush()
    {
        LinearGradientBrush brush = new()
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1)
        };
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 0, 0), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 255, 0), 1d / 6));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0, 255, 0), 2d / 6));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0, 255, 255), 3d / 6));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0, 0, 255), 4d / 6));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 0, 255), 5d / 6));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 0, 0), 1));
        return brush;
    }

    private static double ColorToHue(Color color)
    {
        double red = color.R / 255d;
        double green = color.G / 255d;
        double blue = color.B / 255d;
        double max = Math.Max(red, Math.Max(green, blue));
        double min = Math.Min(red, Math.Min(green, blue));
        double delta = max - min;

        if (delta == 0) return 0;
        if (max == red) return 60 * (((green - blue) / delta) % 6);
        if (max == green) return 60 * ((blue - red) / delta + 2);
        return 60 * ((red - green) / delta + 4);
    }

    private static double ColorToSaturation(Color color)
    {
        double max = Math.Max(color.R, Math.Max(color.G, color.B)) / 255d;
        double min = Math.Min(color.R, Math.Min(color.G, color.B)) / 255d;
        return max == 0 ? 0 : (max - min) / max;
    }

    private void AddRecentColor(Color color)
    {
        _recentColors.Remove(color);
        _recentColors.Insert(0, color);
        if (_recentColors.Count > 8) _recentColors.RemoveAt(8);
        _inspectorViewModel?.SetRecentColors(_recentColors);
    }

    private static Color HsvToColor(double hue, double saturation, double value)
    {
        hue = ((hue % 360) + 360) % 360;
        saturation = Math.Clamp(saturation, 0, 1);
        value = Math.Clamp(value, 0, 1);

        double chroma = value * saturation;
        double x = chroma * (1 - Math.Abs((hue / 60 % 2) - 1));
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

        return Color.FromRgb((byte)Math.Round((red + m) * 255),
            (byte)Math.Round((green + m) * 255),
            (byte)Math.Round((blue + m) * 255));
    }

    private void ApplyHexColorInput(string text)
    {
        string raw = new(text.Where(Uri.IsHexDigit).ToArray());
        if (raw.Length == 3)
            raw = string.Concat(raw.Select(character => new string(character, 2)));

        if (raw.Length == 6 &&
            byte.TryParse(raw.AsSpan(0, 2), System.Globalization.NumberStyles.HexNumber, null, out byte red) &&
            byte.TryParse(raw.AsSpan(2, 2), System.Globalization.NumberStyles.HexNumber, null, out byte green) &&
            byte.TryParse(raw.AsSpan(4, 2), System.Globalization.NumberStyles.HexNumber, null, out byte blue))
        {
            SetCurrentColor(Color.FromRgb(red, green, blue));
            return;
        }

        _inspectorViewModel?.SetHexTextFromState($"#{_currentColor.R:X2}{_currentColor.G:X2}{_currentColor.B:X2}");
        ToolStatusText.Text = "Введите HEX-цвет: 3 или 6 символов.";
    }

    private void ApplyHexColorInput()
    {
        if (_colorHexText is not null)
            ApplyHexColorInput(_colorHexText.Text);
    }

    private static StackPanel BuildColorSwatches(Action<string> choose, string selected) =>
        Presentation.ControlFactory.BuildColorSwatches(choose, selected);
}