using System.Runtime.InteropServices;
using Nox.Core;

namespace Nox.Platform.Windows;

/// <summary>
/// Reversibler, nicht-protokollierender Windows-Tasten-Interceptor für solo Win-Taps.
/// Sicherheitsgarantien:
/// - Blockiert niemals VK_LWIN/VK_RWIN-Keydown → Win+L, Win+Shift+S, Win+Tab etc. bleiben 100 % nativ!
/// - Inspiziert oder speichert niemals Zeichen-Tasten (kein Keylogger!).
/// - Nur aktiv, wenn Nox im Vordergrund (oder Startmenü offen) und Gaming-Modus AUS ist.
/// - Injiziert bei erkanntem Solo-Tap einen offiziellen unbelegten Mask-Key (0xE8), damit das
///   Windows-Startmenü stumm bleibt, und entfernt sich automatisch beim Beenden oder Absturz von Nox.
/// </summary>
public sealed class WindowsWinKeyInterceptor : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyUp = 0x0105;
    private const uint VkLWin = 0x5B;
    private const uint VkRWin = 0x5C;
    private const uint VkMaskUnassigned = 0xE8;
    private const uint LlkhfInjected = 0x10;
    private const uint KeyEventFKeyUp = 0x0002;
    private const uint InputKeyboard = 1;

    private readonly WinKeyTapStateMachine _stateMachine = new();
    private LowLevelKeyboardProc? _hookProc;
    private IntPtr _hookHandle;
    private bool _disposed;

    public Func<bool>? IsEnabledCallback { get; set; }
    public Func<bool>? IsNoxForegroundOrStartOpenCallback { get; set; }
    public Func<bool>? IsGamingModeActiveCallback { get; set; }
    public event Action? StartMenuToggleRequested;

    public bool IsInstalled => _hookHandle != IntPtr.Zero;

    public bool Install()
    {
        if (_hookHandle != IntPtr.Zero) return true;
        _hookProc = HookCallback;
        using var mod = System.Diagnostics.Process.GetCurrentProcess().MainModule;
        IntPtr hMod = mod is not null ? GetModuleHandle(mod.ModuleName) : IntPtr.Zero;
        _hookHandle = SetWindowsHookExW(WhKeyboardLl, _hookProc, hMod, 0);
        return _hookHandle != IntPtr.Zero;
    }

    public void Uninstall()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
        _stateMachine.Reset();
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            bool isDown = msg == WmKeyDown || msg == WmSysKeyDown;
            bool isUp = msg == WmKeyUp || msg == WmSysKeyUp;

            KBDLLHOOKSTRUCT kb = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            // Eigene injizierte Mask-Events sofort durchlassen.
            if ((kb.flags & LlkhfInjected) == 0)
            {
                bool isWinKey = kb.vkCode == VkLWin || kb.vkCode == VkRWin;
                if (isWinKey)
                {
                    bool enabled = IsEnabledCallback?.Invoke() ?? false;
                    bool foreground = IsNoxForegroundOrStartOpenCallback?.Invoke() ?? false;
                    bool gaming = IsGamingModeActiveCallback?.Invoke() ?? false;

                    if (isDown)
                    {
                        _stateMachine.OnWinKeyDown(enabled, foreground, gaming);
                    }
                    else if (isUp)
                    {
                        WinKeyEvaluation eval = _stateMachine.OnWinKeyUp(enabled, foreground, gaming);
                        if (eval.ShouldMaskWindowsStartMenu)
                        {
                            SendUnassignedMaskKey();
                        }
                        if (eval.ShouldToggleStartMenu)
                        {
                            StartMenuToggleRequested?.Invoke();
                        }
                    }
                }
                else if (isDown && _stateMachine.IsWinHeld)
                {
                    // Kein Inhalt wird gelesen/gespeichert — nur ein Bool für Chord-Erkennung!
                    _stateMachine.OnOtherKeyActivity();
                }
            }
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private static void SendUnassignedMaskKey()
    {
        INPUT[] inputs =
        [
            new INPUT { type = InputKeyboard, u = new InputUnion { ki = new KEYBDINPUT { wVk = (ushort)VkMaskUnassigned, dwFlags = 0 } } },
            new INPUT { type = InputKeyboard, u = new InputUnion { ki = new KEYBDINPUT { wVk = (ushort)VkMaskUnassigned, dwFlags = KeyEventFKeyUp } } }
        ];
        _ = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Uninstall();
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookExW(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint nInputs, [MarshalAs(UnmanagedType.LPArray)] INPUT[] pInputs, int cbSize);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
