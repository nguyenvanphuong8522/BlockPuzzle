using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VContainer;

namespace Survivor
{
    // Home > Thử thách: one card per Boss Rush (ChallengeSettings), copied from the template at runtime. Play pays
    // energy + one of today's attempts (ChallengeService.TryBegin), then loads the run scene like the chapter Play.
    public sealed class ChallengePage : MonoBehaviour
    {
        [SerializeField] RectTransform list;
        [SerializeField] ChallengeCardView template;
        [Tooltip("Short line at the bottom (no energy, no attempts left...). Fades out.")]
        [SerializeField] TextMeshProUGUI message;
        [SerializeField, Min(0.1f)] float messageTime = 2f;
        [SerializeField] Color playColor = new Color(1f, 0.72f, 0.15f);
        [SerializeField] Color playDisabledColor = new Color(0.45f, 0.45f, 0.5f);

        ChallengeService challenges;
        EnergyService energy;
        HomeSettings home;
        readonly List<ChallengeCardView> cards = new List<ChallengeCardView>();
        float refreshTimer, messageTimer;
        bool starting;

        [Inject]
        public void Construct(ChallengeService challengeService, EnergyService energyService, HomeSettings homeSettings)
        {
            challenges = challengeService;
            energy = energyService;
            home = homeSettings;
            challenges.Changed += Refresh;
            Loc.Changed += Refresh;
        }

        void OnEnable()
        {
            if (challenges == null) return;
            Build();
            Refresh();
            if (message != null) message.text = "";
        }

        void OnDestroy()
        {
            if (challenges != null) challenges.Changed -= Refresh;
            Loc.Changed -= Refresh;
        }

        void Update()
        {
            if (challenges == null) return;
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 0.5f;
                Refresh(); // energy refills, the day changes
            }
            if (messageTimer > 0f && message != null)
            {
                messageTimer -= Time.unscaledDeltaTime;
                var c = message.color;
                c.a = Mathf.Clamp01(messageTimer / 0.4f);
                message.color = c;
            }
        }

        void Build()
        {
            template.gameObject.SetActive(false);
            while (cards.Count < challenges.Count)
            {
                var card = Instantiate(template, list);
                var index = cards.Count;
                card.PlayButton.OnPressed = () => Play(index);
                cards.Add(card);
            }
        }

        void Refresh()
        {
            if (challenges == null || cards.Count == 0) return;
            for (var i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var c = challenges.Get(i);
                card.gameObject.SetActive(c != null);
                if (c == null) continue;
                var open = challenges.IsUnlocked(i);
                var left = challenges.AttemptsLeft(i);
                var save = challenges.Find(i);
                card.Background.color = c.CardColor;
                card.Preview.sprite = c.Preview;
                card.Preview.enabled = c.Preview != null;
                card.Preview.color = open ? Color.white : new Color(0.15f, 0.15f, 0.2f, 1f);
                card.Name.text = c.DisplayName;
                card.Desc.text = Loc.Format(c.DescKey, c.BossCount);
                var best = save != null && save.BestClearSeconds > 0f
                    ? Loc.Format("challenge.best_time", Clock(save.BestClearSeconds))
                    : Loc.Format("challenge.best_bosses", save != null ? save.BestBosses : 0, c.BossCount);
                var attempts = left == int.MaxValue ? "" : "\n" + Loc.Format("challenge.attempts", left, c.DailyAttempts);
                card.Info.text = best + attempts;
                card.Lock.SetActive(!open);
                if (!open)
                    card.LockText.text = Loc.Format("challenge.locked", c.UnlockAfterChapter + 1);
                card.PlayCost.text = challenges.CostOf(i).ToString();
                var canPlay = open && left > 0 && energy.Current >= challenges.CostOf(i);
                card.PlayBackground.color = canPlay ? playColor : playDisabledColor;
                if (card.Rewards != null)
                {
                    var p = challenges.Find(i);
                    card.Rewards.Set(p != null && p.FirstClearClaimed ? c.ClearRewards : c.FirstClearRewards);
                }
            }
        }

        void Play(int index)
        {
            if (starting) return;
            switch (challenges.TryBegin(index))
            {
                case ChallengeService.StartResult.Locked:
                    ShowMessage(Loc.Format("challenge.locked", challenges.Get(index).UnlockAfterChapter + 1));
                    return;
                case ChallengeService.StartResult.NoAttempts:
                    ShowMessage(Loc.Get("challenge.no_attempts"));
                    return;
                case ChallengeService.StartResult.NoEnergy:
                    ShowMessage(Loc.Get("home.no_energy"));
                    return;
            }
            starting = true;
            ScreenFader.Get(home.TransitionColor).Cover(home.TransitionCover, () => SceneFlow.LoadGame(home));
        }

        void ShowMessage(string text)
        {
            if (message == null) return;
            message.text = text;
            messageTimer = messageTime;
        }

        static string Clock(float seconds)
        {
            var s = Mathf.CeilToInt(seconds);
            return $"{s / 60:00}:{s % 60:00}";
        }
    }
}
