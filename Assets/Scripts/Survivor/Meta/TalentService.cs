using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    public enum TalentUnlockResult
    {
        Ok,
        AlreadyOwned,
        NotNext,        // a node below it must be bought first
        LevelTooLow,    // the player has not reached its level
        RowNotDone,     // milestone: the level's nodes are not all bought
        NoGold,
    }

    // Home > Cường hóa: which talent nodes / milestones are bought (PlayerPrefs "talent.nodes" = how many nodes, in order;
    // "talent.milestones" = bought milestone levels, comma separated) and the hero stats they give. Settings: TalentSettings.
    public sealed class TalentService
    {
        const string NodesKey = "talent.nodes";
        const string MilestonesKey = "talent.milestones";

        readonly TalentSettings settings;
        readonly PlayerProfileService profile;
        readonly GoldService gold;
        readonly PlayerTuning tuning;
        readonly HashSet<int> milestones = new HashSet<int>();
        int owned;

        public event Action Changed;

        public TalentService(TalentSettings settings, PlayerProfileService profile, GoldService gold, PlayerTuning tuning)
        {
            this.settings = settings;
            this.profile = profile;
            this.gold = gold;
            this.tuning = tuning;
            Load();
        }

        public TalentSettings Settings => settings;
        public int PlayerLevel => profile.Level;

        // ---- Nodes (left column) ----

        public int PerLevel => Mathf.Max(1, settings.Cycle.Length);
        public int Levels => Mathf.Max(1, settings.Levels);
        public int NodeCount => settings.Cycle.Length == 0 ? 0 : Levels * PerLevel;
        public int OwnedNodes => owned;

        public int NodeLevel(int node) => node / PerLevel + 1;
        public HeroStat NodeStat(int node) => settings.Cycle[node % PerLevel].Stat;

        public float NodeValue(int node) =>
            settings.Cycle[node % PerLevel].Value * (1f + settings.ValueGrowth * (NodeLevel(node) - 1));

        public int NodeCost(int node)
        {
            var raw = settings.FirstCost * Mathf.Pow(settings.CostGrowth, NodeLevel(node) - 1);
            var step = Mathf.Max(1, settings.CostRounding);
            return Mathf.RoundToInt(raw / step) * step;
        }

        public bool IsOwned(int node) => node < owned;

        public TalentUnlockResult CheckNode(int node)
        {
            if (node < owned) return TalentUnlockResult.AlreadyOwned;
            if (node > owned) return TalentUnlockResult.NotNext;
            if (profile.Level < NodeLevel(node)) return TalentUnlockResult.LevelTooLow;
            return gold.CanPay(NodeCost(node)) ? TalentUnlockResult.Ok : TalentUnlockResult.NoGold;
        }

        public TalentUnlockResult TryBuyNode(int node)
        {
            var check = CheckNode(node);
            if (check != TalentUnlockResult.Ok) return check;
            if (!gold.TrySpend(NodeCost(node))) return TalentUnlockResult.NoGold;
            owned++;
            Save();
            return TalentUnlockResult.Ok;
        }

        // ---- Milestones (right side) ----

        public int MilestoneCount => settings.Milestones.Length;
        public TalentMilestone Milestone(int i) => settings.Milestones[i];
        public bool IsMilestoneOwned(int i) => milestones.Contains(settings.Milestones[i].Level);

        // Index of the milestone on this level, -1 = none.
        public int MilestoneAt(int level)
        {
            for (var i = 0; i < settings.Milestones.Length; i++)
                if (settings.Milestones[i].Level == level) return i;
            return -1;
        }

        public TalentUnlockResult CheckMilestone(int i)
        {
            var m = settings.Milestones[i];
            if (milestones.Contains(m.Level)) return TalentUnlockResult.AlreadyOwned;
            if (profile.Level < m.Level) return TalentUnlockResult.LevelTooLow;
            if (owned < Mathf.Min(NodeCount, m.Level * PerLevel)) return TalentUnlockResult.RowNotDone;
            return gold.CanPay(m.Cost) ? TalentUnlockResult.Ok : TalentUnlockResult.NoGold;
        }

        public TalentUnlockResult TryBuyMilestone(int i)
        {
            var check = CheckMilestone(i);
            if (check != TalentUnlockResult.Ok) return check;
            if (!gold.TrySpend(settings.Milestones[i].Cost)) return TalentUnlockResult.NoGold;
            milestones.Add(settings.Milestones[i].Level);
            Save();
            return TalentUnlockResult.Ok;
        }

        // Something can be bought right now (red dot on the tab).
        public bool AnyAvailable
        {
            get
            {
                if (owned < NodeCount && CheckNode(owned) == TalentUnlockResult.Ok) return true;
                for (var i = 0; i < settings.Milestones.Length; i++)
                    if (CheckMilestone(i) == TalentUnlockResult.Ok) return true;
                return false;
            }
        }

        // ---- Totals / hero stats ----

        // Sum of everything bought for one stat (defense capped at TalentSettings.MaxDefense).
        public float Total(HeroStat stat)
        {
            var sum = 0f;
            for (var n = 0; n < owned && n < NodeCount; n++)
                if (NodeStat(n) == stat) sum += NodeValue(n);
            foreach (var m in settings.Milestones)
                if (m.Stat == stat && milestones.Contains(m.Level)) sum += m.Value;
            return stat == HeroStat.Defense ? Mathf.Min(sum, settings.MaxDefense) : sum;
        }

        // Start of a run: every talent goes on the Permanent layer, on top of PlayerTuning.
        public void ApplyTo(PlayerStats stats)
        {
            for (var s = 0; s < HeroStats.Count; s++)
            {
                var stat = (HeroStat)s;
                var total = Total(stat);
                if (total == 0f) continue;
                // ATK is bought in points: Base Atk points = +100% damage.
                stats.Add(stat, StatLayer.Permanent, stat == HeroStat.Atk ? total / Mathf.Max(1f, settings.BaseAtk) : total);
            }
        }

        // The hero outside a run (Home): PlayerTuning + talents, no run bonuses.
        public float Hero(HeroStat stat)
        {
            var stats = new PlayerStats(tuning);
            ApplyTo(stats);
            var value = stats.Get(stat, StatLayer.Permanent);
            return stat == HeroStat.Atk ? value * settings.BaseAtk : value; // shown in ATK points
        }

        public float HeroAtk => Hero(HeroStat.Atk);
        public float HeroMaxHp => Hero(HeroStat.Hp);

        // Debug: forget every talent (gold is not given back).
        public void ResetAll()
        {
            owned = 0;
            milestones.Clear();
            Save();
        }

        void Load()
        {
            owned = Mathf.Max(0, PlayerPrefs.GetInt(NodesKey, 0));
            milestones.Clear();
            foreach (var part in PlayerPrefs.GetString(MilestonesKey, "").Split(','))
                if (int.TryParse(part, out var level)) milestones.Add(level);
        }

        void Save()
        {
            PlayerPrefs.SetInt(NodesKey, owned);
            PlayerPrefs.SetString(MilestonesKey, string.Join(",", milestones));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
