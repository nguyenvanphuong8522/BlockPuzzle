using System;
using UnityEngine;

namespace Survivor
{
    // Created by GameController for the run scene: tells it when the app is about to stop running (sent to the
    // background, focus lost, quitting), so the unfinished run is saved first (RunSaveService).
    public sealed class RunLifecycleHook : MonoBehaviour
    {
        public event Action Leaving;

        public static RunLifecycleHook Create(Action onLeaving)
        {
            var go = new GameObject(nameof(RunLifecycleHook));
            var hook = go.AddComponent<RunLifecycleHook>();
            hook.Leaving += onLeaving;
            return hook;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Leaving?.Invoke();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) Leaving?.Invoke();
        }

        void OnApplicationQuit() => Leaving?.Invoke();
    }
}
