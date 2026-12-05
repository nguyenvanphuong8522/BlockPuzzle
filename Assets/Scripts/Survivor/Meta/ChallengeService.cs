using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Home > Thử thách (Boss Rush): which challenges are open, attempts left today, starting one (energy + an attempt,
    // then ChapterService.Challenge makes the run scene play its Run chapter) and the end of a challenge run (records,
    // rewards). Progress is in the player's save (PlayerSaveData.Challenges, by asset name). Both scopes use it.
    public sealed class ChallengeService
    {
        public enum StartResult { Ok, Locked, NoAttempts, NoEnergy }

        // What the last challenge run gave (for the result screen).
        public sealed class Outcome
        {
            public ChallengeData Challenge;
            public bool Won;
            public int Bosses;
            public int BossCount;
            public bool NewRecord;   // fastest clear, or more bosses than before
            public bool FirstClear;
            public List<RewardItem> Rewards = new List<RewardItem>();
        }

        readonly ChallengeSettings settings;
        readonly HomeSettings home;
        readonly SaveService save;
        readonly ChapterService chapters;
        readonly EnergyService energy;
        readonly RewardService rewards;
        readonly PlayerProfileService profile;

        public event Action Changed;

        public ChallengeService(ChallengeSettings settings, HomeSettings home, SaveService save, ChapterService chapters,
            EnergyService energy, RewardService rewards, PlayerProfileService profile)
        {
            this.settings = settings;
            this.home = home;
            this.save = save;
            this.chapters = chapters;
            this.energy = energy;
            this.rewards = rewards;
            this.profile = profile;
        }

        public int Count => settings.Challenges != null ? settings.Challenges.Length : 0;
        public ChallengeData Get(int index) => index >= 0 && index < Count ? settings.Challenges[index] : null;

        // The challenge being played (null = a chapter run).
        public ChallengeData Active => ChapterService.Challenge;
        public int ActiveIndex => Array.IndexOf(settings.Challenges ?? new ChallengeData[0], Active);

        public bool IsUnlocked(int index)
        {
            var c = Get(index);
            return c != null && c.Run != null && (c.UnlockAfterChapter < 0 || chapters.IsCleared(c.UnlockAfterChapter));
        }

        public int CostOf(int index)
        {
            var c = Get(index);
            return c != null && c.EnergyCost > 0 ? c.EnergyCost : home.PlayCost;
        }

        static int Today
        {
            get
            {
                var d = DateTime.Now;
                return d.Year * 10000 + d.Month * 100 + d.Day;
            }
        }

        public ChallengeSave Find(int index) => Get(index) != null ? save.Data.FindChallenge(Get(index).name) : null;

        // Runs left today; int.MaxValue = no limit.
        public int AttemptsLeft(int index)
        {
            var c = Get(index);
            if (c == null) return 0;
            if (c.DailyAttempts <= 0) return int.MaxValue;
            var p = Find(index);
            var used = p != null && p.Day == Today ? p.AttemptsToday : 0;
            return Mathf.Max(0, c.DailyAttempts - used);
        }

        // Pays energy and one attempt, then marks the next run as this challenge. The caller loads the run scene.
        public StartResult TryBegin(int index)
        {
            var c = Get(index);
            if (!IsUnlocked(index)) return StartResult.Locked;
            if (AttemptsLeft(index) <= 0) return StartResult.NoAttempts;
            if (!energy.TryConsume(CostOf(index), "challenge")) return StartResult.NoEnergy;
            if (c.DailyAttempts > 0)
            {
                var p = save.Data.Challenge(c.name);
                if (p.Day != Today)
                {
                    p.Day = Today;
                    p.AttemptsToday = 0;
                }
                p.AttemptsToday++;
            }
            save.Commit();
            ChapterService.Challenge = c;
            Changed?.Invoke();
            return StartResult.Ok;
        }

        // End of a challenge run: records the result and gives the rewards (bosses beaten, clear, first clear, account EXP).
        public Outcome Finish(bool won, int bossesBeaten, float runSeconds, float gameSeconds)
        {
            var c = Active;
            var o = new Outcome { Challenge = c, Won = won, Bosses = bossesBeaten };
            if (c == null) return o;
            o.BossCount = c.BossCount;
            var p = save.Data.Challenge(c.name);
            if (bossesBeaten > p.BestBosses)
            {
                p.BestBosses = bossesBeaten;
                o.NewRecord = true;
            }
            var totals = new SortedDictionary<RewardKind, int>();
            for (var i = 0; i < bossesBeaten; i++) Add(totals, c.PerBossRewards);
            if (won)
            {
                if (p.BestClearSeconds <= 0f || runSeconds < p.BestClearSeconds)
                {
                    o.NewRecord = true;
                    p.BestClearSeconds = runSeconds;
                }
                p.Cleared = true;
                Add(totals, c.ClearRewards);
                if (!p.FirstClearClaimed)
                {
                    p.FirstClearClaimed = true;
                    o.FirstClear = true;
                    Add(totals, c.FirstClearRewards);
                }
            }
            var exp = profile.RunExp(gameSeconds, won);
            if (exp > 0) Add(totals, new[] { new RewardItem(RewardKind.Exp, exp) });
            foreach (var pair in totals)
                if (pair.Value > 0) o.Rewards.Add(new RewardItem(pair.Key, pair.Value));
            save.Commit();
            rewards.Grant(o.Rewards, "challenge");
            Changed?.Invoke();
            return o;
        }

        static void Add(SortedDictionary<RewardKind, int> totals, RewardItem[] items)
        {
            if (items == null) return;
            foreach (var r in items)
            {
                if (r == null) continue;
                totals.TryGetValue(r.Kind, out var sum);
                totals[r.Kind] = sum + r.Amount;
            }
        }
    }
}
