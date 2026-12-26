namespace PrismPulse.Core.Light
{
    /// <summary>What stands on a cell. How each kind treats light is data in <see cref="OpticCatalog"/>.</summary>
    public enum PieceKind : byte
    {
        /// <summary>Nothing here. Light passes, and beams cross without touching.</summary>
        Empty = 0,
        /// <summary>Opaque block.</summary>
        Wall = 1,
        /// <summary>Lamp. Emits its colour; at rotation 0 it shines north.</summary>
        Source = 2,
        /// <summary>Crystal that wants exactly its colour. Beams that arrive together mix.</summary>
        Target = 3,
        /// <summary>Two-sided diagonal mirror, "/" at rotation 0 and "\" at rotation 1.</summary>
        Mirror = 4,
        /// <summary>Two-sided mirror standing "-" at rotation 0 and "|" at rotation 1. For diagonal beams.</summary>
        FlatMirror = 5,
        /// <summary>Half-silvered "/" mirror: light both passes and reflects.</summary>
        Splitter = 6,
        /// <summary>Stained glass: only its own colour components pass, in any direction.</summary>
        Filter = 7,
        /// <summary>
        /// Dispersion. At rotation 0, light travelling north splits: red leaves west, green north, blue east.
        /// Light is reversible, so the same prism joins red, green and blue back into one beam going south.
        /// </summary>
        Prism = 8,
        /// <summary>"/" mirror that reflects its own colour components and lets the others pass.</summary>
        Dichroic = 9,
        /// <summary>Refraction. At rotation 0, light travelling north bends to north-east, and south-west to south.</summary>
        Wedge = 10,
        /// <summary>
        /// One end of a glass fibre (total internal reflection). Its mouth faces north at rotation 0.
        /// Light entering one mouth leaves through the mouth with the same Link.
        /// </summary>
        Fiber = 11
    }
}
