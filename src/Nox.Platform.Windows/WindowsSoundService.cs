using System.Runtime.InteropServices;

namespace Nox.Platform.Windows;

public enum NoxSoundCue
{
    Startup,
    Notification,
    Confirm,
    Error,
    AiReady
}

/// <summary>
/// Optionales, lautlos-als-Standard Nox Sound System.
/// Nutzt ausschließlich native Windows-Systemklänge (PlaySound Alias) ohne fremde Audio-Assets.
/// </summary>
public static class WindowsSoundService
{
    private const uint SndAlias = 0x00010000;
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;

    public static void Play(NoxSoundCue cue, bool enabled)
    {
        if (!enabled) return;
        string alias = cue switch
        {
            NoxSoundCue.Error => "SystemHand",
            NoxSoundCue.Confirm => "SystemAsterisk",
            NoxSoundCue.AiReady => "SystemExclamation",
            _ => "SystemNotification"
        };

        try
        {
            _ = PlaySoundW(alias, IntPtr.Zero, SndAlias | SndAsync | SndNoDefault);
        }
        catch { }
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySoundW(string pszSound, IntPtr hmod, uint fdwSound);
}
