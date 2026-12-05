using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

using VeigarK643.Shell.Presentation;
namespace VeigarK643.Shell;

public partial class MainWindow : Window
{
    private const int WmInput = 0x00FF;
    private const int WmInputDeviceChange = 0x00FE;
    private const uint RidInput = 0x10000003;
    private const uint RidiDeviceName = 0x20000007;
    private const uint RimTypeKeyboard = 1;
    private const ushort RiKeyBreak = 0x0001;
    private const ushort RiKeyE0 = 0x0002;
    private const ushort RiKeyE1 = 0x0004;
    private const uint RidevRemove = 0x00000001;
    private const uint RidevNoLegacy = 0x00000030;
    private const uint GidcArrival = 1;
    private const uint RidevInputSink = 0x00000100;
    private const uint RidevDevNotify = 0x00002000;
    private const uint GidcRemoval = 2;
    private const string VeigarVendorProduct = "VID_258A&PID_0049";

    private bool _rawInputRegistered;
    private bool _physicalInputCaptureActive;
    private readonly Dictionary<IntPtr, bool> _physicalInputDeviceMatchCache = new();
    private readonly Dictionary<string, HashSet<IntPtr>> _physicalInputSourcesByKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Border>> _physicalInputOverlays = new(StringComparer.Ordinal);

    // Scan-code Set 1 mappings are position-based and do not depend on the active Windows layout.
    private static readonly Dictionary<(ushort MakeCode, bool Extended), string> PhysicalScanCodeMap = new()
    {
        [(0x01, false)] = "Escape",
        [(0x02, false)] = "D1", [(0x03, false)] = "D2", [(0x04, false)] = "D3",
        [(0x05, false)] = "D4", [(0x06, false)] = "D5", [(0x07, false)] = "D6",
        [(0x08, false)] = "D7", [(0x09, false)] = "D8", [(0x0A, false)] = "D9",
        [(0x0B, false)] = "D0", [(0x0C, false)] = "OemMinus", [(0x0D, false)] = "OemPlus",
        [(0x0E, false)] = "Back", [(0x0F, false)] = "Tab",
        [(0x10, false)] = "Q", [(0x11, false)] = "W", [(0x12, false)] = "E",
        [(0x13, false)] = "R", [(0x14, false)] = "T", [(0x15, false)] = "Y",
        [(0x16, false)] = "U", [(0x17, false)] = "I", [(0x18, false)] = "O",
        [(0x19, false)] = "P", [(0x1A, false)] = "OemOpenBrackets", [(0x1B, false)] = "Oem6",
        [(0x1C, false)] = "Return", [(0x1D, false)] = "LeftCtrl",
        [(0x1E, false)] = "A", [(0x1F, false)] = "S", [(0x20, false)] = "D",
        [(0x21, false)] = "F", [(0x22, false)] = "G", [(0x23, false)] = "H",
        [(0x24, false)] = "J", [(0x25, false)] = "K", [(0x26, false)] = "L",
        [(0x27, false)] = "Oem1", [(0x28, false)] = "OemQuotes", [(0x29, false)] = "Oem3",
        [(0x2A, false)] = "LeftShift", [(0x2B, false)] = "Oem5",
        [(0x2C, false)] = "Z", [(0x2D, false)] = "X", [(0x2E, false)] = "C",
        [(0x2F, false)] = "V", [(0x30, false)] = "B", [(0x31, false)] = "N",
        [(0x32, false)] = "M", [(0x33, false)] = "OemComma", [(0x34, false)] = "OemPeriod",
        [(0x35, false)] = "OemQuestion", [(0x36, false)] = "RightShift",
        [(0x38, false)] = "LeftAlt", [(0x39, false)] = "Space", [(0x3A, false)] = "Capital",
        [(0x3B, false)] = "F1", [(0x3C, false)] = "F2", [(0x3D, false)] = "F3",
        [(0x3E, false)] = "F4", [(0x3F, false)] = "F5", [(0x40, false)] = "F6",
        [(0x41, false)] = "F7", [(0x42, false)] = "F8", [(0x43, false)] = "F9",
        [(0x44, false)] = "F10", [(0x45, false)] = "NumLock",
        [(0x47, false)] = "NumPad7", [(0x48, false)] = "NumPad8", [(0x49, false)] = "NumPad9",
        [(0x4A, false)] = "Subtract", [(0x4B, false)] = "NumPad4",
        [(0x4C, false)] = "NumPad5", [(0x4D, false)] = "NumPad6",
        [(0x37, false)] = "Multiply",
        [(0x4E, false)] = "Add", [(0x4F, false)] = "NumPad1",
        [(0x50, false)] = "NumPad2", [(0x51, false)] = "NumPad3",
        [(0x52, false)] = "NumPad0", [(0x53, false)] = "Decimal",
        [(0x57, false)] = "F11", [(0x58, false)] = "F12",

        [(0x1C, true)] = "Return", [(0x1D, true)] = "RightCtrl",
        [(0x35, true)] = "Divide", [(0x37, true)] = "PrtSc",
        [(0x38, true)] = "RightAlt", [(0x48, true)] = "Up",
        [(0x4B, true)] = "Left", [(0x4D, true)] = "Right",
        [(0x50, true)] = "Down", [(0x5B, true)] = "LWin"
    };

    private void InitializePhysicalInputMonitoring()
    {
        if (!SetRawInputMode(suppressLegacyMessages: false))
            Debug.WriteLine("Veigar K643 Raw Input monitor registration failed.");
    }

    private bool StartPhysicalKeyboardCapture()
    {
        if (_physicalInputCaptureActive) return true;

        if (!SetRawInputMode(suppressLegacyMessages: true))
            return false;

        _physicalInputDeviceMatchCache.Clear();
        _physicalInputSourcesByKey.Clear();
        ToolStatusText.Text = "Ожидание физического ввода от Veigar K643 (USB VID_258A / PID_0049)…";
        return true;
    }

    private bool SetRawInputMode(bool suppressLegacyMessages)
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            if (suppressLegacyMessages)
                ToolStatusText.Text = "Не удалось запустить физический ввод: окно ещё не создано.";
            return false;
        }

        RawInputDevice[] devices =
        {
            new()
            {
                UsagePage = 0x01,
                Usage = 0x06,
                // Passive monitoring refreshes NumLock's firmware indicator.
                // Capture mode also suppresses legacy keyboard messages to this application.
                Flags = RidevInputSink | RidevDevNotify | (suppressLegacyMessages ? RidevNoLegacy : 0),
                Target = hwnd
            }
        };

        if (!RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RawInputDevice>()))
        {
            int error = Marshal.GetLastWin32Error();
            if (suppressLegacyMessages)
                ToolStatusText.Text = $"Не удалось включить Raw Input (ошибка Windows {error}).";
            Debug.WriteLine($"Veigar K643 Raw Input registration failed: {error}");
            return false;
        }

        _rawInputRegistered = true;
        _physicalInputCaptureActive = suppressLegacyMessages;
        return true;
    }

    private void StopPhysicalKeyboardCapture()
    {
        if (_physicalInputCaptureActive && !SetRawInputMode(suppressLegacyMessages: false))
            StopPhysicalInputMonitoring();

        ClearPhysicalInputState();
    }

    private void StopPhysicalInputMonitoring()
    {
        if (_rawInputRegistered)
        {
            RawInputDevice[] devices =
            {
                new()
                {
                    UsagePage = 0x01,
                    Usage = 0x06,
                    Flags = RidevRemove,
                    Target = IntPtr.Zero
                }
            };
            if (!RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RawInputDevice>()))
                Debug.WriteLine($"Veigar K643 Raw Input removal failed: {Marshal.GetLastWin32Error()}");
            _rawInputRegistered = false;
        }

        _physicalInputCaptureActive = false;
        ClearPhysicalInputState();
    }

    private void ClearPhysicalInputState()
    {
        foreach (string key in _physicalInputOverlays.Keys)
            SetPhysicalInputKeyVisual(key, false);
        _physicalInputSourcesByKey.Clear();
        _physicalInputDeviceMatchCache.Clear();
    }

    private IntPtr HandlePhysicalRawInput(IntPtr hwnd, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        try
        {
            uint headerSize = (uint)Marshal.SizeOf<RawInputHeader>();
            uint size = 0;
            uint queryResult = GetRawInputData(lParam, RidInput, IntPtr.Zero, ref size, headerSize);
            if (queryResult != uint.MaxValue &&
                size >= headerSize + (uint)Marshal.SizeOf<RawKeyboard>() &&
                size <= 64 * 1024)
            {
                IntPtr buffer = Marshal.AllocHGlobal((int)size);
                try
                {
                    uint copiedSize = size;
                    uint copied = GetRawInputData(lParam, RidInput, buffer, ref copiedSize, headerSize);
                    if (copied != uint.MaxValue && copied >= headerSize + (uint)Marshal.SizeOf<RawKeyboard>())
                    {
                        RawInputHeader header = Marshal.PtrToStructure<RawInputHeader>(buffer);
                        if (header.Type == RimTypeKeyboard && IsVeigarKeyboard(header.Device))
                        {
                            RawKeyboard keyboard = Marshal.PtrToStructure<RawKeyboard>(IntPtr.Add(buffer, (int)headerSize));
                            ProcessPhysicalKeyEvent(header.Device, keyboard);
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Veigar K643 Raw Input read failed: " + ex);
        }

        handled = true;
        // DefWindowProc performs the required cleanup for foreground WM_INPUT messages.
        return DefWindowProc(hwnd, WmInput, wParam, lParam);
    }

    private bool IsVeigarKeyboard(IntPtr deviceHandle)
    {
        if (deviceHandle == IntPtr.Zero) return false;
        if (_physicalInputDeviceMatchCache.TryGetValue(deviceHandle, out bool cached)) return cached;

        uint length = 0;
        uint result = GetRawInputDeviceInfo(deviceHandle, RidiDeviceName, IntPtr.Zero, ref length);
        if (result == uint.MaxValue || length == 0 || length > 64 * 1024)
        {
            _physicalInputDeviceMatchCache[deviceHandle] = false;
            return false;
        }

        string path;
        IntPtr pathBuffer = Marshal.AllocHGlobal(checked((int)length * sizeof(char)));
        try
        {
            uint capacity = length;
            result = GetRawInputDeviceInfo(deviceHandle, RidiDeviceName, pathBuffer, ref capacity);
            if (result == uint.MaxValue)
            {
                _physicalInputDeviceMatchCache[deviceHandle] = false;
                return false;
            }
            path = Marshal.PtrToStringUni(pathBuffer) ?? string.Empty;
        }
        finally
        {
            Marshal.FreeHGlobal(pathBuffer);
        }

        bool matches = path.Contains(VeigarVendorProduct, StringComparison.OrdinalIgnoreCase);
        _physicalInputDeviceMatchCache[deviceHandle] = matches;
        return matches;
    }

    private void ProcessPhysicalKeyEvent(IntPtr deviceHandle, RawKeyboard keyboard)
    {
        bool isExtended = (keyboard.Flags & RiKeyE0) != 0;
        bool isE1 = (keyboard.Flags & RiKeyE1) != 0;
        bool isKeyUp = (keyboard.Flags & RiKeyBreak) != 0;
        if (keyboard.MakeCode == 0x00 || keyboard.MakeCode == 0xFF || isE1)
        {
            if (_physicalInputCaptureActive)
                ToolStatusText.Text = $"K643: необработанный scan code {keyboard.MakeCode:X2} (E0={isExtended}, E1={isE1}).";
            return;
        }

        if (!PhysicalScanCodeMap.TryGetValue((keyboard.MakeCode, isExtended), out string? keyName) ||
            !_keyGlows.ContainsKey(keyName))
        {
            if (_physicalInputCaptureActive)
            {
                ToolStatusText.Text = $"K643: неизвестный scan code {keyboard.MakeCode:X2} (E0={isExtended}).";
                Debug.WriteLine($"Veigar K643 unmapped scan code: MakeCode=0x{keyboard.MakeCode:X2}, Flags=0x{keyboard.Flags:X4}, VKey=0x{keyboard.VirtualKey:X4}");
            }
            return;
        }

        // Re-apply the saved frame after the keyboard firmware changes its NumLock indicator.
        if (string.Equals(keyName, "NumLock", StringComparison.Ordinal))
            ScheduleHardwareFrame(force: true);

        if (!_physicalInputCaptureActive) return;

        if (!_physicalInputSourcesByKey.TryGetValue(keyName, out HashSet<IntPtr>? sources))
        {
            sources = new HashSet<IntPtr>();
            _physicalInputSourcesByKey[keyName] = sources;
        }

        bool wasPressed = sources.Count > 0;
        bool changed = isKeyUp ? sources.Remove(deviceHandle) : sources.Add(deviceHandle);
        if (!changed) return;

        bool isPressed = sources.Count > 0;
        if (!isPressed) _physicalInputSourcesByKey.Remove(keyName);
        if (wasPressed != isPressed)
        {
            SetPhysicalInputKeyVisual(keyName, isPressed);
            if (isPressed)
            {
                // Commit the currently selected palette color on the physical key-down edge.
                // Reset the brush's per-stroke de-duplication so each physical key is independent.
                _lastPaintedKey = null;
                PaintKey(keyName, _currentColor);
                _lastPaintedKey = null;
            }
        }

        ToolStatusText.Text = $"K643: {keyName} {(isKeyUp ? "отпущена" : "нажата")} · scan {keyboard.MakeCode:X2}{(isExtended ? " E0" : "")}";
        Debug.WriteLine($"Veigar K643 key {(isKeyUp ? "up" : "down")}: {keyName}; MakeCode=0x{keyboard.MakeCode:X2}; Flags=0x{keyboard.Flags:X4}; VKey=0x{keyboard.VirtualKey:X4}");
    }

    private void HandlePhysicalInputDeviceChange(IntPtr wParam, IntPtr lParam)
    {
        uint change = unchecked((uint)wParam.ToInt64());
        IntPtr device = lParam;

        if (change == GidcArrival)
        {
            _physicalInputDeviceMatchCache.Remove(device);
            if (IsVeigarKeyboard(device))
            {
                BeginHardwareReconnect();
                if (_physicalInputCaptureActive)
                    ToolStatusText.Text = "Veigar K643 подключена. Восстанавливаем подсветку…";
            }
            return;
        }

        if (change != GidcRemoval) return;

        bool wasVeigarDevice = _physicalInputDeviceMatchCache.TryGetValue(device, out bool matched) && matched;
        _physicalInputDeviceMatchCache.Remove(device);
        foreach (KeyValuePair<string, HashSet<IntPtr>> entry in _physicalInputSourcesByKey.ToArray())
        {
            if (!entry.Value.Remove(device)) continue;
            if (entry.Value.Count == 0)
            {
                _physicalInputSourcesByKey.Remove(entry.Key);
                SetPhysicalInputKeyVisual(entry.Key, false);
            }
        }

        if (wasVeigarDevice && _physicalInputCaptureActive)
            ToolStatusText.Text = "Veigar K643 отключена. Ожидание повторного подключения…";
    }

    private void BeginHardwareReconnect()
    {
        _reconnectAttempts = 0;
        _continueReconnectAttempts = true;
        _reconnectBurstAnySendSucceeded = false;
        _reconnectTimer.Stop();
        _reconnectTimer.Start();
    }

    private void AddPhysicalInputKeyOverlay(string keyName, double left, double top, double width, double height)
    {
        Border overlay = new()
        {
            Width = width,
            Height = height,
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(AppTheme.Radii.Small),
            Opacity = 0,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(overlay, left);
        Canvas.SetTop(overlay, top);
        KeyPressOverlayCanvas.Children.Add(overlay);

        if (!_physicalInputOverlays.TryGetValue(keyName, out List<Border>? overlays))
        {
            overlays = new List<Border>();
            _physicalInputOverlays[keyName] = overlays;
        }
        overlays.Add(overlay);
    }

    private void SetPhysicalInputKeyVisual(string keyName, bool pressed)
    {
        if (!_physicalInputOverlays.TryGetValue(keyName, out List<Border>? overlays)) return;

        Color color = _currentColor;
        foreach (Border overlay in overlays)
        {
            if (pressed)
            {
                overlay.Background = new SolidColorBrush(Color.FromArgb(55, color.R, color.G, color.B));
                overlay.BorderBrush = new SolidColorBrush(Color.FromArgb(235, color.R, color.G, color.B));
                overlay.Effect = new DropShadowEffect
                {
                    Color = color,
                    BlurRadius = 13,
                    ShadowDepth = 0,
                    Opacity = 0.85
                };
                overlay.Opacity = 1;
            }
            else
            {
                overlay.Opacity = 0;
                overlay.Effect = null;
                overlay.Background = Brushes.Transparent;
                overlay.BorderBrush = Brushes.Transparent;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader
    {
        public uint Type;
        public uint Size;
        public IntPtr Device;
        public IntPtr WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawKeyboard
    {
        public ushort MakeCode;
        public ushort Flags;
        public ushort Reserved;
        public ushort VirtualKey;
        public uint Message;
        public uint ExtraInformation;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterRawInputDevices(
        [In] RawInputDevice[] devices, uint deviceCount, uint structureSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(
        IntPtr rawInput, uint command, IntPtr data, ref uint size, uint headerSize);

    [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", SetLastError = true)]
    private static extern uint GetRawInputDeviceInfo(
        IntPtr deviceHandle, uint command, IntPtr data, ref uint size);

    [DllImport("user32.dll", EntryPoint = "DefWindowProcW", SetLastError = false)]
    private static extern IntPtr DefWindowProc(
        IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
}
