using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // One milestone row of ChapterRewardPopup: goal, progress, rewards and the Claim button.
    public sealed class ChapterRewardRow : MonoBehaviour
    {
        public TextMeshProUGUI Goal;
        public TextMeshProUGUI Progress;
        public RewardListView Rewards;
        public TapButton ClaimButton;
        public Image ClaimBackground;
        public TextMeshProUGUI ClaimLabel;
    }
}
