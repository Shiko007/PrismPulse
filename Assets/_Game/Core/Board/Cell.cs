using PrismPulse.Core.Light;

namespace PrismPulse.Core.Board
{
    /// <summary>One cell. A piece moves as a whole, so everything here except the socket travels with it.</summary>
    public struct Cell
    {
        public PieceKind Kind;
        /// <summary>Clockwise quarter turns, always below the piece's period.</summary>
        public byte Rotation;
        /// <summary>Lamp colour, wanted colour, or the piece's own glass colour.</summary>
        public LightColor Color;
        /// <summary>Fibre pair number, 0 when unused.</summary>
        public byte Link;
        /// <summary>The player may turn it.</summary>
        public bool CanTurn;

        public bool IsEmpty => Kind == PieceKind.Empty;
    }
}
