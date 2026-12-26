using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PrismPulse.Board
{
    /// <summary>
    /// The glass of one crystal in pieces. Every facet of the gem (see target() in Tools/Blender/pieces.py) becomes a thin
    /// splinter that flies out, bounces once or twice on the board and fades by shrinking. All in one mesh.
    /// </summary>
    internal sealed class Shatter
    {
        public const float Life = 1.5f;
        private const float Gravity = 7.5f, Floor = 0.03f, Shrink = 0.55f;
        private static readonly int TintId = Shader.PropertyToID("_Tint"), InnerId = Shader.PropertyToID("_Inner"), GoneId = Shader.PropertyToID("_Gone");

        private struct Splinter
        {
            public Vector3 At, Speed, Axis;
            public float Angle, Spin, Life;
        }

        private static Vector3[] _shape; // four corners per splinter, around its own centre
        private static Vector3[] _centre;
        private static readonly int[] Faces = { 0, 1, 2, 0, 3, 1, 1, 3, 2, 2, 3, 0 };

        private readonly GameObject _root;
        private readonly Mesh _mesh;
        private readonly Material _glass;
        private readonly Splinter[] _splinters;
        private readonly List<Vector3> _points, _normals;
        private float _age;
        private Vector4 _light;

        public bool Active { get; private set; }

        public Shatter(PieceLibrary library, Transform parent)
        {
            if (_shape == null) Cut();
            _glass = new Material(library.Glass) { hideFlags = HideFlags.HideAndDontSave };
            _splinters = new Splinter[_centre.Length];
            int count = _centre.Length * Faces.Length;
            _points = new List<Vector3>(count);
            _normals = new List<Vector3>(count);
            var order = new int[count];
            for (int i = 0; i < count; i++) { _points.Add(Vector3.zero); _normals.Add(Vector3.up); order[i] = i; }
            _mesh = new Mesh { name = "Shatter", hideFlags = HideFlags.HideAndDontSave };
            _mesh.MarkDynamic();
            _mesh.SetVertices(_points);
            _mesh.SetNormals(_normals);
            _mesh.SetTriangles(order, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 40);
            _root = new GameObject("Shatter") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            _root.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _glass;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            _root.SetActive(false);
        }

        // The facets of the brilliant cut: point, two girdle rings, crown ring, table ring.
        private static void Cut()
        {
            var rings = new[] { (0.235f, 0.35f, 0.5f), (0.235f, 0.385f, 0.5f), (0.17f, 0.485f, 0f), (0.105f, 0.545f, 0.5f) };
            Vector3 P(int ring, int i)
            {
                float a = (i + rings[ring].Item3) * Mathf.PI / 4;
                return new Vector3(rings[ring].Item1 * Mathf.Cos(a), rings[ring].Item2, rings[ring].Item1 * Mathf.Sin(a));
            }
            var shape = new List<Vector3>();
            var centre = new List<Vector3>();
            var heart = new Vector3(0, 0.36f, 0);
            void Add(Vector3 a, Vector3 b, Vector3 c)
            {
                var middle = (a + b + c) / 3;
                var inner = Vector3.Lerp(middle, heart, 0.28f);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), middle - heart) < 0) (b, c) = (c, b);
                var own = (a + b + c + inner) / 4;
                centre.Add(own);
                shape.Add(a - own); shape.Add(b - own); shape.Add(c - own); shape.Add(inner - own);
            }
            for (int i = 0; i < 8; i++)
            {
                int j = i + 1;
                Add(new Vector3(0, 0.175f, 0), P(0, i), P(0, j));
                Add(P(1, i), P(1, j), P(2, j));
                Add(P(1, i), P(2, j), P(2, i));
                Add(P(2, i), P(2, j), P(3, i));
                Add(P(2, j), P(3, j), P(3, i));
                Add(new Vector3(0, 0.545f, 0), P(3, i), P(3, j));
            }
            _centre = centre.ToArray();
            _shape = shape.ToArray();
        }

        public void Break(Vector3 ground, Vector4 tint, Vector4 light, int seed, float force = 1)
        {
            var random = new System.Random(seed);
            float Between(float a, float b) => a + (b - a) * (float)random.NextDouble();
            for (int i = 0; i < _splinters.Length; i++)
            {
                var out_ = _centre[i] - new Vector3(0, 0.30f, 0);
                out_ = (out_.normalized + new Vector3(Between(-0.35f, 0.35f), Between(-0.1f, 0.35f), Between(-0.35f, 0.35f))).normalized;
                float speed = Between(1.1f, 2.7f) * force;
                _splinters[i] = new Splinter
                {
                    At = ground + _centre[i],
                    Speed = new Vector3(out_.x * speed, Mathf.Max(0.2f, out_.y) * speed * 1.35f, out_.z * speed),
                    Axis = new Vector3(Between(-1, 1), Between(-1, 1), Between(-1, 1.01f)).normalized,
                    Spin = Between(250, 900),
                    Life = Between(0.75f, 1) * Life
                };
            }
            _glass.SetVector(TintId, tint);
            _glass.SetFloat(GoneId, 0);
            _light = light;
            _age = 0;
            Active = true;
            _root.SetActive(true);
            Tick(0);
        }

        /// <summary>Returns true while splinters are still seen.</summary>
        public bool Tick(float dt)
        {
            if (!Active) return false;
            _age += dt;
            if (_age >= Life) { Stop(); return false; }
            int v = 0;
            for (int i = 0; i < _splinters.Length; i++)
            {
                ref var s = ref _splinters[i];
                s.Speed.y -= Gravity * dt;
                s.At += s.Speed * dt;
                s.Angle += s.Spin * dt;
                if (s.At.y < Floor && s.Speed.y < 0)
                {
                    s.At.y = Floor;
                    s.Speed = new Vector3(s.Speed.x * 0.6f, -s.Speed.y * 0.38f, s.Speed.z * 0.6f);
                    s.Spin *= 0.55f;
                }
                float left = Mathf.Clamp01((s.Life - _age) / Shrink);
                float size = left * left * (3 - 2 * left);
                var turn = Quaternion.AngleAxis(s.Angle, s.Axis);
                Vector3 a = s.At + turn * (_shape[i * 4] * size), b = s.At + turn * (_shape[i * 4 + 1] * size),
                    c = s.At + turn * (_shape[i * 4 + 2] * size), d = s.At + turn * (_shape[i * 4 + 3] * size);
                Face(ref v, a, b, c);
                Face(ref v, a, d, b);
                Face(ref v, b, d, c);
                Face(ref v, c, d, a);
            }
            _mesh.SetVertices(_points);
            _mesh.SetNormals(_normals);
            _glass.SetVector(InnerId, _light * Mathf.Lerp(1, 0.25f, _age / Life));
            return true;
        }

        /// <summary>Where some of the splinters are now, and their light.</summary>
        public void Collect(List<Vector3> at, List<Vector4> light, int step)
        {
            if (!Active) return;
            for (int i = 0; i < _splinters.Length; i += step) { at.Add(_splinters[i].At); light.Add(_light); }
        }

        private void Face(ref int v, Vector3 a, Vector3 b, Vector3 c)
        {
            var normal = Vector3.Cross(b - a, c - a);
            float length = normal.magnitude;
            normal = length > 1e-9f ? normal / length : Vector3.up;
            _points[v] = a; _points[v + 1] = b; _points[v + 2] = c;
            _normals[v] = _normals[v + 1] = _normals[v + 2] = normal;
            v += 3;
        }

        public void Stop()
        {
            Active = false;
            _root.SetActive(false);
        }

        public void Destroy()
        {
            Object.DestroyImmediate(_mesh);
            Object.DestroyImmediate(_glass);
            Object.DestroyImmediate(_root);
        }
    }
}
