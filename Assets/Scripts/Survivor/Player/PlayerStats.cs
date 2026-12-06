using UnityEngine;

namespace Survivor
{
    // The hero's stats in layers (same rule as God Slayer's stat values):
    //   base (PlayerTuning, read live) -> Permanent (talents): (base + add) x (1 + %)
    //                                  -> Run (items, cards, companions): (that + add) x (1 + %)
    // then clamped to the stat's floor / cap (HeroStats). Write with Add, read with Get or the named properties.
    public sealed class PlayerStats
    {
        readonly PlayerTuning baseStats;
        readonly float[] add = new float[HeroStats.Count * 2];
        readonly float[] mul = new float[HeroStats.Count * 2];

        // Item armor (Giảm sát thương) never applies above the highest Cap of the items picked.
        public float DamageReductionCap;

        public PlayerStats(PlayerTuning baseStats) => this.baseStats = baseStats;

        // add: plain amount in the stat's unit; percent: 0.1 = +10% of the value of the layer below.
        public void Add(HeroStat stat, StatLayer layer, float amount, float percent = 0f)
        {
            var i = (int)layer * HeroStats.Count + (int)stat;
            add[i] += amount;
            mul[i] += percent;
        }

        // Run resume (RunSaveService): the Run layer as it is, and back.
        public void CaptureRun(System.Collections.Generic.List<float> adds, System.Collections.Generic.List<float> muls)
        {
            adds.Clear();
            muls.Clear();
            for (var s = 0; s < HeroStats.Count; s++)
            {
                adds.Add(add[HeroStats.Count + s]);
                muls.Add(mul[HeroStats.Count + s]);
            }
        }

        public void RestoreRun(System.Collections.Generic.List<float> adds, System.Collections.Generic.List<float> muls)
        {
            for (var s = 0; s < HeroStats.Count; s++)
            {
                add[HeroStats.Count + s] = adds != null && s < adds.Count ? adds[s] : 0f;
                mul[HeroStats.Count + s] = muls != null && s < muls.Count ? muls[s] : 0f;
            }
        }

        public float Base(HeroStat stat) => stat switch
        {
            HeroStat.Atk => baseStats.Might,
            HeroStat.Hp => baseStats.MaxHp,
            HeroStat.CritChance => baseStats.CritChance,
            HeroStat.CritDamage => baseStats.CritDamage,
            HeroStat.MoveSpeed => baseStats.MoveSpeed,
            HeroStat.Magnet => baseStats.MagnetRadius,
            HeroStat.Haste => baseStats.Haste,
            HeroStat.Area => baseStats.Area,
            _ => 0f,
        };

        // Value after the layers up to `upTo` (Permanent = what the Home screen shows), clamped.
        public float Get(HeroStat stat, StatLayer upTo = StatLayer.Run)
        {
            var s = (int)stat;
            var v = (Base(stat) + add[s]) * (1f + mul[s]);
            if (upTo == StatLayer.Run)
            {
                var r = HeroStats.Count + s;
                v = (v + add[r]) * (1f + mul[r]);
            }
            return Mathf.Clamp(v, HeroStats.Floor(stat), HeroStats.Cap(stat));
        }

        public float MaxHp => Get(HeroStat.Hp);
        public float MoveSpeed => Get(HeroStat.MoveSpeed);
        public float MagnetRadius => Get(HeroStat.Magnet);
        public float Might => Get(HeroStat.Atk);           // damage multiplier
        public float Haste => Get(HeroStat.Haste);         // cooldown multiplier (lower = faster)
        public float Area => Get(HeroStat.Area);           // size multiplier for area weapons
        public float HpRegen => Get(HeroStat.HpRegen);     // HP healed per second
        public float HealBonus => Get(HeroStat.HealBonus); // 0.2 = heal pickups (drumsticks) heal 20% more
        public float CritChance => Get(HeroStat.CritChance);
        public float CritDamage => Get(HeroStat.CritDamage); // 1.5 = a crit deals 150%
        public float Defense => Get(HeroStat.Defense);     // talents: 0.1 = takes 10% less damage
        public float DamageReduction => Mathf.Min(Get(HeroStat.DamageReduction), DamageReductionCap); // items
    }
}
