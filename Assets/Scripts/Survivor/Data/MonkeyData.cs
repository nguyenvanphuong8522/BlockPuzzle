using UnityEngine;

namespace Survivor
{
    [CreateAssetMenu(menuName = "Survivor/Companion/Khỉ Ném Chuối", fileName = "Monkey")]
    public sealed class MonkeyData : CompanionData
    {
        [Header("Chỉ số theo cấp")]
        public float[] Damage = { 120, 160, 200, 260, 340 };
        [Tooltip("Bananas per throw, per level.")]
        public int[] Bananas = { 1, 1, 2, 2, 3 };
        [Tooltip("Seconds between throws, per level.")]
        public float[] Cooldown = { 2.0f, 1.8f, 1.6f, 1.4f, 1.2f };
        [Tooltip("How far a banana flies before coming back, per level.")]
        public float[] Range = { 5f, 5.5f, 6f, 6.5f, 7f };

        [Header("Quả chuối")]
        [Tooltip("Size of the banana on screen (longest side, world units). Was 0.55.")]
        [Min(0.1f)] public float BananaSize = 0.55f;
        [Tooltip("Enemies inside this circle around the banana are hit (world units). Was 0.35. Usually ~0.65 x Banana Size.")]
        [Min(0.05f)] public float BananaHitRadius = 0.35f;
        [Tooltip("Banana size per level, times Banana Size AND Banana Hit Radius (1 = as set above, 1.5 = half again " +
                 "bigger picture and hit circle).")]
        public float[] BananaScale = { 1f, 1.1f, 1.2f, 1.35f, 1.5f };

        [Header("Khác")]
        [Min(1f)] public float ThrowSpeed = 14f;
        [Tooltip("Angle between bananas when it throws several (degrees).")]
        [Min(0f)] public float SpreadDegrees = 18f;
        [Tooltip("Only enemies within this distance are targeted.")]
        [Min(0.5f)] public float SightRange = 9f;

        public override CompanionKind Kind => CompanionKind.Monkey;
        public override Companion Create() => new MonkeyCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return AtLevel(Damage, level) * AtLevel(Bananas, level) * 2f / AtLevel(Cooldown, level); // hits going out and coming back
        }
    }
}
