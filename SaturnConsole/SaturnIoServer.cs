using SaturnData.IO;

namespace SaturnConsole;

public class SaturnIoServer() : IoServer(Program.IDENT)
{
    private bool inputInit = false;
    private bool colorInit = false;

    public void UpdateStatus(bool? input, bool? color)
    {
        if(input.HasValue) inputInit = input.Value;
        if(color.HasValue) colorInit = color.Value;
    }

    protected override IoHardwareInitResult InitializeHardware()
    {
        return new IoHardwareInitResult(inputInit, colorInit);
    }
}