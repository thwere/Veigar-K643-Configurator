using System;
using System.Windows.Media;

namespace VeigarK643.Shell.Presentation;

// AppTheme is the single source of truth for how the application looks.
// It contains only presentation values: colours, fonts and geometry tokens.
// No editor, HID or storage logic belongs here. Design work happens here and
// inside ControlFactory; functional code should never hard-code a colour.
internal static class AppTheme
{
    // Colours used across the window. Keep the ARGB strings identical to the
    // values that were previously scattered through the code-behind, so this
    // extraction does not change the rendered result.
    internal static class Colors
    {
        internal const string WindowBackground = "#FF191B22";
        internal const string TitleBarBackground = "#FF242730";
        internal const string TitleBarBorder = "#FF3A3D47";
        internal const string ToolbarBackground = "#FF20232B";
        internal const string ToolbarBorder = "#FF353944";
        internal const string PanelBackground = "#FF22252E";
        internal const string PanelBorder = "#FF383C47";
        internal const string CardBackground = "#FF252832";
        internal const string CardBorder = "#FF4A505D";

        internal const string TextPrimary = "#FFE3E5EA";
        internal const string TextSecondary = "#FF9DA4B2";
        internal const string TextMuted = "#FF89919F";
        internal const string TextFaint = "#FF747C8B";
        internal const string TextTitle = "#FFE5E8EF";

        internal const string Surface = "#FF2A2E38";
        internal const string SurfaceHover = "#FF3A3E48";
        internal const string SurfaceActive = "#FF515A6B";
        internal const string SurfaceActiveBorder = "#FF818B9F";
        internal const string SurfaceBorder = "#FF3E4350";
        internal const string InputBackground = "#FF191B22";
        internal const string InputSurface = "#FF292D37";
        internal const string DeleteBackground = "#FF8F302F";
        internal const string Danger = "#FFFF6666";

        // Toolbar/list icon foregrounds and secondary chrome details.
        internal const string IconForeground = "#FFDCE0E8";
        internal const string IconMuted = "#FFB8BEC9";
        internal const string DragHandle = "#FF818A99";
        internal const string Separator = "#FF515763";
        internal const string ProfileBorder = "#FF515866";
        internal const string CardBorderSoft = "#FF3A3F4A";
        internal const string Divider = "#FF414652";
        internal const string ListActive = "#FF3A414F";
        internal const string SelectionAccent = "#FF9DB7FF";
        internal const string Accent = "#FF6D8CFF";
        internal const string SwatchSelectedBorder = "#FFFFFFFF";
        internal const string SwatchBorder = "#FF4A4F5B";

        // Named colour palette offered by the group/profile editors.
        internal static readonly string[] SwatchPalette =
        {
            "#FFE85D5D", "#FFFFA94D", "#FFFFD166", "#FF65C18C", "#FF4DB6AC",
            "#FF5B9BFF", "#FF9B7BFF", "#FFE879B9", "#FFB8BEC9"
        };
    }

    // Font families referenced by the UI. Heading/title/icon families are kept
    // here so typography can be changed in one place later.
    internal static class Fonts
    {
        internal const string Body = "Colville";
        internal const string Ui = "Segoe UI";
        internal const string Title = "Dungeon";
        internal const string Icons = "Segoe MDL2 Assets";
        internal const string Symbols = "Segoe UI Symbol";
    }

    // Corner-radius scale. Values mirror the radii previously used inline so
    // the extraction does not change the rendered result; the design pass can
    // consolidate them later.
    internal static class Radii
    {
        internal const double Micro = 4;
        internal const double Small = 5;
        internal const double Medium = 8;
        internal const double Large = 10;
        internal const double Card = 18;
        internal const double Pill = 17;
    }

    // Creates a brush from an ARGB hex string. Matches the previous
    // BrushFrom behaviour exactly: a fresh, unfrozen brush per call, so any
    // later mutation by a caller behaves the same as before.
    internal static Brush Brush(string color)
    {
        return (Brush)new BrushConverter().ConvertFromString(color)!;
    }
}
