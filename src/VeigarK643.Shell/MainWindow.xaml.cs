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
using VeigarK643.Shell.Presentation.Views;

namespace VeigarK643.Shell;

public partial class MainWindow : Window
{
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpDoNotRound = 1;

    private enum EditorTool { Brush, Fill, Select, Eraser, Eyedropper, ExperimentalInput }
    private readonly Dictionary<string, List<Border>> _keyGlows = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Rect>> _keyBounds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Color> _keyColors = new(StringComparer.Ordinal);
    private readonly HashSet<string> _selectedKeys = new(StringComparer.Ordinal);
    private readonly List<EditorGroup> _groups = new();
    private readonly Stack<EditorSnapshot> _undoHistory = new();
    private readonly Stack<EditorSnapshot> _redoHistory = new();
    private const int HistoryLimit = 250;
    private const long MaxProfileFileBytes = 1024 * 1024;
    private static readonly JsonSerializerOptions LayoutJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };
    private static readonly JsonSerializerOptions ProfileJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        MaxDepth = 16
    };
    private const int MaxGroupsPerProfile = 15;
    private readonly List<ToggleButton> _toolButtons = new();
    private readonly string _profilesDirectory = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VeigarConfig", "Profiles");
    private readonly string _profileOrderPath = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VeigarConfig", "Profiles", "profiles.order");
    private readonly List<string> _profileOrder = new();
    private string _activeProfileName = "Основной";
    private string _activeProfileColor = Presentation.AppTheme.Colors.Accent;
    private string _dialogColor = Presentation.AppTheme.Colors.Accent;
    private IntPtr _deviceNotification = IntPtr.Zero;
    private int _reconnectAttempts;
    private bool _continueReconnectAttempts;
    private bool _reconnectBurstAnySendSucceeded;
    private bool _forceHardwareFrameOnNextTick;
    private string? _lastHardwareFrameSignature;
    private EditorTool _activeTool = EditorTool.Brush;
    private Color _currentColor = Color.FromRgb(109, 140, 255);
    private bool _toolsPanelIsOpen;
    private bool _isPointerDown;
    private bool _isMarquee;
    private bool _shiftAtStart;
    private Point _dragStart;
    private string? _lastPaintedKey;
    private Rectangle? _marquee;
    private Canvas? _colorField;
    private Ellipse? _colorThumb;
    private Border? _colorPreview;
    private TextBox? _colorHexText;
    private TextBlock? _colorToolHeading;
    private TextBlock? _activeToolHeading;
    private StackPanel? _colorSettingsSection;
    private Border? _groupSettingsPanel;
    private Button? _profileButton;
    private WorkspaceView? _workspaceView;
    private ShellViewModel? _shellViewModel;
    private InspectorViewModel? _inspectorViewModel;
    private GroupEditor? _groupEditorView;
    private Popup? _profilesPopup;
    private ProfilesFlyout? _profilesFlyoutView;
    private ProfilesFlyoutViewModel? _profilesFlyoutViewModel;
    private Point _profileDragStartPoint;
    private ProfileItemViewModel? _profileDragSource;
    private bool _profileDragWasStarted;
    private bool _strokeUndoPushed;
    private bool _isGroupRemapping;
    private EditorGroup? _remappingGroup;
    private readonly List<Color> _recentColors = new();
    private StackPanel? _recentColorsPanel;
    private StackPanel? _groupManagerContent;
    private TextBlock? _colorHintText;
    private Slider? _hueSlider;
    private double _selectedHue;
    private double _selectedValue = 1;
    private double _selectedSaturation = 1;
    private readonly DispatcherTimer _profileSaveTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private const int ReconnectBurstAttempts = 8;
    private readonly DispatcherTimer _reconnectTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private readonly DispatcherTimer _hardwareUpdateTimer = new() { Interval = TimeSpan.FromMilliseconds(45) };


    private WorkspaceView Workspace => _workspaceView ?? throw new InvalidOperationException("Workspace view has not been initialized.");
    private StackPanel ToolbarHost => Workspace.ToolRailHost;
    private Canvas KeyGlowCanvas => Workspace.KeyGlowCanvasControl;
    private Canvas SelectionOverlayCanvas => Workspace.SelectionOverlayCanvasControl;
    private Canvas KeyPressOverlayCanvas => Workspace.KeyPressOverlayCanvasControl;
    private Canvas KeyHitboxCanvas => Workspace.KeyHitboxCanvasControl;
    private Inspector _inspectorView => Workspace.InspectorViewControl;
    private TextBlock ToolStatusText => Workspace.ToolStatusTextControl;
    private TextBlock ShortcutHintsText => Workspace.ShortcutHintsTextControl;
    private Grid ModalOverlay => Workspace.ModalOverlayControl;
    private ContentControl ModalContentHost => Workspace.ModalContentHostControl;
    private FrameworkElement ToolsPanel => Workspace.InspectorViewControl;

    static MainWindow()
    {
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.LoadedEvent,
            new RoutedEventHandler(ApplyHeadingLetterSpacing), true);
    }

    public MainWindow()
    {
        InitializeComponent();
        _workspaceView = new WorkspaceView();
        AppShellView.WorkspaceHostControl.Content = _workspaceView;
        _shellViewModel = new ShellViewModel(ToggleProfilesFlyout,
            () => WindowState = WindowState.Minimized,
            Close);
        AppShellView.DataContext = _shellViewModel;
        _profileButton = AppShellView.ProfileButtonControl;
        CreateKeyVisuals();
        BuildToolbar();
        BuildToolsPanel();
        SetActiveTool(EditorTool.Brush);
        ShowGroupsManager();
        SourceInitialized += MainWindow_SourceInitialized;
        PreviewKeyDown += MainWindow_PreviewKeyDown;
        Closed += (_, _) =>
        {
            StopPhysicalKeyboardCapture();
            StopPhysicalInputMonitoring();
            _profileSaveTimer.Stop();
            _hardwareUpdateTimer.Stop();
            _reconnectTimer.Stop();
            SaveCurrentProfile();
            if (_deviceNotification != IntPtr.Zero) UnregisterDeviceNotification(_deviceNotification);
        };
        Deactivated += (_, _) => ReleasePointer();
        InitializeProfiles();
        UpdateProfileButton();
        _reconnectTimer.Start();
        _hardwareUpdateTimer.Tick += async (_, _) =>
        {
            _hardwareUpdateTimer.Stop();
            bool force = _forceHardwareFrameOnNextTick;
            _forceHardwareFrameOnNextTick = false;
            await SendHardwareFrameAsync(force: force);
        };
        _profileSaveTimer.Tick += (_, _) => { _profileSaveTimer.Stop(); SaveCurrentProfile(); };
        _reconnectTimer.Tick += async (_, _) =>
        {
            _reconnectTimer.Stop();
            bool sent = await SendHardwareFrameAsync(force: true);

            if (_continueReconnectAttempts)
            {
                // A fresh USB enumeration can precede the keyboard's RGB engine being ready.
                // Keep replaying the complete frame for a short stabilization window even
                // after HidD_SetFeature starts returning success.
                _reconnectBurstAnySendSucceeded |= sent;
                _reconnectAttempts++;
                if (_reconnectAttempts < ReconnectBurstAttempts)
                {
                    _reconnectTimer.Start();
                    return;
                }

                _reconnectAttempts = 0;
                _continueReconnectAttempts = false;
                bool restored = _reconnectBurstAnySendSucceeded;
                _reconnectBurstAnySendSucceeded = false;

                if (_activeTool == EditorTool.ExperimentalInput)
                {
                    ToolStatusText.Text = restored
                        ? "Подсветка восстановлена."
                        : "Не удалось восстановить подсветку автоматически. Проверьте USB-подключение.";
                }
                return;
            }

            if (sent)
            {
                _reconnectAttempts = 0;
            }
            else
            {
                _reconnectAttempts++;
                if (_reconnectAttempts < 10)
                    _reconnectTimer.Start();
            }
        };
    }

    private static void ApplyHeadingLetterSpacing(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBlock text) return;
        ApplyTextBlockPresentation(text);
    }

    // Presentation logic now lives in Presentation/ControlFactory.cs.
    // These thin wrappers keep every existing call site unchanged and make the
    // split explicit: functional partials delegate, the factory owns the visuals.
    private static void ApplyTextBlockPresentation(TextBlock text) =>
        Presentation.ControlFactory.ApplyTextBlockPresentation(text);

    private static TextBlock CreateHeadingText(string value, bool primary = false) =>
        Presentation.ControlFactory.CreateHeadingText(value, primary);

    private static void SetHeadingText(TextBlock? text, string value) =>
        Presentation.ControlFactory.SetHeadingText(text, value);

}
