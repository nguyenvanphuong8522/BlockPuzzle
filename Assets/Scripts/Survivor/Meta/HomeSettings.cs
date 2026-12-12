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

        [Header("Vàng")]
        [Tooltip("Gold on the very first launch.")]
        [Min(0)] public int StartGold = 0;

        [Header("Gem")]
        [Tooltip("Gems on the very first launch.")]
        [Min(0)] public int StartGems = 100;
        [Tooltip("Gems an energy pack costs (bought from the Home screen when energy runs out, or with the + button).")]
        [Min(0)] public int EnergyPackGems = 50;
        [Tooltip("Energy an energy pack gives (may go above Max Energy).")]
        [Min(1)] public int EnergyPackAmount = 60;

        [Header("Cấp người chơi")]
        [Tooltip("EXP from level 1 to level 2.")]
        [Min(1)] public int ProfileFirstLevelExp = 100;
        [Tooltip("Each next level needs this many times the EXP of the one before (1.2 = +20% per level).")]
        [Min(1f)] public float ProfileExpGrowth = 1.2f;
        [Min(1)] public int ProfileMaxLevel = 99;
        [Tooltip("EXP at the end of every run, won or lost: this x minutes played (game time).")]
        [Min(0f)] public float ProfileExpPerMinute = 10f;
        [Tooltip("Extra EXP when the run is won (chapter survived).")]
        [Min(0)] public int ProfileExpWinBonus = 50;

        [Header("Tuần tra (AFK)")]
        [Tooltip("Most hours of patrol income that pile up (real time, also while the game is closed).")]
        [Min(0.1f)] public float PatrolMaxHours = 24f;
        [Tooltip("Minutes that must pass after a claim before the next one.")]
        [Min(0f)] public float PatrolMinClaimMinutes = 10f;
        [Tooltip("On = the rate comes from the highest chapter CLEARED (chapter 1 until one is cleared). " +
                 "Off = from the highest chapter UNLOCKED. Rates per hour: ChapterData > Tuần tra.")]
        public bool PatrolByClearedChapter;
        [Tooltip("Quick Patrol: hours of patrol income it gives at once (the patrol clock is not touched).")]
        [Min(0.1f)] public float QuickPatrolHours = 2f;
        [Tooltip("Quick Patrols allowed per day (UTC day).")]
        [Min(0)] public int QuickPatrolPerDay = 3;
        [Tooltip("How many of those are free each day; the others cost Quick Patrol Gem Cost.")]
        [Min(0)] public int QuickPatrolFreePerDay = 1;
        [Min(0)] public int QuickPatrolGemCost = 50;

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
