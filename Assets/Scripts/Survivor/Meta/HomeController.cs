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
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = GameController.TargetFps;
            Time.timeScale = 1f;
            UiEvents.Ensure(); // one EventSystem for the whole game (survives going back to Home)

            var fader = ScreenFader.Get(settings.TransitionColor);
            fader.Reveal(settings.TransitionReveal);
            audio.PlayMusic();
            popups.PreloadAsync(name => name == nameof(SettingsPopup)).Forget();
            popups.Show<HomePopup>(new HomeData
            {
                OnPlay = () => fader.Cover(settings.TransitionCover, () => SceneFlow.LoadGame(settings))
            });
        }
    }
}
