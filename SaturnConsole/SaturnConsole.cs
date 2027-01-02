using System.Drawing;
using LilyConsole;
using SaturnData.Utilities;
using Timer = System.Timers.Timer;

namespace SaturnConsole;

public class SaturnConsole
{
    private LightController lightController;
    private TouchController touchController;
    private ReaderController readerController;
    private IO4Controller io4Controller;

    private SaturnIoServer server;
    private Timer cardTimer = new Timer(100);

    private bool readingCard;
    private readonly object touchSendLock = new();
    
    public SaturnConsole(SaturnIoServer server)
    {
        this.server = server;
        this.server.ClientDisconnected += BeNice;
        
        touchController = new TouchController();
        lightController = new LightController();
        readerController = new ReaderController();
        io4Controller = new IO4Controller();
        
        Console.WriteLine("\n === INIT ===");

        try
        {
            io4Controller.Initialize();
            io4Controller.ButtonStateChanged += SendPanelData;
            this.server.PanelColorReceived += UpdatePanelLights;
            Console.WriteLine("IO4 ready!");
            #if DEBUG
            io4Controller.SetColor(LightColor.Blue);
            #endif
        }
        catch (IOException)
        {
            Console.WriteLine("IO4 not initialized!");
        }

        lightController.Initialize();
        if (lightController.Initialized)
        {
            this.server.ControllerColorReceived += UpdateControllerLights;

            #if DEBUG
            lightController.SendLightFrame(new LightFrame(LightColor.Green));
            #endif
            Console.WriteLine("Lights ready!");
        }
        else
        {
            Console.WriteLine("Lights not initialized! (Are you missing USBIntLED.dll?)");
        }
        
        
        // TODO: touch
        try
        {
            touchController.Initialize();
            touchController.DataReceived += SendData;
            touchController.StartPolling();
            Console.WriteLine("Touch ready!");
        }
        catch (IOException)
        {
            Console.WriteLine("Touch not initialized!");
        }
        // thresholds failed to be set, this probably isn't a big deal, they were probably already set
        // and the defaults are also largely fine
        catch (InvalidDataException ex)
        {
            Console.WriteLine(ex.Message);
        }

        try
        {
            readerController.Initialize();
            readerController.RadioOn();
            cardTimer.Elapsed += PollForCard;
            cardTimer.Start();
            #if DEBUG
            readerController.SetColor(LightColor.Red);
            #endif
            this.server.ReaderColorReceived += UpdateReaderLights;
            Console.WriteLine("Reader ready!");
        }
        catch (IOException)
        {
            Console.WriteLine("Reader not initialized!");
        }
        catch (InvalidDataException)
        {
            Console.WriteLine("Reader not initialized!");
        }
        catch (ReaderException)
        {
            Console.WriteLine("Reader error!");
        }
        
        this.server.UpdateStatus(touchController.Initialized, lightController.Initialized);
        Console.WriteLine(" === READY! ===\n");
    }

    private readonly LightColor[] _colors = new LightColor[480];

    private LightColor[] ConvertLightData(Color[,] colors)
    {
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 60; x++)
            {
                // convert coordinate origin
                _colors[LightLayer.GetIndexFromCoordinate(SaturnMath.Modulo(x-15, 60),y)] = 
                    colors[x, y].ToLightColor();
            }
        }
        
        return _colors;
    }

    private void UpdateControllerLights(object? sender, EventArgs e)
    {
        lightController.SendRawData(ConvertLightData(server.ControllerColor.Colors));
    }

    private void UpdatePanelLights(object? sender, EventArgs e)
    {
        io4Controller.SetColor(server.PanelColor.Color.ToLightColor());
    }

    private void UpdateReaderLights(object? sender, EventArgs e)
    {
        readerController.SetColor(server.ReaderColor.Color.ToLightColor());
    }

    public void SendData(List<ActiveSegment> segments, SyncBoardSide side)
    {
        if (!server.IsConnectedAndTalking) return;
        try
        {
            lock (touchSendLock)
            {
                for (int x = 0; x < 60; x++)
                {
                    for (int y = 0; y < 4; y++)
                    {
                        // convert coordinate origin
                        server.ControllerInput.Inputs[SaturnMath.Modulo(x + 15, 60), y] = touchController.TouchData[x, y];
                    }
                }

                server.Send(server.ControllerInput).GetAwaiter().GetResult();
            }
        }
        catch (NullReferenceException)
        {
            // ignore this, for some reason this happens on touchController before a certain point, debug later???
        }
        #if DEBUG
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
        #endif
    }

    private void SendPanelData(IO4ButtonState io4ButtonState)
    {
        IO4ButtonState state = io4Controller.ButtonState;
        
        server.PanelInput.Test = state.HasFlag(IO4ButtonState.Test);
        server.PanelInput.Service = state.HasFlag(IO4ButtonState.Service);
        server.PanelInput.VolumeUp = state.HasFlag(IO4ButtonState.VolumeUp);
        server.PanelInput.VolumeDown = state.HasFlag(IO4ButtonState.VolumeDown);
        
        _ = server.Send(server.PanelInput);
    }

    private void PollForCard(object? sender, EventArgs e)
    {
        if (readingCard) return;
        
        bool success = readerController.Poll() == ReaderResponseStatus.Ok;
        if (readerController.lastPoll.Count == 0) return;
        
        readingCard = true;
        string cardId = "";
            
        try
        {
            ReaderCard cardInfo = readerController.ReadCardInfo();
            Console.WriteLine($"Access Code: {cardInfo}");
            cardId = cardInfo.ToString();
        }
        catch (ReaderException ex)
        {
            Console.WriteLine($"Couldn't read card: {ex.Message}");
            success = false;
        }

        SendReaderData(success, cardId);
        Thread.Sleep(500);
        readingCard = false;
    }

    private void SendReaderData(bool success, string cardId)
    {
        server.ReaderInput.CardId = cardId;
        server.ReaderInput.Success = success;

        _ = server.Send(server.ReaderInput);
    }

    private void BeNice(object? sender, EventArgs e)
    {
        if(lightController.Initialized) lightController.Clear();
        if(readerController.Initialized) readerController.ClearColor();
        if(io4Controller.Initialized) io4Controller.ClearColor();
    }

    internal void CleanUp()
    {
        touchController.DataReceived -= SendData;
        touchController.Close();
        
        server.ControllerColorReceived -= UpdateControllerLights;
        lightController.Close();

        if (readerController.Initialized)
        {
            cardTimer.Stop();
            readerController.RadioOff();
            server.ReaderColorReceived -= UpdateReaderLights;
            readerController.Close();
        }
        
        server.PanelColorReceived -= UpdatePanelLights;
        io4Controller.Close();

        server.Stop();
    }
    
    ~SaturnConsole()
    {
        CleanUp();
    }
}