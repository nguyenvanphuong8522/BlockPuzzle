using System;
using UnityEngine;

namespace Survivor
{
    // A talent adds a plain amount in the stat's unit (HeroStat), except ATK, which is given in ATK points
    // (TalentSettings.BaseAtk points = +100% damage). Percent stats use fractions: 0.01 = +1%.
    [Serializable]
    public struct TalentStep
    {
        public HeroStat Stat;
        [Tooltip("Amount at level 1. ATK / HP: points. Percent stats: 0.01 = +1%. Tốc chạy / Tầm nhặt: plain units.")]
        public float Value;
    }

    [Serializable]
    public struct TalentMilestone
    {
        [Tooltip("Player level this milestone sits on (right side of the path).")]
        [Min(1)] public int Level;
        public HeroStat Stat;
        [Tooltip("ATK / HP: points. Percent stats: 0.01 = +1%. Tốc chạy / Tầm nhặt: plain units.")]
        public float Value;
        [Tooltip("Gold to unlock it.")]
        [Min(0)] public int Cost;
    }

    // Home > Cường hóa: the talent path. Each player level has one round of Cycle nodes (left column, bought in order with
    // gold once the player has reached that level) and may have a milestone (right side, opens once the level's nodes
    // are all bought). Bonuses apply to the hero in every run (TalentService.ApplyTo).
    // Assets/Resources/TalentSettings.asset (live-tunable).
    [CreateAssetMenu(menuName = "Survivor/Talent Settings", fileName = "TalentSettings")]
    public sealed class TalentSettings : ScriptableObject
    {
        [Header("Hero")]
        [Tooltip("ATK the hero shows with no talents. In a run, damage x (ATK / Base Atk), so +10% ATK = +10% damage.")]
        [Min(1f)] public float BaseAtk = 100f;
        [Tooltip("Talent defense never goes above this (0.6 = takes at most 60% less damage from talents).")]
        [Range(0f, 0.95f)] public float MaxDefense = 0.6f;

        [Header("Đường cường hóa")]
        [Tooltip("Levels on the path (one round of Cycle per level).")]
        [Min(1)] public int Levels = 30;
        [Tooltip("Nodes of one level, bottom to top. Repeats every level.")]
        public TalentStep[] Cycle =
        {
            new TalentStep { Stat = HeroStat.Atk, Value = 4f },
            new TalentStep { Stat = HeroStat.Hp, Value = 20f },
            new TalentStep { Stat = HeroStat.Defense, Value = 0.005f },
            new TalentStep { Stat = HeroStat.HealBonus, Value = 0.02f },
        };
        [Tooltip("Each level's values are this much bigger than the level before (0.1 = +10% per level, added).")]
        [Min(0f)] public float ValueGrowth = 0.1f;
        [Tooltip("Gold of one node at level 1.")]
        [Min(0)] public int FirstCost = 200;
        [Tooltip("Each level's nodes cost this many times the level before (1.2 = +20%).")]
        [Min(1f)] public float CostGrowth = 1.2f;
        [Tooltip("Costs are rounded to this (10 = 1234 -> 1230).")]
        [Min(1)] public int CostRounding = 10;

        [Header("Mốc (bên phải)")]
        public TalentMilestone[] Milestones = DefaultMilestones();

        static TalentMilestone[] DefaultMilestones()
        {
            var list = new TalentMilestone[15];
            for (var i = 0; i < list.Length; i++)
            {
                var level = (i + 1) * 2;
                var stat = (HeroStat)(i % 4);
                var scale = 1f + i / 4;
                list[i] = new TalentMilestone
                {
                    Level = level,
                    Stat = stat,
                    Value = stat switch
                    {
                        HeroStat.Atk => 20f * scale,
                        HeroStat.Hp => 100f * scale,
                        HeroStat.Defense => 0.02f,
                        _ => 0.1f * scale,
                    },
                    Cost = 1000 * level,
                };
            }
            return list;
        }

        public static TalentSettings LoadOrDefault()
        {
            var settings = Resources.Load<TalentSettings>("TalentSettings");
            return settings != null ? settings : CreateInstance<TalentSettings>();
        }
    }
}
