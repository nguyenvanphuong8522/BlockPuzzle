using System;
using UnityEngine;

namespace Survivor
{
    // What a reward gives (chapter milestones, end of run). Add a kind here + its case in RewardService.Grant and its
    // icon in RewardListView to give something new. Values are saved in assets: only add at the end.
    public enum RewardKind
    {
        [InspectorName("Gem")] Gem,
        [InspectorName("Năng lượng")] Energy,
        [InspectorName("Vàng")] Gold,
        [InspectorName("Kinh nghiệm (cấp người chơi)")] Exp,
        [InspectorName("Trang bị ngẫu nhiên (thường)")] Equipment, // Amount = how many random Common pieces
    }

    [Serializable]
    public sealed class RewardItem
    {
        public RewardKind Kind = RewardKind.Gem;
        [Min(1)] public int Amount = 10;

        public RewardItem() { }

        public RewardItem(RewardKind kind, int amount)
        {
            Kind = kind;
            Amount = amount;
        }
    }

    // End-of-run reward step (ChapterData.RunRewards): every step whose minute the run reached is given, won or lost.
    [Serializable]
    public sealed class RunRewardTier
    {
        [Tooltip("Minutes the run must last (game time, the clock stops during boss fights). 0 = every run.")]
        [Min(0f)] public float Minutes;
        public RewardItem[] Rewards = { new RewardItem(RewardKind.Gold, 20) };

        public float Seconds => Minutes * 60f;
    }

    public enum MilestoneGoal
    {
        [InspectorName("Sống sót X phút")] SurviveMinutes,
        [InspectorName("Qua ải (vượt qua chương)")] ClearChapter,
    }

    // One reward of a chapter (ChapterData.Milestones): reached when the best run of that chapter lasted Minutes
    // (game time, the clock stops during boss fights), or when the chapter is cleared. Claimed once, on the Home
    // screen (chest button above Play). The claimed flag is saved by goal + minutes, so changing the rewards keeps
    // it, but changing the minutes makes it a new milestone.
    [Serializable]
    public sealed class ChapterMilestone
    {
        public MilestoneGoal Goal = MilestoneGoal.SurviveMinutes;
        [Tooltip("Survive X minutes: the minute to reach (0.5 = 30 seconds). Ignored by 'clear'.")]
        [Min(0.1f)] public float Minutes = 3f;
        public RewardItem[] Rewards = { new RewardItem() };

        public float Seconds => Minutes * 60f;
    }
}
