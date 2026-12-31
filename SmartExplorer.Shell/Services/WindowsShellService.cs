using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace SmartExplorer.Shell.Services;

public sealed class WindowsShellService : IShellService
{
    private const int FO_DELETE = 0x0003;
    private const ushort FOF_ALLOWUNDO = 0x0040;      // Send to Recycle Bin instead of permanent delete
    private const ushort FOF_NOCONFIRMATION = 0x0010; // Skip OS prompt (we confirm in our UI)
    private const ushort FOF_SILENT = 0x0004;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT fileOp);

    public void OpenFile(string fullPath)
    {
        if (!File.Exists(fullPath)) return;

        Process.Start(new ProcessStartInfo(fullPath)
        {
            UseShellExecute = true
        });
    }

    public void RevealInExplorer(string fullPath)
    {
        if (!File.Exists(fullPath) && !Directory.Exists(fullPath)) return;

        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{fullPath}\"")
        {
            UseShellExecute = true
        });
    }

    public bool MoveToRecycleBin(string fullPath)
    {
        if (!File.Exists(fullPath)) return false;

        // SHFileOperation requires double-null-terminated paths
        var fileOp = new SHFILEOPSTRUCT
        {
            wFunc = FO_DELETE,
            pFrom = fullPath + '\0' + '\0',
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT
        };

        int result = SHFileOperation(ref fileOp);
        return result == 0 && !fileOp.fAnyOperationsAborted;
    }
}