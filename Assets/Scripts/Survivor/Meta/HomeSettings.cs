using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Survivor
{
    // Home screen and energy: Assets/Resources/HomeSettings.asset (live-tunable).
    [CreateAssetMenu(menuName = "Survivor/Home Settings", fileName = "HomeSettings")]
    public sealed class HomeSettings : ScriptableObject
    {
        [Header("Năng lượng")]
        [Tooltip("Most energy you can hold (refilling over time stops here).")]
        [Min(1)] public int MaxEnergy = 60;
        [Tooltip("Energy a run costs (a chapter can override it).")]
        [Min(0)] public int PlayCost = 5;
        [Tooltip("Seconds to get 1 energy back (also while the game is closed).")]
        [Min(1f)] public float RegenSeconds = 720f;
        [Tooltip("Energy on the very first launch.")]
        [Min(0)] public int StartEnergy = 60;

        [Header("Cảnh")]
        [Tooltip("The run scene (Main.unity), an Addressable: loaded when Play is pressed. Set by Survivor > Setup Scenes.")]
        public AssetReference GameScene;
        [Tooltip("Name of the Home scene (in Build Settings, the start scene).")]
        public string HomeScene = "Home";

        [Header("Chuyển cảnh")]
        [Tooltip("Seconds the screen takes to go dark (Play, Quit, Restart).")]
        [Min(0f)] public float TransitionCover = 0.35f;
        [Tooltip("Seconds it takes to show the new screen again.")]
        [Min(0f)] public float TransitionReveal = 0.45f;
        [Tooltip("Color of the curtain.")]
        public Color TransitionColor = new Color(0.02f, 0.04f, 0.08f, 1f);

        [Header("Chương")]
        [Tooltip("Chapters in order. Chapter N opens once chapter N-1 has been survived.")]
        public ChapterData[] Chapters = new ChapterData[0];

        public static HomeSettings LoadOrDefault()
        {
            var settings = Resources.Load<HomeSettings>("HomeSettings");
            return settings != null ? settings : CreateInstance<HomeSettings>();
        }
    }
}
