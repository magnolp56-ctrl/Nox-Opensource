using System.Runtime.InteropServices;

namespace Nox.Platform.Windows;

/// <summary>
/// Sendet Dateien und Ordner sicher in den nativen Windows-Papierkorb (SHFileOperationW + FOF_ALLOWUNDO).
/// Verhindert versehentlichen dauerhaften Datenverlust.
/// </summary>
public static class WindowsRecycleBinService
{
    private const uint FoDelete = 0x0003;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;

    public static bool TryMoveToRecycleBin(IEnumerable<string> paths, out string error)
    {
        error = string.Empty;
        List<string> valid = paths.Where(p => !string.IsNullOrWhiteSpace(p) && (File.Exists(p) || Directory.Exists(p))).ToList();
        if (valid.Count == 0)
        {
            error = "Keine gültigen Elemente zum Löschen.";
            return false;
        }

        string doubleNullList = string.Join('\0', valid) + "\0\0";
        var op = new SHFILEOPSTRUCT
        {
            wFunc = FoDelete,
            pFrom = doubleNullList,
            fFlags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi
        };

        int code = SHFileOperationW(ref op);
        if (code != 0)
        {
            error = $"Papierkorb-Vorgang fehlgeschlagen (Code 0x{code:X}).";
            return false;
        }

        if (op.fAnyOperationsAborted)
        {
            error = "Vorgang wurde abgebrochen.";
            return false;
        }

        return true;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperationW(ref SHFILEOPSTRUCT lpFileOp);
}
