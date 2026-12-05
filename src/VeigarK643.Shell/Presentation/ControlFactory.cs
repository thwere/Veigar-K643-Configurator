using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VeigarK643.Shell.Presentation;

// ControlFactory builds every reusable piece of chrome: buttons, headings,
// text boxes, combo boxes, context menus and colour swatches.
// All methods here are pure presentation: they take data and return a visual.
// The logic that wires clicks to editor actions stays in the MainWindow
// partial classes and passes callbacks in. This keeps behaviour identical
// while giving design work a single place to touch.
internal static class ControlFactory
{
    private static Brush Brush(string color) => AppTheme.Brush(color);

    internal static ControlTemplate RoundedToolbarButtonTemplate(double radius)
    {
        FrameworkElementFactory border = new(typeof(Border));
        border.Name = "Surface";
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        border.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        FrameworkElementFactory content = new(typeof(ContentPresenter));
        content.SetBinding(ContentPresenter.HorizontalAlignmentProperty, new Binding("HorizontalContentAlignment") { RelativeSource = RelativeSource.TemplatedParent });
        content.SetBinding(ContentPresenter.VerticalAlignmentProperty, new Binding("VerticalContentAlignment") { RelativeSource = RelativeSource.TemplatedParent });
        content.SetBinding(FrameworkElement.MarginProperty, new Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });
        border.AppendChild(content);
        ControlTemplate template = new(typeof(Button)) { VisualTree = border };
        Trigger hover = new() { Property = Button.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, Brush(AppTheme.Colors.SurfaceHover), "Surface"));
        template.Triggers.Add(hover);
        Trigger pressed = new() { Property = Button.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.78));
        template.Triggers.Add(pressed);
        return template;
    }

    internal static FontFamily IconFontFor(string glyph) =>
        glyph is "\uE70F" or "\uE75C" or "\uE76D"
            ? new FontFamily(AppTheme.Fonts.Icons)
            : new FontFamily(AppTheme.Fonts.Symbols);

    internal static Button CreateToolbarButton(string glyph, string tooltip, Action action)
    {
        Button button = new()
        {
            Content = new TextBlock { Text = glyph, Tag = "Icon", FontFamily = new FontFamily(AppTheme.Fonts.Icons), FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            Width = 42, Height = 34, Margin = new Thickness(2, 0, 2, 0), ToolTip = null,
            Foreground = Brush("#FFDCE0E8"), Background = Brush(AppTheme.Colors.Surface),
            BorderThickness = new Thickness(0), Template = RoundedToolbarButtonTemplate(8),
            Cursor = Cursors.Hand, Focusable = false
        };
        button.Click += (_, _) => action();
        return button;
    }

    internal static Button CreatePanelButton(string text) => new()
    {
        Content = text, Height = 34, HorizontalContentAlignment = HorizontalAlignment.Center,
        Foreground = Brush(AppTheme.Colors.TextPrimary), Background = Brush("#FF343945"),
        BorderThickness = new Thickness(0), Template = RoundedToolbarButtonTemplate(9),
        Cursor = Cursors.Hand, Focusable = false
    };

    internal static TextBlock CreateHeadingText(string value, bool primary = false)
    {
        TextBlock text = new()
        {
            Text = value,
            Tag = primary ? "MainHeading" : "Heading",
            FontFamily = new FontFamily(AppTheme.Fonts.Ui),
            FontSize = primary ? 15 : 14,
            FontWeight = FontWeights.SemiBold,
            FontStretch = FontStretches.SemiExpanded,
            SnapsToDevicePixels = true
        };
        return text;
    }

    internal static void ApplyTextBlockPresentation(TextBlock text)
    {
        string role = text.Tag as string ?? "Standard";
        if (role == "Icon") return;

        if (role is "Heading" or "MainHeading")
        {
            // Use a native UI font and real glyph shaping. No inserted spacer
            // characters, per-character runs, outlines or synthetic shadows.
            text.FontFamily = new FontFamily(AppTheme.Fonts.Ui);
            text.FontWeight = FontWeights.SemiBold;
            text.FontStretch = FontStretches.SemiExpanded;
            text.FontSize = role == "MainHeading" ? 15 : 14;
            text.SnapsToDevicePixels = true;
            return;
        }

        string family = role switch
        {
            "Title" => AppTheme.Fonts.Title,
            "Status" => AppTheme.Fonts.Ui,
            _ => AppTheme.Fonts.Body
        };
        text.FontFamily = new FontFamily(family);
        text.FontSize = role switch { "Title" => 15, "Button" => 11, _ => 10 };
        if (role == "Status") text.FontWeight = FontWeights.Normal;
    }

    internal static void SetHeadingText(TextBlock? text, string value)
    {
        if (text is null) return;
        text.Text = value;
        ApplyTextBlockPresentation(text);
    }

    internal static TextBox CreateRoundedTextBox(string text = "")
    {
        TextBox box = new() { Text = text, Height = 32, Padding = new Thickness(9, 0, 9, 0), FontSize = 12, Background = Brush(AppTheme.Colors.InputBackground), Foreground = Brush(AppTheme.Colors.TextPrimary), BorderThickness = new Thickness(0), CaretBrush = Brush(AppTheme.Colors.TextPrimary), VerticalContentAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap, AcceptsReturn = false, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden };
        ControlTemplate template = new(typeof(TextBox)); FrameworkElementFactory border = new(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty)); border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        FrameworkElementFactory host = new(typeof(ScrollViewer)); host.Name = "PART_ContentHost"; host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled); host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden); host.SetValue(FrameworkElement.MarginProperty, new Thickness(0)); border.AppendChild(host); template.VisualTree = border; box.Template = template; return box;
    }

    internal static TextBox CreatePlaceholderTextBox(string placeholder, string value = "")
    {
        TextBox box = CreateRoundedTextBox(value); box.Tag = placeholder;
        ControlTemplate template = new(typeof(TextBox)); FrameworkElementFactory grid = new(typeof(Grid));
        FrameworkElementFactory bg = new(typeof(Border)); bg.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty)); bg.SetValue(Border.CornerRadiusProperty, new CornerRadius(7)); grid.AppendChild(bg);
        FrameworkElementFactory host = new(typeof(ScrollViewer)); host.Name = "PART_ContentHost"; host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled); host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden); host.SetValue(FrameworkElement.MarginProperty, new Thickness(0)); grid.AppendChild(host);
        FrameworkElementFactory hint = new(typeof(TextBlock)); hint.Name = "Watermark"; hint.SetBinding(TextBlock.TextProperty, new Binding("Tag") { RelativeSource = RelativeSource.TemplatedParent }); hint.SetValue(TextBlock.ForegroundProperty, Brush(AppTheme.Colors.TextFaint)); hint.SetValue(FrameworkElement.MarginProperty, new Thickness(9, 0, 0, 0)); hint.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); hint.SetValue(UIElement.IsHitTestVisibleProperty, false); hint.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed); grid.AppendChild(hint);
        template.VisualTree = grid; Trigger empty = new() { Property = TextBox.TextProperty, Value = "" }; empty.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "Watermark")); template.Triggers.Add(empty); box.Template = template; return box;
    }

    internal static ComboBox CreateDarkComboBox(IEnumerable<string> values, string selected)
    {
        ComboBox combo = new() { ItemsSource = values, SelectedItem = selected, Height = 32, Foreground = Brush(AppTheme.Colors.TextPrimary), Background = Brush("#FF292D37"), BorderThickness = new Thickness(0), Padding = new Thickness(9, 4, 9, 4), IsTextSearchEnabled = false };
        Style itemStyle = new(typeof(ComboBoxItem));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brush(AppTheme.Colors.TextPrimary))); itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#FF292D37"))); itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 7, 9, 7))); itemStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        Trigger hover = new() { Property = ComboBoxItem.IsHighlightedProperty, Value = true }; hover.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#FF3A414D"))); itemStyle.Triggers.Add(hover); combo.ItemContainerStyle = itemStyle;
        ControlTemplate template = new(typeof(ComboBox)); FrameworkElementFactory root = new(typeof(Grid));
        FrameworkElementFactory surface = new(typeof(Border)); surface.SetValue(Border.BackgroundProperty, Brush("#FF292D37")); surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(7)); root.AppendChild(surface);
        FrameworkElementFactory selectedPresenter = new(typeof(ContentPresenter)); selectedPresenter.SetValue(ContentPresenter.MarginProperty, new Thickness(9, 0, 28, 0)); selectedPresenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center); selectedPresenter.SetBinding(ContentPresenter.ContentProperty, new Binding("SelectionBoxItem") { RelativeSource = RelativeSource.TemplatedParent }); root.AppendChild(selectedPresenter);
        FrameworkElementFactory arrow = new(typeof(TextBlock)); arrow.SetValue(TextBlock.TextProperty, "⌄"); arrow.SetValue(TextBlock.ForegroundProperty, Brush(AppTheme.Colors.TextSecondary)); arrow.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right); arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center); arrow.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 9, 0)); root.AppendChild(arrow);
        FrameworkElementFactory toggle = new(typeof(ToggleButton)); toggle.Name = "PART_ToggleButton"; toggle.SetValue(Control.BackgroundProperty, Brushes.Transparent); toggle.SetValue(Control.BorderThicknessProperty, new Thickness(0)); toggle.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsDropDownOpen") { RelativeSource = RelativeSource.TemplatedParent, Mode = BindingMode.TwoWay }); root.AppendChild(toggle);
        FrameworkElementFactory popup = new(typeof(Popup)); popup.Name = "PART_Popup"; popup.SetValue(Popup.PlacementProperty, PlacementMode.Bottom); popup.SetValue(Popup.AllowsTransparencyProperty, true); popup.SetBinding(Popup.IsOpenProperty, new Binding("IsDropDownOpen") { RelativeSource = RelativeSource.TemplatedParent });
        FrameworkElementFactory popupBg = new(typeof(Border)); popupBg.SetValue(Border.BackgroundProperty, Brush("#FF292D37")); popupBg.SetValue(Border.CornerRadiusProperty, new CornerRadius(7)); popupBg.SetValue(Border.PaddingProperty, new Thickness(3)); FrameworkElementFactory items = new(typeof(ItemsPresenter)); popupBg.AppendChild(items); popup.AppendChild(popupBg); root.AppendChild(popup); template.VisualTree = root; combo.Template = template;
        combo.PreviewMouseWheel += (_, e) => { if (!combo.IsDropDownOpen) e.Handled = true; };
        return combo;
    }

    internal static ContextMenu CreateDarkContextMenu(Button target)
    {
        ContextMenu menu = new()
        {
            Placement = PlacementMode.Bottom, PlacementTarget = target,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), HasDropShadow = true
        };
        FrameworkElementFactory menuSurface = new(typeof(Border));
        menuSurface.SetValue(Border.BackgroundProperty, Brush(AppTheme.Colors.CardBackground));
        menuSurface.SetValue(Border.BorderBrushProperty, Brush("#FF3A3F4A"));
        menuSurface.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        menuSurface.SetValue(Border.PaddingProperty, new Thickness(4));
        FrameworkElementFactory itemsPresenter = new(typeof(ItemsPresenter));
        menuSurface.AppendChild(itemsPresenter);
        menu.Template = new ControlTemplate(typeof(ContextMenu)) { VisualTree = menuSurface };
        Style itemStyle = new(typeof(MenuItem));
        itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brush(AppTheme.Colors.TextPrimary)));
        itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(14, 8, 28, 8)));
        itemStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        itemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        ControlTemplate itemTemplate = new(typeof(MenuItem));
        FrameworkElementFactory surface = new(typeof(Border));
        surface.Name = "MenuSurface";
        surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        surface.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        FrameworkElementFactory presenter = new(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        presenter.SetValue(ContentPresenter.MarginProperty, new Thickness(8, 3, 8, 3));
        surface.AppendChild(presenter);
        itemTemplate.VisualTree = surface;
        Trigger hover = new() { Property = MenuItem.IsHighlightedProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, Brush("#FF3A414D"), "MenuSurface"));
        itemTemplate.Triggers.Add(hover);
        itemStyle.Setters.Add(new Setter(Control.TemplateProperty, itemTemplate));
        menu.ItemContainerStyle = itemStyle;
        return menu;
    }

    internal static StackPanel BuildColorSwatches(Action<string> choose, string selected)
    {
        StackPanel row = new() { Orientation = Orientation.Horizontal };
        foreach (string color in AppTheme.Colors.SwatchPalette)
        {
            Button swatch = new() { Width = 25, Height = 25, Margin = new Thickness(0, 0, 7, 0), Padding = new Thickness(0), Background = Brush(color), BorderBrush = Brush(color == selected ? AppTheme.Colors.SwatchSelectedBorder : AppTheme.Colors.SwatchBorder), BorderThickness = new Thickness(color == selected ? 2 : 1), Cursor = Cursors.Hand, ToolTip = null };
            swatch.Click += (_, _) => { choose(color); foreach (Button item in row.Children.OfType<Button>()) item.BorderThickness = new Thickness(1); swatch.BorderThickness = new Thickness(2); };
            row.Children.Add(swatch);
        }
        return row;
    }
}
