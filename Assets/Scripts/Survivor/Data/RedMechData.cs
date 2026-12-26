using UnityEngine;

namespace Survivor
{
    // Fusion of the lightning orb and the laser soldier: a red armored robot that fires lasers from the core in its chest
    // at up to Max Targets enemies at once. Each beam works like the soldier's: it stays on its enemy until it dies,
    // its damage grows the longer it stays, and it moves to another enemy when its own leaves the range.
    [CreateAssetMenu(menuName = "Survivor/Companion/Chiến Giáp Đỏ (hợp thể)", fileName = "RedMech")]
    public sealed class RedMechData : CompanionData
    {
        [Header("Laser")]
        [Tooltip("Enemies hit at the same time (one beam each).")]
        [Range(1, 30)] public int MaxTargets = 15;
        [Tooltip("Damage per second of one beam when it starts on an enemy.")]
        [Min(0f)] public float Dps = 400f;
        [Tooltip("Damage multiplier of a beam after Ramp Time on the same enemy.")]
        [Min(1f)] public float MaxRamp = 4f;
        [Tooltip("Seconds on the same enemy to reach Max Ramp.")]
        [Min(0.05f)] public float RampTime = 2.5f;
        [Tooltip("Beam reach (world units) from the robot.")]
        [Min(0.5f)] public float Range = 8f;
        [Tooltip("Each beam deals its damage in small hits this often (seconds).")]
        [Min(0.02f)] public float TickInterval = 0.1f;
        [Tooltip("Push back of each small hit (the beam hits about 10 times a second, so keep it small; 0 = none).")]
        [Min(0f)] public float Knockback = 0.12f;
        [Tooltip("Pause before a beam turns on a new enemy (seconds).")]
        [Min(0f)] public float RetargetDelay = 0.1f;
        [Tooltip("Where the beams leave: the chest core, from the robot's center (world units, y = up).")]
        public Vector2 ChestOffset = new Vector2(0f, 0.04f);

        [Header("Hình tia laser (xanh dương + trắng)")]
        [Min(0.01f)] public float CoreWidth = 0.06f;
        [Min(0.01f)] public float GlowWidth = 0.3f;
        [Min(1f)] public float MaxWidthScale = 1.7f;
        public Color CoreColor = Color.white;
        public Color GlowColor = new Color(0.2f, 0.55f, 1f, 0.6f);
        public Color HotGlowColor = new Color(0.55f, 0.9f, 1f, 0.8f);
        [Min(0f)] public float PulseSpeed = 9f;
        [Min(0.1f)] public float PulseSpacing = 1.2f;
        [Min(0f)] public float ThrobSpeed = 9f;
        [Min(0.05f)] public float ImpactSize = 0.28f;

        [Header("Bay lơ lửng")]
        [Tooltip("Height above its spot and how much it bobs (world units).")]
        public float HoverHeight = 0.15f;
        [Min(0f)] public float BobAmount = 0.06f;

        public LaserBeamStyle BeamStyle => new LaserBeamStyle
        {
            CoreWidth = CoreWidth, GlowWidth = GlowWidth, MaxWidthScale = MaxWidthScale, PulseSpeed = PulseSpeed,
            PulseSpacing = PulseSpacing, ThrobSpeed = ThrobSpeed, ImpactSize = ImpactSize,
            CoreColor = CoreColor, GlowColor = GlowColor, HotGlowColor = HotGlowColor,
        };

        public override CompanionKind Kind => CompanionKind.RedMech;
        public override Companion Create() => new RedMechCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return Dps * (1f + MaxRamp) * 0.5f * MaxTargets; // halfway between cold and hot beams
        }
    }
}
