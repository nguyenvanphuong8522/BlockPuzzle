using UnityEngine;

namespace Survivor
{
    // One Boss Rush challenge (Home > Thử thách): Assets/Resources/Challenges/<Id>.asset, listed in ChallengeSettings.
    // The run itself is a normal run of the Run chapter (its BossSchedule = the bosses back to back, its SpawnTimeline,
    // difficulty and scenery); Survive Seconds of that chapter = the last boss's time, so the run is won once the last
    // boss is beaten. Live-tunable.
    [CreateAssetMenu(menuName = "Survivor/Challenge", fileName = "Challenge")]
    public sealed class ChallengeData : ScriptableObject
    {
        [Header("Hiển thị")]
        [Tooltip("Localization key of its name (Localization.csv), e.g. challenge.rush1.name.")]
        public string NameKey = "challenge.rush1.name";
        [Tooltip("Localization key of its one-line description.")]
        public string DescKey = "challenge.rush1.desc";
        public Sprite Preview;
        public Color CardColor = new Color(0.45f, 0.16f, 0.2f, 1f);

        [Header("Lượt chơi")]
        [Tooltip("The run: bosses (its Boss Schedule), enemies, difficulty, scenery. Its rewards fields are not used.")]
        public ChapterData Run;
        [Tooltip("Index of the chapter that must be cleared first (0 = chapter 1). -1 = always open.")]
        [Min(-1)] public int UnlockAfterChapter = -1;
        [Tooltip("Energy a run costs. 0 = Play Cost in HomeSettings.")]
        [Min(0)] public int EnergyCost;
        [Tooltip("Runs per day (local day). 0 = no limit.")]
        [Min(0)] public int DailyAttempts = 3;
        [Tooltip("Level-up choices given at the start, so the first boss can be fought early.")]
        [Min(0)] public int StartLevelUps = 6;

        [Header("Phần thưởng")]
        [Tooltip("Given for every boss beaten, won or lost.")]
        public RewardItem[] PerBossRewards = { new RewardItem(RewardKind.Gold, 40) };
        [Tooltip("Given every time the challenge is cleared (every boss beaten).")]
        public RewardItem[] ClearRewards = { new RewardItem(RewardKind.Gem, 10) };
        [Tooltip("Given once, the first time it is cleared.")]
        public RewardItem[] FirstClearRewards = { new RewardItem(RewardKind.Gem, 50), new RewardItem(RewardKind.Equipment, 1) };

        public string DisplayName => Loc.Get(NameKey, name);
        public int BossCount => Run != null && Run.Bosses != null ? Run.Bosses.Bosses.Count : 0;
    }

    // The challenge list: Assets/Resources/Challenges/ChallengeSettings.asset.
    [CreateAssetMenu(menuName = "Survivor/Challenge Settings", fileName = "ChallengeSettings")]
    public sealed class ChallengeSettings : ScriptableObject
    {
        public ChallengeData[] Challenges = new ChallengeData[0];

        public static ChallengeSettings LoadOrDefault()
        {
            var s = Resources.Load<ChallengeSettings>("Challenges/ChallengeSettings");
            return s != null ? s : CreateInstance<ChallengeSettings>();
        }
    }
}
