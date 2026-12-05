using System;
using UnityEngine;

namespace Survivor
{
    // Chapter milestone rewards (ChapterData.Milestones): which are reached / claimed, and claiming them (gives gems /
    // gold / energy). Claimed ones are kept in the player's save (ChapterSave.ClaimedRewards: "t180" / "clear").
    public sealed class ChapterRewardService
    {
        readonly ChapterService chapters;
        readonly RewardService rewards;
        readonly SaveService save;

        public event Action Changed;

        public ChapterRewardService(ChapterService chapters, RewardService rewards, SaveService save)
        {
            this.chapters = chapters;
            this.rewards = rewards;
            this.save = save;
        }

        public ChapterMilestone[] MilestonesOf(int chapter) =>
            chapters.Get(chapter).Milestones ?? Array.Empty<ChapterMilestone>();

        ChapterMilestone At(int chapter, int index)
        {
            var list = MilestonesOf(chapter);
            return index >= 0 && index < list.Length ? list[index] : null;
        }

        public bool IsReached(int chapter, int index)
        {
            var m = At(chapter, index);
            if (m == null || !chapters.IsUnlocked(chapter)) return false;
            return m.Goal == MilestoneGoal.ClearChapter
                ? chapters.IsCleared(chapter)
                : chapters.IsCleared(chapter) || chapters.BestSeconds(chapter) >= m.Seconds - 0.01f;
        }

        public bool IsClaimed(int chapter, int index)
        {
            var m = At(chapter, index);
            return m != null && (chapters.Find(chapter)?.ClaimedRewards.Contains(MilestoneId(m)) ?? false);
        }

        public bool CanClaim(int chapter, int index) => IsReached(chapter, index) && !IsClaimed(chapter, index);

        public bool CanClaimAny(int chapter)
        {
            var count = MilestonesOf(chapter).Length;
            for (var i = 0; i < count; i++)
                if (CanClaim(chapter, i)) return true;
            return false;
        }

        // Red dot on the chest: something to claim in any chapter.
        public bool AnyClaimable
        {
            get
            {
                for (var c = 0; c < chapters.Count; c++)
                    if (CanClaimAny(c)) return true;
                return false;
            }
        }

        // First chapter with something to claim, else -1.
        public int FirstClaimableChapter()
        {
            for (var c = 0; c < chapters.Count; c++)
                if (CanClaimAny(c)) return c;
            return -1;
        }

        // Gives the milestone's rewards once. False = not reached or already claimed.
        public bool Claim(int chapter, int index)
        {
            if (!CanClaim(chapter, index)) return false;
            var m = At(chapter, index);
            chapters.Progress(chapter).ClaimedRewards.Add(MilestoneId(m));
            save.Commit();
            rewards.Grant(m.Rewards, "chapter_reward");
            Changed?.Invoke();
            return true;
        }

        // Debug: every milestone can be claimed again.
        public void ResetClaims()
        {
            for (var c = 0; c < chapters.Count; c++)
                chapters.Find(c)?.ClaimedRewards.Clear();
            save.Commit();
            Changed?.Invoke();
        }

        // Saved id of a milestone: "clear", or "t" + its seconds ("t180"). Never change it once released.
        public static string MilestoneId(ChapterMilestone m) =>
            m.Goal == MilestoneGoal.ClearChapter ? "clear" : "t" + Mathf.RoundToInt(m.Seconds);
    }
}
