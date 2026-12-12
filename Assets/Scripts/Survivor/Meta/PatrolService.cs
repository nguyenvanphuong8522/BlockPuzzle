using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Patrol income (AFK): rewards pile up with real time since the last claim (also while the game is closed), up to
    // HomeSettings.PatrolMaxHours. The rate per hour is the ChapterData.PatrolRates of the highest chapter reached
    // (unlocked, or cleared: HomeSettings.PatrolByClearedChapter). A claim needs at least PatrolMinClaimMinutes.
    // Kept in the player's save: PlayerSaveData.PatrolSinceTicks = UTC ticks of the last claim (when the save was
    // created, the first time).
    public sealed class PatrolService
    {
        readonly HomeSettings settings;
        readonly ChapterService chapters;
        readonly RewardService rewards;
        readonly SaveService save;
        readonly GemService gems;

        public event Action Changed;

        public PatrolService(HomeSettings settings, ChapterService chapters, RewardService rewards, SaveService save,
            GemService gems)
        {
            this.settings = settings;
            this.chapters = chapters;
            this.rewards = rewards;
            this.save = save;
            this.gems = gems;
        }

        long since
        {
            get => save.Data.PatrolSinceTicks;
            set => save.Data.PatrolSinceTicks = value;
        }

        static long Now => DateTime.UtcNow.Ticks;

        public float MaxSeconds => Mathf.Max(60f, settings.PatrolMaxHours * 3600f);
        public float MinClaimSeconds => Mathf.Max(0f, settings.PatrolMinClaimMinutes * 60f);

        // Seconds patrolled since the last claim, capped at MaxSeconds (0 if the clock went back).
        public float Seconds => Mathf.Clamp((float)TimeSpan.FromTicks(Now - since).TotalSeconds, 0f, MaxSeconds);

        public bool IsFull => Seconds >= MaxSeconds;

        // Seconds left before a claim is allowed (0 = allowed).
        public float SecondsToClaim => Mathf.Max(0f, MinClaimSeconds - Seconds);

        public bool CanClaim => SecondsToClaim <= 0f && Pending().Count > 0;

        // Chapter whose rates are used: the highest one unlocked (or cleared), at least the first.
        public int RateChapter
        {
            get
            {
                var best = 0;
                for (var i = 0; i < chapters.Count; i++)
                    if (settings.PatrolByClearedChapter ? chapters.IsCleared(i) : chapters.IsUnlocked(i)) best = i;
                return best;
            }
        }

        // Amount per hour of each kind (same kinds added together, in RewardKind order).
        public List<RewardItem> Rates() => Combine(chapters.Get(RateChapter).PatrolRates, 1f);

        // What a claim would give now: rate x hours, rounded down; kinds that give 0 yet are left out.
        public List<RewardItem> Pending() => Combine(chapters.Get(RateChapter).PatrolRates, Seconds / 3600f);

        // Gives the pending rewards and restarts the clock. False = too early or nothing yet.
        public bool Claim()
        {
            if (!CanClaim) return false;
            var items = Pending();
            since = Now;
            Save();
            rewards.Grant(items, "patrol");
            return true;
        }

        // ---- Quick Patrol: HomeSettings.QuickPatrolHours of income at once, a few times a day (the first ones free,
        // then gems). Counted per UTC day in PlayerSaveData.QuickPatrolDay / QuickPatrolUsed.

        static int Today => (int)(DateTime.UtcNow.Ticks / TimeSpan.TicksPerDay);

        int QuickUsedToday => save.Data.QuickPatrolDay == Today ? save.Data.QuickPatrolUsed : 0;

        public int QuickPerDay => settings.QuickPatrolPerDay;
        public int QuickLeft => Mathf.Max(0, settings.QuickPatrolPerDay - QuickUsedToday);

        // Gems the next Quick Patrol costs (0 = free).
        public int QuickCost => QuickUsedToday < settings.QuickPatrolFreePerDay ? 0 : settings.QuickPatrolGemCost;

        public List<RewardItem> QuickRewards() =>
            Combine(chapters.Get(RateChapter).PatrolRates, settings.QuickPatrolHours);

        public bool CanQuick => QuickLeft > 0 && gems.CanPay(QuickCost) && QuickRewards().Count > 0;

        // Pays (if not free) and gives the Quick Patrol rewards. False = no use left, not enough gems or nothing to give.
        public bool QuickPatrol()
        {
            if (!CanQuick) return false;
            var cost = QuickCost;
            if (cost > 0 && !gems.TrySpend(cost, "quick_patrol")) return false;
            var used = QuickUsedToday + 1;
            save.Data.QuickPatrolDay = Today;
            save.Data.QuickPatrolUsed = used;
            Save();
            rewards.Grant(QuickRewards(), "quick_patrol");
            return true;
        }

        // The save is shared by every scope, so a change made from the run scene is already seen here: this only
        // tells the screens to refresh.
        public void Reload() => Changed?.Invoke();

        // Debug: patrol `seconds` longer (negative = shorter, never before now).
        public void AddTime(float seconds)
        {
            since = Math.Min(Now, since - TimeSpan.FromSeconds(seconds).Ticks);
            Save();
        }

        // Debug: back to 0.
        public void ResetTime()
        {
            since = Now;
            Save();
        }

        void Save()
        {
            save.Commit();
            Changed?.Invoke();
        }

        static List<RewardItem> Combine(RewardItem[] rates, float hours)
        {
            var totals = new SortedDictionary<RewardKind, float>();
            if (rates != null)
                foreach (var r in rates)
                {
                    if (r == null || r.Amount <= 0) continue;
                    totals.TryGetValue(r.Kind, out var sum);
                    totals[r.Kind] = sum + r.Amount * hours;
                }
            var list = new List<RewardItem>();
            foreach (var pair in totals)
            {
                var amount = Mathf.FloorToInt(pair.Value + 0.0001f);
                if (amount > 0) list.Add(new RewardItem(pair.Key, amount));
            }
            return list;
        }
    }
}
