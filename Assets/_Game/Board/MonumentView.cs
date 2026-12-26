using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PrismPulse.Board
{
    /// <summary>
    /// The chapter sculpture, slowly swaying on its turntable. It stands close in front of the stage camera inside the given part
    /// of the screen, so it works over any board, or none, and behind the UI.
    /// </summary>
    public sealed class MonumentView : MonoBehaviour
    {
        [SerializeField] internal BoardStage _stage;
        [SerializeField] internal PieceLibrary _library;

        private const int ShardCount = 12;
        private const float Distance = 5, Swing = 38, FirstIgnite = 0.35f, IgniteStep = 0.45f, IgniteTime = 0.7f;
        private const int LevelsPerShard = 3, MaxSparks = 44, Trail = 12;
        private const float VeilDistance = 6.3f, VeilStrength = 0.86f, VeilTime = 0.35f, RiseTime = 0.5f, FlyTime = 0.62f, FlySpread = 0.4f, SparkWait = 0.12f;
        private static readonly int LitId = Shader.PropertyToID("_Lit"), ColorId = Shader.PropertyToID("_Color");

        private readonly Material[] _shards = new Material[ShardCount], _cores = new Material[ShardCount];
        private readonly float[] _igniteAt = new float[ShardCount], _from = new float[ShardCount], _to = new float[ShardCount];
        private readonly Renderer[] _shapes = new Renderer[ShardCount];
        private readonly List<Spark> _sparks = new List<Spark>(MaxSparks);
        private QuadMesh _sparkMesh;
        private Mesh _quad;
        private GameObject _sparkObject, _veil;
        private Material _veilMaterial;
        private int _goal;           // the shard the sparks fly to
        private bool _win, _arrived;
        private Transform _model;
        private int _chapter = -1;
        private Rect _viewport;
        private float _swing, _age, _height, _width;
        private bool _shown, _igniting;

        private struct Spark
        {
            public Vector3 From, Bend; // in front of the camera
            public Vector4 Light;
            public float Start, Size;
        }

        public bool ReducedMotion { get; set; }
        /// <summary>The light of a solved level reaches the sculpture.</summary>
        public event Action LightArrived;

        /// <param name="litShards">Shards that are lit in the end, including the new ones.</param>
        /// <param name="newlyLit">How many of those light up now, one after another.</param>
        /// <param name="part">How much of the next shard is filled, 0 to 1.</param>
        public void Show(int chapter, int litShards, int newlyLit, Rect normalizedViewport, float part = 0)
        {
            chapter = Mathf.Clamp(chapter, 1, _library.Monuments.Length);
            _stage.SetTheme(chapter);
            Stand(chapter, normalizedViewport);
            litShards = Mathf.Clamp(litShards, 0, ShardCount);
            newlyLit = Mathf.Clamp(newlyLit, 0, litShards);
            for (int i = 0; i < ShardCount; i++) { _from[i] = 0; _to[i] = 1; }
            if (litShards < ShardCount && part > 0) _from[litShards] = _to[litShards] = Glow(part);
            for (int i = 0; i < ShardCount; i++)
                _igniteAt[i] = i >= litShards ? float.MaxValue : i < litShards - newlyLit ? -10 : FirstIgnite + (i - litShards + newlyLit) * IgniteStep;
            Tick(0);
        }

        /// <summary>
        /// After a solved level: the board dims, the sculpture rises over it, and the splinters fly into its next shard.
        /// </summary>
        /// <param name="before">Solved levels of the chapter before this one, and after it.</param>
        /// <param name="splinters">Where the glass is now on the board, with its light.</param>
        public void ShowWin(int chapter, int before, int after, Rect normalizedViewport, List<Vector3> splinters, List<Vector4> lights)
        {
            Stand(Mathf.Clamp(chapter, 1, _library.Monuments.Length), normalizedViewport);
            PrepareWin();
            _win = true;
            _arrived = false;
            _goal = Mathf.Clamp((after - 1) / LevelsPerShard, 0, ShardCount - 1);
            for (int i = 0; i < ShardCount; i++)
            {
                _from[i] = Glow((before - i * LevelsPerShard) / (float)LevelsPerShard);
                _to[i] = Glow((after - i * LevelsPerShard) / (float)LevelsPerShard);
                _igniteAt[i] = i == _goal ? SparkWait + FlyTime + 0.22f : -10;
            }

            var camera = _stage.Camera;
            var random = new System.Random(after);
            float Between(float a, float b) => a + (b - a) * (float)random.NextDouble();
            _sparks.Clear();
            for (int i = 0; i < splinters.Count && _sparks.Count < MaxSparks; i++)
            {
                var seen = camera.WorldToViewportPoint(splinters[i]);
                float side = Between(-0.35f, 0.35f);
                _sparks.Add(new Spark
                {
                    From = InFront(seen.x, seen.y, Distance - 0.6f), Bend = new Vector3(side, Between(0.05f, 0.35f), -0.1f),
                    Light = lights[i], Start = SparkWait + FlySpread * i / Mathf.Max(1, Mathf.Min(splinters.Count, MaxSparks)), Size = Between(0.016f, 0.032f)
                });
            }
            Tick(0);
        }

        /// <summary>Follow the board area while the result sheet slides in.</summary>
        public void Place(Rect normalizedViewport) { _viewport = normalizedViewport; }

        // A shard fills in steps; only a full one shines.
        private static float Glow(float part) => part >= 1 ? 1 : part <= 0 ? 0 : 0.5f * part;

        private void Stand(int chapter, Rect viewport)
        {
            _viewport = viewport;
            Load(chapter);
            _model.gameObject.SetActive(true);
            _shown = _igniting = true;
            _age = 0;
            EndWin();
        }

        private void EndWin()
        {
            _win = false;
            _sparks.Clear();
            if (_veil == null) return;
            _veil.SetActive(false);
            _sparkObject.SetActive(false);
        }

        private void PrepareWin()
        {
            if (_veil == null)
            {
                _veilMaterial = new Material(_library.Veil) { hideFlags = HideFlags.HideAndDontSave };
                _quad = new Mesh { name = "Veil", hideFlags = HideFlags.HideAndDontSave };
                _quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) };
                _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                _veil = Layer("Veil", _quad, _veilMaterial);
                _sparkMesh = new QuadMesh("Sparks", MaxSparks * Trail);
                _sparkObject = Layer("Sparks", _sparkMesh.Mesh, _library.Spark);
            }
            _veil.SetActive(true);
            _sparkObject.SetActive(true);
        }

        private GameObject Layer(string name, Mesh mesh, Material material)
        {
            var made = new GameObject(name) { hideFlags = HideFlags.DontSave };
            made.transform.SetParent(transform, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return made;
        }

        /// <summary>A point of the screen at some distance, in the space of the camera.</summary>
        private Vector3 InFront(float x, float y, float distance)
        {
            var camera = _stage.Camera;
            float height = 2 * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return new Vector3((x - 0.5f) * height * camera.aspect, (y - 0.5f) * height, distance);
        }

        private void TickWin()
        {
            var view = _stage.Camera.transform;
            var size = InFront(1, 1, VeilDistance) * 2.1f;
            _veil.transform.SetPositionAndRotation(view.position + view.forward * VeilDistance, view.rotation);
            _veil.transform.localScale = new Vector3(size.x, size.y, 1);
            var theme = _stage.Theme;
            _veilMaterial.SetVector(ColorId, Palette.Linear(Color.Lerp(theme.Bottom, theme.Top, 0.45f), VeilStrength * Mathf.SmoothStep(0, 1, _age / VeilTime)));

            if (_sparks.Count == 0) return;
            var goal = view.InverseTransformPoint(_shapes[_goal] != null ? _shapes[_goal].bounds.center : _model.position);
            bool flying = false;
            _sparkMesh.Begin();
            foreach (var spark in _sparks)
            {
                float t = (_age - spark.Start) / FlyTime;
                if (t >= 1) continue;
                flying = true;
                for (int k = 0; k < Trail; k++)
                {
                    float u = Mathf.Clamp01(t - k * 0.014f);
                    if (k > 0 && u <= 0) break;
                    float e = u * u * (1.6f - 0.6f * u); // waits, then rushes in
                    var at = Vector3.Lerp(spark.From, goal, e) + spark.Bend * (4 * e * (1 - e));
                    float fade = (1 - k / (float)Trail) * Mathf.Clamp01(_age / 0.12f);
                    _sparkMesh.Add(view.TransformPoint(at), -1, Vector2.one * (spark.Size * (1 - 0.07f * k)), Vector4.zero,
                        new Vector4(spark.Light.x, spark.Light.y, spark.Light.z, fade * (k == 0 ? 0.9f : 0.3f)));
                }
            }
            _sparkMesh.End();
            if (!flying) _sparks.Clear();
        }

        public void Hide()
        {
            _shown = false;
            EndWin();
            if (_model != null) _model.gameObject.SetActive(false);
        }

        private void Load(int chapter)
        {
            if (_chapter == chapter) return;
            if (_model != null) DestroyImmediate(_model.gameObject);
            _chapter = chapter;
            _model = Instantiate(_library.Monuments[chapter - 1], transform, false).transform;
            _model.gameObject.hideFlags = HideFlags.DontSave;
            var theme = _library.Themes.For(chapter);
            for (int i = 0; i < ShardCount; i++)
            {
                if (_shards[i] == null)
                {
                    _shards[i] = new Material(_library.Shard) { hideFlags = HideFlags.HideAndDontSave };
                    _cores[i] = new Material(_library.ShardCore) { hideFlags = HideFlags.HideAndDontSave };
                }
                var color = Palette.Linear(Between(theme.MonumentLow, theme.MonumentHigh, i / (ShardCount - 1f)));
                _shards[i].SetVector(ColorId, color);
                _cores[i].SetVector(ColorId, color);
            }
            _model.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _model.localScale = Vector3.one;
            Array.Clear(_shapes, 0, ShardCount);
            var bounds = new Bounds();
            foreach (var renderer in _model.GetComponentsInChildren<MeshRenderer>(true))
            {
                bounds.Encapsulate(renderer.bounds);
                string name = renderer.name;
                if (!name.StartsWith("Shard_") || !int.TryParse(name.Substring(6, 2), out int number) || number < 1 || number > ShardCount) continue;
                if (_shapes[number - 1] == null) _shapes[number - 1] = renderer;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = materials[i] == _library.ShardCore ? _cores[number - 1] : _shards[number - 1];
                renderer.sharedMaterials = materials;
            }
            _height = bounds.max.y;
            _width = Mathf.Max(bounds.size.x, bounds.size.z);
        }

        /// <summary>Blend around the colour circle, so the middle of a sculpture stays vivid.</summary>
        private static Color Between(Color a, Color b, float t)
        {
            Color.RGBToHSV(a, out float h0, out float s0, out float v0);
            Color.RGBToHSV(b, out float h1, out float s1, out float v1);
            return Color.HSVToRGB(Mathf.Repeat(h0 + Mathf.DeltaAngle(h0 * 360, h1 * 360) / 360 * t, 1), Mathf.Lerp(s0, s1, t), Mathf.Lerp(v0, v1, t));
        }

        private void LateUpdate() => Tick(Mathf.Min(Time.deltaTime, 0.05f));

        internal void Tick(float dt)
        {
            if (!_shown) return;
            _age += dt;
            if (!ReducedMotion) _swing = Mathf.Repeat(_swing + dt * 0.35f, Mathf.PI * 2);
            Stand();
            if (_win)
            {
                TickWin();
                if (!_arrived && _age >= _igniteAt[_goal])
                {
                    _arrived = true;
                    LightArrived?.Invoke();
                    if (!_shown) return;
                }
            }
            if (!_igniting) return;
            _igniting = false;
            for (int i = 0; i < ShardCount; i++)
            {
                float t = Mathf.Clamp01((_age - _igniteAt[i]) / IgniteTime);
                if (t < 1 && _igniteAt[i] < float.MaxValue) _igniting = true;
                // Flash above the resting brightness, then settle.
                float flash = ReducedMotion || _from[i] == _to[i] ? 0 : (_to[i] >= 1 ? 1.4f : 0.7f) * Mathf.Sin(t * Mathf.PI) * (1 - t);
                float lit = Mathf.Lerp(_from[i], _to[i], ReducedMotion ? t : Mathf.Min(1, t * 5)) + flash;
                _shards[i].SetFloat(LitId, lit);
                _cores[i].SetFloat(LitId, lit);
            }
        }

        private void Stand()
        {
            var camera = _stage.Camera;
            var view = camera.transform;
            float height = 2 * Distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad), width = height * camera.aspect;
            float scale = Mathf.Min(height * _viewport.height / _height, width * _viewport.width / _width) * 0.86f;
            if (_win) scale *= Mathf.Lerp(0.55f, 1, 1 - Mathf.Pow(1 - Mathf.Clamp01(_age / RiseTime), 3)) * Mathf.Clamp01(_age / 0.12f + 0.001f);
            var centre = new Vector3((_viewport.center.x - 0.5f) * width, (_viewport.center.y - 0.5f) * height, Distance);
            var tilt = view.rotation * Quaternion.Euler(-14, 0, 0);
            // Many sculptures are flat, so they sway instead of turning their thin side to the player.
            var rotation = tilt * Quaternion.Euler(0, Mathf.Sin(_swing) * Swing, 0);
            _model.localScale = Vector3.one * scale;
            _model.SetPositionAndRotation(view.TransformPoint(centre) - tilt * Vector3.up * (scale * _height * 0.5f), rotation);
        }

        private void OnDestroy()
        {
            _sparkMesh?.Destroy();
            if (_quad != null) DestroyImmediate(_quad);
            if (_veilMaterial != null) DestroyImmediate(_veilMaterial);
            for (int i = 0; i < ShardCount; i++)
            {
                if (_shards[i] == null) continue;
                DestroyImmediate(_shards[i]);
                DestroyImmediate(_cores[i]);
            }
        }
    }
}
