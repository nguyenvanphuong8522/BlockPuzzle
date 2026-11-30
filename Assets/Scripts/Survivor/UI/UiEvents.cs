using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Survivor
{
    // One EventSystem (taps / clicks on uGUI) for the whole game, kept across scene loads. Each scene used to make its
    // own: going back to Home loads Home while the run scene still exists (Home saw the run's EventSystem and made
    // none), then the run scene is unloaded with its EventSystem, and no button could be pressed any more.
    public static class UiEvents
    {
        public static void Ensure()
        {
            var current = EventSystem.current != null ? EventSystem.current : Object.FindFirstObjectByType<EventSystem>();
            if (current != null)
            {
                // One that lives in a scene (e.g. placed in Main.unity) would die with that scene: keep it alive instead.
                if (current.transform.parent == null && current.gameObject.scene.name != "DontDestroyOnLoad")
                    Object.DontDestroyOnLoad(current.gameObject);
                return;
            }
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Object.DontDestroyOnLoad(go);
        }
    }
}
