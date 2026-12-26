using PrismPulse.Core.Light;
using UnityEngine;

namespace PrismPulse.Board
{
    /// <summary>One part of the board that breaks off at the end of a chapter: it tumbles up, shrinks and is gone.</summary>
    internal sealed class Blast
    {
        public const float Life = 0.95f;

        public readonly PieceView Piece; // or a part of the ground
        public readonly Vector3 Home;
        public readonly float Start;
        public readonly Vector4 Light;
        public bool Burst;
        private readonly Transform _part;
        private readonly Vector3 _axis, _scale;
        private readonly Quaternion _rotation;

        public Blast(Transform part, PieceView piece, Vector3 home, Vector3 axis, float start)
        {
            _part = part;
            Piece = piece;
            Home = home;
            Start = start;
            _axis = axis;
            if (part != null) { _scale = part.localScale; _rotation = part.localRotation; }
            // Pieces keep their own colour; the ground runs through the rainbow from the middle outwards.
            Light = piece != null && piece.Shown != LightColor.None ? Palette.Light(piece.Shown, 1.6f)
                : Palette.Linear(Color.HSVToRGB(Mathf.Repeat(start * 1.4f, 1), 0.75f, 1)) * 1.6f;
        }

        public void Set(float t)
        {
            if (Piece != null) { Piece.Blow(t, _axis); return; }
            var p = Home;
            var turn = _rotation;
            float scale = 1;
            Pose(t, _axis, ref p, ref turn, ref scale);
            _part.localPosition = p;
            _part.localRotation = turn;
            _part.localScale = _scale * scale;
        }

        public static void Pose(float t, Vector3 axis, ref Vector3 at, ref Quaternion turn, ref float scale)
        {
            at += new Vector3(axis.x * 0.9f, 1.6f * (2 - t), axis.z * 0.9f) * t;
            turn = Quaternion.AngleAxis(260 * t, axis) * turn;
            scale *= Mathf.Max(0.0001f, 1 - t * t * (3 - 2 * t));
        }
    }
}
