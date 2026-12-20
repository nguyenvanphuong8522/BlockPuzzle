using System;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    public sealed class PauseData
    {
        public Action OnResume;
        public Action OnRestart;
        public Action OnQuit;     // back to the Home screen (asks first)
    }

    // Pause menu: music / sound-effect volume, companion visibility, Resume, Restart, Quit (to Home, after a
    // confirmation). The language is only changed on the Home screen (Settings).
    // Gamepad / arrows: up/down picks a row, left/right moves a slider, Submit presses a button.
    public sealed class PausePopup : BasePopup
    {
        [SerializeField] Slider musicSlider;
        [SerializeField] TextMeshProUGUI musicPercent;
        [SerializeField] Slider sfxSlider;
        [SerializeField] TextMeshProUGUI sfxPercent;
        [Tooltip("How solid the companions look (lower = see-through). Optional row.")]
        [SerializeField] Slider companionSlider;
        [SerializeField] TextMeshProUGUI companionPercent;
        [SerializeField] TapButton resumeButton;
        [SerializeField] TapButton restartButton;
        [Tooltip("Quit row (bottom): back to the Home screen after a Yes / No question.")]
        [FormerlySerializedAs("languageButton")] [SerializeField] TapButton quitButton;
        [Tooltip("Opens the DPS table (damage per second and total damage of each companion). Optional.")]
        [SerializeField] TapButton dpsButton;
        [Tooltip("Rows in navigation order (top to bottom). Each needs an Outline (the highlight). A row with a Slider " +
                 "inside moves it with left / right; a row with a TapButton is pressed with Submit.")]
        [SerializeField] Outline[] rows;
        [SerializeField] float sliderStep = 0.1f;

        AudioService audio;
        PauseData data;
        int selected;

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
            resumeButton.OnPressed = () => data?.OnResume?.Invoke();
            restartButton.OnPressed = () => data?.OnRestart?.Invoke();
            if (quitButton != null) quitButton.OnPressed = () => data?.OnQuit?.Invoke();
            // The pause menu hides while the table is open and comes back when it closes.
            if (dpsButton != null)
                dpsButton.OnPressed = () => Controller.Show<DpsPopup>(null, PopupShowAction.PauseCurrent);
        }

        protected override void OnShow(object d)
        {
            data = (PauseData)d;
            musicSlider.SetValueWithoutNotify(audio.MusicVolume);
            musicPercent.text = Percent(audio.MusicVolume);
            sfxSlider.SetValueWithoutNotify(audio.SfxVolume);
            sfxPercent.text = Percent(audio.SfxVolume);
            if (companionSlider != null)
            {
                companionSlider.SetValueWithoutNotify(DisplaySettings.CompanionOpacity);
                if (companionPercent != null) companionPercent.text = Percent(DisplaySettings.CompanionOpacity);
            }
            Select(0);
        }

        protected override void OnHide() => audio.SaveSettings();

        public void HandleNavigation(int vertical, int horizontal, bool submit)
        {
            if (rows == null || rows.Length == 0) return;
            if (vertical != 0) Select((selected - vertical + rows.Length) % rows.Length); // up = previous row
            var row = rows[selected];
            if (row == null) return;
            if (horizontal != 0)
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
            for (var i = 0; i < rows.Length; i++)
                if (rows[i] != null) rows[i].enabled = i == row;
        }

        static string Percent(float v) => $"{Mathf.RoundToInt(v * 100)}%";
    }
}
