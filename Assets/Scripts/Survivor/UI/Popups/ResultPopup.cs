using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Survivor
{
    public sealed class ResultData
    {
        public bool Survived;
        public float Seconds;
        public int Kills;
        public int Level;
        public List<RewardItem> Rewards;   // already given (end-of-run reward)
        public Action OnRestart;
        public string Note;                // extra line under the stats (challenge: bosses beaten, new record)
    }

    // End-of-run screen.
    public sealed class ResultPopup : BasePopup
    {
        [SerializeField] TextMeshProUGUI title;
        [Tooltip("Its Sprite Asset must be Art/TextSprites/ui_skull (the kill counter icon).")]
        [SerializeField] TextMeshProUGUI stats;
        [SerializeField] TapButton restartButton;
        [Tooltip("End-of-run rewards: the label above and the icons. Hidden when there is none.")]
        [SerializeField] GameObject rewardsBlock;
        [SerializeField] RewardListView rewardList;
        // Texts: Localization.csv (result.*).
        const string KillsSprite = "<sprite name=\"ui_skull\">";
        [SerializeField] Color survivedColor = new Color(1f, 0.85f, 0.3f);
        [SerializeField] Color defeatedColor = new Color(0.84f, 0.44f, 0.44f);

        protected override void OnShow(object data)
        {
            var d = (ResultData)data;
            title.text = Loc.Get(d.Survived ? "result.survived" : "result.defeated");
            title.color = d.Survived ? survivedColor : defeatedColor;
            var s = Mathf.FloorToInt(d.Seconds);
            // Kills: the skull from the text's Sprite Asset (Art/TextSprites/ui_skull) + the number, no label.
            stats.text = Loc.Format("result.stats", $"{s / 60:00}:{s % 60:00}", KillsSprite + " " + d.Kills, d.Level) +
                         (string.IsNullOrEmpty(d.Note) ? "" : "\n" + d.Note);
            restartButton.OnPressed = d.OnRestart;
            var hasRewards = d.Rewards != null && d.Rewards.Count > 0;
            if (rewardsBlock != null) rewardsBlock.SetActive(hasRewards);
            if (rewardList != null && hasRewards) rewardList.Set(d.Rewards);
        }
    }
}
