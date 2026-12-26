using UnityEngine;

namespace PrismPulse.Board
{
    /// <summary>
    /// The chapter sculpture on a slow turntable. It stands close in front of the stage camera inside the given part
    /// of the screen, so it works over any board, or none, and behind the UI.
    /// </summary>
    public sealed class MonumentView : MonoBehaviour
    {
        [SerializeField] internal BoardStage _stage;
        [SerializeField] internal PieceLibrary _library;

        private const int ShardCount = 12;
        private const float Distance = 5, ModelHeight = 2.05f, ModelWidth = 1.7f, FirstIgnite = 0.35f, IgniteStep = 0.45f, IgniteTime = 0.7f;
        private static readonly int LitId = Shader.PropertyToID("_Lit"), LowId = Shader.PropertyToID("_ColorA"), HighId = Shader.PropertyToID("_ColorB");

        private readonly Material[] _shards = new Material[ShardCount];
        private readonly float[] _igniteAt = new float[ShardCount];
        private Transform _model;
        private int _chapter = -1;
        private Rect _viewport;
        private float _angle, _age;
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
                if (_shards[i] == null) _shards[i] = new Material(_library.Shard) { hideFlags = HideFlags.HideAndDontSave };
                float t = i / (ShardCount - 1f);
                _shards[i].SetVector(LowId, Palette.Linear(Color.Lerp(theme.MonumentLow, theme.MonumentHigh, t * 0.6f)));
                _shards[i].SetVector(HighId, Palette.Linear(Color.Lerp(theme.MonumentLow, theme.MonumentHigh, 0.4f + t * 0.6f)));
            }
            foreach (var renderer in _model.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name = renderer.name;
                if (!name.StartsWith("Shard_") || !int.TryParse(name.Substring(6, 2), out int number) || number < 1 || number > ShardCount) continue;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = _shards[number - 1];
                renderer.sharedMaterials = materials;
            }
        }

        private void LateUpdate() => Tick(Mathf.Min(Time.deltaTime, 0.05f));

        internal void Tick(float dt)
        {
            if (!_shown) return;
            _age += dt;
            if (!ReducedMotion) _angle = Mathf.Repeat(_angle + dt * 11, 360);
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
            }
        }

        private void Stand()
        {
            var camera = _stage.Camera;
            var view = camera.transform;
            float height = 2 * Distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad), width = height * camera.aspect;
            float scale = Mathf.Min(height * _viewport.height / ModelHeight, width * _viewport.width / ModelWidth) * 0.92f;
            var centre = new Vector3((_viewport.center.x - 0.5f) * width, (_viewport.center.y - 0.5f) * height, Distance);
            var tilt = view.rotation * Quaternion.Euler(-14, 0, 0);
            var rotation = tilt * Quaternion.Euler(0, 180 + _angle, 0);
            _model.localScale = Vector3.one * scale;
            _model.SetPositionAndRotation(view.TransformPoint(centre) - tilt * Vector3.up * (scale * ModelHeight * 0.5f), rotation);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < ShardCount; i++)
                if (_shards[i] != null) DestroyImmediate(_shards[i]);
        }
    }
}
