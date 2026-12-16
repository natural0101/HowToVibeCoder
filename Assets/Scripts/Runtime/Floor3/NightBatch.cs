namespace HowToVibeCoder.Floor3
{
    // The backs offer a visual solution, not a second PIN. Two strips
    // for the same rack share one punch. Each has one unique stray hole.
    // Reconstruct from the actual receipts only; no access to the answer key.
    internal static class SlipPunches
    {
        internal static int Layout(int ab, int bc, int ca)
        {
            if (ab < 1 || ab > 9 || bc < 1 || bc > 9 || ca < 1 || ca > 9) return 0;
            int total = ab + bc + ca;
            if ((total & 1) != 0) return 0;
            int a = total / 2 - bc, b = total / 2 - ca, c = total / 2 - ab;
            if ((uint)a > 5 || (uint)b > 5 || (uint)c > 5 || a == b || b == c || c == a) return 0;
            int ra = 1 << a, rb = 1 << b, rc = 1 << c;
            int spare = 63 & ~(ra | rb | rc);
            int first = spare & -spare;
            spare ^= first;
            int second = spare & -spare;
            int last = spare ^ second;
            return (ra | rb | first) | ((rb | rc | second) << 6) | ((rc | ra | last) << 12);
        }

        internal static bool Window(int layout, int slip, int digit) =>
            (uint)slip < 3 && (uint)digit < 6 && (layout & (1 << (slip * 6 + digit))) != 0;
    }

    // One slip per cabinet. A, B and C recorded the number of builds overnight;
    // the printer merged its counters in pairs. Digits are counts, not prices.
    internal readonly struct NightBatch
    {
        internal readonly int Edition, Seated, Tries;
        private readonly int _drums;
        internal NightBatch(int edition) : this((uint)edition < 120 ? edition : 0, 0, 0, 0) { }
        private NightBatch(int edition, int seated, int drums, int tries)
        {
            Edition = edition;
            Seated = seated;
            _drums = drums;
            Tries = tries;
        }

        // Slots are in left-to-right reading order. Archive identifiers are A=0, B=2, C=1.
        internal static int Circuit(int slot) => slot switch { 0 => 0, 1 => 2, 2 => 1, _ => -1 };
        internal static string Letter(int slot) => slot switch { 0 => "A", 1 => "B", 2 => "C", _ => "" };
        internal static string Pair(int slip) => slip switch { 0 => "A + B", 1 => "B + C", 2 => "C + A", _ => "" };
        internal int Connected => Seated switch { 1 => 1, 2 => 5, 3 => 7, _ => 0 };
        internal bool Ready => Seated == 3;
        internal int SaveCode => 1 + (((Edition * 4 + Seated) * 216 + _drums) * 3 + Tries);

        internal static NightBatch Restore(int code, int collected, bool online)
        {
            if (code < 1 || code > 120 * 4 * 216 * 3) code = 1;
            int value = code - 1;
            int state = value / (216 * 3);
            int seats = (collected & 7) == 7 ? state % 4 : 0;
            var plan = new NightBatch(state / 4, seats, seats == 3 ? value / 3 % 216 : 0,
                seats == 3 ? value % 3 : 0);
            if (!online) return plan;
            int right = 0;
            for (int i = 0; i < 3; ++i) right += Factor(i) * plan.Builds(i);
            return new NightBatch(plan.Edition, 3, right, 0);
        }

        // All 6 * 5 * 4 schedules are possible. Even 0 is meaningful: a quiet rack.
        private int Builds(int slot)
        {
            int a = Edition / 20;
            if (slot == 0) return a;
            int b = Edition / 4 % 5;
            if (b >= a) b++;
            if (slot == 1) return b;
            int c = Edition % 4;
            if (c >= (a < b ? a : b)) c++;
            if (c >= (a > b ? a : b)) c++;
            return c;
        }

        private static int Factor(int i) => i switch { 0 => 36, 1 => 6, _ => 1 };
        internal int Dial(int slot) => (uint)slot < 3 ? _drums / Factor(slot) % 6 : -1;
        internal int Total(int slip) => Builds(slip) + Builds((slip + 1) % 3);
        internal int Entered(int slip) => Dial(slip) + Dial((slip + 1) % 3);

        internal int Mismatch
        {
            get
            {
                if (!Ready) return -2;
                for (int i = 0; i < 3; ++i) if (Entered(i) != Total(i)) return i;
                return -1;
            }
        }

        internal NightBatch Insert(int slot, int collected) =>
            !Ready && slot == Seated && (collected & 7) == 7
                ? new NightBatch(Edition, Seated + 1, 0, 0) : this;

        internal NightBatch Turn(int slot)
        {
            if (!Ready || (uint)slot >= 3) return this;
            int next = _drums + (Dial(slot) == 5 ? -5 : 1) * Factor(slot);
            return new NightBatch(Edition, 3, next, Tries);
        }

        internal NightBatch Retry() => Mismatch >= 0 && Tries < 2
            ? new NightBatch(Edition, 3, _drums, Tries + 1) : this;
    }
}
