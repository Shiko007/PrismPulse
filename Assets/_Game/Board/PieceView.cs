using System.Collections.Generic;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;
using UnityEngine;

namespace PrismPulse.Board
{
    internal enum Mood : byte { Calm, Wanting, Partial, Satisfied, Spoiled }

    /// <summary>One piece on the board: its model, glass mount, own glass and glow, and its small motions.</summary>
    internal sealed class PieceView
    {
        private const float TurnTime = 0.16f, CarryTime = 0.18f, ShakeTime = 0.32f, PopTime = 0.38f, HopTime = 0.4f;
        private const float HeldHeight = 0.55f, HeldScale = 1.12f;
        private const float BaseBody = 0.5f; // the mount has the colour of its glass, but hides more of the board
        private static readonly int TintId = Shader.PropertyToID("_Tint"), InnerId = Shader.PropertyToID("_Inner"),
            PulseId = Shader.PropertyToID("_Pulse"), GoneId = Shader.PropertyToID("_Gone"), ColorId = Shader.PropertyToID("_Color");
        private static readonly Vector4 Clear = new Vector4(0.55f, 0.72f, 1f, 0.16f);

        public readonly PieceKind Kind;
        public readonly bool CanTurn, CanCarry;
        private readonly GameObject _root;
        private readonly Transform _transform;
        private readonly Material _glass, _base, _glow;

        public LightColor Color;
        public byte Link;
        public int Rotation;
        public Mood Mood;
        public LightColor Shown;     // light currently in the piece, as displayed

        private Vector3 _home, _from, _offset;
        private float _carry = 1, _carryTime = CarryTime, _hop;
        private float _angle, _angleFrom, _angleTo, _turn = 1;
        private float _shake = 1, _pop = 1, _popDelay, _hopWave = 1, _hopDelay;
        private bool _held, _pressed;
        private float _blown;        // 0 stands, 1 gone: the finale of a chapter
        private Vector3 _blownAxis;
        private float _lift, _press;
        private Vector4 _inner, _innerTo, _emit, _emitTo;
        private bool _lightMoving;

        public PieceView(PieceLibrary library, PieceKind kind, bool canTurn, bool canCarry, Transform parent)
        {
            Kind = kind;
            CanTurn = canTurn;
            CanCarry = canCarry;
            _root = new GameObject(kind.ToString());
            _root.hideFlags = HideFlags.DontSave;
            _transform = _root.transform;
            _transform.SetParent(parent, false);
            _glass = new Material(library.Glass) { hideFlags = HideFlags.HideAndDontSave };
            _base = new Material(library.Base) { hideFlags = HideFlags.HideAndDontSave };
            _glow = new Material(library.Glow) { hideFlags = HideFlags.HideAndDontSave };

            var model = library.Piece(kind);
            if (model != null) Object.Instantiate(model, _transform, false);
            var mount = library.Mount(canTurn, canCarry);
            if (mount != null && (kind != PieceKind.Wall || canCarry || canTurn)) Object.Instantiate(mount, _transform, false);

            var renderers = new List<MeshRenderer>();
            var materials = new List<Material>();
            _root.GetComponentsInChildren(true, renderers);
            foreach (var renderer in renderers)
            {
                renderer.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++)
                    materials[i] = materials[i] == library.Glass ? _glass : materials[i] == library.Base ? _base : materials[i] == library.Glow ? _glow : materials[i];
                renderer.SetSharedMaterials(materials);
            }
        }

        /// <summary>Where it stands on the floor right now, for its shade and symbol.</summary>
        public Vector3 Ground => new Vector3(_transform.localPosition.x, 0, _transform.localPosition.z);
        public float Lift => _transform.localPosition.y;
        public float Scale => _transform.localScale.x;
        public bool Moving { get; private set; }
        public bool Held => _held;

        public bool Fits(in Cell cell, bool canCarry) => Kind == cell.Kind && Color == cell.Color && Link == cell.Link
            && CanTurn == cell.CanTurn && CanCarry == canCarry;

        public void Place(in Cell cell, Vector3 at)
        {
            Color = cell.Color;
            Link = cell.Link;
            Rotation = cell.Rotation;
            _home = _from = at;
            _offset = Vector3.zero;
            _carry = _turn = _shake = _pop = _hopWave = 1;
            _angle = _angleFrom = _angleTo = Rotation * 90;
            _lift = _press = 0;
            _held = _pressed = false;
            _blown = 0;
            Shown = LightColor.None;
            Mood = Kind == PieceKind.Target ? Mood.Wanting : Mood.Calm;
            var tint = GlassTint();
            _glass.SetVector(TintId, tint);
            _base.SetVector(TintId, new Vector4(tint.x, tint.y, tint.z, BaseBody));
            _glass.SetFloat(GoneId, 0);
            Broken = false;
            SetLight(LightColor.None, Mood, true);
            _root.SetActive(true);
            Tick(0);
        }

        public void Remove() => _root.SetActive(false);

        public void PopIn(float delay)
        {
            _pop = 0;
            _popDelay = delay;
            Tick(0);
        }

        public void TurnBy(int quarters, bool instant)
        {
            Rotation += quarters;
            _angleFrom = _angle;
            _angleTo += quarters * 90;
            _turn = instant ? 1 : 0;
            if (instant) _angle = _angleTo;
            Moving = true;
        }

        public void MoveTo(Vector3 to, bool instant)
        {
            _from = _transform.localPosition;
            _from.y = 0;
            _home = to;
            _offset = Vector3.zero;
            float distance = Vector3.Distance(_from, to);
            _carry = instant ? 1 : 0;
            _carryTime = Mathf.Clamp(CarryTime * (0.6f + distance * 0.2f), 0.12f, 0.34f);
            _hop = _held ? 0 : Mathf.Min(0.35f, distance * 0.3f);
            _held = false;
            Moving = true;
        }

        public void Grab() { _held = true; _pressed = false; Moving = true; }
        public void DragTo(Vector3 ground) { _home = ground; _carry = 1; Moving = true; }
        public void Press(bool down) { _pressed = down; Moving = true; }
        public void Shake() { _shake = 0; Moving = true; }
        public void Hop(float delay) { _hopWave = 0; _hopDelay = delay; Moving = true; }

        /// <summary>Returns true while something still moves.</summary>
        public bool Tick(float dt)
        {
            bool moving = _held;
            var p = _home;
            if (_carry < 1)
            {
                _carry = Mathf.Min(1, _carry + dt / _carryTime);
                float e = 1 - (1 - _carry) * (1 - _carry) * (1 - _carry);
                p = Vector3.LerpUnclamped(_from, _home, e);
                p.y += _hop * 4 * _carry * (1 - _carry);
                moving = true;
            }
            if (_turn < 1)
            {
                _turn = Mathf.Min(1, _turn + dt / TurnTime);
                float t = _turn - 1;
                _angle = Mathf.LerpUnclamped(_angleFrom, _angleTo, 1 + 2.2f * t * t * t + 1.2f * t * t); // a hint of overshoot
                if (_turn >= 1)
                {
                    _angle = _angleTo = Mathf.Repeat(_angleTo, 360);
                    _angleFrom = _angle;
                }
                moving = true;
            }
            _lift = Mathf.MoveTowards(_lift, _held ? 1 : 0, dt / 0.10f);
            _press = Mathf.MoveTowards(_press, _pressed ? 1 : 0, dt / 0.05f);
            moving |= (_lift > 0 && _lift < 1) || (_press > 0 && _press < 1);
            float lift = _lift * _lift * (3 - 2 * _lift);
            p.y += lift * HeldHeight;
            float scale = Mathf.Lerp(1, HeldScale, lift) * (1 - 0.05f * _press);

            if (_shake < 1)
            {
                _shake = Mathf.Min(1, _shake + dt / ShakeTime);
                p.x += Mathf.Sin(_shake * Mathf.PI * 6) * 0.055f * (1 - _shake);
                moving = true;
            }
            if (_pop < 1)
            {
                if (_popDelay > 0) _popDelay -= dt;
                else _pop = Mathf.Min(1, _pop + dt / PopTime);
                float t = _pop - 1;
                scale *= _pop <= 0 ? 0.0001f : 1 + 2.4f * t * t * t + 1.4f * t * t;
                moving = true;
            }
            if (_hopWave < 1)
            {
                if (_hopDelay > 0) _hopDelay -= dt;
                else _hopWave = Mathf.Min(1, _hopWave + dt / HopTime);
                p.y += Mathf.Sin(_hopWave * Mathf.PI) * 0.12f;
                moving = true;
            }
            if (_lightMoving) TickLight(dt);
            var rotation = Quaternion.Euler(0, _angle, 0);
            if (_blown > 0) Blast.Pose(_blown, _blownAxis, ref p, ref rotation, ref scale);

            _transform.localPosition = p;
            _transform.localRotation = rotation;
            _transform.localScale = new Vector3(scale, scale, scale);
            return Moving = moving;
        }

        public bool Glowing => _lightMoving;

        /// <summary>True while only the core of a crystal is left.</summary>
        public bool Broken { get; private set; }
        public Vector4 Tint => GlassTint();
        public Vector4 Inner => _inner;

        /// <summary>The light swells just before the glass gives way.</summary>
        public void Swell()
        {
            _innerTo *= 2.2f;
            _emitTo *= 1.5f;
            _lightMoving = true;
        }

        public void BreakGlass()
        {
            Broken = true;
            _glass.SetFloat(GoneId, 1);
        }

        public void Blow(float t, Vector3 axis) { _blown = t; _blownAxis = axis; }

        public void Mend()
        {
            _blown = 0;
            if (Kind != PieceKind.Target) return;
            Broken = false;
            _glass.SetFloat(GoneId, 0);
            SetLight(Shown, Mood, false);
        }

        public void SetLight(LightColor light, Mood mood, bool instant)
        {
            Shown = light;
            Mood = mood;
            switch (Kind)
            {
                case PieceKind.Source:
                    _innerTo = Palette.Light(Color, 0.9f);
                    _emitTo = Palette.Light(Color, 2.0f);
                    break;
                case PieceKind.Target:
                    _innerTo = mood == Mood.Satisfied ? Palette.Light(Color, 1.7f)
                        : mood == Mood.Wanting ? Palette.Light(Color, 0.035f)
                        : Palette.Light(light, mood == Mood.Spoiled ? 0.75f : 0.45f);
                    _emitTo = mood == Mood.Satisfied ? Palette.Light(Color, 2.4f)
                        : mood == Mood.Wanting ? Palette.Light(Color, 0.06f)
                        : Palette.Light(light, mood == Mood.Spoiled ? 0.9f : 0.5f);
                    break;
                case PieceKind.Filter:
                    _innerTo = Palette.Light(light & Color, 0.55f);
                    _emitTo = Palette.Light(light & Color, 1.2f);
                    break;
                default:
                    // Idle pieces stay neutral: coloured light on the board always means real light. The marks of clear
                    // glass (its white bars, the prism's red, green and blue exits) always show, so turns can be planned.
                    bool coil = Kind == PieceKind.Fiber;
                    _innerTo = Palette.Light(light, (coil ? 0.30f : 0.42f) * Calm(light));
                    _emitTo = coil ? (light == LightColor.None ? new Vector4(0.10f, 0.115f, 0.14f, 1) : Palette.Light(light, 0.8f))
                        : light == LightColor.None ? new Vector4(0.50f, 0.55f, 0.62f, 1) : Vector4.one * 0.9f;
                    break;
            }
            float pulse = mood == Mood.Spoiled ? 0.35f : 0;
            _glass.SetFloat(PulseId, pulse);
            _glow.SetFloat(PulseId, pulse);
            _lightMoving = true;
            if (!instant) return;
            _inner = _innerTo;
            _emit = _emitTo;
            TickLight(0);
        }

        // Mixed light is brighter; keep the shape of the glass readable in it.
        private static float Calm(LightColor light) =>
            light == LightColor.White ? 0.22f : light == LightColor.Red || light == LightColor.Green || light == LightColor.Blue ? 1 : 0.7f;

        private void TickLight(float dt)
        {
            float k = 1 - Mathf.Exp(-dt * 16);
            _inner = Vector4.Lerp(_inner, _innerTo, k);
            _emit = Vector4.Lerp(_emit, _emitTo, k);
            if ((_inner - _innerTo).sqrMagnitude + (_emit - _emitTo).sqrMagnitude < 1e-5f)
            {
                _inner = _innerTo;
                _emit = _emitTo;
                _lightMoving = false;
            }
            _glass.SetVector(InnerId, _inner);
            _glow.SetVector(ColorId, _emit);
        }

        private Vector4 GlassTint()
        {
            switch (Kind)
            {
                case PieceKind.Target: return Palette.Light(Color, 0.55f, 0.55f);
                case PieceKind.Filter: return Palette.Light(Color, 0.9f, 0.45f);
                case PieceKind.Dichroic: return Palette.Light(Color, 0.9f, 0.40f);
                case PieceKind.Source: return Palette.Light(Color, 0.6f, 0.35f);
                default: return Clear;
            }
        }

        /// <summary>Use one see-through material everywhere: the ghost that shows where a hint wants a piece.</summary>
        public void MakeGhost(Material ghost)
        {
            var materials = new List<Material>();
            foreach (var renderer in _root.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++) materials[i] = ghost;
                renderer.SetSharedMaterials(materials);
            }
        }

        public void Destroy()
        {
            Object.DestroyImmediate(_glass);
            Object.DestroyImmediate(_base);
            Object.DestroyImmediate(_glow);
            Object.DestroyImmediate(_root);
        }
    }
}
