using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // One card of Home > Thử thách (a Boss Rush): picture, name, rule line, record / attempts, Play with its energy
    // cost, lock cover. Filled by ChallengePage.
    public sealed class ChallengeCardView : MonoBehaviour
    {
        public Image Background;
        public Image Preview;
        public TextMeshProUGUI Name;
        public TextMeshProUGUI Desc;
        public TextMeshProUGUI Info;
        public TapButton PlayButton;
        public Image PlayBackground;
        public TextMeshProUGUI PlayCost;
        [Tooltip("Shown while the challenge is locked.")]
        public GameObject Lock;
        public TextMeshProUGUI LockText;
        public RewardListView Rewards;
    }
}
