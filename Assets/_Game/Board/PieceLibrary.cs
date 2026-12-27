using System;
using PrismPulse.Core.Light;
using UnityEngine;

namespace PrismPulse.Board
{
    /// <summary>Every model and material the board needs. Filled by BoardSetup, referenced by the BoardRig prefab.</summary>
    [CreateAssetMenu(menuName = "Prism Pulse/Piece Library")]
    public sealed class PieceLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public PieceKind Kind;
            public GameObject Prefab;
        }

        [Header("Models")]
        public Entry[] Pieces = new Entry[0];
        public GameObject MountTurn, MountFixed, MountCarry, MountCarryTurn;
        public GameObject Tile, Socket, Edge, Corner;
        public GameObject[] Monuments = new GameObject[0];

        [Header("Material slots")]
        public Material Frame;
        public Material Glass, Base, Glow, Mirror, Stone, Shard, ShardCore;

        [Header("Stage")]
        public Material Slate;
        public Material Rim, SocketGlow, MountGlow, Beam, Fx, Ghost, Spark, Veil;
        public ThemeLibrary Themes;

        public GameObject Piece(PieceKind kind)
        {
            for (int i = 0; i < Pieces.Length; i++)
                if (Pieces[i].Kind == kind) return Pieces[i].Prefab;
            return null;
        }

        /// <summary>The mount tells the player what a piece allows.</summary>
        public GameObject Mount(bool canTurn, bool canCarry) =>
            canCarry ? (canTurn ? MountCarryTurn : MountCarry) : canTurn ? MountTurn : MountFixed;
    }
}
