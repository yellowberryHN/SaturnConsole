using System.Drawing;
using LilyConsole;

namespace SaturnConsole;

public static class LilyConsoleExtensions
{
    public static LightColor ToLightColor (this Color input)
    {
        return new LightColor(input.R, input.G, input.B);
    }
}