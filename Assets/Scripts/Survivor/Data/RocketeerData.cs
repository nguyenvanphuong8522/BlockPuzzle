using UnityEngine;

namespace Survivor
{
    // Fusion of the turtle mage and Chi Pheo: a red-suited gunner in goggles with a bazooka. Fires red-and-white
    // rockets that fly up in an arc (like Chi Pheo's bottle, height and sideways bend editable), nose-dive onto the
    // target and explode, hurting every enemy in the blast.
    [CreateAssetMenu(menuName = "Survivor/Companion/Pháo Thủ Tên Lửa (hợp thể)", fileName = "Rocketeer")]
    public sealed class RocketeerData : CompanionData
    {
        [Header("Chỉ số theo cấp")]
        [Tooltip("Damage of one explosion to each enemy in it, per level (a fusion has only level 1).")]
        public float[] Damage = { 700f, 850f, 1000f, 1200f, 1450f };
        [Tooltip("Explosion radius (world units), per level.")]
        public float[] BlastRadius = { 1.8f, 1.9f, 2f, 2.2f, 2.4f };
        [Tooltip("Seconds between two volleys, per level.")]
        public float[] Cooldown = { 1.6f, 1.5f, 1.4f, 1.3f, 1.2f };
        [Tooltip("Rockets per volley (each at another nearby enemy), per level.")]
        public int[] Rockets = { 2, 2, 3, 3, 4 };

        [Header("Đường bay tên lửa")]
        [Tooltip("Only enemies within this distance of the gunner are targeted.")]
        [Min(0.5f)] public float SightRange = 9f;
        [Tooltip("Speed along the ground (world units / second): far targets take longer (clamped by Flight Time).")]
        [Min(0.5f)] public float FlightSpeed = 9f;
        [Tooltip("Shortest / longest flight time (seconds).")]
        public Vector2 FlightTime = new Vector2(0.55f, 1.1f);
        [Tooltip("Height of the arc (world units): how high the rocket climbs before diving.")]
        [Min(0f)] public float ArcHeight = 3f;
        [Tooltip("Where the top of the arc is (0.5 = middle; lower = climbs fast then a long dive; higher = long climb, " +
                 "steep dive).")]
        [Range(0.2f, 0.8f)] public float ApexAt = 0.4f;
        [Tooltip("Sideways bend of the path, as a part of the distance (0 = straight line seen from above; 0.3 = a clear " +
                 "curve). Rockets of one volley bend to alternate sides.")]
        [Range(0f, 1f)] public float SideCurve = 0.25f;
        [Tooltip("Rockets of one volley leave this many seconds apart.")]
        [Min(0f)] public float VolleyGap = 0.12f;

        [Header("Vụ nổ")]
        [Tooltip("Pushback away from the blast center.")]
        [Min(0f)] public float Knockback = 3f;
        [Tooltip("Screen shake per explosion (0 = none).")]
        [Min(0f)] public float ScreenShake = 0.12f;
        [Tooltip("How long the explosion picture plays (seconds).")]
        [Min(0.1f)] public float ExplosionTime = 0.45f;
        [Tooltip("Scorch mark left on the ground (alpha = strength; 0 = none) and how long it stays (seconds).")]
        public Color Scorch = new Color(0.12f, 0.06f, 0.04f, 0.35f);
        [Min(0f)] public float ScorchTime = 1.2f;

        [Header("Vùng cháy sau nổ (như chai của Chí Phèo)")]
        [Tooltip("After the blast the ground burns: every enemy standing in it loses Fire Dps per second. Off = no fire.")]
        public bool LeaveFire = true;
        [Tooltip("Damage per second to each enemy standing in the fire, per level.")]
        public float[] FireDps = { 300f, 360f, 420f, 500f, 600f };
        [Tooltip("Fire radius as a part of the blast radius (1 = same size as the explosion).")]
        [Range(0.2f, 1.5f)] public float FireRadiusScale = 0.85f;
        [Tooltip("How long the ground burns (seconds), per level.")]
        public float[] FireDuration = { 3f, 3f, 3.5f, 3.5f, 4f };
        [Tooltip("Seconds between two fire damage ticks (damage per tick = Fire Dps × this).")]
        [Min(0.05f)] public float FireTickInterval = 0.25f;
        [Tooltip("Flames drawn per patch (more = fuller fire).")]
        [Range(1, 30)] public int Flames = 14;
        [Tooltip("Height of one flame (world units), scaled with the patch radius.")]
        [Min(0.05f)] public float FlameSize = 0.75f;
        [Tooltip("Flame tint (white = the art's own orange).")]
        public Color FlameTint = Color.white;
        [Tooltip("Glow on the ground under the fire.")]
        public Color FireGroundGlow = new Color(1f, 0.4f, 0.1f, 0.35f);
        [Tooltip("Time the fire takes to fade out at the end (seconds).")]
        [Min(0.01f)] public float FireFadeTime = 0.5f;

        [Header("Hình tên lửa")]
        [Tooltip("Length of the rocket picture (world units).")]
        [Min(0.1f)] public float RocketSize = 0.75f;
        [Tooltip("Smoke trail: how long a puff of it stays (seconds). 0 = no trail.")]
        [Min(0f)] public float TrailLifetime = 0.4f;
        [Min(0f)] public float TrailWidth = 0.2f;
        public Color TrailColor = new Color(0.95f, 0.92f, 0.88f, 0.6f);
        [Tooltip("Flame at the back of the rocket.")]
        public Color ExhaustColor = new Color(1f, 0.6f, 0.15f, 0.9f);
        [Tooltip("Show a target ring on the ground where each rocket will land.")]
        public bool ShowLandingMark = true;
        public Color LandingMarkColor = new Color(1f, 0.25f, 0.2f, 0.55f);

        public override CompanionKind Kind => CompanionKind.Rocketeer;
        public override Companion Create() => new RocketeerCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return AtLevel(Damage, level) * AtLevel(Rockets, level) / AtLevel(Cooldown, level) + AtLevel(FireDps, level);
        }
    }
}
