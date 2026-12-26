using UnityEngine;

namespace Survivor
{
    [CreateAssetMenu(menuName = "Survivor/Companion/Xạ Thủ Nhí", fileName = "Gunner")]
    public sealed class GunnerData : CompanionData
    {
        [Header("Chỉ số theo cấp")]
        public float[] Damage = { 30f, 40f, 50f, 70f, 90f };
        [Tooltip("Shooting range, per level.")]
        public float[] Range = { 6f, 6.5f, 7f, 7.5f, 8f };
        [Tooltip("Enemies a bullet passes through, per level.")]
        public int[] Pierce = { 0, 0, 1, 1, 2 };
        [Tooltip("Random spread of each bullet (degrees, ±), per level.")]
        public float[] SpreadDegrees = { 8f, 7f, 6f, 5f, 4f };

        [Header("Khác")]
        [Tooltip("Seconds between two shots.")]
        [Min(0.02f)] public float FireInterval = 0.14f;
        [Min(1f)] public float BulletSpeed = 16f;
        public Color TracerColor = new Color(1f, 0.9f, 0.5f, 0.85f);

        [Header("Súng")]
        [Tooltip("Drawn height of the gun (world units).")]
        [Min(0.05f)] public float GunSize = 0.24f;
        [Tooltip("Where the hands hold the gun, from the gunner's center (world units, scaled by Body Scale). " +
                 "x is toward the side it aims at (mirrored when it aims left), y is up.")]
        public Vector2 HandsOffset = new Vector2(0.17f, 0f);
        [Tooltip("The gun's center sits this far in front of the hands; the muzzle this far in front of its center " +
                 "(bullets and the flash start at the muzzle).")]
        public float GripOffset = 0.1f;
        public float MuzzleOffset = 0.2f;
        [Tooltip("Size of the muzzle flash (world units).")]
        [Min(0f)] public float FlashSize = 0.24f;
        [Tooltip("How far the gun kicks back on each shot (world units).")]
        [Min(0f)] public float Recoil = 0.05f;

        public override CompanionKind Kind => CompanionKind.Gunner;
        public override Companion Create() => new GunnerCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return AtLevel(Damage, level) / FireInterval;
        }
    }
}
