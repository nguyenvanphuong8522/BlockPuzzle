using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    public sealed class HomeData
    {
        public Action OnPlay;    // energy is already paid and the chapter picked
    }

    // First screen: energy (top left), settings (top right), chapter card in the middle (arrows / swipe to change,
    // locked until the previous chapter is survived), Play at the bottom (costs energy).
    public sealed class HomePopup : BasePopup
    {
        [Header("Năng lượng")]
        [SerializeField] TextMeshProUGUI energyText;
        [SerializeField] TextMeshProUGUI energyTimer;
        [SerializeField] TapButton settingsButton;
        [Tooltip("The + on the energy pill: buy an energy pack with gems.")]
        [SerializeField] TapButton buyEnergyButton;

        [Header("Gem")]
        [SerializeField] TextMeshProUGUI gemText;

        [Header("Vàng")]
        [SerializeField] TextMeshProUGUI goldText;

        [Header("Chương")]
        [SerializeField] Image card;
        [SerializeField] TextMeshProUGUI chapterNumber;
        [SerializeField] TextMeshProUGUI chapterName;
        [SerializeField] Image preview;
        [SerializeField] TextMeshProUGUI chapterInfo;
        [SerializeField] TextMeshProUGUI pageText;
        [SerializeField] GameObject lockOverlay;
        [SerializeField] TapButton previousButton;
        [SerializeField] TapButton nextButton;
        [SerializeField] SwipeArea swipe;

        [Header("Chơi")]
        [SerializeField] TapButton playButton;
        [SerializeField] Image playBackground;
        [SerializeField] TextMeshProUGUI playCost;
        [SerializeField] TextMeshProUGUI message;
        [SerializeField] Color playColor = new Color(1f, 0.72f, 0.15f);
        [SerializeField] Color playDisabledColor = new Color(0.45f, 0.45f, 0.5f);
        [SerializeField] float messageTime = 2f;

        [Header("Phần thưởng chương")]
        [Tooltip("Chest above Play: opens the chapter rewards.")]
        [SerializeField] TapButton rewardButton;
        [Tooltip("Red dot on the chest: a reward can be claimed.")]
        [SerializeField] GameObject rewardDot;

        [Header("Tuần tra")]
        [Tooltip("Opens the patrol income (AFK) popup.")]
        [SerializeField] TapButton patrolButton;
        [Tooltip("Red dot on the patrol button: income can be claimed.")]
        [SerializeField] GameObject patrolDot;

        [Header("Người chơi")]
        [Tooltip("Player name at the top left; tapping it opens the rename popup.")]
        [SerializeField] TextMeshProUGUI nameText;
        [SerializeField] TapButton nameButton;
        [SerializeField] TextMeshProUGUI levelText;
        [Tooltip("EXP bar fill (Image type Filled, horizontal).")]
        [SerializeField] Image expFill;
        [SerializeField] TextMeshProUGUI expText;

        [Header("Thanh tab")]
        [Tooltip("Bottom tabs (shop, gear, chapter, locked ones). A locked tab shows the 'coming soon' message.")]
        [SerializeField] HomeTabBar tabBar;
        [Tooltip("Red dot on the Cường hóa tab: a talent can be bought.")]
        [SerializeField] GameObject talentDot;
        [Tooltip("Red dot on the Cửa hàng tab: a free shop offer is ready.")]
        [SerializeField] GameObject shopDot;
        [Tooltip("Red dot on the Trang bị tab: some gear can be merged.")]
        [SerializeField] GameObject gearDot;

        ShopService shop;
        EquipmentService equipment;
        PlayerProfileService profile;
        TalentService talents;
        PatrolService patrol;
        EnergyService energy;
        ChapterRewardService rewards;
        GemService gems;
        GoldService gold;
        HomeSettings settings;
        ChapterService chapters;
        AudioService audio;
        HomeData data;
        int index;
        float refreshTimer, messageTimer;

        [Inject]
        public void Construct(EnergyService energyService, GemService gemService, HomeSettings homeSettings,
            ChapterService chapterService, AudioService audioService, ChapterRewardService rewardService,
            GoldService goldService)
        {
            energy = energyService;
            rewards = rewardService;
            gems = gemService;
            gold = goldService;
            settings = homeSettings;
            chapters = chapterService;
            audio = audioService;
            // Buttons play their own click (TapButton > Sound); only the swipe needs one from here.
            settingsButton.OnPressed = () => Controller.Show<SettingsPopup>();
            previousButton.OnPressed = () => Step(-1);
            nextButton.OnPressed = () => Step(1);
            if (swipe != null)
                swipe.Swiped = direction =>
                {
                    if (Step(direction)) audio.Play(Sfx.Click, 0.6f, 0f, 0f);
                };
            playButton.OnPressed = Play;
            if (buyEnergyButton != null) buyEnergyButton.OnPressed = () => AskBuyEnergy(false);
            if (rewardButton != null) rewardButton.OnPressed = OpenRewards;
            gems.Changed += RefreshEnergy;
            gold.Changed += RefreshEnergy;
            rewards.Changed += RefreshRewardDot;
            Loc.Changed += Refresh;
        }

        // Patrol income (second inject method: keeps Construct as it is).
        [Inject]
        public void ConstructPatrol(PatrolService patrolService)
        {
            patrol = patrolService;
            if (patrolButton != null) patrolButton.OnPressed = () => Controller.Show<PatrolPopup>();
            patrol.Changed += RefreshPatrolDot;
        }

        // Player name / level / EXP (third inject method: keeps Construct as it is).
        [Inject]
        public void ConstructProfile(PlayerProfileService profileService)
        {
            profile = profileService;
            if (nameButton != null) nameButton.OnPressed = () => Controller.Show<RenamePopup>();
            profile.Changed += RefreshProfile;
            Loc.Changed += RefreshProfile;
        }

        void RefreshProfile()
        {
            if (profile == null) return;
            if (nameText != null) nameText.text = profile.DisplayName;
            if (levelText != null) levelText.text = profile.Level.ToString();
            if (expFill != null) expFill.fillAmount = profile.Progress;
            if (expText != null)
                expText.text = profile.IsMaxLevel ? Loc.Get("profile.max_level") : $"{profile.Exp}/{profile.ExpToNext}";
        }

        // Talents (fourth inject method: keeps Construct as it is).
        [Inject]
        public void ConstructTalents(TalentService talentService)
        {
            talents = talentService;
            talents.Changed += RefreshTalentDot;
        }

        void RefreshTalentDot()
        {
            if (talentDot != null && talents != null) talentDot.SetActive(talents.AnyAvailable);
        }

        // Shop (fifth inject method: keeps Construct as it is).
        [Inject]
        public void ConstructShop(ShopService shopService)
        {
            shop = shopService;
            shop.Changed += RefreshShopDot;
        }

        void RefreshShopDot()
        {
            if (shopDot != null && shop != null) shopDot.SetActive(shop.AnyFreeReady);
        }

        // Gear (sixth inject method: keeps Construct as it is).
        [Inject]
        public void ConstructGear(EquipmentService equipmentService)
        {
            equipment = equipmentService;
            equipment.Changed += RefreshGearDot;
        }

        void RefreshGearDot()
        {
            if (gearDot != null && equipment != null) gearDot.SetActive(equipment.AnyMergeable);
        }

        void OnLockedTab() => ShowMessage(Loc.Get("tab.locked"));

        void RefreshPatrolDot()
        {
            if (patrolDot != null && patrol != null) patrolDot.SetActive(patrol.CanClaim);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (patrol != null) patrol.Changed -= RefreshPatrolDot;
            if (talents != null) talents.Changed -= RefreshTalentDot;
            if (shop != null) shop.Changed -= RefreshShopDot;
            if (equipment != null) equipment.Changed -= RefreshGearDot;
            if (profile != null) profile.Changed -= RefreshProfile;
            Loc.Changed -= RefreshProfile;
            Loc.Changed -= Refresh;
            if (gems != null) gems.Changed -= RefreshEnergy;
            if (gold != null) gold.Changed -= RefreshEnergy;
            if (rewards != null) rewards.Changed -= RefreshRewardDot;
        }

        // Opens on the card's chapter when it has something to claim, else on the first chapter that has.
        void OpenRewards()
        {
            var first = rewards.FirstClaimableChapter();
            var chapter = rewards.CanClaimAny(index) || first < 0 ? index : first;
            Controller.Show<ChapterRewardPopup>(new ChapterRewardData { Chapter = chapter });
        }

        void RefreshRewardDot()
        {
            if (rewardDot != null) rewardDot.SetActive(rewards.AnyClaimable);
        }

        protected override void OnShow(object d)
        {
            data = d as HomeData;
            index = chapters.SelectedIndex;
            message.text = "";
            Refresh();
            RefreshRewardDot();
            patrol?.Reload();
            RefreshPatrolDot();
            RefreshTalentDot();
            RefreshShopDot();
            RefreshGearDot();
            RefreshProfile();
            if (tabBar != null)
            {
                tabBar.LockedTapped -= OnLockedTab;
                tabBar.LockedTapped += OnLockedTab;
            }
            tutorial?.Signal(TutorialSignals.HomeShown);
        }

        // First-time tutorials: the Play button and the tabs can be pointed at; Home being shown can start one.
        TutorialService tutorial;

        [Inject]
        public void ConstructTutorial(TutorialService tutorialService)
        {
            tutorial = tutorialService;
            TutorialTarget.Mark(playButton.gameObject, TutorialTargets.HomePlay);
            if (tabBar != null) tabBar.MarkTutorialTargets();
        }

        void Update()
        {
            if (!IsShown) return;
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = 0.25f;
                RefreshEnergy();
                RefreshPatrolDot();
                RefreshTalentDot(); // gold / level change it too
                RefreshShopDot();   // the free offer's cooldown ends with time
                RefreshGearDot();
            }
            if (messageTimer > 0f)
            {
                messageTimer -= Time.unscaledDeltaTime;
                var c = message.color;
                c.a = Mathf.Clamp01(messageTimer / 0.4f);
                message.color = c;
            }
        }

        // False = already at the first / last chapter.
        bool Step(int direction)
        {
            var next = Mathf.Clamp(index + direction, 0, Mathf.Max(0, chapters.Count - 1));
            if (next == index) return false;
            index = next;
            Refresh();
            return true;
        }

        void Play()
        {
            if (!chapters.IsUnlocked(index))
            {
                ShowMessage(Loc.Get("home.locked"));
                return;
            }
            if (!energy.TryConsume(chapters.CostOf(index)))
            {
                AskBuyEnergy(true);
                return;
            }
            chapters.Select(index);
            data?.OnPlay?.Invoke();
        }

        // Energy pack for gems, after a Yes / No question. outOfEnergy = asked because Play had too little energy.
        void AskBuyEnergy(bool outOfEnergy)
        {
            var price = settings.EnergyPackGems;
            var amount = settings.EnergyPackAmount;
            if (!gems.CanPay(price))
            {
                ShowMessage(outOfEnergy ? Loc.Get("home.no_energy") + " - " + Loc.Get("home.no_gems") : Loc.Get("home.no_gems"));
                return;
            }
            var question = Loc.Format("home.buy_energy", amount, price);
            Controller.Show<ConfirmPopup>(new ConfirmData
            {
                Message = outOfEnergy ? Loc.Get("home.no_energy") + "\n" + question : question,
                OnYes = () =>
                {
                    if (!gems.TryBuyEnergy(energy))
                    {
                        ShowMessage(Loc.Get("home.no_gems"));
                        return;
                    }
                    ShowMessage(Loc.Format("home.bought_energy", amount));
                    RefreshEnergy();
                }
            });
        }

        void ShowMessage(string text)
        {
            message.text = text;
            messageTimer = messageTime;
            audio.Play(Sfx.Click, 0.5f, 0f, 0f);
        }

        void Refresh()
        {
            if (chapters == null) return;
            var c = chapters.Get(index);
            var open = chapters.IsUnlocked(index);
            card.color = c.CardColor;
            chapterNumber.text = Loc.Format("home.chapter", index + 1);
            chapterName.text = c.DisplayName;
            preview.sprite = c.Preview;
            preview.enabled = c.Preview != null;
            preview.color = open ? Color.white : new Color(0.15f, 0.15f, 0.2f, 1f);
            preview.preserveAspect = true;
            lockOverlay.SetActive(!open);
            var best = chapters.BestSeconds(index);
            chapterInfo.text = !open ? Loc.Get("home.locked")
                : chapters.IsCleared(index) ? Loc.Get("home.cleared") + (best > 0f ? "\n" + Loc.Format("home.best", Clock(best)) : "")
                : best > 0f ? Loc.Format("home.best", Clock(best)) : Loc.Get("home.best_none");
            pageText.text = $"{index + 1} / {Mathf.Max(1, chapters.Count)}";
            previousButton.gameObject.SetActive(index > 0);
            nextButton.gameObject.SetActive(index < chapters.Count - 1);
            playCost.text = chapters.CostOf(index).ToString();
            RefreshEnergy();
        }

        void RefreshEnergy()
        {
            var now = energy.Current;
            energyText.text = $"{now}/{energy.Max}";
            if (gemText != null) gemText.text = gems.Current.ToString();
            if (goldText != null) goldText.text = gold.Current.ToString();
            energyTimer.text = now >= energy.Max ? Loc.Get("home.energy_full") : Loc.Format("home.energy_next", Clock(energy.SecondsToNext));
            var canPlay = chapters.IsUnlocked(index) && now >= chapters.CostOf(index);
            playBackground.color = canPlay ? playColor : playDisabledColor;
        }

        static string Clock(float seconds)
        {
            var s = Mathf.CeilToInt(seconds);
            return $"{s / 60:00}:{s % 60:00}";
        }
    }
}
