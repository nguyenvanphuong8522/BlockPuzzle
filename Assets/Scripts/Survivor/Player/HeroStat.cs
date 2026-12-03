using UnityEngine;

namespace Survivor
{
    // Every hero stat, shared by talents (Cường hóa), items, level-up cards, companions and the hero detail panel.
    // The numbers are SAVED in assets (TalentSettings, items): never reorder or renumber, only add at the end.
    public enum HeroStat
    {
        [InspectorName("Tấn công (ATK)")] Atk = 0,                       // damage multiplier (1 = normal); talents give ATK points
        [InspectorName("Máu tối đa")] Hp = 1,
        [InspectorName("Giáp (% giảm sát thương)")] Defense = 2,          // talents; capped by TalentSettings.MaxDefense
        [InspectorName("Hồi máu khi nhặt (% thêm)")] HealBonus = 3,
        [InspectorName("Tỉ lệ chí mạng")] CritChance = 4,
        [InspectorName("Sát thương chí mạng")] CritDamage = 5,           // 1.5 = a crit deals 150%
        [InspectorName("Tốc chạy")] MoveSpeed = 6,
        [InspectorName("Tầm nhặt")] Magnet = 7,
        [InspectorName("Hồi máu mỗi giây")] HpRegen = 8,
        [InspectorName("Giảm sát thương (đồ)")] DamageReduction = 9,      // items; capped by the highest item Cap picked
        [InspectorName("Hồi chiêu (thấp = nhanh)")] Haste = 10,
        [InspectorName("Phạm vi")] Area = 11,
    }

    // Permanent = outside the run (talents); Run = picked up during the run (items, cards, companions).
    public enum StatLayer
    {
        Permanent = 0,
        Run = 1,
    }

    // How each stat is named and shown. One place for names, percent / decimals and hard caps.
    public static class HeroStats
    {
        public const int Count = 12;

        public static readonly HeroStat[] DetailOrder =
        {
            HeroStat.Atk, HeroStat.Hp, HeroStat.CritChance, HeroStat.CritDamage, HeroStat.Defense, HeroStat.HealBonus,
            HeroStat.MoveSpeed, HeroStat.Magnet,
        };

        // Localization key of the stat's name.
        public static string NameKey(HeroStat stat) => stat switch
        {
            HeroStat.Atk => "talent.stat.atk",
            HeroStat.Hp => "talent.stat.hp",
            HeroStat.Defense => "talent.stat.defense",
            HeroStat.HealBonus => "talent.stat.healbonus",
            HeroStat.CritChance => "talent.stat.critchance",
            HeroStat.CritDamage => "talent.stat.critdamage",
            HeroStat.MoveSpeed => "hero.move_speed",
            HeroStat.Magnet => "hero.magnet",
            HeroStat.HpRegen => "stat.hp_regen",
            HeroStat.DamageReduction => "stat.damage_reduction",
            HeroStat.Haste => "stat.haste",
            _ => "stat.area",
        };

        // Localization key of the talent tooltip description.
        public static string DescKey(HeroStat stat) => "talent.desc." + stat.ToString().ToLowerInvariant();

        public static string Name(HeroStat stat) => Loc.Get(NameKey(stat));

        // Stored as a fraction, shown as a percent (0.05 -> "5%").
        public static bool IsPercent(HeroStat stat) => stat is HeroStat.Defense or HeroStat.HealBonus
            or HeroStat.CritChance or HeroStat.CritDamage or HeroStat.DamageReduction;

        // Highest value that ever applies (the stat may add up past it).
        public static float Cap(HeroStat stat) => stat switch
        {
            HeroStat.CritChance => 1f,
            HeroStat.Defense or HeroStat.DamageReduction => 0.95f,
            _ => float.MaxValue,
        };

        // Lowest value that ever applies.
        public static float Floor(HeroStat stat) => stat switch
        {
            HeroStat.CritDamage => 1f,
            HeroStat.Haste => 0.05f,
            _ => 0f,
        };

        // A stat value as the detail panel shows it: "5%", "150%", "4.5", "120".
        public static string Format(HeroStat stat, float value)
        {
            if (IsPercent(stat)) return (value * 100f).ToString("0.#") + "%";
            return stat switch
            {
                HeroStat.Atk or HeroStat.Hp => Mathf.RoundToInt(value).ToString(),
                HeroStat.HpRegen => Loc.Format("stat.per_second", value.ToString("0.##")),
                _ => value.ToString("0.##"),
            };
        }

        // A bonus as talents / tooltips show it: "ATK + 4", "Giáp + 1%", "Hồi máu mỗi giây + 0.5/giây".
        public static string FormatBonus(HeroStat stat, float value)
        {
            if (IsPercent(stat)) return Loc.Format("talent.value_percent", Name(stat), (value * 100f).ToString("0.#"));
            if (stat is HeroStat.Atk or HeroStat.Hp) return Loc.Format("talent.value", Name(stat), Mathf.RoundToInt(value));
            return Loc.Format("talent.value", Name(stat), value.ToString("0.##"));
        }
    }
}
