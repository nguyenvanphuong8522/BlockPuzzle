using UnityEngine;

namespace Survivor
{
    // Archer in a conical straw hat (nón lá): shoots one straight arrow at the nearest enemy; every Volley Every-th shot is a volley
    // of curved arrows, one per enemy around (more arrows than enemies = the spare ones are shared out).
    [CreateAssetMenu(menuName = "Survivor/Companion/Cung Thủ Nón Lá", fileName = "Archer")]
    public class ArcherData : CompanionData
    {
        [Header("Chỉ số theo cấp")]
        [Tooltip("Damage of one arrow, per level.")]
        public float[] Damage = { 140f, 180f, 230f, 290f, 360f };
        [Tooltip("Seconds between shots, per level.")]
        public float[] Cooldown = { 1.1f, 1.0f, 0.95f, 0.85f, 0.75f };
        [Tooltip("Arrows in a volley, per level.")]
        public int[] VolleyArrows = { 3, 3, 4, 4, 5 };

        [Header("Loạt tên cong")]
        [Tooltip("Every N-th shot is a volley (3 = shots 1 and 2 are single straight arrows, shot 3 is the volley).")]
        [Min(1)] public int VolleyEvery = 3;
        [Tooltip("How far around the archer a volley looks for enemies (each arrow takes a different one, nearest first).")]
        [Min(0.5f)] public float VolleyRange = 9f;
        [Tooltip("How much the volley arrows bend: sideways bulge as a fraction of the distance (0 = straight).")]
        [Range(0f, 1.2f)] public float CurveAmount = 0.45f;
        [Tooltip("Speed of the curved volley arrows (world units / second).")]
        [Min(1f)] public float VolleyArrowSpeed = 13f;
        [Tooltip("Damage multiplier of a volley arrow (1 = same as a straight one).")]
        [Min(0f)] public float VolleyDamageMultiplier = 1f;

        [Header("Mũi tên")]
        [Tooltip("Speed of the straight arrow (world units / second).")]
        [Min(1f)] public float ArrowSpeed = 17f;
        [Tooltip("Only enemies within this distance are targeted.")]
        [Min(0.5f)] public float SightRange = 9f;
        [Tooltip("Length of the arrow picture (world units).")]
        [Min(0.1f)] public float ArrowSize = 0.8f;
        [Tooltip("Pushback on hit.")]
        [Min(0f)] public float Knockback = 1.2f;
        [Header("Vệt sau mũi tên")]
        [Tooltip("Color of the trail (alpha = how strong at its newest end).")]
        public Color TrailColor = new Color(0.45f, 1f, 0.35f, 0.6f);
        [Tooltip("How long a point of the trail stays (seconds): longer = a longer tail that follows the curve and " +
                 "fades out, even a moment after the arrow hit. 0 = no trail.")]
        [Min(0f)] public float TrailLifetime = 0.18f;
        [Tooltip("Width of the trail at its newest end (it thins out as it fades).")]
        [Min(0f)] public float TrailWidth = 0.12f;

        public override CompanionKind Kind => CompanionKind.Archer;
        public override Companion Create() => new ArcherCompanion(this);

        public override float AttackPerSecond(int level)
        {
            var every = Mathf.Max(1, VolleyEvery);
            var hits = every - 1 + AtLevel(VolleyArrows, level) * VolleyDamageMultiplier; // one round: single shots + a volley
            return AtLevel(Damage, level) * hits / (every * AtLevel(Cooldown, level));
        }
    }
}
