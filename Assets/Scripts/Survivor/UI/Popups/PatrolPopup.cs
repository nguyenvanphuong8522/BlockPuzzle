using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    // Patrol income (Home, patrol button): time patrolled, rates per hour of the highest chapter, what piled up, and
    // Claim (locked with a countdown until PatrolService.MinClaimSeconds have passed). See PatrolService.
    public sealed class PatrolPopup : BasePopup
    {
        [SerializeField] TextMeshProUGUI timeText;
        [Tooltip("\"Hourly income (Chapter 2)\".")]
        [SerializeField] TextMeshProUGUI rateTitle;
        [Tooltip("Rates per hour: icon + \"6600/h\".")]
        [SerializeField] RewardListView rates;
        [Tooltip("What a claim gives now.")]
        [SerializeField] RewardListView pending;
        [Tooltip("Shown instead of the pending list while it is empty.")]
        [SerializeField] TextMeshProUGUI emptyText;
        [SerializeField] TextMeshProUGUI maxText;
        [SerializeField] TapButton claimButton;
        [SerializeField] Image claimBackground;
        [SerializeField] TextMeshProUGUI claimLabel;
        [SerializeField] TapButton closeButton;

        [Header("Look")]
        [SerializeField] Color claimColor = new Color(0.3f, 0.75f, 0.35f);
        [SerializeField] Color waitColor = new Color(0.35f, 0.38f, 0.45f);
        [SerializeField] Color fullColor = new Color(1f, 0.55f, 0.35f);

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
            timeText.text = Loc.Format("patrol.time", Duration(seconds));
            timeText.color = patrol.IsFull ? fullColor : Color.white;
            rateTitle.text = Loc.Format("patrol.rate_title", patrol.RateChapter + 1);
            rates.Set(patrol.Rates(), amount => Loc.Format("patrol.rate", amount));
            var items = patrol.Pending();
            pending.Set(items);
            if (emptyText != null) emptyText.gameObject.SetActive(items.Count == 0);
            maxText.text = Loc.Format("patrol.max", Hours(patrol.MaxSeconds));

            var wait = patrol.SecondsToClaim;
            var canClaim = patrol.CanClaim;
            claimButton.Interactable = canClaim;
            claimBackground.color = canClaim ? claimColor : waitColor;
            claimLabel.text = canClaim ? Loc.Get("reward.claim")
                : wait > 0f ? Duration(wait)
                : Loc.Get("patrol.nothing");
            claimLabel.alpha = canClaim ? 1f : 0.8f;
        }

        void Claim()
        {
            if (!patrol.Claim()) return;
            audio.Play(Sfx.Chest, 1f, 0f, 0f);
            Refresh();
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
