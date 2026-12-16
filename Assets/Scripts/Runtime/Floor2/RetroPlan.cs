namespace HowToVibeCoder.Floor2
{
    // One fifteen-minute booking. The three HR receipts ARE the magnets;
    // a partial arrangement is not another inventory and cannot consume one.
    internal readonly struct RetroPlan
    {
        internal enum Issue { None, Away, Deadline, Sequence, Minutes }

        internal readonly int Edition;
        private readonly int _order;
        internal RetroPlan(int edition) : this((uint)edition < 6 ? edition : 0, 0) { }
        private RetroPlan(int edition, int digits) { Edition = edition; _order = digits; }

        internal static int Duration(int topic) => 3 + topic * 2;
        internal int Count => _order == 0 ? 0 : _order < 10 ? 1 : _order < 100 ? 2 : 3;
        internal int Code => 1000 * (Edition + 1) + _order;
        internal bool Transcript => Edition >= 3;
        internal int Away => Edition % 3;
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

        // The second set of notes describes yesterday, not availability.
        // All timestamps are taken thirty seconds into an integer minute.
        private bool OnAir(int topic, int minute)
        {
            int begin = Start(Slot(topic));
            return begin <= minute && minute < begin + Duration(topic);
        }

        internal bool Matches(int topic)
        {
            if (!Transcript || Count != 3) return false;
            int frogs = Slot(0), files = Slot(1), interview = Slot(2);
            return (Edition, topic) switch
            {
                (3, 0) => frogs < files,
                (3, 1) => OnAir(1, 7),
                (3, 2) => interview > frogs,
                (4, 0) => frogs == interview + 1,
                (4, 1) => files < frogs,
                (4, 2) => OnAir(2, 11),
                (5, 0) => frogs > interview,
                (5, 1) => OnAir(1, 10),
                (5, 2) => System.Math.Abs(interview - files) == 2,
                _ => false
            };
        }

        internal int Agreements => (Matches(0) ? 1 : 0) + (Matches(1) ? 1 : 0) + (Matches(2) ? 1 : 0);

        // All times are offsets from 18:00. Endpoints may touch; no gap,
        // overlap or forced permutation independent of the written notes.
        internal Issue Conflict
        {
            get
            {
                if (Count != 3) return Issue.None;
                if (Transcript) return Agreements == 2 ? Issue.None : Issue.Minutes;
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
            if (filed)
            {
                if (!empty.Transcript) return empty.Toggle(empty.Away).Toggle(empty.Leaving).Toggle(empty.Waiting);
                // Reconstruct from the statements themselves, not a second answer key.
                for (int a = 0; a < 3; ++a)
                    for (int b = 0; b < 3; ++b)
                    {
                        if (a == b) continue;
                        var restored = empty.Toggle(a).Toggle(b).Toggle(3 - a - b);
                        if (restored.Filed) return restored;
                    }
                return empty;
            }
            if ((nodes & 7) != 7 || code < 1000 || code > 6999) return empty;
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
