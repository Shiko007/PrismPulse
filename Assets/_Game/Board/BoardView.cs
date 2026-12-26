using System;
using System.Collections.Generic;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;
using PrismPulse.Core.Puzzle;
using UnityEngine;

namespace PrismPulse.Board
{
    /// <summary>Which of the faint preview marks a lesson talks about.</summary>
    public enum MarkFocus { None, Dots, Curves }

    /// <summary>
    /// Draws a puzzle and turns touches into move requests. It never changes the session: the App validates a
    /// requested move and then calls <see cref="Apply"/>.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] internal BoardStage _stage;
        [SerializeField] internal PieceLibrary _library;
        [SerializeField] internal MeshRenderer _beamRenderer, _fxRenderer;

        private const float TileWave = 0.035f, LightAfterTurn = 0.09f, LightAfterCarry = 0.12f, EntranceLight = 0.45f;
        private const float GuideGain = 0.06f, PreviewGain = 0.15f, FocusGain = 3.5f;
        private const float WaveTime = 1.2f, BreakStart = 0.32f, BreakGap = 0.13f, BreakSpan = 0.65f, BreakRest = 0.5f, PerfectRest = 0.8f, SwellTime = 0.24f, SlowRate = 0.35f, ShakeFade = 6.5f, BreakShake = 0.07f, LastShake = 0.11f, PerfectShake = 0.15f, FinaleShake = 0.13f, FinaleStart = 0.42f, FinaleStep = 0.10f, DragStart = 0.16f, TouchReach = 0.95f, TurnReach = 0.75f, SnapReach = 0.72f, FingerOffset = 0.35f, TapReach = 0.3f;

        /// <summary>The player asks for a move. Validate it, change the session, then call Apply. If Apply is not called, a dragged piece returns.</summary>
        public event Action<Move> MoveRequested;
        /// <summary>Lit and total targets, raised as light visibly reaches or leaves a target, one target at a time.</summary>
        public event Action<int, int> TargetsChanged;
        public event Action PieceGrabbed;
        /// <summary>The glass of a crystal breaks after the puzzle is solved: which one, starting at 1, and how many.</summary>
        public event Action<int, int> CrystalBroke;
        /// <summary>The last crystal of a perfect solve bursts in all colours.</summary>
        public event Action RainbowBurst;
        /// <summary>The whole board starts to break into light, at the end of a chapter.</summary>
        public event Action BoardBroke;
        /// <summary>The player tapped something that cannot turn.</summary>
        public event Action IllegalTap;
        /// <summary>Set by the App: is a screen point (pixels, origin bottom left) covered by UI?</summary>
        public Func<Vector2, bool> IsPointerOverUI;

        private static readonly int WaveId = Shader.PropertyToID("_BoardWave"), WaveColorId = Shader.PropertyToID("_BoardWaveColor"),
            BaseId = Shader.PropertyToID("_Base"), ColorId = Shader.PropertyToID("_Color");

        private readonly Dictionary<int, Stack<PieceView>> _pool = new Dictionary<int, Stack<PieceView>>();
        private readonly List<PieceView> _active = new List<PieceView>(64);
        private readonly List<Transform> _tiles = new List<Transform>(64), _edges = new List<Transform>(32), _corners = new List<Transform>(4), _sockets = new List<Transform>(16);
        private PieceView[] _at = new PieceView[0];
        private float[] _lightAt = new float[0], _flareAt = new float[0], _burstAt = new float[0];
        private bool[] _lightPending = new bool[0];

        private BoardInput _input;
        private BeamLayer _beams;
        private FxLayer _fx;
        private LightPool _pool2D;
        private Material _slate, _rim, _socketGlow;
        private Transform _content;
        private PuzzleSession _session;
        private Rect _viewport = new Rect(0, 0, 1, 1);
        private int _pixelWidth, _pixelHeight, _themeVersion = -1;
        private MarkFocus _focus;
        private bool _inputEnabled = true, _colorSymbols, _reducedMotion, _lightGuides = true;

        private float _shownAt;
        private bool _tilesMoving, _piecesMoving, _fxDirty, _anyLightPending;
        private float _poolUntil;
        private int _litShown;

        private int _pressed = -1, _drop = -1;
        private bool _dragging, _touch, _applied;
        private Vector3 _pressPoint, _grabOffset;
        private float _slid; // how far the finger has been from where it went down

        private bool _hasHint;
        private Move _hint;
        private float _hintAt;
        private PieceView _ghost;

        private Action _finished;
        private float _waveAt = -1;
        private bool _solving;
        private readonly List<Shatter> _shatters = new List<Shatter>();
        private readonly List<int> _toBreak = new List<int>(8);
        private int _swelled, _broken;
        private bool _shattering;
        private bool _perfect, _finale;
        private float _rainbowAt = -1;
        private Vector3 _burstCentre;
        private readonly List<Blast> _blasts = new List<Blast>(96);
        private bool _blowing;
        private float _shake, _shakeAge; // strength in cells

        public bool InputEnabled
        {
            get => _inputEnabled;
            set
            {
                _inputEnabled = value;
                RefreshInput();
            }
        }

        public bool ColorSymbols { get => _colorSymbols; set { _colorSymbols = value; _fxDirty = true; } }

        /// <summary>Faint marks that show how mirrors bend light, and where light would go after one more tap.</summary>
        /// <summary>The preview marks a lesson is about are drawn brighter. Every new puzzle starts without.</summary>
        public MarkFocus Focus { get => _focus; set { _focus = value; _fxDirty = true; } }
        public bool LightGuides { get => _lightGuides; set { _lightGuides = value; _fxDirty = true; } }

        public bool ReducedMotion
        {
            get => _reducedMotion;
            set
            {
                _reducedMotion = value;
                _stage.ReducedMotion = value;
            }
        }

        public bool IsShown => _session != null;

        // ---------------------------------------------------------------- lifetime

        private void Awake() => Prepare();
        private void OnEnable() => RefreshInput();
        private void OnDisable() => _input?.Disable();
        private void OnApplicationFocus(bool focus) { if (!focus) _input?.Cancel(); }
        private void OnApplicationPause(bool paused) { if (paused) _input?.Cancel(); }

        private void Prepare()
        {
            if (_content != null) return;
            _content = new GameObject("Board content") { hideFlags = HideFlags.DontSave }.transform;
            _content.SetParent(transform, false);
            _input = new BoardInput(this);
            _beams = new BeamLayer();
            _fx = new FxLayer();
            _pool2D = new LightPool();
            _slate = new Material(_library.Slate) { hideFlags = HideFlags.HideAndDontSave };
            _rim = new Material(_library.Rim) { hideFlags = HideFlags.HideAndDontSave };
            _socketGlow = new Material(_library.SocketGlow) { hideFlags = HideFlags.HideAndDontSave };
            _beamRenderer.GetComponent<MeshFilter>().sharedMesh = _beams.Mesh;
            _fxRenderer.GetComponent<MeshFilter>().sharedMesh = _fx.Mesh;
            _beamRenderer.sharedMaterial = _library.Beam;
            _fxRenderer.sharedMaterial = _library.Fx;
            Shader.SetGlobalVector(WaveId, Vector4.zero);
            _pool2D.Prepare(7, 7);
            SetVisible(false);
        }

        private void OnDestroy()
        {
            _input?.Dispose();
            _beams?.Destroy();
            _fx?.Destroy();
            _pool2D?.Destroy();
            foreach (var piece in _active) piece.Destroy();
            foreach (var stack in _pool.Values)
                foreach (var piece in stack) piece.Destroy();
            foreach (var shatter in _shatters) shatter.Destroy();
            _ghost?.Destroy();
            DestroyImmediate(_slate);
            DestroyImmediate(_rim);
            DestroyImmediate(_socketGlow);
        }

        private void RefreshInput()
        {
            if (_input == null) return;
            if (_inputEnabled && _session != null && isActiveAndEnabled) _input.Enable();
            else _input.Disable();
        }

        private void SetVisible(bool visible)
        {
            _content.gameObject.SetActive(visible);
            _beamRenderer.enabled = visible;
            _fxRenderer.enabled = visible;
        }

        // ---------------------------------------------------------------- contract

        public void Show(PuzzleSession session, int chapter)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            Prepare();
            _input.Cancel();
            _stage.SetTheme(chapter);
            _session = session;
            _focus = MarkFocus.None;
            var board = session.Board;
            _finished = null;
            _solving = false;
            _waveAt = -1;
            Shader.SetGlobalVector(WaveId, Vector4.zero);
            ClearHint();
            StopBreaking();

            for (int i = 0; i < _active.Count; i++) Return(_active[i]);
            _active.Clear();
            if (_at.Length != board.Count)
            {
                _at = new PieceView[board.Count];
                _lightAt = new float[board.Count];
                _flareAt = new float[board.Count];
                _burstAt = new float[board.Count];
                _lightPending = new bool[board.Count];
            }
            _shownAt = _stage.Clock;
            BuildGround(board);
            for (int i = 0; i < board.Count; i++)
            {
                _at[i] = null;
                _flareAt[i] = _burstAt[i] = -1;
                _lightPending[i] = false;
                if (board.Cells[i].IsEmpty) continue;
                var piece = Rent(board.Cells[i], board.CanCarry(i));
                piece.Place(board.Cells[i], BoardSpace.Centre(board, i));
                if (!_reducedMotion) piece.PopIn(0.16f + EntranceDelay(board, i));
                _at[i] = piece;
                _active.Add(piece);
            }
            _pool2D.Prepare(board.Width, board.Height);
            SetVisible(true);
            FitCamera();
            RefreshInput();

            _litShown = 0;
            _beams.Clear();
            RefreshLight(_reducedMotion ? 0 : EntranceLight);
            TargetsChanged?.Invoke(0, session.Light.TargetCount);
            _piecesMoving = _fxDirty = true;
        }

        public void Apply(Move move, bool undone)
        {
            if (_session == null) return;
            _applied = true;
            // Another finger can press Undo while a piece is held. Its cell is about to change, so let go of it first.
            if (_pressed >= 0) { _input.Cancel(); PointerCancel(); }
            ClearHint();
            var board = _session.Board;
            float delay = LightAfterTurn;
            if (move.Kind == MoveKind.Turn)
            {
                _at[move.From]?.TurnBy(undone ? -1 : 1, _reducedMotion);
            }
            else
            {
                (_at[move.From], _at[move.To]) = (_at[move.To], _at[move.From]);
                _at[move.From]?.MoveTo(BoardSpace.Centre(board, move.From), _reducedMotion);
                _at[move.To]?.MoveTo(BoardSpace.Centre(board, move.To), _reducedMotion);
                delay = LightAfterCarry;
            }
            _piecesMoving = true;
            RefreshLight(_reducedMotion ? 0 : delay);
        }

        public void Rebuild()
        {
            if (_session == null) return;
            _input.Cancel();
            ClearHint();
            _finished = null;
            _solving = false;
            _waveAt = -1;
            Shader.SetGlobalVector(WaveId, Vector4.zero);
            bool rebuild = _blowing;
            StopBreaking();
            for (int i = 0; i < _active.Count; i++) _active[i].Mend();
            if (rebuild)
            {
                _shownAt = _stage.Clock;
                BuildGround(_session.Board);
            }

            // Keep every piece that is already in its place, then let the carried ones fly home.
            var board = _session.Board;
            for (int i = 0; i < board.Count; i++)
            {
                if (board.Cells[i].IsEmpty || (_at[i] != null && _at[i].Fits(board.Cells[i], board.CanCarry(i)))) continue;
                for (int k = 0; k < board.Count; k++)
                {
                    if (_at[k] == null || !_at[k].Fits(board.Cells[i], board.CanCarry(i))) continue;
                    if (!board.Cells[k].IsEmpty && _at[k].Fits(board.Cells[k], board.CanCarry(k))) continue;
                    (_at[i], _at[k]) = (_at[k], _at[i]);
                    _at[i].MoveTo(BoardSpace.Centre(board, i), _reducedMotion);
                    _at[k]?.MoveTo(BoardSpace.Centre(board, k), _reducedMotion);
                    break;
                }
            }
            for (int i = 0; i < board.Count; i++)
            {
                if (_at[i] == null || board.Cells[i].IsEmpty) continue;
                int period = OpticCatalog.Period(board.Cells[i].Kind);
                int turn = ((board.Cells[i].Rotation - _at[i].Rotation) % period + period) % period;
                if (turn == 0) continue;
                _at[i].TurnBy(turn > period / 2 ? turn - period : turn, _reducedMotion);
            }
            _piecesMoving = true;
            RefreshLight(_reducedMotion ? 0 : LightAfterCarry);
        }

        public void ShowHint(Move move)
        {
            if (_session == null) return;
            ClearHint();
            _hasHint = true;
            _hint = move;
            _hintAt = _stage.Clock;
            _fxDirty = true;
            if (move.Kind != MoveKind.Carry || _at[move.From] == null) return;
            var cell = _session.Board.Cells[move.From];
            _ghost = new PieceView(_library, cell.Kind, cell.CanTurn, true, _content);
            _ghost.MakeGhost(_library.Ghost);
            _ghost.Place(cell, BoardSpace.Centre(_session.Board, move.To));
        }

        public void ClearHint()
        {
            if (!_hasHint) return;
            _hasHint = false;
            _ghost?.Destroy();
            _ghost = null;
            _fxDirty = true;
        }

        /// <param name="perfect">Solved at par: the last crystal bursts in all colours.</param>
        /// <param name="finale">The end of a chapter: the whole board breaks into light.</param>
        public void PlaySolved(Action finished, bool perfect = false, bool finale = false)
        {
            if (_session == null) { finished?.Invoke(); return; }
            _input.Cancel();
            ClearHint();
            _finished = finished;
            _solving = true;
            _waveAt = Mathf.Max(_stage.Clock, _beams.SettledAt + 0.15f);
            var board = _session.Board;
            if (_reducedMotion) return;
            for (int i = 0; i < board.Count; i++)
            {
                if (_at[i] == null) continue;
                if (_at[i].Kind == PieceKind.Target) _toBreak.Add(i); // these get their own ending
                else _at[i].Hop(_waveAt - _stage.Clock + BoardSpace.Centre(board, i).magnitude * 0.11f);
            }
            _toBreak.Sort((a, b) =>
            {
                int near = BoardSpace.Centre(board, a).sqrMagnitude.CompareTo(BoardSpace.Centre(board, b).sqrMagnitude);
                return near != 0 ? near : a.CompareTo(b);
            });
            _shattering = _toBreak.Count > 0;
            _perfect = perfect;
            _finale = finale && _shattering;
            _piecesMoving = true;
        }

        /// <summary>The splinters that are flying now, for the light that goes into the sculpture.</summary>
        public void CollectSplinters(List<Vector3> at, List<Vector4> light)
        {
            int flying = 0;
            foreach (var shatter in _shatters) if (shatter.Active) flying++;
            foreach (var shatter in _shatters) shatter.Collect(at, light, Mathf.Max(3, flying * 2));
        }

        private void StopBreaking()
        {
            _shattering = false;
            _swelled = _broken = 0;
            _perfect = _finale = _blowing = false;
            _rainbowAt = -1;
            _blasts.Clear();
            _stage.Rate = 1;
            _shake = 0;
            _stage.Shake(Vector2.zero, 0);
            _toBreak.Clear();
            for (int i = 0; i < _shatters.Count; i++) _shatters[i].Stop();
        }

        private float BreakTime => Mathf.Min(BreakGap, BreakSpan / Mathf.Max(1, _toBreak.Count)); // many crystals break faster

        private float LastBreak => _waveAt + BreakStart + BreakTime * (_toBreak.Count - 1);

        /// <summary>Time slows while the last crystal swells, and runs again once it has burst.</summary>
        private float Rate(float now)
        {
            if (!_solving || _toBreak.Count == 0) return 1;
            float u = now - LastBreak;
            float slow = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-SwellTime, -0.15f, u)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.06f, 0.26f, u)));
            return Mathf.Lerp(1, SlowRate, slow);
        }

        /// <summary>Every break is a jolt that dies away quickly; the finale keeps rumbling while the board flies apart.</summary>
        private void Jolt(float strength)
        {
            _shake = Mathf.Max(_shake, strength);
            _shakeAge = 0;
        }

        private void TickShake(float dt)
        {
            if (_shake <= 0) return;
            _shakeAge += dt;
            _shake *= Mathf.Exp(-dt * ShakeFade);
            if (_shake < 0.003f) { _shake = 0; _stage.Shake(Vector2.zero, 0); return; }
            // Starts with a push, not from rest, and never repeats exactly.
            float a = _shakeAge * 62;
            _stage.Shake(new Vector2(Mathf.Cos(a) + 0.4f * Mathf.Sin(a * 1.7f), 0.8f * Mathf.Sin(a * 1.23f + 1) + 0.3f * Mathf.Cos(a * 2.1f)) * _shake, Mathf.Sin(a * 0.9f) * _shake * 6);
        }

        private Shatter FreeShatter()
        {
            foreach (var shatter in _shatters) if (!shatter.Active) return shatter;
            var made = new Shatter(_library, _content);
            _shatters.Add(made);
            return made;
        }

        private void Rainbow(PieceView piece, float now)
        {
            _rainbowAt = now;
            for (int i = 0; i < Spectrum.Length; i++)
                FreeShatter().Break(piece.Ground, Palette.Light(Spectrum[i], 0.7f, 0.6f), Palette.Light(Spectrum[i], 2.2f), 1000 + i, 1.75f);
            _shattering = true;
            RainbowBurst?.Invoke();
        }

        private static readonly LightColor[] Spectrum = { LightColor.Red, LightColor.Yellow, LightColor.Green, LightColor.Cyan, LightColor.Blue, LightColor.Magenta };

        private void StartFinale()
        {
            _blowing = true;
            var random = new System.Random(36);
            void Add(Transform part, PieceView piece, Vector3 at, float late)
            {
                var axis = new Vector3((float)random.NextDouble() * 2 - 1, 0.35f, (float)random.NextDouble() * 2 - 1).normalized;
                float start = Vector3.Distance(at, _burstCentre) * FinaleStep + late + 0.06f * (float)random.NextDouble();
                _blasts.Add(new Blast(part, piece, at, axis, start));
            }
            var board = _session.Board;
            for (int i = 0; i < board.Count; i++)
            {
                Add(_tiles[i], null, BoardSpace.Centre(board, i), 0.08f);
                if (_at[i] != null) Add(null, _at[i], BoardSpace.Centre(board, i), 0);
            }
            foreach (var list in new[] { _edges, _corners, _sockets })
                foreach (var part in list) if (part.gameObject.activeSelf) Add(part, null, part.localPosition, 0.08f);
            _beams.Clear();
            BoardBroke?.Invoke();
        }

        /// <summary>When the last part of the board is gone, in seconds after the finale starts.</summary>
        private float FinaleTime()
        {
            var board = _session.Board;
            return new Vector2(board.Width, board.Height).magnitude * FinaleStep + 0.2f + Blast.Life;
        }

        private void TickFinale(float age, float now)
        {
            if (age < FinaleTime() - Blast.Life) _shake = Mathf.Max(_shake, FinaleShake); // until the last part has broken off
            foreach (var blast in _blasts)
            {
                float t = Mathf.Clamp01((age - blast.Start) / Blast.Life);
                if (t <= 0) continue;
                blast.Set(t);
                if (blast.Piece == null || blast.Burst) continue;
                blast.Burst = true;
                if (blast.Piece.Kind == PieceKind.Wall || blast.Piece.Broken || Flying() >= 14) continue;
                FreeShatter().Break(blast.Piece.Ground, blast.Piece.Tint, blast.Light, _blasts.IndexOf(blast), 1.2f);
                _shattering = true;
            }
            _piecesMoving = _fxDirty = true;
        }

        private int Flying()
        {
            int n = 0;
            foreach (var shatter in _shatters) if (shatter.Active) n++;
            return n;
        }

        private void TickBreaking(float now, float dt)
        {
            bool flying = false;
            float gap = BreakTime;
            for (int i = 0; i < _shatters.Count; i++) flying |= _shatters[i].Tick(dt);
            while (_swelled < _toBreak.Count && now >= _waveAt + BreakStart + gap * _swelled - SwellTime)
            {
                _at[_toBreak[_swelled++]].Swell();
                _piecesMoving = true;
            }
            while (_broken < _toBreak.Count && now >= _waveAt + BreakStart + gap * _broken)
            {
                int cell = _toBreak[_broken];
                var piece = _at[cell];
                FreeShatter().Break(piece.Ground, piece.Tint, piece.Inner, cell * 31 + 7);
                piece.BreakGlass();
                _burstAt[cell] = now;
                _broken++;
                _fxDirty = _piecesMoving = true;
                Jolt(_broken < _toBreak.Count ? BreakShake : _perfect ? PerfectShake : LastShake);
                CrystalBroke?.Invoke(_broken, _toBreak.Count);
                if (_session == null || !_shattering) return; // a listener hid the board
                if (_broken == _toBreak.Count)
                {
                    _burstCentre = piece.Ground;
                    if (_perfect) Rainbow(piece, now);
                    if (_session == null || !_shattering) return;
                }
                flying = true;
            }
            // The burst of light is drawn as long as something flies.
            _fxDirty = true;
            _shattering = flying || _broken < _toBreak.Count;
        }

        public void SetViewport(Rect normalized)
        {
            _viewport = normalized;
            FitCamera();
        }

        public void Hide()
        {
            if (_content == null) return;
            _input.Cancel();
            ClearHint();
            _session = null;
            _finished = null;
            _solving = false;
            StopBreaking();
            for (int i = 0; i < _active.Count; i++) Return(_active[i]);
            _active.Clear();
            Array.Clear(_at, 0, _at.Length);
            _beams.Clear();
            _fx.Clear();
            Shader.SetGlobalVector(WaveId, Vector4.zero);
            SetVisible(false);
            RefreshInput();
        }

        // ---------------------------------------------------------------- frame

        private void LateUpdate() => Tick(Mathf.Min(Time.deltaTime, 0.05f));

        internal void Tick(float dt)
        {
            if (_session == null) return;
            dt *= _stage.Rate; // the clock has already run at this rate
            float now = _stage.Clock;
            _stage.Rate = Rate(now);
            if (_pixelWidth != _stage.Camera.pixelWidth || _pixelHeight != _stage.Camera.pixelHeight) FitCamera();
            if (_themeVersion != _stage.ThemeVersion) ApplyTheme();
            if (_tilesMoving) TickTiles(now - _shownAt);
            if (_anyLightPending) TickLight(now);

            bool fxFollows = false;
            if (_piecesMoving)
            {
                _piecesMoving = false;
                for (int i = 0; i < _active.Count; i++) _piecesMoving |= _active[i].Tick(dt) | _active[i].Glowing;
                fxFollows = true;
            }
            if (_shattering) TickBreaking(now, dt);
            if (_finale && _solving && _broken == _toBreak.Count)
            {
                float age = now - LastBreak - FinaleStart;
                if (age >= 0 && !_blowing) StartFinale();
                if (_blowing) TickFinale(age, now);
            }
            if (_solving) TickWave(now);
            if (_session == null) return;
            TickShake(dt);

            if (_fxDirty || fxFollows) FillFx(now);
            if (_fxDirty || fxFollows || now < _poolUntil || _pool2D.Lost)
                _pool2D.Draw(_beams.Mesh, _library.Beam, _fx.Mesh, _library.Fx);
            _fxDirty = false;
        }

        private void FitCamera()
        {
            _pixelWidth = _stage.Camera.pixelWidth;
            _pixelHeight = _stage.Camera.pixelHeight;
            if (_session == null) return;
            var board = _session.Board;
            _stage.Fit(new Bounds(new Vector3(0, 0.15f, 0), new Vector3(board.Width + 0.5f, 0.5f, board.Height + 0.5f)), _viewport);
        }

        private void ApplyTheme()
        {
            _themeVersion = _stage.ThemeVersion;
            var theme = _stage.Theme;
            _slate.SetVector(BaseId, Palette.Linear(theme.Slate));
            _rim.SetVector(BaseId, Palette.Linear(theme.Rim));
            _socketGlow.SetVector(ColorId, Palette.Linear(Color.Lerp(theme.Studio, Color.white, 0.25f)) * 0.42f);
            Shader.SetGlobalVector(WaveColorId, Palette.Linear(Color.Lerp(theme.Studio, Color.white, 0.5f)));
        }

        // ---------------------------------------------------------------- ground

        private static float EntranceDelay(BoardState board, int cell) =>
            TileWave * BoardSpace.Centre(board, cell).magnitude;

        private void BuildGround(BoardState board)
        {
            int sockets = 0;
            for (int i = 0; i < board.Count; i++)
            {
                Spawn(_tiles, i, _library.Tile).localPosition = BoardSpace.Centre(board, i);
                if (board.Sockets[i]) Spawn(_sockets, sockets++, _library.Socket).localPosition = BoardSpace.Centre(board, i);
            }
            Trim(_tiles, board.Count);
            Trim(_sockets, sockets);

            // Edge and corner models belong to a border cell and lie outside its north and north-east.
            float w = (board.Width - 1) * 0.5f, h = (board.Height - 1) * 0.5f;
            int edges = 0;
            for (int side = 0; side < 4; side++)
            {
                var rotation = Quaternion.Euler(0, 90 * side, 0);
                bool acrossX = (side & 1) == 0;
                float along = acrossX ? w : h, reach = acrossX ? h : w;
                for (float x = -along; x < along + 0.5f; x++)
                {
                    var edge = Spawn(_edges, edges++, _library.Edge);
                    edge.localPosition = rotation * new Vector3(x, 0, reach);
                    edge.localRotation = rotation;
                }
                var corner = Spawn(_corners, side, _library.Corner);
                corner.localPosition = rotation * new Vector3(along, 0, reach);
                corner.localRotation = rotation;
            }
            Trim(_edges, edges);
            _tilesMoving = !_reducedMotion;
            if (_tilesMoving) TickTiles(0);
            else for (int i = 0; i < _tiles.Count; i++) _tiles[i].localScale = Vector3.one;
        }

        private Transform Spawn(List<Transform> list, int index, GameObject prefab)
        {
            if (index == list.Count)
            {
                var made = Instantiate(prefab, _content, false);
                made.hideFlags = HideFlags.DontSave;
                foreach (var renderer in made.GetComponentsInChildren<MeshRenderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                        materials[i] = materials[i] == _library.Slate ? _slate : materials[i] == _library.Rim ? _rim
                            : materials[i] == _library.SocketGlow ? _socketGlow : materials[i];
                    renderer.sharedMaterials = materials;
                }
                list.Add(made.transform);
            }
            list[index].gameObject.SetActive(true);
            list[index].localRotation = prefab.transform.localRotation;
            list[index].localScale = prefab.transform.localScale;
            return list[index];
        }

        private static void Trim(List<Transform> list, int used)
        {
            for (int i = used; i < list.Count; i++) list[i].gameObject.SetActive(false);
        }

        private void TickTiles(float age)
        {
            var board = _session.Board;
            _tilesMoving = false;
            for (int i = 0; i < board.Count; i++)
            {
                float t = Mathf.Clamp01((age - EntranceDelay(board, i)) / 0.32f);
                _tilesMoving |= t < 1;
                float e = 1 - (1 - t) * (1 - t) * (1 - t);
                var p = _tiles[i].localPosition;
                p.y = (e - 1) * 0.6f;
                _tiles[i].localPosition = p;
                float s = Mathf.Lerp(0.6f, 1, e);
                _tiles[i].localScale = new Vector3(s, 1, s);
            }
        }

        // ---------------------------------------------------------------- pieces

        private static int PoolKey(PieceKind kind, bool turn, bool carry) => (int)kind * 4 + (turn ? 1 : 0) + (carry ? 2 : 0);

        private PieceView Rent(in Cell cell, bool canCarry)
        {
            return _pool.TryGetValue(PoolKey(cell.Kind, cell.CanTurn, canCarry), out var stack) && stack.Count > 0
                ? stack.Pop() : new PieceView(_library, cell.Kind, cell.CanTurn, canCarry, _content);
        }

        private void Return(PieceView piece)
        {
            piece.Remove();
            int key = PoolKey(piece.Kind, piece.CanTurn, piece.CanCarry);
            if (!_pool.TryGetValue(key, out var stack)) _pool[key] = stack = new Stack<PieceView>();
            stack.Push(piece);
        }

        // ---------------------------------------------------------------- light

        private void RefreshLight(float delay)
        {
            var board = _session.Board;
            float now = _stage.Clock;
            _beams.Set(board, _session.Light, now, now + delay);
            for (int i = 0; i < board.Count; i++)
            {
                if (_at[i] == null) { _flareAt[i] = -1; continue; }
                float at = _beams.ArrivalAt(i);
                if (_at[i].Kind == PieceKind.Fiber)
                {
                    int end = board.FiberPartner(i);
                    if (end >= 0) at = Mathf.Max(at, _beams.ArrivalAt(end) + BeamLayer.FiberDelay);
                }
                var light = LightIn(board, i);
                // Light that goes away is gone at once; new light waits for its front.
                _lightAt[i] = light == LightColor.None || (light & ~_at[i].Shown) == 0 && light != _at[i].Shown ? now + Mathf.Min(delay, 0.05f) : at;
                _lightPending[i] = _at[i].Shown != light || _at[i].Mood != MoodOf(board, i, light);
                _anyLightPending |= _lightPending[i];
                // Same light in a cell whose piece was exchanged: only the sparkle has to follow.
                if (!_lightPending[i]) _flareAt[i] = light == LightColor.None ? -1 : _flareAt[i] < 0 ? now : _flareAt[i];
            }
            _poolUntil = Mathf.Max(_poolUntil, _beams.SettledAt + 0.3f);
            _fxDirty = true;
        }

        private LightColor LightIn(BoardState board, int cell)
        {
            var light = _session.Light.Arriving[cell];
            if (board.Cells[cell].Kind == PieceKind.Source) return board.Cells[cell].Color;
            if (board.Cells[cell].Kind != PieceKind.Fiber) return light;
            int end = board.FiberPartner(cell);
            var mouth = _session.Light.In[cell * 8 + (int)Dir.S.Turn(board.Cells[cell].Rotation)];
            return end < 0 ? mouth : mouth | _session.Light.In[end * 8 + (int)Dir.S.Turn(board.Cells[end].Rotation)];
        }

        private static Mood MoodOf(BoardState board, int cell, LightColor light)
        {
            if (board.Cells[cell].Kind != PieceKind.Target) return Mood.Calm;
            var wanted = board.Cells[cell].Color;
            return light == LightColor.None ? Mood.Wanting : light == wanted ? Mood.Satisfied : (light & ~wanted) == 0 ? Mood.Partial : Mood.Spoiled;
        }

        private void TickLight(float now)
        {
            var board = _session.Board;
            _anyLightPending = false;
            for (int i = 0; i < board.Count; i++)
            {
                if (!_lightPending[i]) continue;
                if (now < _lightAt[i]) { _anyLightPending = true; continue; }
                _lightPending[i] = false;
                var piece = _at[i];
                if (piece == null) continue;
                var light = LightIn(board, i);
                var before = piece.Mood;
                piece.SetLight(light, MoodOf(board, i, light), false);
                _flareAt[i] = light == LightColor.None ? -1 : now;
                _piecesMoving = _fxDirty = true;
                _poolUntil = Mathf.Max(_poolUntil, now + 0.3f);
                if (before == piece.Mood || (before != Mood.Satisfied && piece.Mood != Mood.Satisfied)) continue;
                _burstAt[i] = piece.Mood == Mood.Satisfied ? now : -1;
                _litShown += piece.Mood == Mood.Satisfied ? 1 : -1;
                TargetsChanged?.Invoke(_litShown, _session.Light.TargetCount);
                if (_session == null) return; // a listener hid the board
            }
        }

        // ---------------------------------------------------------------- marks

        private void FillFx(float now)
        {
            var board = _session.Board;
            _fx.Begin();
            if (_rainbowAt >= 0)
                for (int i = 0; i < Spectrum.Length; i++)
                    if (now - _rainbowAt - 0.07f * i < 0.8f)
                        _fx.Add(FxKind.Burst, _burstCentre + new Vector3(0, 0.5f + 0.01f * i, 0), 3.4f - 0.3f * i, Palette.Light(Spectrum[i], 1.5f), 1, 0, _rainbowAt + 0.07f * i);
            if (_blowing)
            {
                float started = LastBreak + FinaleStart;
                foreach (var blast in _blasts)
                {
                    float age = now - started - blast.Start;
                    if (age < 0 || age > 0.75f) continue;
                    _fx.Add(FxKind.Burst, blast.Home + new Vector3(0, 0.4f, 0), blast.Piece != null ? 1.5f : 0.8f, blast.Light * (blast.Piece != null ? 0.8f : 0.4f), 0, 0, started + blast.Start);
                }
                _fx.End();
                return;
            }
            Cables(board, now);
            for (int i = 0; i < board.Count; i++)
            {
                var piece = _at[i];
                if (piece == null) continue;
                var ground = piece.Ground;
                float s = piece.Scale;
                float lift = piece.Lift;
                _fx.Add(FxKind.Shade, ground + new Vector3(0.05f + lift * 0.2f, 0, -0.06f - lift * 0.25f), 0.62f * s + lift * 0.1f,
                    new Vector4(0, 0, 0, Mathf.Min(1, s * s) * (1 - lift * 0.6f)), 0.35f);

                bool satisfied = piece.Mood == Mood.Satisfied;
                if (piece.Kind == PieceKind.Target)
                {
                    _fx.Add(FxKind.Ring, ground + new Vector3(0, 0.14f + lift, 0), 0.53f * s, Palette.Light(piece.Color, satisfied ? 1.4f : 0.9f), satisfied ? 1 : 0);
                    if (satisfied) _fx.Add(FxKind.Pool, ground, 1.25f, Palette.Light(piece.Color, 0.9f), 0, 0, _flareAt[i]);
                    if (_burstAt[i] >= 0 && now - _burstAt[i] < 0.8f && !_reducedMotion)
                        _fx.Add(FxKind.Burst, ground + new Vector3(0, 0.5f, 0), 1.35f, Palette.Light(piece.Color, 1.6f), 0, 0, _burstAt[i]);
                }
                if (piece.Kind == PieceKind.Source) _fx.Add(FxKind.Pool, ground, 0.85f, Palette.Light(piece.Color, 0.6f));
                if (_flareAt[i] >= 0 && piece.Kind != PieceKind.Wall)
                {
                    float size = satisfied ? 0.85f : piece.Kind == PieceKind.Source ? 0.62f : 0.5f;
                    var light = piece.Kind == PieceKind.Filter ? piece.Shown & piece.Color : piece.Shown;
                    _fx.Add(FxKind.Flare, ground + new Vector3(0, BeamLayer.Height + lift, 0), size, Palette.Light(light, light == LightColor.White ? 0.28f : 0.7f), 0, 0, _flareAt[i]);
                }
                Marks(board, i, piece, ground, lift, s);
            }
            if (_dragging)
            {
                SocketMarks(board);
                var held = _at[_pressed];
                _fx.Add(FxKind.Ring, held.Ground + new Vector3(0, held.Lift + 0.05f, 0), 0.60f, new Vector4(0.7f, 0.85f, 1.1f, 1), 0.5f);
            }
            if (_lightGuides && !_session.Solved) Guides(board);
            if (_hasHint) HintMarks(board);
            _fx.End();
        }

        private void Marks(BoardState board, int cell, PieceView piece, Vector3 ground, float lift, float scale)
        {
            if (piece.Kind == PieceKind.Fiber && piece.Link > 0)
                _fx.Add(FxKind.Pips, ground + new Vector3(0, 0.62f + lift, -0.30f), 0.20f * scale, new Vector4(0.8f, 0.85f, 1, 1), piece.Link);
            if (!_colorSymbols || piece.Color == LightColor.None) return;
            _fx.Symbol(piece.Color, ground + new Vector3(0.0f, 0.62f + lift, -0.04f), 0.21f * scale);
            // A spoiled or half-filled crystal also says what it is getting.
            if (piece.Kind == PieceKind.Target && (piece.Mood == Mood.Spoiled || piece.Mood == Mood.Partial))
                _fx.Symbol(piece.Shown, ground + new Vector3(0.32f, 0.62f + lift, 0.30f), 0.12f * scale);
        }

        private void Guides(BoardState board)
        {
            float start = Mathf.Max(_shownAt + EntranceLight, _beams.SettledAt) + 0.1f;
            for (int i = 0; i < board.Count; i++)
            {
                var piece = _at[i];
                if (piece == null || piece.Scale < 0.9f || (_dragging && i == _pressed)) continue;
                var cell = board.Cells[i];
                if (_session.Light.Arriving[i] == LightColor.None && cell.Kind != PieceKind.Source)
                {
                    if (cell.Kind != PieceKind.Mirror && cell.Kind != PieceKind.Dichroic) continue;
                    float gain = GuideGain * (_focus == MarkFocus.Curves ? FocusGain : 1);
                    var tint = cell.Kind == PieceKind.Dichroic ? Palette.Light(cell.Color, gain * 1.4f) : new Vector4(gain, gain, gain * 1.15f, 1);
                    _fx.Add(FxKind.Guide, piece.Ground + new Vector3(0, BeamLayer.Height + piece.Lift, 0), 0.5f, tint, 0, -Mathf.PI / 2 * cell.Rotation, start);
                }
                else if (board.CanTurn(i) && !_dragging) Previews(board, i, start);
            }
        }

        /// <summary>Only the light that would be new, and only up to the next piece, so the rest stays for the player to work out.</summary>
        private void Previews(BoardState board, int cell, float start)
        {
            for (int d = 0; d < 8; d++)
            {
                var light = LightTracer.AfterTurn(board, _session.Light, cell, (Dir)d) & ~_session.Light.Out[cell * 8 + d];
                if (light == LightColor.None) continue;
                var dir = (Dir)d;
                int steps = 1, end = board.Step(cell, dir);
                while (end >= 0 && board.Cells[end].IsEmpty) { end = board.Step(end, dir); steps++; }
                var way = new Vector3(dir.DCol(), 0, -dir.DRow());
                float unit = way.magnitude;
                float length = steps * unit - (end >= 0 ? 0.38f : 0.25f);
                var from = BoardSpace.Centre(board, cell) + new Vector3(0, BeamLayer.Height, 0);
                way /= unit;
                _fx.Strip(FxKind.Preview, from + way * 0.3f, from + way * length, 0.13f, Palette.Light(light, PreviewGain * (_focus == MarkFocus.Dots ? FocusGain : 1)), length - 0.3f, start);
            }
        }

        private void Cables(BoardState board, float now)
        {
            const int steps = 14;
            for (int i = 0; i < board.Count; i++)
            {
                if (_at[i] == null || _at[i].Kind != PieceKind.Fiber || _at[i].Scale < 0.5f) continue;
                int end = board.FiberPartner(i);
                if (end < i || _at[end] == null) continue;
                Vector3 a = _at[i].Ground, b = _at[end].Ground;
                // Leave each piece through its back, so the cable reads as part of the piece and not as a beam.
                float reach = 0.35f + 0.22f * Vector3.Distance(a, b);
                Vector3 ta = a - Forward(board, i) * reach, tb = b - Forward(board, end) * reach;
                bool lit = _flareAt[i] >= 0 && _at[i].Shown != LightColor.None;
                var color = lit ? Palette.Light(_at[i].Shown, 0.45f) : Vector4.zero;
                bool backwards = _session.Light.In[i * 8 + (int)Dir.S.Turn(board.Cells[i].Rotation)] == LightColor.None;
                var from = a;
                for (int k = 1; k <= steps; k++)
                {
                    float t = k / (float)steps, u = 1 - t;
                    var to = a * (u * u * u) + ta * (3 * u * u * t) + tb * (3 * u * t * t) + b * (t * t * t);
                    var lift = new Vector3(0, 0.05f, 0);
                    _fx.Strip(FxKind.Cable, from + lift, to + lift, 0.045f, color, backwards ? u * 2 : t * 2);
                    from = to;
                }
            }
        }

        private static Vector3 Forward(BoardState board, int cell)
        {
            var dir = Dir.N.Turn(board.Cells[cell].Rotation);
            return new Vector3(dir.DCol(), 0, -dir.DRow());
        }

        private void SocketMarks(BoardState board)
        {
            for (int i = 0; i < board.Count; i++)
                if (board.Sockets[i])
                    _fx.Add(FxKind.Socket, BoardSpace.Centre(board, i) + new Vector3(0, 0.06f, 0), 0.52f,
                        i == _drop ? new Vector4(0.9f, 0.97f, 1.1f, 1) : new Vector4(0.45f, 0.6f, 0.9f, 0.8f), i == _drop ? 1 : 0);
        }

        private void HintMarks(BoardState board)
        {
            var gold = new Vector4(1.5f, 1.05f, 0.42f, 1);
            var from = BoardSpace.Centre(board, _hint.From) + new Vector3(0, 0.08f, 0);
            _fx.Add(FxKind.HintRing, from, 0.72f, gold, 0, 0, _hintAt);
            if (_hint.Kind == MoveKind.Turn)
            {
                _fx.Add(FxKind.TurnArrow, from + new Vector3(0, 0.55f, 0), 0.62f, gold, 0, 0, _hintAt);
                return;
            }
            var to = BoardSpace.Centre(board, _hint.To) + new Vector3(0, 0.08f, 0);
            _fx.Add(FxKind.HintRing, to, 0.72f, gold, 0, 0, _hintAt);
            _fx.Strip(FxKind.Path, from + new Vector3(0, 0.6f, 0), to + new Vector3(0, 0.6f, 0), 0.17f, gold, Vector3.Distance(from, to), _hintAt);
        }

        private void TickWave(float now)
        {
            float age = now - _waveAt;
            if (age < 0) return;
            float t = Mathf.Clamp01(age / (_reducedMotion ? 0.4f : WaveTime));
            var board = _session.Board;
            float reach = new Vector2(board.Width, board.Height).magnitude * 0.5f + 1.5f;
            Shader.SetGlobalVector(WaveId, _reducedMotion ? Vector4.zero : new Vector4(0, 0, t * reach, (1 - t) * 0.9f));
            // The last crystal must be seen before anything covers the board.
            float rest = _finale ? FinaleStart + FinaleTime() : _perfect ? PerfectRest : BreakRest;
            if (t < 1 || (_toBreak.Count > 0 && now < LastBreak + rest)) return;
            _solving = false;
            Shader.SetGlobalVector(WaveId, Vector4.zero);
            var finished = _finished;
            _finished = null;
            finished?.Invoke();
        }

        // ---------------------------------------------------------------- pointer, called by BoardInput

        private bool CanPlay => _session != null && _inputEnabled && !_solving && !_session.Solved;

        private bool OnFloor(Vector2 screen, float height, out Vector3 point)
        {
            var ray = _stage.Camera.ScreenPointToRay(screen);
            float t = (height - ray.origin.y) / ray.direction.y;
            point = ray.origin + ray.direction * t;
            return ray.direction.y < -0.01f;
        }

        /// <summary>The piece a touch means: the one under it, or the nearest one the player can use.</summary>
        private int Pick(Vector3 point)
        {
            var board = _session.Board;
            int under = BoardSpace.Nearest(board, point, out float distance);
            if (distance > TouchReach) return -1;
            if (distance <= 0.5f && _at[under] != null && (board.CanTurn(under) || board.CanCarry(under))) return under;
            int best = distance <= 0.5f && _at[under] != null ? under : -1;
            float bestDistance = best >= 0 ? 0.62f : TurnReach; // a fixed piece gives way only to a close neighbour
            for (int i = 0; i < board.Count; i++)
            {
                if (_at[i] == null || !(board.CanTurn(i) || board.CanCarry(i))) continue;
                var c = BoardSpace.Centre(board, i);
                float d = new Vector2(point.x - c.x, point.z - c.z).magnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = i;
            }
            return best;
        }

        internal bool PointerDown(Vector2 screen, bool touch)
        {
            if (!CanPlay || (IsPointerOverUI != null && IsPointerOverUI(screen))) return false;
            if (!OnFloor(screen, 0.2f, out var point)) return false;
            int cell = Pick(point);
            if (cell < 0) return false;
            _pressed = cell;
            _pressPoint = point;
            _touch = touch;
            _slid = 0;
            _dragging = false;
            _at[cell].Press(true);
            _piecesMoving = true;
            return true;
        }

        internal void PointerMove(Vector2 screen)
        {
            if (_pressed < 0 || _session == null || !OnFloor(screen, 0.2f, out var point)) return;
            var board = _session.Board;
            _slid = Mathf.Max(_slid, (point - _pressPoint).magnitude);
            if (!_dragging)
            {
                if ((point - _pressPoint).sqrMagnitude < DragStart * DragStart || !board.CanCarry(_pressed)) return;
                _dragging = true;
                _grabOffset = BoardSpace.Centre(board, _pressed) - _pressPoint;
                _grabOffset.y = 0;
                _at[_pressed].Grab();
                ClearHint();
                PieceGrabbed?.Invoke();
                if (_pressed < 0) return;
            }
            // Stay just above the finger, so the piece and its landing place can be seen.
            var at = point + _grabOffset * 0.5f + new Vector3(0, 0, _touch ? FingerOffset : 0);
            at.x = Mathf.Clamp(at.x, -board.Width * 0.5f - 0.2f, board.Width * 0.5f + 0.2f);
            at.z = Mathf.Clamp(at.z, -board.Height * 0.5f - 0.2f, board.Height * 0.5f + 0.2f);
            at.y = 0;
            _at[_pressed].DragTo(at);
            _drop = DropTarget(board, at);
            _piecesMoving = true;
        }

        private static int DropTarget(BoardState board, Vector3 at)
        {
            int best = -1;
            float bestDistance = SnapReach;
            for (int i = 0; i < board.Count; i++)
            {
                if (!board.Sockets[i]) continue;
                float d = Vector3.Distance(BoardSpace.Centre(board, i), at);
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = i;
            }
            return best;
        }

        internal void PointerUp(Vector2 screen)
        {
            if (_pressed < 0 || _session == null) return;
            if (_dragging) PointerMove(screen);
            int cell = _pressed, drop = _drop;
            bool dragged = _dragging;
            _pressed = _drop = -1;
            _dragging = false;
            var board = _session.Board;
            var piece = _at[cell];
            piece.Press(false);
            _piecesMoving = _fxDirty = true;

            if (dragged)
            {
                _applied = false;
                bool tap = _slid < TapReach; // a finger that slipped a little meant a tap
                if (!tap && drop >= 0 && drop != cell) MoveRequested?.Invoke(Move.Carry(cell, drop));
                if (!_applied && _session != null) piece.MoveTo(BoardSpace.Centre(board, cell), _reducedMotion);
                if (tap && board.CanTurn(cell)) MoveRequested?.Invoke(Move.Turn(cell));
                return;
            }
            // Sliding well away from a piece is a way to change your mind.
            if (OnFloor(screen, 0.2f, out var point) && (point - _pressPoint).magnitude > 0.8f) return;
            if (board.CanTurn(cell)) { MoveRequested?.Invoke(Move.Turn(cell)); return; }
            piece.Shake();
            IllegalTap?.Invoke();
        }

        internal void PointerCancel()
        {
            if (_pressed < 0 || _session == null) return;
            var piece = _at[_pressed];
            piece.Press(false);
            if (_dragging) piece.MoveTo(BoardSpace.Centre(_session.Board, _pressed), _reducedMotion);
            _pressed = _drop = -1;
            _dragging = false;
            _piecesMoving = _fxDirty = true;
        }
    }
}
