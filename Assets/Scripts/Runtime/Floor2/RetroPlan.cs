namespace HowToVibeCoder.Floor2
{
    // One fifteen-minute booking. The three HR receipts ARE the magnets;
    // a partial arrangement is not another inventory and cannot consume one.
    internal readonly struct RetroPlan
    {
        internal enum Issue { None, Away, Deadline, Sequence }

        internal readonly int Edition;
        private readonly int _order;
        internal RetroPlan(int edition) : this((uint)edition < 3 ? edition : 0, 0) { }
        private RetroPlan(int edition, int digits) { Edition = edition; _order = digits; }

        internal static int Duration(int topic) => 3 + topic * 2;
        internal int Count => _order == 0 ? 0 : _order < 10 ? 1 : _order < 100 ? 2 : 3;
        internal int Code => 1000 * (Edition + 1) + _order;
        internal int Away => Edition;
        internal int Leaving => (Edition + 1) % 3;
        internal int Waiting => (Edition + 2) % 3;
        internal int At(int slot)
        {
            if ((uint)slot >= (uint)Count) return -1;
            int by = Count - slot == 1 ? 1 : Count - slot == 2 ? 10 : 100;
            return (_order / by) % 10 - 1;
        }
        internal int Slot(int topic)
        {
            for (int i = 0; i < Count; ++i) if (At(i) == topic) return i;
            return -1;
        }

        internal int Start(int slot)
        {
            int minute = 0;
            for (int i = 0; i < slot && i < Count; ++i) minute += Duration(At(i));
            return minute;
        }

        // All times are offsets from 18:00. Endpoints may touch; no gap,
        // overlap or forced permutation independent of the written notes.
        internal Issue Conflict
        {
            get
            {
                if (Count != 3) return Issue.None;
                int a = Start(Slot(Away)), length = Duration(Away);
                if (a < 15 - length && a + length > length) return Issue.Away;
                if (Start(Slot(Leaving)) + Duration(Leaving) > 12) return Issue.Deadline;
                if (Slot(Waiting) < Slot(Away)) return Issue.Sequence;
                return Issue.None;
            }
        }

        internal bool Filed => Count == 3 && Conflict == Issue.None;

        internal RetroPlan Toggle(int topic)
        {
            if ((uint)topic >= 3 || Filed) return this;
            if (Slot(topic) < 0) return new RetroPlan(Edition, _order * 10 + topic + 1);
            int next = 0;
            for (int slot = 0; slot < Count; ++slot)
            {
                int current = At(slot);
                if (current != topic) next = 10 * next + current + 1;
            }
            return new RetroPlan(Edition, next);
        }

        internal static RetroPlan Restore(int code, bool filed, int nodes)
        {
            var empty = new RetroPlan(code / 1000 - 1);
            // Paid takes precedence if an older checkpoint lost its arrangement.
            if (filed) return empty.Toggle(empty.Away).Toggle(empty.Leaving).Toggle(empty.Waiting);
            if ((nodes & 7) != 7 || code < 1000 || code > 3999) return empty;
            var plan = new RetroPlan(empty.Edition, code % 1000);
            for (int i = 0; i < plan.Count; ++i)
            {
                int topic = plan.At(i);
                if ((uint)topic >= 3 || plan.Slot(topic) != i) return empty;
            }
            return plan;
        }
    }
}
