using PrismPulse.Core.Light;
using UnityEngine;

namespace PrismPulse.Board
{
    /// <summary>Numbers shared with Fx.shader.</summary>
    internal enum FxKind { Flare, Ring, Burst, HintRing, TurnArrow, Path, Symbol, Pips, Socket, Cable, Pool, Shade, Guide, Preview }

    /// <summary>Small marks and glows, all in one mesh. The shader animates them, so it is refilled only when something moves or changes.</summary>
    internal sealed class FxLayer
    {
        private readonly QuadMesh _mesh = new QuadMesh("Fx", 1024);
        public Mesh Mesh => _mesh.Mesh;
        public int QuadCount => _mesh.Count;

        public void Begin() => _mesh.Begin();
        public void End() => _mesh.End();
        public void Clear() { Begin(); End(); }

        public void Add(FxKind kind, Vector3 at, float size, Vector4 color, float value = 0, float turn = 0, float start = 0) =>
            _mesh.Add(at, -1, new Vector2(size, size), new Vector4((int)kind, value, turn, start), color);

        /// <summary>A flat strip on the floor between two points.</summary>
        public void Strip(FxKind kind, Vector3 from, Vector3 to, float halfWidth, Vector4 color, float value, float start = 0)
        {
            var d = to - from;
            _mesh.Add((from + to) * 0.5f, -1, new Vector2(new Vector2(d.x, d.z).magnitude * 0.5f, halfWidth),
                new Vector4((int)kind, value, Mathf.Atan2(d.z, d.x), start), color);
        }

        public void Symbol(LightColor color, Vector3 at, float size) =>
            Add(FxKind.Symbol, at, size, new Vector4(1, 1, 1, 0.95f), (int)color);

        public void Destroy() => _mesh.Destroy();
    }
}
