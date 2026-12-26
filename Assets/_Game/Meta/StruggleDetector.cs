using System;

namespace PrismPulse.Meta
{
    public enum HelpOffer : byte { None, Hint, LeaveForLater }

    /// <summary>
    /// Notices when a puzzle has stopped moving and says when to offer help openly. It never changes the puzzle.
    /// Three signs add up: moves beyond par, restarts, and time without a new crystal. The caller feeds it events and time.
    /// </summary>
    public sealed class StruggleDetector
    {
        /// <summary>Never two offers closer together than this many seconds.</summary>
        public const float Pause = 90f;
        /// <summary>Someone who just lit a new crystal, or just took a hint, is left alone this long.</summary>
        private const float FreshProgress = 40f;
        /// <summary>One point of struggle per this many seconds of thinking.</summary>
        private const float SecondsPerPoint = 75f;
        /// <summary>Time stops counting this long after the last touch: the phone may lie on a table.</summary>
        private const float AwayAfter = 160f;
        private const float HintAt = 2f;
        private const float LeaveAt = 4f;

        private int _par = 1;
        private int _moves;
        private int _restarts;
        private int _best;
        private int _total;
        private int _lit;
        private int _ignored;
        private float _stuck;
        private float _sinceTouch;
        private float _sinceProgress;
        private float _sinceOffer;
        private bool _helped;
        private bool _finished;
        private bool _canLeave;

        /// <summary>How stuck the player seems. 2 is worth a hint, 4 is worth leaving it for later.</summary>
        public float Struggle => Math.Min(2f, Math.Max(0f, _moves - _par) / Math.Max(4f, _par))
                               + Math.Min(2f, _restarts * 0.5f)
                               + _stuck / SecondsPerPoint;

        /// <summary>Start watching a level. Pass canLeave = true for levels and endless (where it means skip), false for the daily.</summary>
        public void Begin(int par, int lit, int total, bool canLeave)
        {
            _par = Math.Max(1, par);
            _moves = _restarts = _ignored = 0;
            _lit = _best = lit;
            _total = total;
            _stuck = _sinceTouch = _sinceProgress = _sinceOffer = 0f;
            _helped = _finished = false;
            _canLeave = canLeave;
        }

        /// <summary>After every turn or carry. Moves are counted over all attempts, so restarting doesn't hide them.</summary>
        public void Moved(int lit) { _moves++; Touched(lit); }

        public void Undone(int lit) => Touched(lit);

        /// <summary>The best number of crystals is kept, so lighting the same ones again is not new progress.</summary>
        public void Restarted(int lit)
        {
            // Restarting an untouched board means nothing.
            if (_moves > 0) _restarts++;
            Touched(lit);
        }

        public void HintTaken()
        {
            _helped = true;
            _sinceProgress = 0f;
            _sinceTouch = 0f;
            _stuck *= 0.5f;
        }

        public void Finished() => _finished = true;

        private void Touched(int lit)
        {
            _sinceTouch = 0f;
            _lit = lit;
            if (lit <= _best) return;
            _best = lit;
            _sinceProgress = 0f;
            _stuck *= 0.5f;
        }

        /// <summary>Call each frame or each second. Returns an offer at most once per 90 seconds; the caller shows it.</summary>
        public HelpOffer Tick(float seconds)
        {
            if (_finished) return HelpOffer.None;
            // A pause of the app must not count as thinking.
            seconds = Math.Max(0f, Math.Min(1f, seconds));
            _sinceTouch += seconds;
            _sinceProgress += seconds;
            _sinceOffer += seconds;
            if (_sinceTouch < AwayAfter) _stuck += seconds;

            if (_sinceOffer < Pause || _sinceProgress < FreshProgress) return HelpOffer.None;
            float struggle = Struggle;
            // One crystal away: more patience, because the player may be about to finish alone.
            if (_total > 1 && _lit == _total - 1) struggle -= 1f;

            HelpOffer offer;
            if (_canLeave && _helped && struggle >= LeaveAt) offer = HelpOffer.LeaveForLater;
            else if (struggle >= HintAt + _ignored * 1.5f) offer = HelpOffer.Hint;
            else return HelpOffer.None;

            // Ignored twice: the player wants to do it alone, so ask less and less often.
            if (offer == HelpOffer.Hint) { _ignored++; if (_ignored >= 2) _helped = true; }
            else { _ignored += 2; _helped = false; }
            _sinceOffer = 0f;
            return offer;
        }
    }
}
