using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    public sealed class PauseData
    {
        public Action OnResume;
        public Action OnQuit;     // back to the Home screen (asks first)
        public IReadOnlyList<OwnedPick> OwnedCompanions; // picked so far, shown on the two boards
        public IReadOnlyList<OwnedPick> OwnedItems;
        public float Hp, MaxHp, Seconds;
        public int Kills;
    }

    // Pause menu: hero HP / kills / time, two boards with the companions and items picked so far, and the buttons
    // Continue, DPS table, Home (after a confirmation) and Sound. Sound opens the options panel over it: music /
    // sound-effect volume and companion visibility. The language is only changed on the Home screen (Settings).
    // Made by the menu "Survivor/Build Pause Menu". Gamepad / arrows: any direction walks the buttons, Submit presses;
    // in the options up / down picks a row, left / right moves a slider.
    public sealed class PausePopup : BasePopup
    {
        [Header("Menu")]
        [SerializeField] GameObject menu;
        [SerializeField] TextMeshProUGUI hpText;
        [SerializeField] TextMeshProUGUI killsText;
        [SerializeField] TextMeshProUGUI timeText;
        [SerializeField] OwnedTrayView companionBoard;
        [SerializeField] OwnedTrayView itemBoard;
        [SerializeField] TapButton continueButton;
        [Tooltip("Opens the DPS table (damage per second and total damage of each companion).")]
        [SerializeField] TapButton dpsButton;
        [Tooltip("Home: back to the Home screen after a Yes / No question.")]
        [SerializeField] TapButton quitButton;
        [Tooltip("Opens the options panel (volumes, companion visibility).")]
        [SerializeField] TapButton soundButton;
        [Tooltip("Buttons of the menu in gamepad order. Each needs an Outline (the highlight).")]
        [SerializeField] Outline[] menuRows;

        [Header("Options")]
        [SerializeField] GameObject options;
        [SerializeField] Slider musicSlider;
        [SerializeField] TextMeshProUGUI musicPercent;
        [SerializeField] Slider sfxSlider;
        [SerializeField] TextMeshProUGUI sfxPercent;
        [Tooltip("How solid the companions look (lower = see-through). Optional row.")]
        [SerializeField] Slider companionSlider;
        [SerializeField] TextMeshProUGUI companionPercent;
        [Tooltip("Back arrow in the bottom left corner of the options: back to the menu.")]
        [SerializeField] TapButton backButton;
        [Tooltip("Rows of the options in navigation order (top to bottom). Each needs an Outline (the highlight). A row " +
                 "with a Slider inside moves it with left / right; a row with a TapButton is pressed with Submit.")]
        [SerializeField] Outline[] rows;
        [SerializeField] float sliderStep = 0.1f;

        AudioService audio;
        PauseData data;
        int selected;

        bool OptionsOpen => options.activeSelf;
        Outline[] Rows => OptionsOpen ? rows : menuRows;

        [Inject]
        public void Construct(AudioService audioService)
        {
            audio = audioService;
            musicSlider.onValueChanged.AddListener(v =>
            {
                audio.MusicVolume = v;
                musicPercent.text = Percent(v);
            });
            sfxSlider.onValueChanged.AddListener(v =>
            {
                audio.SfxVolume = v;
                sfxPercent.text = Percent(v);
                audio.Play(Sfx.Gem, 1f, 0f, 0.08f); // sample so you hear the new level
            });
            if (companionSlider != null)
            {
                companionSlider.minValue = DisplaySettings.MinCompanionOpacity;
                companionSlider.maxValue = 1f;
                companionSlider.onValueChanged.AddListener(v =>
                {
                    DisplaySettings.CompanionOpacity = v;
                    if (companionPercent != null) companionPercent.text = Percent(v);
                });
            }
            continueButton.OnPressed = () => data?.OnResume?.Invoke();
            quitButton.OnPressed = () => data?.OnQuit?.Invoke();
            // The pause menu hides while the table is open and comes back when it closes.
            dpsButton.OnPressed = () => Controller.Show<DpsPopup>(null, PopupShowAction.PauseCurrent);
            soundButton.OnPressed = () => ShowOptions(true);
            backButton.OnPressed = () => ShowOptions(false);
        }

        protected override void OnShow(object d)
        {
            data = (PauseData)d;
            hpText.text = $"{Mathf.CeilToInt(data.Hp)}/{Mathf.RoundToInt(data.MaxHp)}";
            killsText.text = data.Kills.ToString();
            var seconds = Mathf.FloorToInt(data.Seconds);
            timeText.text = $"{seconds / 60:00}:{seconds % 60:00}";
            companionBoard.Bind(data.OwnedCompanions);
            itemBoard.Bind(data.OwnedItems);

            musicSlider.SetValueWithoutNotify(audio.MusicVolume);
            musicPercent.text = Percent(audio.MusicVolume);
            sfxSlider.SetValueWithoutNotify(audio.SfxVolume);
            sfxPercent.text = Percent(audio.SfxVolume);
            if (companionSlider != null)
            {
                companionSlider.SetValueWithoutNotify(DisplaySettings.CompanionOpacity);
                if (companionPercent != null) companionPercent.text = Percent(DisplaySettings.CompanionOpacity);
            }
            ShowOptions(false);
        }

        protected override void OnHide() => audio.SaveSettings();

        // Esc / gamepad B: leaves the options if they are open. False = they were not, the caller closes the menu.
        public bool CloseOptions()
        {
            if (!OptionsOpen) return false;
            ShowOptions(false);
            return true;
        }

        void ShowOptions(bool open)
        {
            options.SetActive(open);
            menu.SetActive(!open);
            // Nothing looks selected on a phone until a gamepad moves.
            Select(Application.isMobilePlatform ? -1 : 0);
        }

        public void HandleNavigation(int vertical, int horizontal, bool submit)
        {
            var list = Rows;
            if (list == null || list.Length == 0) return;
            var step = -vertical; // up = previous row
            if (!OptionsOpen && step == 0) step = horizontal;
            if (step != 0) Select(selected < 0 ? 0 : (selected + step + list.Length) % list.Length);
            if (selected < 0) return;
            var row = list[selected];
            if (row == null) return;
            if (OptionsOpen && horizontal != 0)
            {
                var slider = row.GetComponentInChildren<Slider>();
                if (slider != null) slider.value = Step(slider, horizontal);
            }
            if (submit)
            {
                var button = row.GetComponent<TapButton>();
                if (button != null) button.OnPressed?.Invoke();
            }
        }

        float Step(Slider slider, int direction) =>
            Mathf.Clamp(Mathf.Round((slider.value + direction * sliderStep) / sliderStep) * sliderStep,
                slider.minValue, slider.maxValue);

        void Select(int row)
        {
            selected = row;
            var list = Rows;
            for (var i = 0; i < list.Length; i++)
                if (list[i] != null) list[i].enabled = i == row;
        }

        static string Percent(float v) => $"{Mathf.RoundToInt(v * 100)}%";
    }
}
