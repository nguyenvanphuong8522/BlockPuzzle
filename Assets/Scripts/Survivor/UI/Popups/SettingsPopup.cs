using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    // Settings from the Home screen: music / sound-effect volume, companion opacity, the FPS counter and the language (only changed here, not in a run).
    public sealed class SettingsPopup : BasePopup
    {
        [SerializeField] Slider musicSlider;
        [SerializeField] TextMeshProUGUI musicPercent;
        [SerializeField] Slider sfxSlider;
        [SerializeField] TextMeshProUGUI sfxPercent;
        [Tooltip("How solid the companions look in a run (lower = see-through). Optional row.")]
        [SerializeField] Slider companionSlider;
        [SerializeField] TextMeshProUGUI companionPercent;
        [Tooltip("Show FPS row: tap the switch to turn the FPS counter of a run on / off. Optional row.")]
        [SerializeField] TapButton fpsToggle;
        [SerializeField] Image fpsToggleBackground;
        [SerializeField] TextMeshProUGUI fpsToggleLabel;
        [SerializeField] Color toggleOnColor = new Color(0.28f, 0.55f, 0.34f);
        [SerializeField] Color toggleOffColor = new Color(0.4f, 0.4f, 0.45f);
        [Tooltip("Language row: tap = next language; the arrows step back / forward.")]
        [SerializeField] TapButton languageButton;
        [SerializeField] TextMeshProUGUI languageLabel;
        [SerializeField] TapButton languagePrevious;
        [SerializeField] TapButton languageNext;
        [SerializeField] TapButton closeButton;

        AudioService audio;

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
            if (fpsToggle != null)
                fpsToggle.OnPressed = () =>
                {
                    DisplaySettings.ShowFps = !DisplaySettings.ShowFps;
                    RefreshFps();
                };
            languageButton.OnPressed = () => Loc.CycleLanguage();
            if (languagePrevious != null) languagePrevious.OnPressed = () => Loc.CycleLanguage(-1);
            if (languageNext != null) languageNext.OnPressed = () => Loc.CycleLanguage();
            closeButton.OnPressed = Close;
            Loc.Changed += RefreshLanguage;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Loc.Changed -= RefreshLanguage;
        }

        protected override void OnShow(object data)
        {
            musicSlider.SetValueWithoutNotify(audio.MusicVolume);
            musicPercent.text = Percent(audio.MusicVolume);
            sfxSlider.SetValueWithoutNotify(audio.SfxVolume);
            sfxPercent.text = Percent(audio.SfxVolume);
            if (companionSlider != null)
            {
                companionSlider.SetValueWithoutNotify(DisplaySettings.CompanionOpacity);
                if (companionPercent != null) companionPercent.text = Percent(DisplaySettings.CompanionOpacity);
            }
            RefreshLanguage();
        }

        protected override void OnHide() => audio.SaveSettings();

        void RefreshLanguage()
        {
            var language = Loc.CurrentLanguage;
            if (languageLabel != null && language != null) languageLabel.text = language.NativeName;
            RefreshFps(); // its On / Off word follows the language too
        }

        void RefreshFps()
        {
            var on = DisplaySettings.ShowFps;
            if (fpsToggleBackground != null) fpsToggleBackground.color = on ? toggleOnColor : toggleOffColor;
            if (fpsToggleLabel != null) fpsToggleLabel.text = Loc.Get(on ? "common.on" : "common.off");
        }

        static string Percent(float v) => $"{Mathf.RoundToInt(v * 100)}%";
    }
}
