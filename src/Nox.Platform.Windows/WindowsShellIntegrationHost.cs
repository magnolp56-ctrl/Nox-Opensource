using System.Runtime.InteropServices;

namespace Nox.Platform.Windows;

/// <summary>
/// Natives Win32-System-Tray-Icon und globale Notfall-/Schnellzugriffs-Tastenkombinationen
/// auf einem leichtgewichtigen Nachrichtenfenster (keine WinForms-Abhängigkeit).
/// </summary>
public sealed class WindowsShellIntegrationHost : IDisposable
{
    private const uint WmUser = 0x0400;
    private const uint WmTrayCallback = WmUser + 0x42;
    private const uint WmHotkey = 0x0312;
    private const uint WmDestroy = 0x0002;
    private const uint WmRButtonUp = 0x0205;
    private const uint WmLButtonDblClk = 0x0203;
    private const uint WmQuit = 0x0012;

    private const uint NimAdd = 0x00000000;
    private const uint NimDelete = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;

    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModNoRepeat = 0x4000;
    private const uint VkX = 0x58;
    private const uint VkF12 = 0x7B;
    private const uint VkSpace = 0x20;
    private const uint VkR = 0x52;
    private const uint VkE = 0x45;
    private const uint VkI = 0x49;
    private const uint VkT = 0x54;
    private const uint VkM = 0x4D;
    private const uint VkA = 0x41;

    private const int HotkeyEmergencyExit = 1001;
    private const int HotkeyEmergencyExitAlt = 1010;
    private const int HotkeySummonNox = 1002;
    private const int HotkeyUniversalSearch = 1003;
    private const int HotkeyRun = 1004;
    private const int HotkeyExplorer = 1005;
    private const int HotkeySettings = 1006;
    private const int HotkeyTerminal = 1007;
    private const int HotkeyMonitor = 1008;
    private const int HotkeyControlCenter = 1009;

    private const uint MenuOpen = 2001;
    private const uint MenuControlCenter = 2002;
    private const uint MenuIntelligence = 2003;
    private const uint MenuBackToWindows = 2004;
    private const uint MenuRecovery = 2005;
    private const uint MenuExit = 2006;

    private const uint MfString = 0x00000000;
    private const uint MfSeparator = 0x00000800;
    private const uint TpmReturnCmd = 0x0100;
    private const uint TpmRightButton = 0x0002;

    private Thread? _thread;
    private IntPtr _hwnd;
    private uint _threadId;
    private WndProcDelegate? _wndProcKeepAlive;
    private bool _trayAdded;
    private bool _disposed;
    private readonly ManualResetEventSlim _started = new(false);

    public bool EmergencyHotkeyRegistered { get; private set; }
    public bool EmergencyAltHotkeyRegistered { get; private set; }
    public bool SummonHotkeyRegistered { get; private set; }
    public bool SearchHotkeyRegistered { get; private set; }
    public bool RunHotkeyRegistered { get; private set; }
    public bool ExplorerHotkeyRegistered { get; private set; }
    public bool SettingsHotkeyRegistered { get; private set; }
    public bool TerminalHotkeyRegistered { get; private set; }
    public bool MonitorHotkeyRegistered { get; private set; }
    public bool ControlHotkeyRegistered { get; private set; }

    public event Action? OpenRequested;
    public event Action? SearchRequested;
    public event Action? RunRequested;
    public event Action? ExplorerRequested;
    public event Action? SettingsRequested;
    public event Action? TerminalRequested;
    public event Action? MonitorRequested;
    public event Action? ControlCenterRequested;
    public event Action? IntelligenceRequested;
    public event Action? BackToWindowsRequested;
    public event Action? RecoveryRequested;
    public event Action? ExitRequested;

    public void Start(string? iconPath = null)
    {
        if (_thread is not null) return;
        _thread = new Thread(() => MessageLoop(iconPath))
        {
            IsBackground = true,
            Name = "Nox.Win32ShellHost"
        };
        _thread.Start();
        _started.Wait(TimeSpan.FromSeconds(3));
    }

    private void MessageLoop(string? iconPath)
    {
        _threadId = GetCurrentThreadId();
        string className = $"NoxShellHost_{Environment.ProcessId}";
        _wndProcKeepAlive = WndProc;

        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcKeepAlive),
            hInstance = GetModuleHandle(null),
            lpszClassName = className
        };
        RegisterClassExW(ref wc);

        _hwnd = CreateWindowExW(0, className, "NoxShellHost", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
        if (_hwnd != IntPtr.Zero)
        {
            EmergencyHotkeyRegistered = RegisterHotKey(_hwnd, HotkeyEmergencyExit, ModControl | ModAlt | ModShift | ModNoRepeat, VkX);
            EmergencyAltHotkeyRegistered = RegisterHotKey(_hwnd, HotkeyEmergencyExitAlt, ModControl | ModAlt | ModShift | ModNoRepeat, VkF12);
            SummonHotkeyRegistered = RegisterHotKey(_hwnd, HotkeySummonNox, ModControl | ModAlt | ModNoRepeat, VkSpace);
            // Globale Win32-Hotkeys via RegisterHotKey (kein Hook, kein Keylogging).
            // Der optionale Solo-Win-Key-Interceptor (WH_KEYBOARD_LL) liegt separat in WindowsWinKeyInterceptor.cs.
            SearchHotkeyRegistered = RegisterHotKey(_hwnd, HotkeyUniversalSearch, ModAlt | ModNoRepeat, VkSpace);
            RunHotkeyRegistered = RegisterHotKey(_hwnd, HotkeyRun, ModControl | ModAlt | ModNoRepeat, VkR);
            ExplorerHotkeyRegistered = RegisterHotKey(_hwnd, HotkeyExplorer, ModControl | ModAlt | ModNoRepeat, VkE);
            SettingsHotkeyRegistered = RegisterHotKey(_hwnd, HotkeySettings, ModControl | ModAlt | ModNoRepeat, VkI);
            TerminalHotkeyRegistered = RegisterHotKey(_hwnd, HotkeyTerminal, ModControl | ModAlt | ModNoRepeat, VkT);
            MonitorHotkeyRegistered = RegisterHotKey(_hwnd, HotkeyMonitor, ModControl | ModAlt | ModNoRepeat, VkM);
            ControlHotkeyRegistered = RegisterHotKey(_hwnd, HotkeyControlCenter, ModControl | ModAlt | ModNoRepeat, VkA);
            AddTrayIcon(iconPath);
        }

        _started.Set();

        while (GetMessageW(out MSG msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessageW(ref msg);
        }

        CleanupNative();
    }

    private void AddTrayIcon(string? iconPath)
    {
        IntPtr hIcon = IntPtr.Zero;
        if (!string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath))
        {
            hIcon = LoadImageW(IntPtr.Zero, iconPath, 1 /* IMAGE_ICON */, 16, 16, 0x0010 /* LR_LOADFROMFILE */);
        }

        if (hIcon == IntPtr.Zero)
        {
            hIcon = LoadIconW(IntPtr.Zero, new IntPtr(32512) /* IDI_APPLICATION */);
        }

        var nid = new NOTIFYICONDATA
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = WmTrayCallback,
            hIcon = hIcon,
            szTip = "Nox — KI-native Systemumgebung"
        };
        _trayAdded = Shell_NotifyIconW(NimAdd, ref nid);
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WmHotkey)
        {
            int id = wParam.ToInt32();
            if (id == HotkeyEmergencyExit || id == HotkeyEmergencyExitAlt) BackToWindowsRequested?.Invoke();
            else if (id == HotkeySummonNox) OpenRequested?.Invoke();
            else if (id == HotkeyUniversalSearch) SearchRequested?.Invoke();
            else if (id == HotkeyRun) RunRequested?.Invoke();
            else if (id == HotkeyExplorer) ExplorerRequested?.Invoke();
            else if (id == HotkeySettings) SettingsRequested?.Invoke();
            else if (id == HotkeyTerminal) TerminalRequested?.Invoke();
            else if (id == HotkeyMonitor) MonitorRequested?.Invoke();
            else if (id == HotkeyControlCenter) ControlCenterRequested?.Invoke();
            return IntPtr.Zero;
        }

        if (msg == WmTrayCallback)
        {
            uint evt = (uint)lParam.ToInt64();
            if (evt == WmLButtonDblClk) OpenRequested?.Invoke();
            else if (evt == WmRButtonUp) ShowContextMenu(hWnd);
            return IntPtr.Zero;
        }

        if (msg == WmDestroy)
        {
            PostQuitMessage(0);
            return IntPtr.Zero;
        }

        return DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private void ShowContextMenu(IntPtr hWnd)
    {
        IntPtr menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;
        try
        {
            AppendMenuW(menu, MfString, MenuOpen, "Nox öffnen");
            AppendMenuW(menu, MfString, MenuControlCenter, "Kontrollzentrum");
            AppendMenuW(menu, MfString, MenuIntelligence, "Nox KI");
            AppendMenuW(menu, MfSeparator, 0, null);
            AppendMenuW(menu, MfString, MenuBackToWindows, "Zurück zu Windows (Strg+Alt+Umschalt+X)");
            AppendMenuW(menu, MfString, MenuRecovery, "Recovery-Werkzeug starten");
            AppendMenuW(menu, MfSeparator, 0, null);
            AppendMenuW(menu, MfString, MenuExit, "Nox vollständig beenden");

            GetCursorPos(out POINT pt);
            SetForegroundWindow(hWnd);
            uint cmd = TrackPopupMenu(menu, TpmReturnCmd | TpmRightButton, pt.X, pt.Y, 0, hWnd, IntPtr.Zero);
            switch (cmd)
            {
                case MenuOpen: OpenRequested?.Invoke(); break;
                case MenuControlCenter: ControlCenterRequested?.Invoke(); break;
                case MenuIntelligence: IntelligenceRequested?.Invoke(); break;
                case MenuBackToWindows: BackToWindowsRequested?.Invoke(); break;
                case MenuRecovery: RecoveryRequested?.Invoke(); break;
                case MenuExit: ExitRequested?.Invoke(); break;
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    private void CleanupNative()
    {
        if (_hwnd != IntPtr.Zero)
        {
            if (_trayAdded)
            {
                var nid = new NOTIFYICONDATA
                {
                    cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
                    hWnd = _hwnd,
                    uID = 1
                };
                Shell_NotifyIconW(NimDelete, ref nid);
                _trayAdded = false;
            }

            if (EmergencyHotkeyRegistered) UnregisterHotKey(_hwnd, HotkeyEmergencyExit);
            if (EmergencyAltHotkeyRegistered) UnregisterHotKey(_hwnd, HotkeyEmergencyExitAlt);
            if (SummonHotkeyRegistered) UnregisterHotKey(_hwnd, HotkeySummonNox);
            if (SearchHotkeyRegistered) UnregisterHotKey(_hwnd, HotkeyUniversalSearch);
            if (RunHotkeyRegistered) UnregisterHotKey(_hwnd, HotkeyRun);
            if (ExplorerHotkeyRegistered) UnregisterHotKey(_hwnd, HotkeyExplorer);
            if (SettingsHotkeyRegistered) UnregisterHotKey(_hwnd, HotkeySettings);
            if (TerminalHotkeyRegistered) UnregisterHotKey(_hwnd, HotkeyTerminal);
            if (MonitorHotkeyRegistered) UnregisterHotKey(_hwnd, HotkeyMonitor);
            if (ControlHotkeyRegistered) UnregisterHotKey(_hwnd, HotkeyControlCenter);
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_threadId != 0)
        {
            PostThreadMessageW(_threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
            _thread?.Join(TimeSpan.FromSeconds(2));
        }
        _started.Dispose();
    }

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassExW(ref WNDCLASSEX wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowExW(uint exStyle, string className, string windowName, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern int GetMessageW(out MSG msg, IntPtr hWnd, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(ref MSG msg);
    [DllImport("user32.dll")] private static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] private static extern bool PostThreadMessageW(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, uint uIDNewItem, string? lpNewItem);
    [DllImport("user32.dll")] private static extern uint TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(IntPtr hMenu);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT pt);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr LoadImageW(IntPtr hInst, string name, uint type, int cx, int cy, uint fuLoad);
    [DllImport("user32.dll")] private static extern IntPtr LoadIconW(IntPtr hInst, IntPtr name);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATA data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? moduleName);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
}
