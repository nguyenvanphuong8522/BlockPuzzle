using UnityEngine;

namespace Survivor
{
    // Robin Hood, fusion of the slingshot frog and the conical-hat archer: shoots exactly like the archer (the fields inherited
    // from ArcherData), plus an ultimate every Ult Cooldown seconds: Ult Waves waves of Ult Bullets piercing bolts
    // spreading out all around, each snaking left and right so it sweeps through many enemies.
    [CreateAssetMenu(menuName = "Survivor/Companion/Robin Hood (hợp thể)", fileName = "FrogArcher")]
    public sealed class FrogArcherData : ArcherData
    {
        [Header("Tuyệt chiêu (ulti)")]
        [Tooltip("Seconds between two ultimates.")]
        [Min(1f)] public float UltCooldown = 20f;
        [Tooltip("Seconds after it joins before the first ultimate.")]
        [Min(0f)] public float UltFirstDelay = 4f;
        [Tooltip("Waves per ultimate.")]
        [Min(1)] public int UltWaves = 3;
        [Tooltip("Seconds between two waves.")]
        [Min(0f)] public float UltWaveGap = 0.4f;
        [Tooltip("Bolts per wave, spread evenly all around the companion (each wave is turned a little).")]
        [Min(1)] public int UltBullets = 5;
        [Tooltip("Damage of a bolt to each enemy it passes through (once per enemy per bolt).")]
        [Min(0f)] public float UltDamage = 450f;
        [Tooltip("Forward speed of a bolt (world units / second).")]
        [Min(0.5f)] public float UltSpeed = 6.5f;
        [Tooltip("How long a bolt lives (seconds): hunting, piercing and circling enemies all that time, then it fades.")]
        [Min(0.1f)] public float UltLifetime = 3.5f;

        [Header("Tuyệt chiêu: đường bay thông minh")]
        [Tooltip("Seconds the bolts fly straight out in their fan before they start hunting.")]
        [Min(0f)] public float UltLaunchTime = 0.15f;
        [Tooltip("A bolt looks for its next enemy within this distance of itself (world units).")]
        [Min(0.5f)] public float UltSeekRange = 8f;
        [Tooltip("How fast a bolt can turn (degrees / second). Lower = wide graceful curves, higher = sharp turns.")]
        [Min(30f)] public float UltTurnRate = 420f;
        [Tooltip("Extra left-right swing while it flies to an enemy (degrees). 0 = it goes smoothly straight at it.")]
        [Range(0f, 80f)] public float UltWiggle = 20f;
        [Tooltip("Swings per second of that wiggle.")]
        [Min(0f)] public float UltWaveFrequency = 1.4f;
        [Tooltip("When every enemy around has already been hit by a bolt (few enemies), it circles the nearest one at " +
                 "this distance (world units).")]
        [Min(0.2f)] public float UltOrbitRadius = 1.1f;
        [Tooltip("While circling an enemy, it hits it again every this many seconds.")]
        [Min(0.05f)] public float UltOrbitHitInterval = 0.4f;
        [Tooltip("Enemies this close to a bolt are hit (world units, plus the enemy's own radius).")]
        [Min(0.05f)] public float UltHitRadius = 0.45f;
        [Tooltip("Knockback of a bolt.")]
        [Min(0f)] public float UltKnockback = 1.5f;

        [Header("Tuyệt chiêu: hình")]
        [Tooltip("Length of a bolt (the arrow picture, bigger).")]
        [Min(0.1f)] public float UltBulletSize = 1.2f;
        [Tooltip("Glow behind each bolt.")]
        public Color UltGlowColor = new Color(0.5f, 1f, 0.35f, 0.45f);
        [Min(0f)] public float UltGlowSize = 0.55f;
        [Tooltip("Trail of a bolt (alpha = strength at the newest end).")]
        public Color UltTrailColor = new Color(0.55f, 1f, 0.4f, 0.75f);
        [Tooltip("How long a trail point stays (seconds). 0 = no trail.")]
        [Min(0f)] public float UltTrailLifetime = 0.35f;
        [Min(0f)] public float UltTrailWidth = 0.22f;
        [Tooltip("Dark edge around the trail (world units on each side, 0 = none) so it stands out on top of enemies.")]
        [Min(0f)] public float UltTrailOutline = 0.025f;
        public Color UltTrailOutlineColor = new Color(0.08f, 0.25f, 0.06f, 0.9f);

        [Header("Thanh hồi chiêu tuyệt chiêu")]
        [Tooltip("Countdown bar under its feet, like the Monkey King's (world units): fills up while the ultimate " +
                 "recharges, blinks when ready, drains while the waves fire. Width 0 = hidden.")]
        [Min(0f)] public float BarWidth = 0.8f;
        [Min(0.02f)] public float BarHeight = 0.09f;
        [Tooltip("Height of the bar relative to its feet (negative = below the feet).")]
        public float BarOffsetY = -0.12f;
        [Min(0f)] public float BarOutline = 0.02f;
        public Color BarColor = new Color(0.45f, 0.95f, 0.35f);
        public Color BarBackground = new Color(0.15f, 0.15f, 0.15f, 0.85f);
        [Tooltip("Bar color while the ultimate is ready / firing (blinks).")]
        public Color BarReadyColor = new Color(1f, 0.95f, 0.6f);

        public override CompanionKind Kind => CompanionKind.FrogArcher;
        public override Companion Create() => new FrogArcherCompanion(this);

        public override float AttackPerSecond(int level)
        {
            return base.AttackPerSecond(level) + UltWaves * UltBullets * UltDamage / UltCooldown;
        }
    }
}
