using UnityEngine;

namespace Survivor
{
    // Storm owl, a little thunder god: every Cooldown seconds it calls lightning from the sky. Each bolt lands on an
    // enemy (so it always hits), preferring crowded spots but picked at random and kept apart from the other bolts of
    // the same volley, so it feels like real lightning instead of hammering one spot.
    [CreateAssetMenu(menuName = "Survivor/Companion/Cú Thần Sấm", fileName = "StormOwl")]
    public sealed class StormOwlData : CompanionData
    {
        [Header("Chỉ số theo cấp")]
        [Tooltip("Damage of one bolt to every enemy in its blast, per level.")]
        public float[] Damage = { 240, 300, 400, 520, 680 };
        [Tooltip("Seconds between volleys, per level.")]
        public float[] Cooldown = { 3.2f, 3.0f, 2.8f, 2.6f, 2.3f };
        [Tooltip("Bolts per volley, per level.")]
        public int[] Strikes = { 2, 3, 3, 4, 5 };
        [Tooltip("Blast radius where a bolt lands (world units), per level.")]
        public float[] BlastRadius = { 1.1f, 1.2f, 1.3f, 1.4f, 1.6f };

        [Header("Chọn chỗ đánh")]
        [Tooltip("Only enemies within this distance of the hero can be struck (about one screen).")]
        [Min(1f)] public float Range = 8.5f;
        [Tooltip("Random enemies looked at per volley as possible landing spots.")]
        [Range(4, 64)] public int Candidates = 24;
        [Tooltip("How much crowded spots are preferred: 0 = any enemy, 1 = weight grows with the crowd, 2 = strongly.")]
        [Range(0f, 3f)] public float CrowdPreference = 1.2f;
        [Tooltip("Bolts of one volley land at least this far apart (world units), so it does not hit one spot too much.")]
        [Min(0f)] public float MinSpacing = 2.6f;
        [Tooltip("Time between bolts of one volley (seconds), random from x to y.")]
        public Vector2 StrikeGap = new Vector2(0.06f, 0.2f);
        [Tooltip("Warning mark on the ground before the bolt falls (seconds). 0 = falls at once.")]
        [Min(0f)] public float WarnTime = 0.12f;

        [Header("Hình tia sét")]
        [Tooltip("How long a bolt stays on screen (seconds).")]
        [Min(0.05f)] public float BoltTime = 0.3f;
        [Tooltip("Height the bolt falls from, above where it lands (world units).")]
        [Min(1f)] public float SkyHeight = 9f;
        [Range(3, 20)] public int BoltSegments = 10;
        [Min(0f)] public float BoltJitter = 0.55f;
        [Min(0.01f)] public float BoltWidth = 0.09f;
        [Min(0.01f)] public float GlowWidth = 0.36f;
        [Tooltip("Small forks breaking off the main bolt.")]
        [Range(0, 6)] public int Forks = 2;
        public Color BoltColor = Color.white;
        public Color GlowColor = new Color(0.65f, 0.6f, 1f, 0.6f);
        public Color BlastColor = new Color(0.75f, 0.75f, 1f, 0.8f);
        [Tooltip("Screen shake per bolt (0 = none).")]
        [Min(0f)] public float ScreenShake = 0.06f;

        [Header("Bay lơ lửng")]
        public float HoverHeight = 0.3f;
        [Min(0f)] public float BobAmount = 0.1f;

        public override CompanionKind Kind => CompanionKind.StormOwl;
        public override Companion Create() => new StormOwlCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return AtLevel(Damage, level) * AtLevel(Strikes, level) / AtLevel(Cooldown, level);
        }
    }
}
