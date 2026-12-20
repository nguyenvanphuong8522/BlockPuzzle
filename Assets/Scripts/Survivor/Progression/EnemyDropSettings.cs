using System;
using UnityEngine;

namespace Survivor
{
    // Every kind of reward an enemy can drop.
    // To add a new one: add a name here, then handle it in RewardDropSystem.Give (one case).
    public enum RewardType
    {
        Gem,     // experience gem; Amount = experience inside it
        Heal,    // heals the hero when walked over
        Magnet,  // pulls the gems around the hero (Magnet Range Screens)
        Chest,   // opens the reward screen (free level-up choice)
    }

    // How drops look and behave on the ground, shared by every enemy: Assets/Resources/EnemyDropSettings.asset
    // (changes apply immediately, even in Play Mode). WHAT each enemy drops and the chances are in the enemy's own
    // <Id>_Stats.asset > Rewards (see DropReward).
    [CreateAssetMenu(menuName = "Survivor/Enemy Drop Settings", fileName = "EnemyDropSettings")]
    public sealed class EnemyDropSettings : ScriptableObject
    {
        [Header("Kích thước đồ rơi trên đất")]
        [Tooltip("Height of the drumstick (heal) on the ground, world units. Was 0.6.")]
        [Min(0.1f)] public float HealSize = 0.95f;
        [Tooltip("Height of the magnet on the ground, world units. Was 0.6.")]
        [Min(0.1f)] public float MagnetSize = 0.9f;
        [Tooltip("Height of the chest on the ground, world units.")]
        [Min(0.1f)] public float ChestSize = 0.9f;
        [Tooltip("How far a drop is picked up from (added to the hero's radius).")]
        [Min(0f)] public float PickupRadius = 0.45f;

        [Header("Nam châm")]
        [Tooltip("The magnet pulls gems from the whole map, nearest first, but only as much experience as this many " +
                 "level-ups (from where the bar is now; 2.5 = two levels and a half). 0 = every gem on the map. The rest stay on the ground.")]
        [Min(0f)] public float MagnetMaxLevels = 3f;
        [Tooltip("On = only gems inside an area the shape of the screen around the hero can be pulled (the old way), " +
                 "Magnet Range Screens times the view. Works together with Magnet Max Levels (set it to 0 to pull every gem in the area).")]
        public bool MagnetLimitByScreen;
        [Tooltip("Size of that area in screens: 1 = what you see, 1.5 = a bit more. Only used when Magnet Limit By Screen is on.")]
        [Min(0.1f)] public float MagnetRangeScreens = 1.5f;

        // Area passed to GemSystem.AttractMagnet: 0 = the whole map.
        public float MagnetScreens => MagnetLimitByScreen ? MagnetRangeScreens : 0f;

        [Header("Hiệu ứng đồ rơi (đùi gà, nam châm)")]
        [Tooltip("Glow, shadow and spreading rings under the drumstick and the magnet so they stand out from the ground.")]
        public bool HighlightDrops = true;
        [Tooltip("Glow color under the drumstick / the magnet (alpha = how strong).")]
        public Color HealGlowColor = new Color(1f, 0.35f, 0.3f, 0.4f);
        public Color MagnetGlowColor = new Color(0.35f, 0.65f, 1f, 0.4f);
        [Tooltip("Size of the glow compared to the drop.")]
        [Min(0.2f)] public float GlowSize = 1.1f;
        [Tooltip("A ring spreads out from the drop every this many seconds (0 = no rings).")]
        [Min(0f)] public float RingInterval = 1.1f;
        [Tooltip("How far a ring spreads (times the drop size) and its thickness (world units).")]
        [Min(0.5f)] public float RingMaxSize = 1.8f;
        [Min(0.01f)] public float RingThickness = 0.08f;

        [Header("Rương boss")]
        [Tooltip("Height of the chest a boss leaves, world units.")]
        [Min(0.1f)] public float BossChestSize = 1.6f;
        [Tooltip("Pillar of light rising from the boss chest: height and width (world units). Height 0 = no pillar.")]
        [Min(0f)] public float BeamHeight = 10f;
        [Min(0.05f)] public float BeamWidth = 1.1f;
        [Tooltip("Color of the pillar (alpha = how strong at the bottom; it fades to nothing at the top).")]
        public Color BeamColor = new Color(1f, 0.85f, 0.35f, 0.4f);
        [Tooltip("Bright core of the pillar (narrower).")]
        public Color BeamCoreColor = new Color(1f, 0.97f, 0.8f, 0.55f);
        [Tooltip("How much the pillar brightness pulses (0 = steady).")]
        [Range(0f, 1f)] public float BeamPulse = 0.25f;
        [Tooltip("When the boss chest is off screen, an icon at the screen edge points toward it.")]
        public bool ShowChestPointer = true;
        [Tooltip("Size of that edge icon (world units) and its distance from the screen edge.")]
        [Min(0.2f)] public float PointerSize = 1.1f;
        [Min(0f)] public float PointerMargin = 0.9f;
        [Tooltip("Background disc of the edge icon, and its ring / arrow color.")]
        public Color PointerBackColor = new Color(0.1f, 0.08f, 0.15f, 0.6f);
        public Color PointerColor = new Color(1f, 0.85f, 0.3f, 1f);

        public static EnemyDropSettings LoadOrDefault()
        {
            var settings = Resources.Load<EnemyDropSettings>("EnemyDropSettings");
            return settings != null ? settings : CreateInstance<EnemyDropSettings>();
        }
    }
}
