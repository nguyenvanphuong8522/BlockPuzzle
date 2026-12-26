using UnityEngine;

namespace Survivor
{
    // Fusion of the bear hunter and Chi Pheo (both at max level): a tipsy bear with a flamethrower. While an enemy is
    // in range it sprays a cone of fire at it; every enemy inside the cone burns. One level only.
    [CreateAssetMenu(menuName = "Survivor/Companion/Gấu Say Phun Lửa (hợp thể)", fileName = "FlameBear")]
    public sealed class FlameBearData : CompanionData
    {
        [Header("Phun lửa")]
        [Tooltip("Damage per second to every enemy inside the cone.")]
        [Min(0f)] public float Dps = 1200f;
        [Tooltip("Seconds between two damage ticks (the damage per tick is Dps x this).")]
        [Min(0.02f)] public float TickInterval = 0.1f;
        [Tooltip("Length of the cone, from the nozzle (world units). Also how far it looks for enemies.")]
        [Min(0.5f)] public float Range = 5.5f;
        [Tooltip("Full opening of the cone (degrees).")]
        [Range(5f, 180f)] public float ConeAngle = 75f;
        [Tooltip("Time before the first damage when it starts spraying (the flame grows to full length).")]
        [Min(0f)] public float IgniteTime = 0.2f;
        [Tooltip("How fast the nozzle turns toward a new target (degrees per second). Slower = sweeps across the crowd.")]
        [Min(10f)] public float AimTurnSpeed = 240f;
        [Min(0f)] public float Knockback = 0.6f;

        [Header("Hình")]
        [Tooltip("Height of the flamethrower sprite (world units).")]
        [Min(0.05f)] public float GunSize = 0.36f;
        [Tooltip("Flame puffs spawned per second while spraying.")]
        [Min(1f)] public float FlamesPerSecond = 130f;
        [Tooltip("Size of a flame puff at the nozzle and at the end of the cone (world units).")]
        public Vector2 FlameSize = new Vector2(0.5f, 2.2f);
        [Tooltip("Colour of the outer flame (middle of a puff's life). It starts at Core Tint and ends at Tip Tint.")]
        public Color FlameTint = new Color(1f, 0.75f, 0.45f, 0.95f);
        [Tooltip("Hot colour at the nozzle and of the bright inner jet.")]
        public Color CoreTint = new Color(1f, 0.97f, 0.7f, 1f);
        [Tooltip("Colour the flame fades to at the end of the cone.")]
        public Color TipTint = new Color(0.95f, 0.3f, 0.12f, 0.85f);
        [Tooltip("Bright inner jet puffs per second (smaller, along the middle of the cone). 0 = none.")]
        [Min(0f)] public float CorePerSecond = 45f;
        [Tooltip("Sparks per second flying out of the flame. 0 = none.")]
        [Min(0f)] public float EmbersPerSecond = 22f;
        [Tooltip("Opacity of the warm glow drawn under the whole cone (flickers). 0 = none.")]
        [Range(0f, 1f)] public float GlowAlpha = 0.22f;
        [Tooltip("How much each puff pulses in size (0 = steady, 0.3 = strong flicker).")]
        [Range(0f, 0.5f)] public float Flicker = 0.18f;
        [Tooltip("Seconds between two whoosh sounds while spraying.")]
        [Min(0.05f)] public float SoundEvery = 0.28f;
        [Range(0.3f, 2f)] public float SoundPitch = 0.55f;

        public override CompanionKind Kind => CompanionKind.FlameBear;
        public override Companion Create() => new FlameBearCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return Dps;
        }
    }
}
