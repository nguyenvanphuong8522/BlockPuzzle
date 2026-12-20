using System;
using UnityEngine;

namespace Survivor
{
    // One line of what an enemy drops when it dies: its `Rewards` list in <Id>_Stats.asset (normal enemies:
    // Resources/Enemies/<Id>, bosses: Resources/Bosses/<Id>). Every line is rolled on its own, so one death can drop
    // several things. Sizes, glow and magnet rules shared by all drops stay in EnemyDropSettings.asset.
    [Serializable]
    public sealed class DropReward
    {
        public RewardType Type = RewardType.Gem;
        [Tooltip("Chance in percent: 100 = always, 80 = 8 times out of 10, 0.15 = very rare.")]
        [Range(0f, 100f)] public float ChancePercent = 100f;
        [Tooltip("Gem: experience inside the gem. Other rewards: how many drop.")]
        [Min(1)] public int Amount = 1;

        // Used while a type has no lines at all: normal enemies = gem (its xp, 100%), magnet 0.15%, heal 0.4%;
        // bosses = chest + a big gem.
        public static DropReward[] Defaults(bool isBoss, int xp) => isBoss
            ? new[]
            {
                new DropReward { Type = RewardType.Chest, ChancePercent = 100f, Amount = 1 },
                new DropReward { Type = RewardType.Gem, ChancePercent = 100f, Amount = xp },
            }
            : new[]
            {
                new DropReward { Type = RewardType.Gem, ChancePercent = 100f, Amount = xp },
                new DropReward { Type = RewardType.Magnet, ChancePercent = 0.15f, Amount = 1 },
                new DropReward { Type = RewardType.Heal, ChancePercent = 0.4f, Amount = 1 },
            };
    }
}
