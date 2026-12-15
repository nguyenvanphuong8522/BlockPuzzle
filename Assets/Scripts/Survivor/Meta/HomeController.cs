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

        readonly SaveService save;
        readonly ChallengeSettings challenges;

        public HomeController(PopupController popups, AudioService audio, HomeSettings settings, SaveService save,
            ChallengeSettings challenges)
        {
            this.popups = popups;
            this.audio = audio;
            this.settings = settings;
            this.save = save;
            this.challenges = challenges;
        }

        public void Start()
        {
            ChapterService.Challenge = null; // back on Home: the next run is a chapter unless a challenge is started
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = GameController.TargetFps;
            Time.timeScale = EditorTimeScale.Multiplier; // 1, or the Editor toolbar slider
            UiEvents.Ensure(); // one EventSystem for the whole game (survives going back to Home)

            var fader = ScreenFader.Get(settings.TransitionColor);
            fader.Reveal(settings.TransitionReveal);
            audio.PlayMusic();
            // On the app's first start the loading screen waits for these (otherwise they just run).
            LoadingScreen.Track("settings", popups.PreloadAsync(name => name == nameof(SettingsPopup)));
            LoadingScreen.Track(LoadingScreen.HomeStep, ShowHomeAsync(fader), 3f);
        }

        async UniTask ShowHomeAsync(ScreenFader fader)
        {
            await popups.ShowAsync<HomePopup>(new HomeData
            {
                OnPlay = () => fader.Cover(settings.TransitionCover, () => SceneFlow.LoadGame(settings))
            });
            AskResume(fader);
        }

        // An unfinished run was left (app closed / killed mid-run, RunSaveService): offer to continue it, for free.
        // Yes = load the run scene, which restores it; Cancel = the run is lost.
        void AskResume(ScreenFader fader)
        {
            var run = RunSaveService.Pending(save, settings, challenges);
            if (run == null) return;
            ChallengeData challenge = null;
            if (!string.IsNullOrEmpty(run.Challenge) && challenges.Challenges != null)
                challenge = System.Array.Find(challenges.Challenges, c => c != null && c.name == run.Challenge);
            ChapterData chapter = null;
            if (challenge == null && settings.Chapters != null)
                chapter = System.Array.Find(settings.Chapters, c => c != null && c.name == run.Chapter);
            var name = challenge != null ? challenge.DisplayName : chapter != null ? chapter.DisplayName : "";
            var seconds = Mathf.FloorToInt(run.Elapsed);
            popups.Show<ConfirmPopup>(new ConfirmData
            {
                Message = Loc.Format("home.resume_run", name, $"{seconds / 60:00}:{seconds % 60:00}"),
                OnYes = () =>
                {
                    RunSaveService.PrepareResume(save, settings, challenges);
                    fader.Cover(settings.TransitionCover, () => SceneFlow.LoadGame(settings));
                },
                OnNo = () => RunSaveService.Discard(save)
            });
        }
    }
}
