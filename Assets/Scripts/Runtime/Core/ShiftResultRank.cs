using System;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// A receipt rating derived only from saved shift totals, never the temporary combat combo.
    /// Spending cash, taking time and reloading the same saved result cannot reduce this rating.
    /// </summary>
    public static class ShiftResultRank
    {
        public readonly struct Result
        {
            public readonly long Score;
            public readonly string Rank;
            public readonly string NextRank;
            public readonly long PointsToNextRank;

            internal Result(long score, string rank, string nextRank, long pointsToNextRank)
            {
                Score = score;
                Rank = rank;
                NextRank = nextRank;
                PointsToNextRank = pointsToNextRank;
            }
        }

        public static Result Calculate(int totalEarned, int codersSoldToHr, int shinyCodersCaught)
        {
            // One point per complete $100 earned; four per coder handed to HR; twelve per shiny catch.
            // Promote before multiplying so corrupt/large imported totals cannot wrap the score.
            long score = Math.Max(0, totalEarned) / 100L
                + (long)Math.Max(0, codersSoldToHr) * 4L
                + (long)Math.Max(0, shinyCodersCaught) * 12L;
            // Keep the familiar D/C/B/A/S/S+ bands of the existing combat-style rating.
            if (score >= 290) return new Result(score, "S+", null, 0);
            if (score >= 200) return new Result(score, "S", "S+", 290 - score);
            if (score >= 128) return new Result(score, "A", "S", 200 - score);
            if (score >= 72) return new Result(score, "B", "A", 128 - score);
            if (score >= 32) return new Result(score, "C", "B", 72 - score);
            return new Result(score, "D", "C", 32 - score);
        }
    }
}
