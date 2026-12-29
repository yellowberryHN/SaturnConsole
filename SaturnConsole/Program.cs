using System.Reflection;
using System.Runtime.InteropServices;

namespace SaturnConsole;

class Program
{
    public static readonly string IDENT = $"SATURN CONSOLE {Assembly.GetExecutingAssembly().GetName().Version}";
    
    private static SaturnConsole? _sc;
    
    private delegate bool ConsoleCtrlHandlerDelegate(int sig);

    [DllImport("Kernel32")]
    private static extern bool SetConsoleCtrlHandler(ConsoleCtrlHandlerDelegate handler, bool add);

    private static ConsoleCtrlHandlerDelegate? _consoleCtrlHandler;

    private static int rotationState = 0;

    private static char[] rotations = new[]
    {
        '\\',
        '|',
        '/',
        '-'
    };

    private static void DrawRotation()
    {
        (int left, int top) = Console.GetCursorPosition();
        Console.SetCursorPosition(28, 0);
        Console.Write(rotations[rotationState]);
        rotationState = (rotationState + 1) % rotations.Length;
        Console.SetCursorPosition(left, top);
    }
    
    static void Main(string[] args)
    {
        Console.Title = IDENT;
        Console.CursorVisible = false;
        DisableConsoleQuickEdit.Disable();
        Console.Clear();
        Console.WriteLine("Welcome to SATURN CONSOLE!");
        Console.WriteLine("by yellow - Powered by LilyConsole");
        
        SaturnIoServer server = new();
        _sc = new SaturnConsole(server);
        server.Start();
        
        _consoleCtrlHandler += _ =>
        {
            _sc.CleanUp();
            Thread.Sleep(500); // give me some grace
            return false; // allow ctrl+c to continue with closing the program
        };
        SetConsoleCtrlHandler(_consoleCtrlHandler, true);
        
        while (server.IsRunning)
        {
            Task.Delay(1000).Wait();
            DrawRotation();
        }
    }
}