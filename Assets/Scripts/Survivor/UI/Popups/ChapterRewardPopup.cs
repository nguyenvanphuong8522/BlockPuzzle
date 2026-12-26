using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    public sealed class ChapterRewardData
    {
        public int Chapter;   // chapter shown first
    }

    // Chapter rewards (Home, chest above Play): one row per milestone of the shown chapter (ChapterData.Milestones)
    // with its goal, progress, rewards and a Claim button. Arrows switch chapters; a red dot on an arrow = something
    // to claim that way.
    public sealed class ChapterRewardPopup : BasePopup
    {
        [SerializeField] TextMeshProUGUI chapterLabel;
        [SerializeField] TapButton previousButton;
        [SerializeField] TapButton nextButton;
        [SerializeField] GameObject previousDot;
        [SerializeField] GameObject nextDot;
        [Tooltip("Content of the scroll view: rows are added here.")]
        [SerializeField] RectTransform rowContainer;
        [Tooltip("Inactive row copied once per milestone.")]
        [SerializeField] ChapterRewardRow rowTemplate;
        [SerializeField] ScrollRect scroll;
        [SerializeField] TapButton closeButton;

        [Header("Look")]
        [SerializeField] Color claimColor = new Color(0.32f, 0.59f, 0.35f);
        [SerializeField] Color claimedColor = new Color(0.35f, 0.38f, 0.45f);
        [SerializeField] Color lockedColor = new Color(0.25f, 0.27f, 0.33f);

        readonly List<ChapterRewardRow> rows = new List<ChapterRewardRow>();
        ChapterRewardService rewards;
        ChapterService chapters;
        AudioService audio;
        int chapter;

        [Inject]
        public void Construct(ChapterRewardService rewardService, ChapterService chapterService, AudioService audioService)
        {
            rewards = rewardService;
            chapters = chapterService;
            audio = audioService;
            previousButton.OnPressed = () => Step(-1);
            nextButton.OnPressed = () => Step(1);
            closeButton.OnPressed = Close;
            rowTemplate.gameObject.SetActive(false);
            Loc.Changed += Refresh;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Loc.Changed -= Refresh;
        }

        protected override void OnShow(object d)
        {
            chapter = Mathf.Clamp(d is ChapterRewardData data ? data.Chapter : chapters.SelectedIndex, 0,
                Mathf.Max(0, chapters.Count - 1));
            Refresh();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        void Step(int direction)
        {
            var next = Mathf.Clamp(chapter + direction, 0, Mathf.Max(0, chapters.Count - 1));
            if (next == chapter) return;
            chapter = next;
            Refresh();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        void Refresh()
        {
            if (rewards == null) return;
            var data = chapters.Get(chapter);
            chapterLabel.text = Loc.Format("home.chapter", chapter + 1) + " - " + data.DisplayName;
            previousButton.gameObject.SetActive(chapter > 0);
            nextButton.gameObject.SetActive(chapter < chapters.Count - 1);
            if (previousDot != null) previousDot.SetActive(AnyClaimable(0, chapter));
            if (nextDot != null) nextDot.SetActive(AnyClaimable(chapter + 1, chapters.Count));

            var milestones = rewards.MilestonesOf(chapter);
            while (rows.Count < milestones.Length)
            {
                var row = Instantiate(rowTemplate, rowContainer);
                var index = rows.Count;
                row.ClaimButton.OnPressed = () => Claim(index);
                rows.Add(row);
            }
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.gameObject.SetActive(i < milestones.Length);
                if (i < milestones.Length) Fill(row, milestones[i], i);
            }
        }

        bool AnyClaimable(int from, int to)
        {
            for (var c = from; c < to; c++)
                if (rewards.CanClaimAny(c)) return true;
            return false;
        }

        void Fill(ChapterRewardRow row, ChapterMilestone m, int index)
        {
            var clear = m.Goal == MilestoneGoal.ClearChapter;
            row.Goal.text = clear ? Loc.Get("reward.goal_clear") : Loc.Format("reward.goal_minutes", Minutes(m.Minutes));
            var reached = rewards.IsReached(chapter, index);
            var claimed = rewards.IsClaimed(chapter, index);
            if (clear)
                row.Progress.text = chapters.IsCleared(chapter) ? Loc.Get("home.cleared") : Loc.Get("reward.not_cleared");
            else
            {
                var best = chapters.IsCleared(chapter) ? m.Seconds : Mathf.Min(chapters.BestSeconds(chapter), m.Seconds);
                row.Progress.text = $"{Clock(best)} / {Clock(m.Seconds)}";
            }

            row.Rewards.Set(m.Rewards);
            var canClaim = reached && !claimed;
            row.ClaimButton.Interactable = canClaim;
            row.ClaimBackground.color = canClaim ? claimColor : claimed ? claimedColor : lockedColor;
            row.ClaimLabel.text = Loc.Get(canClaim ? "reward.claim" : claimed ? "reward.claimed" : "reward.locked");
            row.ClaimLabel.alpha = canClaim ? 1f : 0.7f;
        }

        void Claim(int index)
        {
            if (!rewards.Claim(chapter, index)) return;
            audio.Play(Sfx.Chest, 1f, 0f, 0f);
            Refresh();
        }

        // 3 -> "3", 2.5 -> "2:30".
        static string Minutes(float minutes)
        {
            var seconds = Mathf.RoundToInt(minutes * 60f);
            return seconds % 60 == 0 ? (seconds / 60).ToString() : $"{seconds / 60}:{seconds % 60:00}";
        }

        static string Clock(float seconds)
        {
            var s = Mathf.FloorToInt(seconds);
            return $"{s / 60:00}:{s % 60:00}";
        }
    }
}
