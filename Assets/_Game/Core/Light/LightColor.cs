using System;

namespace PrismPulse.Core.Light
{
    /// <summary>Additive light. Mixing is bitwise OR: red + blue = magenta, all three = white.</summary>
    [Flags]
    public enum LightColor : byte
    {
        None = 0,
        Red = 1,
        Green = 2,
        Blue = 4,
        Yellow = Red | Green,
        Magenta = Red | Blue,
        Cyan = Green | Blue,
        White = Red | Green | Blue
    }
}
