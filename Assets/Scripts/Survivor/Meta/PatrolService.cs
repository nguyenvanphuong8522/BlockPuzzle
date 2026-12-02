using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Patrol income (AFK): rewards pile up with real time since the last claim (also while the game is closed), up to
    // HomeSettings.PatrolMaxHours. The rate per hour is the ChapterData.PatrolRates of the highest chapter reached
    // (unlocked, or cleared: HomeSettings.PatrolByClearedChapter). A claim needs at least PatrolMinClaimMinutes.
    // Saved in PlayerPrefs: "patrol.since" = UTC ticks of the last claim (the first launch on the first time).
    public sealed class PatrolService
    {
        public const string SinceKey = "patrol.since";

        readonly HomeSettings settings;
        readonly ChapterService chapters;
        readonly RewardService rewards;
        long since;

        public event Action Changed;

        public PatrolService(HomeSettings settings, ChapterService chapters, RewardService rewards)
        {
            this.settings = settings;
            this.chapters = chapters;
            this.rewards = rewards;
            Reload();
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
            rewards.Grant(items);
            return true;
        }

        // Reads the saved time again (e.g. after the debug panel changed it from the run scene).
        public void Reload()
        {
            if (long.TryParse(PlayerPrefs.GetString(SinceKey, ""), out var t)) since = t;
            else
            {
                since = Now;
                Save();
            }
        }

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
            PlayerPrefs.SetString(SinceKey, since.ToString());
            PlayerPrefs.Save();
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
