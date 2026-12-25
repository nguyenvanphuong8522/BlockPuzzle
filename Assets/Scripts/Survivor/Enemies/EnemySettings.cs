using UnityEngine;

namespace Survivor
{
    // Rules shared by every normal enemy type: Assets/Resources/EnemySettings.asset (live-tunable in Play mode) -
    // horde interval, elite schedule / look / rewards, ranged movement, swarm, hit squash and knockback.
    // Each type has its own Assets/Resources/Enemies/<Id>/<Id>_Settings.asset (its
    // knockback, its shots) and <Id>_Stats.asset. The boss has BossStats / BossSettings.
    [CreateAssetMenu(menuName = "Survivor/Enemy Settings (shared)", fileName = "EnemySettings")]
    public sealed class EnemySettings : ScriptableObject
    {
        [Header("Xuất hiện")]
        [Tooltip("Seconds between two automatic hordes (a circle of enemies closing in). Off while the spawn timeline replaces them.")]
        [Min(5f)] public float HordeInterval = 60f;

        [Header("Quái tinh anh (elite)")]
        [Tooltip("Now and then a big, tough copy of a normal enemy comes in: tinted, with a glow and its own health bar. " +
                 "It drops a chest and a pile of gems.")]
        public bool EliteEnabled = true;
        [Tooltip("Seconds into the run before the first elite.")]
        [Min(0f)] public float EliteFirstTime = 75f;
        [Tooltip("Average seconds between two elites (± Elite Interval Jitter).")]
        [Min(3f)] public float EliteInterval = 50f;
        [Min(0f)] public float EliteIntervalJitter = 10f;
        [Tooltip("Elites per appearance at the start; +1 every Elite Extra Every minutes. 0 = never more.")]
        [Min(1)] public int EliteCount = 1;
        [Min(0f)] public float EliteExtraEveryMinutes = 4f;
        [Tooltip("Tint of the elite sprite.")]
        public Color EliteTint = new Color(1f, 0.78f, 0.55f);
        [Tooltip("Glow under its feet (pulses).")]
        public Color EliteGlow = new Color(1f, 0.2f, 0.05f, 0.65f);
        [Tooltip("Health bar over its head: width (× its size), height, colors.")]
        [Min(0f)] public float EliteBarWidth = 1.6f;
        [Min(0.02f)] public float EliteBarHeight = 0.12f;
        public Color EliteBarColor = new Color(1f, 0.3f, 0.25f);
        public Color EliteBarBackground = new Color(0.1f, 0.1f, 0.1f, 0.8f);
        [Tooltip("Text over the hero when an elite comes in (empty = none).")]
        public string EliteAnnounce = "announce.elite";
        public Color EliteAnnounceColor = new Color(1f, 0.55f, 0.25f);
        [Header("Quái tinh anh: phần thưởng")]
        [Tooltip("Chance (percent) to drop a chest.")]
        [Range(0f, 100f)] public float EliteChestChance = 0f;
        [Tooltip("Extra experience dropped as a line of gems toward the hero.")]
        [Min(0)] public int EliteBonusXp = 30;
        [Min(1)] public int EliteBonusGems = 10;
        [Tooltip("Chance (percent) to also drop a drumstick (heal).")]
        [Range(0f, 100f)] public float EliteHealChance = 0f;

        [Header("Quái bắn xa (chung; khoảng cách, nhịp bắn, đạn: ở Settings của từng loại)")]
        [Tooltip("Comfort zone around Keep Distance: inside it, it stops walking in/out and circles the hero.")]
        [Min(0.05f)] public float RangedDistanceSlack = 0.8f;
        [Tooltip("Speed while circling around the hero, compared to its walking speed (0 = stands still).")]
        [Range(0f, 1f)] public float RangedStrafeSpeed = 0.45f;
        [Tooltip("Speed while backing off, compared to its walking speed.")]
        [Range(0f, 2f)] public float RangedRetreatSpeed = 0.8f;
        [Tooltip("Only shoot when it is on the screen (fair: you can see who is shooting).")]
        public bool RangedOnlyOnScreen = true;

        [Header("Xuất hiện trong màn hình (SpawnTimeline: Vùng xuất hiện = Trong màn hình)")]
        [Tooltip("On-screen spawns never come closer to the hero than this (world units).")]
        [Min(0f)] public float OnScreenMinDistance = 3.5f;
        [Tooltip("Keep on-screen spawns this far inside the screen edge (world units).")]
        [Min(0f)] public float OnScreenEdgeMargin = 0.6f;
        [Tooltip("Seconds the red X blinks on the spot before the enemy appears there.")]
        [Min(0f)] public float TelegraphDelay = 0.8f;
        [Tooltip("Blinks per second of the red X.")]
        [Min(0f)] public float TelegraphBlinkRate = 6f;
        [Tooltip("Opacity of the X in the bright part of a blink (times Telegraph Color's alpha).")]
        [Range(0f, 1f)] public float TelegraphBlinkOnOpacity = 1f;
        [Tooltip("Opacity of the X in the dim part of a blink (times Telegraph Color's alpha). 0 = it vanishes.")]
        [Range(0f, 1f)] public float TelegraphBlinkOffOpacity = 0.35f;
        [Tooltip("Size of the red X (world units, corner to corner).")]
        [Min(0.05f)] public float TelegraphSize = 0.55f;
        [Tooltip("Thickness of the two strokes of the X (world units).")]
        [Min(0.01f)] public float TelegraphThickness = 0.1f;
        public Color TelegraphColor = new Color(1f, 0.12f, 0.1f, 0.95f);

        [Header("Đàn quái bay ngang (sự kiện Swarm trong SpawnTimeline)")]
        [Tooltip("Flight speed (world units per second).")]
        [Min(0.5f)] public float SwarmSpeed = 7f;
        [Tooltip("Width of the swarm across its path (world units).")]
        [Min(0f)] public float SwarmWidth = 5f;
        [Tooltip("Length of the swarm along its path (world units).")]
        [Min(0f)] public float SwarmDepth = 4f;
        [Tooltip("The swarm's path passes this far from the hero at most (random). 0 = straight through the hero.")]
        [Min(0f)] public float SwarmAimOffset = 1f;
        [Tooltip("On = the swarm flies as a tight block: rows of enemies packed like a honeycomb, all at the same speed, " +
                 "so it keeps its shape all the way across. Off = scattered at random in Swarm Width x Swarm Depth.")]
        public bool SwarmFormation = true;
        [Tooltip("Formation: enemies per row, across the path (the block gets longer with more enemies).")]
        [Range(1, 20)] public int SwarmColumns = 4;
        [Tooltip("Formation: gap between two neighbours, times the enemy's body width (1 = bodies just touching).")]
        [Range(0.5f, 3f)] public float SwarmSpacing = 1.05f;
        [Tooltip("Knockback on flying enemies (swarms, marching walls / groups), times the normal knockback. " +
                 "Low = hits don't knock them out of their block. 1 = like any enemy.")]
        [Range(0f, 1f)] public float SwarmKnockbackMultiplier = 0.15f;

        [Header("Giãn cách quái")]
        [Tooltip("How far apart enemies keep, times the sum of their two radii (1 = bodies just touching, 1.3 = a gap " +
                 "of 30%). Up to 2 (larger can't be seen by the neighbour search).")]
        [Range(0.5f, 2f)] public float SeparationScale = 1f;
        [Tooltip("How hard they push apart each frame (0.5 = the old value). Higher = they spread out faster but jitter " +
                 "more in a dense crowd.")]
        [Range(0.05f, 1f)] public float SeparationStrength = 0.5f;
        [Tooltip("Fastest they can be pushed apart (world units / second). Lower = calmer crowds (less shaking) but they " +
                 "overlap a bit more when pressed together. 0 = no limit (the old behaviour).")]
        [Min(0f)] public float SeparationMaxSpeed = 3f;
        [Tooltip("Enemies about straight above / below the hero (closer than this sideways, world units) keep facing one " +
                 "side instead of flipping left / right every frame.")]
        [Min(0f)] public float FacingDeadZone = 0.35f;
        [Tooltip("Walking into a neighbour that is touching: how much of that push-in is removed (1 = all: it goes " +
                 "around or waits behind; 0 = the old shoving). Calms dense crowds.")]
        [Range(0f, 1f)] public float CrowdSlide = 1f;
        [Tooltip("Enemies touching the hero stop walking into him (they still hurt him). Off = they keep pushing in.")]
        public bool StopAtHero = true;
        [Tooltip("The hero walking into enemies shoves them out of his way (never the boss). His weight is his radius x " +
                 "this, against each enemy's radius x Collision Weight: heavier than it = it moves aside at once, " +
                 "lighter = it barely moves and he walks into it. 0 = off: he walks through enemies (the old behaviour).")]
        [Range(0f, 20f)] public float HeroPushWeight = 3f;
        [Tooltip("Most neighbours one enemy looks at each frame to keep apart from (24 = the old value). Too low and a " +
                 "dense crowd sees only part of its neighbours, so it packs into a lump. Costs more only where it is dense.")]
        [Range(8, 96)] public int SeparationMaxNeighbors = 48;
        [Tooltip("It stops after pushing away from this many overlapping neighbours (6 = the old value). Higher = packed " +
                 "enemies spread out more firmly.")]
        [Range(2, 24)] public int SeparationMaxOverlaps = 10;
        [Tooltip("Seconds the push apart is smoothed over. A heavy enemy (Collision Weight) ploughing through lighter ones " +
                 "pushes them on one frame and not the next: without smoothing they shake. Higher = smoother but softer " +
                 "(they overlap a bit longer). 0 = off (the old behaviour).")]
        [Range(0f, 0.2f)] public float SeparationSmoothing = 0.05f;

        [Header("Đi vòng đám đông (flow field)")]
        [Tooltip("How much enemies follow the flow field (the fastest way to the hero around crowds) instead of " +
                 "walking straight at him. 0 = off: straight at the hero (the old behaviour); 1 = only the field.")]
        [Range(0f, 1f)] public float FlowStrength = 0.7f;
        [Tooltip("How much slower walking through a packed cell is than through an empty one (cost = 1 + this x how " +
                 "much of the cell enemies cover). Higher = they go further round crowds.")]
        [Range(0f, 30f)] public float FlowCrowdCost = 15f;
        [Tooltip("Cells (1 world unit) on each side of the field, centred on the hero. Enemies outside it walk straight. " +
                 "Bigger = sees further, costs more (48: ~0.1 ms per update).")]
        [Range(16, 128)] public int FlowGridSize = 48;
        [Tooltip("Seconds between two updates of the field.")]
        [Range(0.02f, 0.5f)] public float FlowInterval = 0.1f;
        [Tooltip("Seconds the crowd density is smoothed over. Low = reacts fast but the crowd can swing from one side " +
                 "to the other; high = steadier.")]
        [Range(0f, 2f)] public float FlowSmoothing = 0.4f;
        [Tooltip("Closer to the hero than this (world units), enemies walk straight at him (the field is too coarse there).")]
        [Range(0f, 6f)] public float FlowNearHero = 2f;
        [Tooltip("On = elites do not look for a way round crowds: they walk straight at the hero (no flow field, no " +
                 "turn limit) and shove lighter enemies aside (their weight: Elite Collision Weight Multiplier in <Id>_Stats). " +
                 "Off = they follow the flow field like normal enemies.")]
        public bool EliteGoStraight = true;
        [Tooltip("Same for bosses (also never held up by lighter enemies). On = straight at the hero (how bosses always " +
                 "walked). Off = the boss follows the flow field and turns at Turn Speed like a normal enemy.")]
        public bool BossGoStraight = true;
        [Tooltip("How fast walking enemies turn toward the way they want to go (degrees per second), so a change of the " +
                 "field (the hero moving) bends their path instead of the whole crowd snapping round on one frame. Near the " +
                 "hero they turn up to 4x faster, so they still keep up with him. 0 = turn at once (the old behaviour). " +
                 "Not ranged enemies, flyers or bosses.")]
        [Range(0f, 1080f)] public float TurnSpeed = 240f;
        [Tooltip("Each enemy's turn speed differs by up to this share (0.35 = 65% to 135%), so a crowd does not turn in step.")]
        [Range(0f, 0.9f)] public float TurnSpeedVariation = 0.35f;

        [Header("Số sát thương: gộp")]
        [Tooltip("Which enemies add their hits into one number instead of one number per hit (a boss hit by everything " +
                 "at once otherwise sprays dozens of numbers). The hero's own damage numbers are never merged.")]
        public DamageNumberMerge MergeNumbers = DamageNumberMerge.BossAndElite;
        [Tooltip("For this long after a number appears (seconds), further hits on the same enemy add into it (it pops a " +
                 "little each time); then it flies off and the next hit starts a new one. Longer = fewer, bigger numbers.")]
        [Range(0.05f, 1.5f)] public float MergeWindow = 0.3f;
        [Tooltip("On = critical hits add into the same number too (it turns into a crit number). Off = each crit keeps " +
                 "its own big yellow number.")]
        public bool MergeCrits;
        [Tooltip("How much a merged number grows for an instant when a hit adds into it (1 = no pop).")]
        [Range(1f, 2f)] public float MergePop = 1.25f;

        [Header("Chớp trắng khi trúng đòn (boss: ở BossSettings)")]
        [Tooltip("Normal enemies: seconds they turn white when hit. 0 = no flash.")]
        [Min(0f)] public float HitFlashTime = 0.06f;
        [Tooltip("Normal enemies: after a flash, at least this many seconds of normal look before the next one, so a " +
                 "stream of hits blinks instead of keeping them white. 0 = white the whole time they are being hit.")]
        [Min(0f)] public float HitFlashGap = 0.15f;
        [Tooltip("Normal enemies: how white the flash is (1 = fully white, 0.5 = half way).")]
        [Range(0f, 1f)] public float HitFlashStrength = 0.75f;
        [Tooltip("Elites: seconds they turn white when hit. 0 = no flash.")]
        [Min(0f)] public float EliteHitFlashTime = 0.06f;
        [Tooltip("Elites: normal look between two flashes (seconds). Elites are hit a lot, so keep this longer.")]
        [Min(0f)] public float EliteHitFlashGap = 0.25f;
        [Tooltip("Elites: how white the flash is (1 = fully white).")]
        [Range(0f, 1f)] public float EliteHitFlashStrength = 0.6f;

        [Header("Co rúm khi trúng đòn")]
        [Tooltip("How long an enemy (or boss) squashes when hit and survives (seconds). The killing hit never squashes.")]
        [Min(0f)] public float HitSquashTime = 0.14f;
        [Tooltip("How much it squashes: 0.12 = 12% shorter (and a bit wider) at the peak. 0 = off.")]
        [Range(0f, 0.5f)] public float HitSquashAmount = 0.12f;

        [Header("Đẩy lùi quái (knockback)")]
        [Tooltip("Only when the hit does NOT kill. Multiplies every weapon's push (0 = no knockback).")]
        [Min(0f)] public float KnockbackStrength = 2.5f;
        [Tooltip("How fast the push dies out. Lower = enemies slide back further.")]
        [Min(0.5f)] public float KnockbackDecay = 7f;
        [Tooltip("Cap on the push speed, so fast-firing weapons can't launch enemies across the screen.")]
        [Min(0f)] public float KnockbackMaxSpeed = 9f;
        [Tooltip("While pushed faster than this, the enemy stops walking toward the hero (0 = it never stops).")]
        [Min(0f)] public float KnockbackStunSpeed = 2f;

        public static EnemySettings LoadOrDefault()
        {
            var settings = Resources.Load<EnemySettings>("EnemySettings");
            return settings != null ? settings : CreateInstance<EnemySettings>();
        }
    }
}
