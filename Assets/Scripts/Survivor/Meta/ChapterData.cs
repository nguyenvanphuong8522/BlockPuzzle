using UnityEngine;

namespace Survivor
{
    // One chapter of the Home screen (Assets/Resources/Chapters/Chapter<N>.asset, listed in HomeSettings.Chapters).
    // A chapter is the normal run made harder by its numbers, with its own boss order. Chapter N opens once
    // chapter N-1 has been survived. Live-tunable.
    [CreateAssetMenu(menuName = "Survivor/Chapter", fileName = "Chapter")]
    public sealed class ChapterData : ScriptableObject
    {
        [Header("Hiển thị")]
        [Tooltip("Localization key of its name (Localization.csv), e.g. chapter.1.name.")]
        public string NameKey = "chapter.1.name";
        [Tooltip("Picture on the chapter card (e.g. its first boss).")]
        public Sprite Preview;
        [Tooltip("Tint of the chapter card.")]
        public Color CardColor = new Color(0.16f, 0.36f, 0.55f, 1f);

        [Header("Lượt chơi")]
        [Tooltip("Seconds to survive to clear it (a boss due at that moment must be beaten too).")]
        [Min(10f)] public float SurviveSeconds = 600f;
        [Tooltip("Boss order of this chapter. Empty = Resources/Bosses/BossSchedule.asset.")]
        public BossSchedule Bosses;
        [Tooltip("Enemy phases and events of this chapter. Empty = Resources/SpawnTimeline.asset.")]
        public SpawnTimeline Timeline;
        [Tooltip("Energy a run costs. 0 = Play Cost in HomeSettings.")]
        [Min(0)] public int EnergyCost;

        [Header("Độ khó")]
        [Tooltip("Every enemy's HP (bosses too), times this.")]
        [Min(0.1f)] public float EnemyHpScale = 1f;
        [Tooltip("Damage the hero takes from anything, times this.")]
        [Min(0.1f)] public float DamageTakenScale = 1f;
        [Tooltip("How many enemies spawn per second, times this.")]
        [Min(0.1f)] public float SpawnRateScale = 1f;

        [Header("Bối cảnh")]
        [Tooltip("Ground tile of this chapter (repeats endlessly). Empty = SpriteCatalog's ground (the beach sand).")]
        public Texture2D GroundTile;
        [Tooltip("World size of one ground tile.")]
        [Min(0.5f)] public float GroundTileSize = 6f;
        [Tooltip("On = use the Ground Tint / Saturation below instead of PlayerTuning's.")]
        public bool OwnGroundLook;
        [Tooltip("Multiplies the ground tile (white = as drawn).")]
        public Color GroundTint = Color.white;
        [Range(0f, 1.5f)] public float GroundSaturation = 1f;
        [Tooltip("Props scattered on the ground. Empty = SpriteCatalog's (rocks and palms).")]
        public ChapterDecoration[] Decorations = new ChapterDecoration[0];
        [Tooltip("Chance that a 5x5 world cell gets a prop (0.3 = about one cell in three).")]
        [Range(0f, 1f)] public float DecorationDensity = 0.3f;

        public string DisplayName => Loc.Get(NameKey, name);
    }

    // One kind of prop of a chapter's scenery.
    [System.Serializable]
    public sealed class ChapterDecoration
    {
        public Sprite Sprite;
        [Tooltip("Drawn height (world units).")]
        [Min(0.1f)] public float Height = 1f;
        [Tooltip("How often it is picked compared to the other props.")]
        [Min(0f)] public float Weight = 1f;
        [Tooltip("On = lies flat on the ground (under everyone). Off = stands up and is depth-sorted with the characters.")]
        public bool Flat;
    }
}
