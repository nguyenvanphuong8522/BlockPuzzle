using System.Collections.Generic;

namespace Survivor
{
    // Who dealt how much damage in this run (for the pause menu's DPS table).
    // Attribution is ambient: CompanionSystem sets `Source` while a companion ticks, BoomerangSystem while one of its
    // throws hits, and ProjectileSystem remembers the Source at spawn time. EnemySystem.Damage reports the amount
    // that really landed (never more than the target had left). Hits with no Source (hero weapons, boss scripts)
    // are not counted. Keyed by companion instance: a fusion starts the new companion's numbers from zero.
    public sealed class DamageTracker
    {
        public sealed class Entry
        {
            public float Damage;   // total damage dealt
            public float Seconds;  // game time it has been fighting (the game does not tick while paused)
            public float Dps => Seconds > 0.01f ? Damage / Seconds : 0f;
        }

        readonly Dictionary<Companion, Entry> entries = new Dictionary<Companion, Entry>();

        // The companion whose action is running right now (null = not a companion).
        public Companion Source { get; set; }

        public void Record(float amount)
        {
            if (Source == null || amount <= 0f) return;
            Of(Source).Damage += amount;
        }

        public void AddTime(Companion companion, float dt) => Of(companion).Seconds += dt;

        // Never null: a companion that has not hit anything yet reads as 0.
        public Entry Of(Companion companion)
        {
            if (!entries.TryGetValue(companion, out var e))
            {
                e = new Entry();
                entries[companion] = e;
            }
            return e;
        }

        // A companion that left (used up by a fusion): its numbers stay in the table as a snapshot. Buying the same
        // companion again makes a new one with its own line.
        public sealed class Retired
        {
            public CompanionData Data;
            public int Level;
            public Entry Stats;
        }

        readonly List<Retired> retired = new List<Retired>();
        public IReadOnlyList<Retired> RetiredList => retired;

        public void Retire(Companion companion)
        {
            if (!entries.TryGetValue(companion, out var e)) return;
            retired.Add(new Retired { Data = companion.Data, Level = companion.Level, Stats = e });
            entries.Remove(companion);
        }

        public void Clear()
        {
            entries.Clear();
            retired.Clear();
        }
    }
}
