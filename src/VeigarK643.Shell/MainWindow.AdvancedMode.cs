using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using VeigarK643.Shell.Views;

namespace VeigarK643.Shell;

public partial class MainWindow
{
    private static readonly JsonSerializerOptions UiSettingsJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        MaxDepth = 8
    };

    private readonly string _uiSettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Veigar",
        "Configurator",
        "ui-settings.json");

    private UiSettings _uiSettings = new();
    private bool _isAdvancedMode;
    private double _simpleLeft;
    private double _simpleTop;
    private double _simpleWidth;
    private double _simpleHeight;
    private WindowState _simpleWindowState;

    private void InitializeAdvancedMode()
    {
        _uiSettings = LoadUiSettings();
        AdvancedWorkspace.ReturnToSimpleRequested += (_, _) => ExitAdvancedMode();
    }

    private UiSettings LoadUiSettings()
    {
        try
        {
            if (!File.Exists(_uiSettingsPath))
                return new UiSettings();

            string json = File.ReadAllText(_uiSettingsPath);
            return JsonSerializer.Deserialize<UiSettings>(json, UiSettingsJsonOptions) ?? new UiSettings();
        }
        catch
        {
            return new UiSettings();
        }
    }

    private void SaveUiSettings()
    {
        try
        {
            string? directory = Path.GetDirectoryName(_uiSettingsPath);
            if (directory is not null)
                Directory.CreateDirectory(directory);

            string temporaryPath = _uiSettingsPath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(_uiSettings, UiSettingsJsonOptions));
            File.Move(temporaryPath, _uiSettingsPath, overwrite: true);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Unable to save Configurator UI settings: " + ex.Message);
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        StackPanel body = new() { Margin = new Thickness(8, 4, 8, 4) };
        TextBlock intro = new()
        {
            Text = "Настройки интерфейса и поведения Veigar Configurator.",
            Foreground = BrushFrom("#FFB8BEC9"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 14)
        };
        body.Children.Add(intro);

        TextBlock modeTitle = CreateHeadingText("РЕЖИМ РАБОТЫ");
        modeTitle.Foreground = BrushFrom("#FFE5E8EF");
        body.Children.Add(modeTitle);

        TextBlock modeDescription = new()
        {
            Text = _isAdvancedMode
                ? "Сейчас открыт продвинутый режим. Вернитесь к простому режиму, чтобы снова использовать компактный интерфейс."
                : "Продвинутый режим открывает рабочую область для создания композиций, настройки слоёв и анимаций.",
            Foreground = BrushFrom("#FF929BAA"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 7, 0, 12)
        };
        body.Children.Add(modeDescription);

        string actionText = _isAdvancedMode ? "Вернуться в простой режим" : "Открыть продвинутый режим";
        ShowModal("НАСТРОЙКИ", body,
            (actionText, () =>
            {
                CloseModal();
                if (_isAdvancedMode)
                    ExitAdvancedMode();
                else
                    RequestAdvancedMode();
            }),
            ("Закрыть", CloseModal));
    }

    private void RequestAdvancedMode()
    {
        if (_uiSettings.AdvancedWarningAccepted)
        {
            EnterAdvancedMode();
            return;
        }

        StackPanel body = new() { Margin = new Thickness(8, 4, 8, 4) };
        body.Children.Add(new TextBlock
        {
            Text = "Интерфейс программы станет значительно сложнее. Продвинутый режим предназначен для создания, настройки и проверки собственных эффектов подсветки.",
            Foreground = BrushFrom("#FFB8BEC9"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 17
        });
        body.Children.Add(new TextBlock
        {
            Text = "Вы сможете вернуться к простому режиму в любой момент через настройки.",
            Foreground = BrushFrom("#FF929BAA"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0)
        });

        ShowModal("ВКЛЮЧЕНИЕ ПРОДВИНУТОГО РЕЖИМА", body,
            ("Включить", () =>
            {
                _uiSettings.AdvancedWarningAccepted = true;
                SaveUiSettings();
                CloseModal();
                EnterAdvancedMode();
            }),
            ("Отмена", CloseModal));
    }

    private void EnterAdvancedMode()
    {
        if (_isAdvancedMode)
            return;

        _simpleLeft = Left;
        _simpleTop = Top;
        _simpleWidth = Width;
        _simpleHeight = Height;
        _simpleWindowState = WindowState;

        SimpleModeRoot.Visibility = Visibility.Collapsed;
        AdvancedModeRoot.Visibility = Visibility.Visible;
        _isAdvancedMode = true;

        Title = "Veigar K643 Configurator — Продвинутый режим";
        MinWidth = 1100;
        MinHeight = 680;
        ResizeMode = ResizeMode.CanResize;

        WindowChrome? chrome = WindowChrome.GetWindowChrome(this);
        if (chrome is not null)
            chrome.ResizeBorderThickness = new Thickness(7);

        RestoreAdvancedWindowState();
        SaveUiSettings();
    }

    private void ExitAdvancedMode()
    {
        if (!_isAdvancedMode)
            return;

        CaptureAdvancedWindowState();

        AdvancedModeRoot.Visibility = Visibility.Collapsed;
        SimpleModeRoot.Visibility = Visibility.Visible;
        _isAdvancedMode = false;

        Title = "Veigar K643 Configurator";
        ResizeMode = ResizeMode.NoResize;
        MinWidth = 900;
        MinHeight = 520;

        WindowChrome? chrome = WindowChrome.GetWindowChrome(this);
        if (chrome is not null)
            chrome.ResizeBorderThickness = new Thickness(0);

        WindowState = WindowState.Normal;
        Width = _simpleWidth > 0 ? _simpleWidth : 1080;
        Height = _simpleHeight > 0 ? _simpleHeight : 620;
        Left = _simpleLeft;
        Top = _simpleTop;

        if (_simpleWindowState == WindowState.Maximized)
            WindowState = WindowState.Maximized;

        SaveUiSettings();
    }

    private void RestoreAdvancedWindowState()
    {
        if (!_uiSettings.HasAdvancedWindowPlacement)
        {
            WindowState = WindowState.Maximized;
            return;
        }

        WindowState = WindowState.Normal;
        if (_uiSettings.AdvancedWindowState == "Maximized")
        {
            WindowState = WindowState.Maximized;
            return;
        }

        double workWidth = SystemParameters.WorkArea.Width;
        double workHeight = SystemParameters.WorkArea.Height;
        Width = Math.Clamp(_uiSettings.AdvancedWidth, MinWidth, Math.Max(MinWidth, workWidth));
        Height = Math.Clamp(_uiSettings.AdvancedHeight, MinHeight, Math.Max(MinHeight, workHeight));

        double maxLeft = Math.Max(0, workWidth - Width);
        double maxTop = Math.Max(0, workHeight - Height);
        Left = Math.Clamp(_uiSettings.AdvancedLeft, 0, maxLeft);
        Top = Math.Clamp(_uiSettings.AdvancedTop, 0, maxTop);
    }

    private void CaptureAdvancedWindowState()
    {
        if (!_isAdvancedMode || WindowState == WindowState.Minimized)
            return;

        if (WindowState == WindowState.Maximized)
        {
            _uiSettings.AdvancedWindowState = "Maximized";
        }
        else
        {
            _uiSettings.AdvancedWindowState = "Normal";
            _uiSettings.AdvancedLeft = Left;
            _uiSettings.AdvancedTop = Top;
            _uiSettings.AdvancedWidth = Width;
            _uiSettings.AdvancedHeight = Height;
        }

        _uiSettings.HasAdvancedWindowPlacement = true;
    }

    private sealed class UiSettings
    {
        public bool AdvancedWarningAccepted { get; set; }
        public bool HasAdvancedWindowPlacement { get; set; }
        public string AdvancedWindowState { get; set; } = "Maximized";
        public double AdvancedLeft { get; set; } = 80;
        public double AdvancedTop { get; set; } = 60;
        public double AdvancedWidth { get; set; } = 1450;
        public double AdvancedHeight { get; set; } = 920;
    }
}
