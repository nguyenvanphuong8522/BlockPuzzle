using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    // Patrol income (Home, patrol button): a beach banner with the hero walking, time patrolled, rates per hour of the
    // highest chapter, what piled up (a grid of reward cells), and Claim (locked with a countdown until
    // PatrolService.MinClaimSeconds have passed), and Quick Patrol (a few hours of income at once, free or for gems).
    // The X button or a tap outside the panel closes it. See PatrolService.
    // Layout: menu "Survivor/Rebuild patrol popup" (HomeUiBuilder.BuildPatrol).
    public sealed class PatrolPopup : BasePopup
    {
        [Tooltip("The time patrolled, \"03:56:17\".")]
        [SerializeField] TextMeshProUGUI timeText;
        [Tooltip("Optional: \"Hourly income (Chapter 2)\".")]
        [SerializeField] TextMeshProUGUI rateTitle;
        [Tooltip("Rates per hour: icon + \"156 / h\".")]
        [SerializeField] RewardListView rates;
        [Tooltip("What a claim gives now.")]
        [SerializeField] RewardListView pending;
        [Tooltip("Shown instead of the pending list while it is empty.")]
        [SerializeField] TextMeshProUGUI emptyText;
        [SerializeField] TextMeshProUGUI maxText;
        [SerializeField] TapButton claimButton;
        [SerializeField] Image claimBackground;
        [SerializeField] TextMeshProUGUI claimLabel;
        [Tooltip("Optional red dot on Claim, shown while it can be claimed.")]
        [SerializeField] GameObject claimDot;
        [Tooltip("Optional Quick Patrol button, its picture and the line under its label (free / gem cost / uses left).")]
        [SerializeField] TapButton quickButton;
        [SerializeField] Image quickBackground;
        [SerializeField] TextMeshProUGUI quickCostText;
        [Tooltip("Gem icon shown before the cost while Quick Patrol is paid.")]
        [SerializeField] GameObject quickGemIcon;
        [Tooltip("Closes the popup: a Close button, or the dim area around the panel.")]
        [SerializeField] TapButton closeButton;
        [Tooltip("Optional second way to close (e.g. the dim area around the panel).")]
        [SerializeField] TapButton closeArea;

        [Header("Look")]
        [Tooltip("Claim button tint when it can be claimed (white = the button picture as drawn).")]
        [SerializeField] Color claimColor = new Color(0.37f, 0.67f, 0.41f);
        [Tooltip("Claim button tint while locked.")]
        [SerializeField] Color waitColor = new Color(0.42f, 0.45f, 0.53f);
        [Tooltip("Colour of the time patrolled.")]
        [SerializeField] Color timeColor = Color.white;
        [Tooltip("Colour of the time patrolled once the limit is reached.")]
        [SerializeField] Color fullColor = new Color(1f, 0.55f, 0.35f);
        [Tooltip("Text under each pending reward: \"x{0}\" or just \"{0}\".")]
        [SerializeField] bool pendingWithX = true;

        PatrolService patrol;
        AudioService audio;
        float refreshTimer;

        [Inject]
        public void Construct(PatrolService patrolService, AudioService audioService)
        {
            patrol = patrolService;
            audio = audioService;
            claimButton.OnPressed = Claim;
            closeButton.OnPressed = Close;
            if (closeArea != null) closeArea.OnPressed = Close;
            if (quickButton != null) quickButton.OnPressed = Quick;
            Loc.Changed += Refresh;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Loc.Changed -= Refresh;
        }

        protected override void OnShow(object d)
        {
            patrol.Reload();
            Refresh();
        }

        void Update()
        {
            if (!IsShown) return;
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.25f;
            Refresh();
        }

        void Refresh()
        {
            if (patrol == null) return;
            var seconds = patrol.Seconds;
            timeText.text = Clock(seconds);
            timeText.color = patrol.IsFull ? fullColor : timeColor;
            if (rateTitle != null) rateTitle.text = Loc.Format("patrol.rate_title", patrol.RateChapter + 1);
            rates.Set(patrol.Rates(), amount => Loc.Format("patrol.rate", amount));
            var items = patrol.Pending();
            if (pendingWithX) pending.Set(items);
            else pending.Set(items, amount => amount.ToString());
            if (emptyText != null) emptyText.gameObject.SetActive(items.Count == 0);
            maxText.text = Loc.Format("patrol.max", Hours(patrol.MaxSeconds));

            var wait = patrol.SecondsToClaim;
            var canClaim = patrol.CanClaim;
            claimButton.Interactable = canClaim;
            claimBackground.color = canClaim ? claimColor : waitColor;
            claimLabel.text = canClaim ? Loc.Get("reward.claim")
                : wait > 0f ? Duration(wait)
                : Loc.Get("patrol.nothing");
            claimLabel.alpha = canClaim ? 1f : 0.85f;
            if (claimDot != null) claimDot.SetActive(canClaim);
            RefreshQuick();
        }

        void RefreshQuick()
        {
            if (quickButton == null) return;
            var left = patrol.QuickLeft;
            var cost = patrol.QuickCost;
            quickButton.Interactable = patrol.CanQuick;
            if (quickBackground != null) quickBackground.color = patrol.CanQuick ? claimColor : waitColor;
            if (quickGemIcon != null) quickGemIcon.SetActive(left > 0 && cost > 0);
            if (quickCostText != null)
                quickCostText.text = left <= 0 ? Loc.Get("patrol.quick_none")
                    : cost > 0 ? Loc.Format("patrol.quick_cost", cost, left, patrol.QuickPerDay)
                    : Loc.Format("patrol.quick_free", left, patrol.QuickPerDay);
        }

        void Quick()
        {
            if (!patrol.QuickPatrol()) return;
            audio.Play(Sfx.Chest, 1f, 0f, 0f);
            Refresh();
        }

        void Claim()
        {
            if (!patrol.Claim()) return;
            audio.Play(Sfx.Chest, 1f, 0f, 0f);
            Refresh();
        }

        // "03:56:17" (hours can go past 24 only if the limit allows it).
        static string Clock(float seconds)
        {
            var s = Mathf.FloorToInt(seconds);
            return $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
        }

        // Under an hour "08 phút 04" (min + sec), else "05 giờ 12 phút" (h + min).
        public static string Duration(float seconds)
        {
            var s = Mathf.FloorToInt(seconds);
            return s < 3600
                ? Loc.Format("patrol.time_ms", (s / 60).ToString("00"), (s % 60).ToString("00"))
                : Loc.Format("patrol.time_hm", (s / 3600).ToString("00"), (s / 60 % 60).ToString("00"));
        }

        static string Hours(float seconds)
        {
            var h = seconds / 3600f;
            return Mathf.Approximately(h, Mathf.Round(h)) ? Mathf.RoundToInt(h).ToString() : h.ToString("0.#");
        }
    }
}
