using System.Collections.Generic;
using PrismPulse.Core.Light;
using UnityEditor;
using UnityEngine;

namespace PrismPulse.Board.Editor
{
    /// <summary>Simple stand-in models, used only for pieces whose Blender model is missing.</summary>
    internal static class PlaceholderMeshes
    {
        internal sealed class Shape
        {
            private readonly List<Vector3> _points = new List<Vector3>();
            private readonly List<string> _slots = new List<string>();
            private readonly List<List<int>> _triangles = new List<List<int>>();
            public string[] Slots => _slots.ToArray();

            private void Face(string slot, params Vector3[] p)
            {
                int s = _slots.IndexOf(slot);
                if (s < 0) { s = _slots.Count; _slots.Add(slot); _triangles.Add(new List<int>()); }
                int first = _points.Count;
                _points.AddRange(p);
                for (int i = 1; i + 1 < p.Length; i++) { _triangles[s].Add(first); _triangles[s].Add(first + i); _triangles[s].Add(first + i + 1); }
            }

            /// <summary>An outline (clockwise from above) pulled up from y0 to y1 with a bevelled top edge.</summary>
            public Shape Extrude(string slot, Vector2[] outline, float y0, float y1, float bevel)
            {
                int n = outline.Length;
                var inner = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = (outline[i] - outline[(i + n - 1) % n]).normalized, b = (outline[(i + 1) % n] - outline[i]).normalized;
                    Vector2 na = new Vector2(a.y, -a.x), nb = new Vector2(b.y, -b.x);
                    inner[i] = outline[i] + (na + nb) * (bevel / Mathf.Max(0.3f, 1 + Vector2.Dot(na, nb)));
                }
                var top = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    int k = (i + 1) % n;
                    Face(slot, At(outline[i], y0), At(outline[i], y1 - bevel), At(outline[k], y1 - bevel), At(outline[k], y0));
                    Face(slot, At(outline[i], y1 - bevel), At(inner[i], y1), At(inner[k], y1), At(outline[k], y1 - bevel));
                    top[i] = At(inner[i], y1);
                }
                Face(slot, top);
                return this;
            }

            private static Vector3 At(Vector2 p, float y) => new Vector3(p.x, y, p.y);

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_points);
                mesh.subMeshCount = _slots.Count;
                for (int i = 0; i < _slots.Count; i++) mesh.SetTriangles(_triangles[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static Vector2[] Ngon(int n, float r, float turn = 0, Vector2 at = default)
        {
            var p = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = (turn + i * 360f / n) * Mathf.Deg2Rad;
                p[i] = at + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r;
            }
            return p;
        }

        private static Vector2[] Box(float w, float d, float turn = 0, Vector2 at = default)
        {
            var p = new[] { new Vector2(-w, -d), new Vector2(-w, d), new Vector2(w, d), new Vector2(w, -d) };
            float s = Mathf.Sin(turn * Mathf.Deg2Rad), c = Mathf.Cos(turn * Mathf.Deg2Rad);
            for (int i = 0; i < 4; i++) p[i] = at + new Vector2(p[i].x * c + p[i].y * s, -p[i].x * s + p[i].y * c);
            return p;
        }

        public static Shape Piece(PieceKind kind)
        {
            var s = new Shape();
            switch (kind)
            {
                case PieceKind.Wall: return s.Extrude("Stone", Box(0.42f, 0.42f), 0, 0.5f, 0.06f);
                case PieceKind.Source:
                    return s.Extrude("Frame", Ngon(8, 0.32f, 22.5f), 0, 0.42f, 0.05f).Extrude("Glow", Ngon(16, 0.17f), 0.42f, 0.5f, 0.03f)
                        .Extrude("Frame", Box(0.12f, 0.1f, 0, new Vector2(0, 0.32f)), 0.2f, 0.45f, 0.03f);
                case PieceKind.Target: return s.Extrude("Glass", Ngon(6, 0.30f), 0.05f, 0.62f, 0.18f).Extrude("Glow", Ngon(6, 0.12f), 0.05f, 0.4f, 0.05f);
                case PieceKind.Mirror: return s.Extrude("Mirror", Box(0.42f, 0.035f, -45), 0.05f, 0.62f, 0.015f).Extrude("Frame", Box(0.42f, 0.06f, -45), 0.05f, 0.14f, 0.02f);
                case PieceKind.FlatMirror: return s.Extrude("Mirror", Box(0.40f, 0.035f), 0.05f, 0.62f, 0.015f).Extrude("Frame", Box(0.40f, 0.08f), 0.05f, 0.14f, 0.02f);
                case PieceKind.Splitter: return s.Extrude("Glass", Box(0.24f, 0.24f), 0.05f, 0.58f, 0.04f).Extrude("Mirror", Box(0.32f, 0.012f, -45), 0.05f, 0.60f, 0.005f);
                case PieceKind.Filter: return s.Extrude("Glass", Ngon(20, 0.30f), 0.05f, 0.5f, 0.03f);
                case PieceKind.Prism: return s.Extrude("Glass", new[] { new Vector2(0, 0.36f), new Vector2(0.36f, -0.24f), new Vector2(-0.36f, -0.24f) }, 0.05f, 0.58f, 0.04f);
                case PieceKind.Dichroic: return s.Extrude("Glass", Box(0.42f, 0.07f, -45), 0.05f, 0.6f, 0.02f);
                case PieceKind.Wedge: return s.Extrude("Glass", new[] { new Vector2(-0.3f, -0.3f), new Vector2(-0.3f, 0.3f), new Vector2(0.32f, 0.02f), new Vector2(0.32f, -0.3f) }, 0.05f, 0.5f, 0.04f);
                case PieceKind.Fiber: return s.Extrude("Frame", Ngon(12, 0.24f), 0, 0.45f, 0.06f).Extrude("Glow", Box(0.12f, 0.08f, 0, new Vector2(0, 0.26f)), 0.2f, 0.46f, 0.03f);
                default: return s.Extrude("Frame", Ngon(6, 0.2f), 0, 0.2f, 0.02f);
            }
        }

        public static Shape Mount(string name)
        {
            var s = new Shape();
            switch (name)
            {
                case "MountTurn": return s.Extrude("Frame", Ngon(28, 0.42f), 0, 0.07f, 0.025f);
                case "MountFixed": return s.Extrude("Frame", Box(0.40f, 0.40f), 0, 0.06f, 0.02f);
                default: return s.Extrude("Frame", Ngon(12, 0.42f), 0, 0.10f, 0.03f).Extrude("Glow", Ngon(12, 0.33f), 0.1f, 0.105f, 0.002f);
            }
        }

        public static Shape Board(string name)
        {
            var s = new Shape();
            switch (name)
            {
                case "Tile": return s.Extrude("Stone", Box(0.485f, 0.485f), -0.2f, 0, 0.022f);
                case "Socket": return s.Extrude("Glow", Ngon(32, 0.46f), 0, 0.012f, 0.005f).Extrude("Stone", Ngon(32, 0.42f), 0.012f, 0.016f, 0.002f);
                case "Edge": return s.Extrude("Frame", Box(0.5f, 0.09f, 0, new Vector2(0, 0.10f)), -0.22f, 0.07f, 0.03f);
                default: return s.Extrude("Frame", Box(0.095f, 0.095f, 0, new Vector2(0.095f, 0.095f)), -0.22f, 0.07f, 0.03f);
            }
        }

        public static Shape MonumentPart(int shard)
        {
            var s = new Shape();
            if (shard == 0) return s.Extrude("Frame", Ngon(12, 0.55f), 0, 0.18f, 0.05f);
            float a = shard * 137.5f, y = 0.2f + shard * 0.12f, r = 0.42f - shard * 0.025f;
            var at = new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad)) * r;
            return s.Extrude("Glass", Ngon(5, 0.17f, a, at), y - 0.15f, y + 0.42f, 0.12f);
        }

        public static Mesh Save(Shape shape, string name, string folder)
        {
            string path = $"{folder}/{name}.asset";
            var mesh = shape.Build(name);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing);
            return existing;
        }
    }
}
