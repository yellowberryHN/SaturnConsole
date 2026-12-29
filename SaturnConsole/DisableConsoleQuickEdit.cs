using System.Runtime.InteropServices;

namespace SaturnConsole;

public class DisableConsoleQuickEdit
{
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll")]
    static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    [DllImport("kernel32.dll")]
    static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

    public static void Disable()
    {
        if (!OperatingSystem.IsWindows()) return;
        
        IntPtr consoleHandle = GetStdHandle(-10);
        
        uint consoleMode;
        if (!GetConsoleMode(consoleHandle, out consoleMode)) return;
        
        consoleMode &= ~(uint)0x0040;

        SetConsoleMode(consoleHandle, consoleMode);
    }
}