using UnityEngine;

namespace Survivor
{
    // Lightning orb: every Cooldown seconds it strikes the nearest enemies in range all at once (Targets per level),
    // each bolt hurts and slows the enemy for a while.
    [CreateAssetMenu(menuName = "Survivor/Companion/Quả Cầu Sét", fileName = "LightningOrb")]
    public sealed class LightningOrbData : CompanionData
    {
        [Header("Chỉ số theo cấp")]
        [Tooltip("Damage of one bolt, per level.")]
        public float[] Damage = { 180, 240, 320, 420, 560 };
        [Tooltip("Seconds between strikes, per level.")]
        public float[] Cooldown = { 2.6f, 2.4f, 2.2f, 2.0f, 1.8f };
        [Tooltip("Enemies struck at once, per level.")]
        public int[] Targets = { 5, 5, 5, 5, 5 };
        [Tooltip("Speed of a struck enemy while slowed, per level (0.5 = half speed).")]
        public float[] SlowFactor = { 0.6f, 0.55f, 0.5f, 0.5f, 0.4f };
        [Tooltip("How long the slow lasts (seconds), per level.")]
        public float[] SlowDuration = { 1.5f, 1.7f, 1.9f, 2.2f, 2.5f };

        [Header("Tầm và cách giật")]
        [Tooltip("It only strikes enemies within this distance of the orb (world units).")]
        [Min(0.5f)] public float Range = 7.5f;
        [Tooltip("Off = one bolt from the orb to each target. On = each of those bolts then jumps on to more enemies " +
                 "(Chain Jumps), each time to the nearest enemy not struck yet.")]
        public bool Chain;
        [Tooltip("Chain on: extra jumps each bolt makes after its first target, per level.")]
        public int[] ChainJumps = { 2, 2, 3, 3, 4 };
        [Tooltip("Chain on: a bolt only jumps to an enemy within this distance of the last one (world units).")]
        [Min(0.5f)] public float ChainRange = 3.5f;
        [Tooltip("Chain on: damage kept at each jump (0.8 = every jump does 80% of the one before). 1 = no falloff.")]
        [Range(0.1f, 1f)] public float ChainDamageFalloff = 0.85f;

        [Header("Hình tia sét")]
        [Tooltip("How long a bolt stays on screen (seconds).")]
        [Min(0.05f)] public float BoltTime = 0.25f;
        [Tooltip("Width of the bright core and of the glow around it (world units).")]
        [Min(0.01f)] public float BoltWidth = 0.07f;
        [Min(0.01f)] public float GlowWidth = 0.24f;
        [Tooltip("Zigzag: number of kinks and how far they stray from the straight line (world units).")]
        [Range(2, 16)] public int BoltSegments = 7;
        [Min(0f)] public float BoltJitter = 0.35f;
        [Tooltip("The zigzag changes shape this often (seconds), so the bolt flickers.")]
        [Min(0.01f)] public float FlickerInterval = 0.05f;
        public Color BoltColor = new Color(1f, 1f, 1f, 1f);
        public Color GlowColor = new Color(0.45f, 0.8f, 1f, 0.55f);
        [Tooltip("Small sparks crackling on slowed enemies.")]
        public bool ShowSlowSparks = true;
        public Color SparkColor = new Color(0.6f, 0.9f, 1f, 0.9f);
        [Tooltip("Screen shake per strike (0 = none).")]
        [Min(0f)] public float ScreenShake = 0.05f;

        [Header("Bay lơ lửng")]
        [Tooltip("Height above its spot (world units) and how much it bobs up and down.")]
        public float HoverHeight = 0.35f;
        [Min(0f)] public float BobAmount = 0.08f;

        public override CompanionKind Kind => CompanionKind.LightningOrb;
        public override Companion Create() => new LightningOrbCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return AtLevel(Damage, level) * AtLevel(Targets, level) / AtLevel(Cooldown, level);
        }
    }
}
