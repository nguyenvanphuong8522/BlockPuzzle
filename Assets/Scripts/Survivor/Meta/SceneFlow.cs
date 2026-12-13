using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace Survivor
{
    // Moves between the two scenes:
    //   Home.unity - the start scene (Build Settings), Home screen only.
    //   Main.unity - the run, an Addressable scene (HomeSettings > Game Scene, an AssetReference), loaded on Play,
    //                so none of the run's art / sounds are in memory on the Home screen.
    // Back to Home: Home is loaded on top, then the run scene is unloaded through Addressables (its memory is freed).
    public static class SceneFlow
    {
        static AsyncOperationHandle<SceneInstance> game; // the loaded run scene (invalid when none)

        // Home -> run, or run -> new run (Restart). Single mode: the scene before is closed (Addressables frees a run
        // scene it loaded before).
        public static void LoadGame(HomeSettings settings)
        {
            if (settings.GameScene == null || !settings.GameScene.RuntimeKeyIsValid())
            {
                Debug.LogError("SceneFlow: HomeSettings > Game Scene is empty (Survivor > Setup Scenes).");
                return;
            }
            game = Addressables.LoadSceneAsync(settings.GameScene.RuntimeKey, LoadSceneMode.Single);
            // Loading screen with the running hero over the curtain (GameController takes it down when the run is up).
            var handle = game;
            LoadingScreen.ShowForRun(() => handle.IsValid() ? (handle.IsDone ? 1f : handle.PercentComplete) : 1f);
        }

        // Run -> Home.
        public static void LoadHome(HomeSettings settings)
        {
            if (!game.IsValid())
            {
                // The run scene was opened directly (Editor) rather than through Addressables.
                LoadingScreen.ShowForHome(() => 1f);
                SceneManager.LoadScene(settings.HomeScene, LoadSceneMode.Single);
                return;
            }
            var load = SceneManager.LoadSceneAsync(settings.HomeScene, LoadSceneMode.Additive);
            // Loading screen with the running hero over the curtain (HomeController takes it down when Home is up).
            LoadingScreen.ShowForHome(() => load.isDone ? 1f : load.progress);
            load.completed += _ =>
            {
                SceneManager.SetActiveScene(SceneManager.GetSceneByName(settings.HomeScene));
                var handle = game;
                game = default;
                Addressables.UnloadSceneAsync(handle); // closes the run scene and releases its assets
            };
        }
    }
}
