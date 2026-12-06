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
        [Tooltip("Time between the fists of a combo (seconds).")]
        [Min(0f)] public float ComboGap = 0.14f;
        [Tooltip("Push of a fist hit.")]
        [Min(0f)] public float Knockback = 7f;
        [Tooltip("Fist leaves from this far in front of the kangaroo (world units).")]
        [Min(0f)] public float LaunchOffset = 0.45f;

        [Header("Hiệu ứng")]
        public Color StreakColor = new Color(1f, 0.45f, 0.35f, 0.45f);
        public Color HitColor = new Color(1f, 0.85f, 0.6f, 0.95f);
        [Tooltip("Screen shake per fist hit (0 = none).")]
        [Min(0f)] public float ScreenShake = 0.03f;

        public override CompanionKind Kind => CompanionKind.KangarooBoxer;
        public override Companion Create() => new KangarooBoxerCompanion(this);
    }
}
