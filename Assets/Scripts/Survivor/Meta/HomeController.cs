using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using VContainer.Unity;

namespace Survivor
{
    // Home.unity: shows the Home screen; Play (energy paid, chapter picked) covers the screen and loads the run scene
    // (SceneFlow, Addressables).
    public sealed class HomeController : IStartable
    {
        readonly PopupController popups;
        readonly AudioService audio;
        readonly HomeSettings settings;

        public HomeController(PopupController popups, AudioService audio, HomeSettings settings)
        {
            this.popups = popups;
            this.audio = audio;
            this.settings = settings;
        }

        public void Start()
        {
            ChapterService.Challenge = null; // back on Home: the next run is a chapter unless a challenge is started
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = GameController.TargetFps;
            Time.timeScale = 1f;
            UiEvents.Ensure(); // one EventSystem for the whole game (survives going back to Home)

            var fader = ScreenFader.Get(settings.TransitionColor);
            fader.Reveal(settings.TransitionReveal);
            audio.PlayMusic();
            // On the app's first start the loading screen waits for these (otherwise they just run).
            LoadingScreen.Track("settings", popups.PreloadAsync(name => name == nameof(SettingsPopup)));
            LoadingScreen.Track(LoadingScreen.HomeStep, popups.ShowAsync<HomePopup>(new HomeData
            {
                OnPlay = () => fader.Cover(settings.TransitionCover, () => SceneFlow.LoadGame(settings))
            }).AsUniTask(), 3f);
        }
    }
}
