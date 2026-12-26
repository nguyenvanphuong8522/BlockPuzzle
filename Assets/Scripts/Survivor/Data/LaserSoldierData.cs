using UnityEngine;

namespace Survivor
{
    // Laser soldier: locks one enemy in range and keeps a laser beam on it until it dies. The longer the beam stays on
    // the same enemy, the more damage it does (up to Max Ramp). If the enemy leaves the range it switches to another.
    [CreateAssetMenu(menuName = "Survivor/Companion/Lính Laser", fileName = "LaserSoldier")]
    public sealed class LaserSoldierData : CompanionData
    {
        [Header("Chỉ số theo cấp")]
        [Tooltip("Damage per second when the beam starts on an enemy, per level.")]
        public float[] Dps = { 220, 280, 360, 460, 600 };
        [Tooltip("Damage multiplier reached after Ramp Time on the same enemy (3 = triple damage), per level.")]
        public float[] MaxRamp = { 3f, 3.3f, 3.6f, 4f, 4.5f };
        [Tooltip("Seconds on the same enemy to reach Max Ramp, per level.")]
        public float[] RampTime = { 3f, 2.8f, 2.6f, 2.4f, 2.2f };
        [Tooltip("Beam reach (world units), per level. An enemy going farther is dropped.")]
        public float[] Range = { 6f, 6.5f, 7f, 7.5f, 8f };

        [Header("Bắn")]
        [Tooltip("The beam deals its damage in small hits this often (seconds).")]
        [Min(0.02f)] public float TickInterval = 0.1f;
        [Tooltip("Part of the built-up damage kept when it switches to a new enemy (0 = starts over, 1 = keeps it all).")]
        [Range(0f, 1f)] public float KeepRampOnSwitch = 0f;
        [Tooltip("Push back of each small hit (the beam hits about 10 times a second, so keep it small; 0 = none).")]
        [Min(0f)] public float Knockback = 0.12f;
        [Tooltip("Pause before the beam turns on a new enemy (seconds).")]
        [Min(0f)] public float RetargetDelay = 0.12f;
        [Tooltip("How fast the gun swings toward the target.")]
        [Min(1f)] public float AimTurnSpeed = 14f;

        [Header("Hình tia laser (xanh dương + trắng)")]
        [Tooltip("Width of the white core and of the blue glow when the beam starts (world units).")]
        [Min(0.01f)] public float CoreWidth = 0.07f;
        [Min(0.01f)] public float GlowWidth = 0.36f;
        [Tooltip("At full ramp the beam is this many times wider.")]
        [Min(1f)] public float MaxWidthScale = 1.8f;
        public Color CoreColor = Color.white;
        public Color GlowColor = new Color(0.2f, 0.55f, 1f, 0.6f);
        [Tooltip("Glow color at full ramp (the beam heats up from Glow Color to this).")]
        public Color HotGlowColor = new Color(0.55f, 0.9f, 1f, 0.8f);
        [Tooltip("Brighter bands sliding along the beam toward the enemy: speed (world units / s) and gap between two (0 speed = none).")]
        [Min(0f)] public float PulseSpeed = 9f;
        [Min(0.1f)] public float PulseSpacing = 1.2f;
        [Tooltip("How fast the beam width throbs (cycles per second).")]
        [Min(0f)] public float ThrobSpeed = 9f;
        [Tooltip("Size of the flare and sparks where the beam hits.")]
        [Min(0.05f)] public float ImpactSize = 0.32f;

        [Header("Súng")]
        [Tooltip("Drawn height of the laser rifle (world units).")]
        [Min(0.05f)] public float GunSize = 0.3f;
        [Tooltip("The rifle's center sits this far in front of the hands; the muzzle this far in front of its center.")]
        public float GripOffset = 0.12f;
        public float MuzzleOffset = 0.31f;

        public LaserBeamStyle BeamStyle => new LaserBeamStyle
        {
            CoreWidth = CoreWidth, GlowWidth = GlowWidth, MaxWidthScale = MaxWidthScale, PulseSpeed = PulseSpeed,
            PulseSpacing = PulseSpacing, ThrobSpeed = ThrobSpeed, ImpactSize = ImpactSize,
            CoreColor = CoreColor, GlowColor = GlowColor, HotGlowColor = HotGlowColor,
        };

        public override CompanionKind Kind => CompanionKind.LaserSoldier;
        public override Companion Create() => new LaserSoldierCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return AtLevel(Dps, level) * (1f + AtLevel(MaxRamp, level)) * 0.5f; // halfway between a cold and a hot beam
        }
    }
}
