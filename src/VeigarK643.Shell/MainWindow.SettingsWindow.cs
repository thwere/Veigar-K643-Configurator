using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace VeigarK643.Shell;

public partial class MainWindow
{
    private static readonly SettingsCategoryDefinition[] SettingsCategories =
    {
        new("general", "Общие", "⚙"),
        new("appearance", "Внешний вид", "◐"),
        new("controls", "Управление", "⌘"),
        new("device", "Устройство", "⌨"),
        new("profiles", "Профили", "▤"),
        new("about", "О программе", "ⓘ")
    };

    private void ShowSettingsWindow()
    {
        ModalOverlay.Children.Clear();

        Grid windowLayout = new();
        windowLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(226) });
        windowLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Grid navigationLayout = new();
        navigationLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        navigationLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        TextBlock navigationHeading = new()
        {
            Text = "РАЗДЕЛЫ",
            Foreground = BrushFrom("#FF8E99AA"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(18, 22, 12, 16),
            VerticalAlignment = VerticalAlignment.Center
        };
        navigationLayout.Children.Add(navigationHeading);

        StackPanel navigationButtons = new()
        {
            Margin = new Thickness(12, 0, 12, 16)
        };
        Grid.SetRow(navigationButtons, 1);
        navigationLayout.Children.Add(navigationButtons);

        Border navigationPanel = new()
        {
            Background = BrushFrom("#FF1C2029"),
            BorderBrush = BrushFrom("#FF363D49"),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = navigationLayout
        };
        Grid.SetColumn(navigationPanel, 0);
        windowLayout.Children.Add(navigationPanel);

        Grid contentLayout = new();
        contentLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(66) });
        contentLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        Grid headerLayout = new();
        headerLayout.Margin = new Thickness(22, 0, 18, 0);
        headerLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerLayout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel headerText = new()
        {
            Orientation = Orientation.Vertical,
            VerticalAlignment = VerticalAlignment.Center
        };
        headerText.Children.Add(new TextBlock
        {
            Text = "НАСТРОЙКИ",
            Foreground = BrushFrom("#FFE7EAF0"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 17,
            FontWeight = FontWeights.SemiBold
        });
        headerText.Children.Add(new TextBlock
        {
            Text = "Параметры приложения Veigar Configurator",
            Foreground = BrushFrom("#FF818B9B"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 9,
            Margin = new Thickness(0, 3, 0, 0)
        });
        headerLayout.Children.Add(headerText);

        Button closeButton = new()
        {
            Content = "×",
            Width = 36,
            Height = 36,
            Padding = new Thickness(0),
            Margin = new Thickness(12, 0, 0, 0),
            Background = BrushFrom("#FF2B303B"),
            Foreground = BrushFrom("#FFE7EAF0"),
            BorderThickness = new Thickness(0),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 22,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            ToolTip = "Закрыть настройки",
            Template = RoundedToolbarButtonTemplate(8)
        };
        closeButton.Click += (_, _) => CloseModal();
        Grid.SetColumn(closeButton, 1);
        headerLayout.Children.Add(closeButton);

        Border headerBorder = new()
        {
            BorderBrush = BrushFrom("#FF363D49"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = headerLayout
        };
        contentLayout.Children.Add(headerBorder);

        StackPanel categoryContent = new()
        {
            Margin = new Thickness(22, 20, 22, 24)
        };
        ScrollViewer contentScroll = new()
        {
            Content = categoryContent,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Grid.SetRow(contentScroll, 1);
        contentLayout.Children.Add(contentScroll);

        Border contentPanel = new()
        {
            Background = BrushFrom("#FF222630"),
            Child = contentLayout
        };
        Grid.SetColumn(contentPanel, 1);
        windowLayout.Children.Add(contentPanel);

        Dictionary<string, Button> categoryButtons = new(StringComparer.Ordinal);

        void SelectCategory(SettingsCategoryDefinition category)
        {
            foreach (KeyValuePair<string, Button> entry in categoryButtons)
            {
                entry.Value.Background = BrushFrom(
                    entry.Key == category.Id ? "#FF34415A" : "#FF262B35");
            }

            BuildSettingsCategoryContent(category, categoryContent);
        }

        foreach (SettingsCategoryDefinition category in SettingsCategories)
        {
            Button categoryButton = new()
            {
                Height = 46,
                Margin = new Thickness(0, 0, 0, 8),
                Padding = new Thickness(0),
                Background = BrushFrom("#FF262B35"),
                Foreground = BrushFrom("#FFE1E5EC"),
                BorderThickness = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = category.Title,
                Template = RoundedToolbarButtonTemplate(8)
            };

            Grid buttonContent = new();
            TextBlock categoryTitle = new()
            {
                Text = category.Title,
                Foreground = BrushFrom("#FFE1E5EC"),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center
            };
            TextBlock categorySymbol = new()
            {
                Text = category.Symbol,
                Foreground = BrushFrom("#FF9EADCB"),
                FontFamily = new FontFamily("Segoe UI Symbol"),
                FontSize = 16,
                Width = 26,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            buttonContent.Children.Add(categoryTitle);
            buttonContent.Children.Add(categorySymbol);
            categoryButton.Content = buttonContent;
            categoryButton.Click += (_, _) => SelectCategory(category);

            categoryButtons.Add(category.Id, categoryButton);
            navigationButtons.Children.Add(categoryButton);
        }

        Border settingsCard = new()
        {
            Width = Math.Min(1060, Math.Max(820, ActualWidth * 0.86)),
            Height = Math.Min(660, Math.Max(500, ActualHeight * 0.88)),
            MaxWidth = 1120,
            MaxHeight = ActualHeight * 0.94,
            Background = BrushFrom("#FF222630"),
            BorderBrush = BrushFrom("#FF48505E"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            ClipToBounds = true,
            Child = windowLayout
        };

        ModalOverlay.Children.Add(settingsCard);
        ModalOverlay.Visibility = Visibility.Visible;
        SelectCategory(SettingsCategories[0]);
    }

    private void BuildSettingsCategoryContent(
        SettingsCategoryDefinition category,
        StackPanel content)
    {
        content.Children.Clear();

        content.Children.Add(new TextBlock
        {
            Text = category.Title.ToUpperInvariant(),
            Foreground = BrushFrom("#FFE5E9F0"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 20)
        });

        if (category.Id == "general")
        {
            AddSettingsSectionHeading(content, "РЕЖИМ РАБОТЫ");

            string description = _isAdvancedMode
                ? "Сейчас открыт продвинутый режим. Вернитесь к простому интерфейсу, чтобы использовать базовый режим конфигуратора."
                : "Продвинутый режим предназначен для создания композиций, настройки слоёв и работы с анимациями.";

            string actionText = _isAdvancedMode
                ? "Вернуться в простой режим"
                : "Открыть продвинутый режим";

            AddSettingsActionRow(
                content,
                "Продвинутый режим",
                description,
                actionText,
                () =>
                {
                    CloseModal();
                    if (_isAdvancedMode)
                        ExitAdvancedMode();
                    else
                        RequestAdvancedMode();
                });
            return;
        }

        string sectionHeading = category.Id switch
        {
            "appearance" => "ОФОРМЛЕНИЕ И ОТОБРАЖЕНИЕ",
            "controls" => "УПРАВЛЕНИЕ",
            "device" => "ПОДКЛЮЧЕНИЕ УСТРОЙСТВА",
            "profiles" => "ПАРАМЕТРЫ ПРОФИЛЕЙ",
            _ => "СВЕДЕНИЯ О ПРОГРАММЕ"
        };

        AddSettingsSectionHeading(content, sectionHeading);
        AddSettingsPlaceholder(content);
    }

    private void AddSettingsSectionHeading(StackPanel content, string heading)
    {
        content.Children.Add(new TextBlock
        {
            Text = heading,
            Foreground = BrushFrom("#FFAFB9C9"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 11)
        });
    }

    private void AddSettingsActionRow(
        StackPanel content,
        string title,
        string description,
        string actionText,
        Action action)
    {
        Grid rowContent = new();
        rowContent.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(1, GridUnitType.Star)
        });
        rowContent.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        StackPanel descriptionPanel = new()
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 16, 0)
        };
        descriptionPanel.Children.Add(new TextBlock
        {
            Text = title,
            Foreground = BrushFrom("#FFE5E9F0"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold
        });
        descriptionPanel.Children.Add(new TextBlock
        {
            Text = description,
            Foreground = BrushFrom("#FF929CAC"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 16,
            Margin = new Thickness(0, 5, 0, 0),
            MaxWidth = 470
        });
        rowContent.Children.Add(descriptionPanel);

        Button actionButton = new()
        {
            Content = actionText,
            MinWidth = 184,
            Height = 36,
            Padding = new Thickness(12, 5, 12, 5),
            Background = BrushFrom("#FF405987"),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10,
            Cursor = Cursors.Hand,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Template = RoundedToolbarButtonTemplate(8)
        };
        actionButton.Click += (_, _) => action();
        Grid.SetColumn(actionButton, 1);
        rowContent.Children.Add(actionButton);

        Border rowCard = new()
        {
            Background = BrushFrom("#FF282D38"),
            BorderBrush = BrushFrom("#FF3C4452"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(16, 14, 14, 14),
            Child = rowContent,
            Margin = new Thickness(0, 0, 0, 18)
        };
        content.Children.Add(rowCard);

        Border divider = new()
        {
            Height = 1,
            Background = BrushFrom("#FF363D49"),
            Margin = new Thickness(0, 0, 0, 18)
        };
        content.Children.Add(divider);
    }

    private void AddSettingsPlaceholder(StackPanel content)
    {
        Border placeholder = new()
        {
            Background = BrushFrom("#FF282D38"),
            BorderBrush = BrushFrom("#FF3A424F"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(16)
        };
        placeholder.Child = new TextBlock
        {
            Text = "В этом разделе пока нет доступных параметров. Настройки будут добавляться сюда по мере реализации соответствующих функций.",
            Foreground = BrushFrom("#FF929CAC"),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 10,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 16
        };
        content.Children.Add(placeholder);
    }

    private sealed class SettingsCategoryDefinition
    {
        public SettingsCategoryDefinition(string id, string title, string symbol)
        {
            Id = id;
            Title = title;
            Symbol = symbol;
        }

        public string Id { get; }

        public string Title { get; }

        public string Symbol { get; }
    }
}
