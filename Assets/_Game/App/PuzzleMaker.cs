using System;
using System.Threading.Tasks;
using PrismPulse.Core.Board;
using PrismPulse.Core.Generation;
using PrismPulse.Core.Puzzle;

namespace PrismPulse.App
{
    /// <summary>Makes daily and endless puzzles and finds hints on a worker thread, so the picture never stops.</summary>
    public sealed class PuzzleMaker
    {
        // Endless puzzles depend only on the step, so a retry shows the same one.
        private const ulong EndlessSeed = 0x5052495350554C53UL;

        private int _aheadStep = -1;
        private Task<LevelData> _ahead;
        private DateTime _day;
        private Task<LevelData> _daily;

        public Task<LevelData> Daily(DateTime utcDay)
        {
            // The last one is kept, so an impatient second tap doesn't start the work again.
            if (_daily != null && _day == utcDay && !_daily.IsFaulted) return _daily;
            _day = utcDay;
            return _daily = Task.Run(() => LevelGenerator.Generate(LevelSpec.ForDaily(utcDay), LevelSpec.DailySeed(utcDay)));
        }

        public Task<LevelData> Endless(int step)
        {
            Prepare(step);
            return _ahead;
        }

        /// <summary>Start making an endless puzzle before it is needed.</summary>
        public void Prepare(int step)
        {
            if (_aheadStep == step && !_ahead.IsFaulted) return;
            _aheadStep = step;
            _ahead = Task.Run(() => LevelGenerator.Generate(LevelSpec.ForEndless(step), EndlessSeed + (ulong)step * 0x9E3779B97F4A7C15UL));
        }

        /// <summary>The next move of the best solution from here, or null if none was found.</summary>
        public Task<Move?> Hint(BoardState board)
        {
            var copy = board.Clone();
            return Task.Run(() =>
            {
                var moves = new LevelSolver().Solve(copy);
                return moves != null && moves.Length > 0 ? moves[0] : (Move?)null;
            });
        }
    }
}
