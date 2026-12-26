using UnityEngine;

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
        private static readonly int LitId = Shader.PropertyToID("_Lit"), ColorId = Shader.PropertyToID("_Color");

        private readonly Material[] _shards = new Material[ShardCount], _cores = new Material[ShardCount];
        private readonly float[] _igniteAt = new float[ShardCount];
        private Transform _model;
        private int _chapter = -1;
        private Rect _viewport;
        private float _swing, _age, _height, _width;
        private bool _shown, _igniting;

        public bool ReducedMotion { get; set; }

        /// <param name="litShards">Shards that are lit in the end, including the new ones.</param>
        /// <param name="newlyLit">How many of those light up now, one after another.</param>
        public void Show(int chapter, int litShards, int newlyLit, Rect normalizedViewport)
        {
            chapter = Mathf.Clamp(chapter, 1, _library.Monuments.Length);
            _stage.SetTheme(chapter);
            _viewport = normalizedViewport;
            Load(chapter);
            _model.gameObject.SetActive(true);
            _shown = _igniting = true;
            _age = 0;
            litShards = Mathf.Clamp(litShards, 0, ShardCount);
            newlyLit = Mathf.Clamp(newlyLit, 0, litShards);
            for (int i = 0; i < ShardCount; i++)
                _igniteAt[i] = i >= litShards ? float.MaxValue : i < litShards - newlyLit ? -10 : FirstIgnite + (i - litShards + newlyLit) * IgniteStep;
            Tick(0);
        }

        public void Hide()
        {
            _shown = false;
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
            var bounds = new Bounds();
            foreach (var renderer in _model.GetComponentsInChildren<MeshRenderer>(true))
            {
                bounds.Encapsulate(renderer.bounds);
                string name = renderer.name;
                if (!name.StartsWith("Shard_") || !int.TryParse(name.Substring(6, 2), out int number) || number < 1 || number > ShardCount) continue;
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
            if (!_igniting) return;
            _igniting = false;
            for (int i = 0; i < ShardCount; i++)
            {
                float t = Mathf.Clamp01((_age - _igniteAt[i]) / IgniteTime);
                if (t < 1 && _igniteAt[i] < float.MaxValue) _igniting = true;
                // Flash above the resting brightness, then settle.
                float lit = ReducedMotion ? t : t <= 0 ? 0 : Mathf.Min(1, t * 5) + 1.4f * Mathf.Sin(t * Mathf.PI) * (1 - t);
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
            var centre = new Vector3((_viewport.center.x - 0.5f) * width, (_viewport.center.y - 0.5f) * height, Distance);
            var tilt = view.rotation * Quaternion.Euler(-14, 0, 0);
            // Many sculptures are flat, so they sway instead of turning their thin side to the player.
            var rotation = tilt * Quaternion.Euler(0, Mathf.Sin(_swing) * Swing, 0);
            _model.localScale = Vector3.one * scale;
            _model.SetPositionAndRotation(view.TransformPoint(centre) - tilt * Vector3.up * (scale * _height * 0.5f), rotation);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ShardCount; i++)
            {
                if (_shards[i] == null) continue;
                DestroyImmediate(_shards[i]);
                DestroyImmediate(_cores[i]);
            }
        }
    }
}
