using System;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// A receipt rating derived only from saved shift totals, never the temporary combat combo.
    /// Spending cash, taking time and reloading the same saved result cannot reduce this rating.
    /// </summary>
    public static class ShiftResultRank
    {
        // The grade and the remaining points on the receipt use the same promotion thresholds.
        private static readonly (string Rank, int MinimumScore)[] Bands =
        {
            ("D", 0), ("C", 32), ("B", 72), ("A", 128), ("S", 200), ("S+", 290)
        };

        public readonly struct Result
        {
            public readonly long Score;
            public readonly string Rank;
            public readonly int MinimumScore;
            public readonly string NextRank;
            public readonly long PointsToNextRank;

            internal Result(long score, (string Rank, int MinimumScore) band, string nextRank, long pointsToNextRank)
            {
                Score = score;
                Rank = band.Rank;
                MinimumScore = band.MinimumScore;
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
            for (int i = 1; i < Bands.Length; i++)
            {
                var next = Bands[i];
                if (score < next.MinimumScore)
                    return new Result(score, Bands[i - 1], next.Rank, next.MinimumScore - score);
            }
            return new Result(score, Bands[Bands.Length - 1], null, 0);
        }
    }
}
