using UnityEngine;

namespace Survivor
{
    // Kangaroo boxer: stays next to the hero and punches a red boxing-glove fist at the nearest enemy. The fist flies a
    // short way, hits the enemies it passes through (Pierce) with a strong push, then vanishes.
    [CreateAssetMenu(menuName = "Survivor/Companion/Chuột Túi Đấm Bốc", fileName = "KangarooBoxer")]
    public sealed class KangarooBoxerData : CompanionData
    {
        [Header("Chỉ số theo cấp")]
        [Tooltip("Damage of one fist, per level.")]
        public float[] Damage = { 200, 260, 340, 440, 580 };
        [Tooltip("Seconds between attacks, per level.")]
        public float[] Cooldown = { 1.5f, 1.4f, 1.3f, 1.15f, 1.0f };
        [Tooltip("Fists per attack (a one-two combo), per level.")]
        public int[] Punches = { 1, 1, 2, 2, 3 };
        [Tooltip("Enemies one fist can hit before it stops, per level.")]
        public int[] Pierce = { 2, 2, 3, 3, 4 };

        [Header("Nắm đấm")]
        [Tooltip("It only attacks enemies within this distance (world units).")]
        [Min(0.5f)] public float Range = 5.5f;
        [Tooltip("How far a fist flies before it vanishes (world units): a short punch.")]
        [Min(0.3f)] public float FistReach = 3.6f;
        [Tooltip("Fist speed (world units per second).")]
        [Min(0.5f)] public float FistSpeed = 16f;
        [Tooltip("Radius of the fist's hit circle (world units).")]
        [Min(0.05f)] public float FistRadius = 0.38f;
        [Tooltip("Drawn height of the fist (world units).")]
        [Min(0.05f)] public float FistSize = 0.7f;
        [Tooltip("Time between the fists of a combo (seconds). 0 = all fists of the combo leave together.")]
        [Min(0f)] public float ComboGap = 0.14f;
        [Tooltip("Angle between two neighbouring fists of a combo (degrees). The fan is centered on the target: " +
                 "2 fists = half each side of the aim, 3 = left, middle, right. 0 = every fist goes straight at the target.")]
        [Range(0f, 90f)] public float ComboSpread = 20f;
        [Tooltip("Distance between the two hands (world units): the fists of a combo leave alternately from the left " +
                 "and the right hand.")]
        [Min(0f)] public float HandSpacing = 0.24f;
        [Tooltip("Push of a fist hit.")]
        [Min(0f)] public float Knockback = 7f;
        [Tooltip("Fist leaves from this far in front of the kangaroo (world units).")]
        [Min(0f)] public float LaunchOffset = 0.45f;

        [Header("Lao tới (như Heo Chùy)")]
        [Tooltip("On = it dashes to the nearest enemy, punches its combo forward from there, waits Stay Time and runs back " +
                 "to the hero. Off = it punches from its place next to the hero.")]
        public bool DashToTarget = true;
        [Tooltip("Speed when dashing to the enemy (world units per second).")]
        [Min(0.5f)] public float DashSpeed = 18f;
        [Tooltip("Speed when running back next to the hero.")]
        [Min(0.5f)] public float ReturnSpeed = 16f;
        [Tooltip("Longest a dash may last (seconds); it punches from wherever it is when the time is up.")]
        [Min(0.05f)] public float MaxDashTime = 0.35f;
        [Tooltip("It stops this far from the enemy and punches from there (world units). Keep it under Fist Reach.")]
        [Min(0f)] public float DashStopDistance = 1.2f;
        [Tooltip("How long it stays once every fist of the combo has finished flying, before running back (seconds). " +
                 "0 = as soon as the last fist is done.")]
        [Min(0f)] public float StayTime = 0.12f;

        [Header("Hiệu ứng")]
        public Color StreakColor = new Color(1f, 0.45f, 0.35f, 0.45f);
        public Color HitColor = new Color(1f, 0.85f, 0.6f, 0.95f);
        [Tooltip("Screen shake per fist hit (0 = none).")]
        [Min(0f)] public float ScreenShake = 0.03f;

        public override CompanionKind Kind => CompanionKind.KangarooBoxer;
        public override Companion Create() => new KangarooBoxerCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return AtLevel(Damage, level) * AtLevel(Punches, level) / AtLevel(Cooldown, level);
        }
    }
}
