using UnityEngine;

namespace Survivor
{
    // Fusion of the kangaroo boxer and the storm owl: a lightning-fast kangaroo. Every Cooldown seconds it leaves the
    // hero for Rampage Time seconds: it runs to the nearest enemy, punches it nonstop until it dies (chasing it if it
    // moves), then runs to the next nearest one. When time is up it runs back next to the hero.
    // A trail of lightning follows it while it runs; every punch throws electric sparks.
    [CreateAssetMenu(menuName = "Survivor/Companion/Chuột Túi Tia Chớp (hợp thể)", fileName = "BoltKangaroo")]
    public sealed class BoltKangarooData : CompanionData
    {
        [Header("Kỹ năng đặc biệt: nổi điên đấm sát")]
        [Tooltip("How long it fights on its own each time (seconds).")]
        [Min(0.5f)] public float RampageTime = 20f;
        [Tooltip("Seconds next to the hero before the next rampage (multiplied by the hero's Haste).")]
        [Min(0f)] public float Cooldown = 8f;
        [Tooltip("Special skill (rampage): damage of one punch.")]
        [Min(0f)] public float Damage = 300f;
        [Tooltip("Seconds between punches.")]
        [Min(0.02f)] public float PunchInterval = 0.12f;
        [Tooltip("It punches once this close to its enemy (world units, added to the enemy's body radius).")]
        [Min(0.05f)] public float PunchReach = 0.55f;
        [Tooltip("Radius of each punch's hit: enemies around the target get hit too (world units). 0 = target only.")]
        [Min(0f)] public float PunchSplash = 0.7f;
        [Tooltip("Push of a punch (small, so the target stays in reach).")]
        [Min(0f)] public float Knockback = 0.6f;

        [Header("Đòn thường: găng tay bay (như Kangaroo Boxer)")]
        [Tooltip("Normal attack, between rampages: seconds between two combos (multiplied by the hero's Haste).")]
        [Min(0.05f)] public float NormalCooldown = 1.2f;
        [Tooltip("Normal attack: only enemies within this distance of it are punched at (world units).")]
        [Min(0.5f)] public float NormalRange = 6f;
        [Tooltip("Normal attack: gloves per combo.")]
        [Min(1)] public int Punches = 2;
        [Tooltip("Seconds between two gloves of a combo (0 = all at once).")]
        [Min(0f)] public float ComboGap = 0.1f;
        [Tooltip("Angle between two neighbouring gloves of a combo (degrees).")]
        [Min(0f)] public float ComboSpread = 10f;
        [Tooltip("Damage of one glove (multiplied by the hero's Might).")]
        [Min(0f)] public float FistDamage = 200f;
        [Tooltip("Push of a glove.")]
        [Min(0f)] public float FistKnockback = 4f;
        [Tooltip("Speed of a glove (world units per second).")]
        [Min(1f)] public float FistSpeed = 18f;
        [Tooltip("How far a glove flies before it vanishes (world units). Keep it above Stand Off.")]
        [Min(0.2f)] public float FistReach = 3f;
        [Tooltip("Enemies inside this circle around a glove are hit (world units).")]
        [Min(0.05f)] public float FistRadius = 0.55f;
        [Tooltip("Size of the glove picture (longest side, world units).")]
        [Min(0.1f)] public float FistSize = 1.3f;
        [Tooltip("Enemies one glove can hit before it vanishes.")]
        [Min(1)] public int Pierce = 2;
        [Tooltip("Streak behind a flying glove.")]
        public Color StreakColor = new Color(1f, 0.75f, 0.3f, 0.45f);

        [Header("Di chuyển")]
        [Tooltip("Running speed during the rampage (world units per second).")]
        [Min(0.5f)] public float RunSpeed = 17f;
        [Tooltip("Speed when it runs back to the hero.")]
        [Min(0.5f)] public float ReturnSpeed = 20f;
        [Tooltip("Looks for its next enemy within this distance of itself (world units).")]
        [Min(0.5f)] public float SightRange = 9f;
        [Tooltip("Never strays further than this from the hero: a new target must be inside it, and a target that " +
                 "runs out of it is dropped (world units).")]
        [Min(1f)] public float Leash = 10f;
        [Tooltip("No enemy in sight during the rampage: it waits this close to the hero.")]
        [Min(0f)] public float IdleOrbit = 1.6f;

        [Header("Vệt sét khi chạy")]
        [Tooltip("How long a piece of the trail stays (seconds).")]
        [Min(0.05f)] public float TrailTime = 0.4f;
        [Tooltip("A new trail point every this many seconds.")]
        [Min(0.005f)] public float TrailStep = 0.02f;
        [Min(0f)] public float TrailJitter = 0.28f;
        [Min(0.01f)] public float TrailCoreWidth = 0.13f;
        [Min(0.01f)] public float TrailGlowWidth = 0.75f;
        [Tooltip("Parallel lightning strands in the trail.")]
        [Range(1, 4)] public int TrailStrands = 3;
        [Tooltip("The zigzag changes shape this often (seconds), so it crackles.")]
        [Min(0.01f)] public float FlickerInterval = 0.04f;
        public Color CoreColor = Color.white;
        public Color GlowColor = new Color(1f, 0.5f, 0.1f, 0.85f);

        [Header("Tia lửa điện khi đấm")]
        [Range(0, 8)] public int SparksPerPunch = 4;
        [Min(0.05f)] public float SparkLength = 0.75f;
        [Min(0.02f)] public float SparkTime = 0.14f;
        public Color SparkColor = new Color(1f, 0.75f, 0.35f, 1f);
        [Tooltip("Screen shake per punch (0 = none).")]
        [Min(0f)] public float ScreenShake = 0.015f;

        public override CompanionKind Kind => CompanionKind.BoltKangaroo;
        public override Companion Create() => new BoltKangarooCompanion(this);

        public override float AttackPerSecond(int level)
        {
            // Average of the rampage and the normal punches between two of them.
            var rampage = Damage / PunchInterval * RampageTime;
            var normal = Punches * FistDamage / NormalCooldown * Cooldown;
            return (rampage + normal) / (RampageTime + Cooldown);
        }
    }
}
