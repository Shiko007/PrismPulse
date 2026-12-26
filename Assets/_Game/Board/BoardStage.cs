using UnityEngine;

namespace PrismPulse.Board
{
    /// <summary>The camera, the background and the clock that all board shaders share.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class BoardStage : MonoBehaviour
    {
        [SerializeField] internal Camera _camera;
        [SerializeField] internal MeshRenderer _background;
        [SerializeField] internal ThemeLibrary _themes;
        [SerializeField] internal float _pitch = 68;
        [SerializeField] internal float _fieldOfView = 26;

        private static readonly int TimeId = Shader.PropertyToID("_BoardTime"), FlowId = Shader.PropertyToID("_BoardFlow");
        private static readonly int EnvLowId = Shader.PropertyToID("_EnvLow"), EnvHighId = Shader.PropertyToID("_EnvHigh"), EnvBoxId = Shader.PropertyToID("_EnvBox");
        private static readonly int TopId = Shader.PropertyToID("_Top"), BottomId = Shader.PropertyToID("_Bottom"), GlowAId = Shader.PropertyToID("_GlowA"), GlowBId = Shader.PropertyToID("_GlowB");

        private Material _backgroundMaterial;
        private ChapterTheme _from, _to, _now;
        private float _blend = 1;
        private bool _hasTheme;
        private Vector3 _restAt;
        private Quaternion _rest = Quaternion.identity;
        private bool _placed;

        public Camera Camera => _camera;
        /// <summary>Seconds since the stage started. All light effects are timed on this clock.</summary>
        public float Clock { get; private set; }
        /// <summary>How fast the board's time runs: 1, or less for slow motion.</summary>
        internal float Rate { get; set; } = 1;
        public ChapterTheme Theme => _now;
        internal int ThemeVersion { get; private set; }

        public bool ReducedMotion { set => Shader.SetGlobalFloat(FlowId, value ? 0 : 1); }

        private void Awake() => Shader.SetGlobalFloat(FlowId, 1);
        private void Update() => Tick(Mathf.Min(Time.deltaTime, 0.05f));

        internal void Tick(float dt)
        {
            dt *= Rate;
            Clock += dt;
            Shader.SetGlobalFloat(TimeId, Clock);
            if (_blend >= 1) return;
            _blend = Mathf.Min(1, _blend + dt / 0.5f);
            Blend(_blend);
        }

        /// <summary>Change to a chapter's colours: 1 to 10, or 0 for home, daily and endless.</summary>
        public void SetTheme(int chapter)
        {
            _from = _now;
            _to = _themes.For(chapter);
            _blend = _hasTheme && Application.isPlaying ? 0 : 1;
            _hasTheme = true;
            Blend(_blend);
        }

        private void Blend(float t)
        {
            t = Mathf.SmoothStep(0, 1, t);
            _now = _to;
            _now.Top = Color.Lerp(_from.Top, _to.Top, t);
            _now.Bottom = Color.Lerp(_from.Bottom, _to.Bottom, t);
            _now.GlowA = Color.Lerp(_from.GlowA, _to.GlowA, t);
            _now.GlowB = Color.Lerp(_from.GlowB, _to.GlowB, t);
            _now.Slate = Color.Lerp(_from.Slate, _to.Slate, t);
            _now.Rim = Color.Lerp(_from.Rim, _to.Rim, t);
            _now.Studio = Color.Lerp(_from.Studio, _to.Studio, t);
            ThemeVersion++;

            if (_backgroundMaterial == null)
            {
                _backgroundMaterial = new Material(_background.sharedMaterial) { hideFlags = HideFlags.HideAndDontSave };
                _background.sharedMaterial = _backgroundMaterial;
            }
            Paint(_backgroundMaterial);
            var studio = Palette.Linear(_now.Studio);
            Shader.SetGlobalVector(EnvLowId, studio * 0.10f);
            Shader.SetGlobalVector(EnvHighId, studio * 0.55f);
            Shader.SetGlobalVector(EnvBoxId, Vector4.Lerp(studio, Vector4.one, 0.55f) * 0.9f);
        }

        /// <summary>Give a material the colours of the empty stage.</summary>
        internal void Paint(Material material)
        {
            material.SetVector(TopId, Palette.Linear(_now.Top));
            material.SetVector(BottomId, Palette.Linear(_now.Bottom));
            material.SetVector(GlowAId, Palette.Linear(_now.GlowA));
            material.SetVector(GlowBId, Palette.Linear(_now.GlowB));
        }

        /// <summary>
        /// Place the camera so a box exactly fits a part of the screen. Each edge of that part is a plane through the
        /// camera, so the nearest fitting position has a closed form and no search is needed.
        /// </summary>
        public void Fit(Bounds box, Rect viewport)
        {
            if (viewport.width < 0.05f || viewport.height < 0.05f) viewport = new Rect(0, 0, 1, 1);
            var rotation = Quaternion.Euler(_pitch, 0, 0);
            Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up, forward = rotation * Vector3.forward;
            float tanY = Mathf.Tan(_fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanX = tanY * _camera.pixelWidth / Mathf.Max(1, _camera.pixelHeight);
            float l = (viewport.xMin * 2 - 1) * tanX, r = (viewport.xMax * 2 - 1) * tanX;
            float b = (viewport.yMin * 2 - 1) * tanY, t = (viewport.yMax * 2 - 1) * tanY;

            float minL = float.MaxValue, maxR = float.MinValue, minB = float.MaxValue, maxT = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var p = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                float x = Vector3.Dot(p, right), y = Vector3.Dot(p, up), z = Vector3.Dot(p, forward);
                minL = Mathf.Min(minL, x - l * z);
                maxR = Mathf.Max(maxR, x - r * z);
                minB = Mathf.Min(minB, y - b * z);
                maxT = Mathf.Max(maxT, y - t * z);
            }
            float cz = Mathf.Min((minL - maxR) / (r - l), (minB - maxT) / (t - b));
            float cx = (minL + l * cz + maxR + r * cz) * 0.5f;
            float cy = (minB + b * cz + maxT + t * cz) * 0.5f;

            _camera.fieldOfView = _fieldOfView;
            _restAt = right * cx + up * cy + forward * cz;
            _rest = rotation;
            _placed = true;
            _camera.transform.SetPositionAndRotation(_restAt, _rest);
        }

        /// <summary>Move the picture of the board a little: sideways and up in cells, and a roll in degrees. Zero is exactly at rest.</summary>
        internal void Shake(Vector2 offset, float roll)
        {
            if (_placed) _camera.transform.SetPositionAndRotation(_restAt - _rest * new Vector3(offset.x, offset.y, 0), _rest * Quaternion.Euler(0, 0, roll));
        }

        private void OnDestroy()
        {
            if (_backgroundMaterial != null) DestroyImmediate(_backgroundMaterial);
        }
    }
}
