using UnityEngine;

namespace Survivor
{
    // How ONE enemy type behaves: Assets/Resources/Enemies/<Id>/<Id>_Settings.asset (its numbers for balancing are in
    // <Id>_Stats.asset next to it). Live-tunable in Play mode. When / how often it spawns is set in SpawnTimeline (Phases).
    // Rules shared by every type (elite schedule, swarm, knockback...) are in EnemySettings.asset.
    // Shape of a ranged enemy's shot (EnemyBulletSystem).
    public enum EnemyShotShape
    {
        [InspectorName("Viên tròn")] Ball,
        [InspectorName("Đạn dài (giáo / kim)")] Lance,
    }

    [CreateAssetMenu(menuName = "Survivor/Enemy Type Settings", fileName = "Enemy_Settings")]
    public sealed class EnemyTypeSettings : ScriptableObject, IHasEditorPreview
    {
        [Header("Editor")]
        [Tooltip("Picture shown for this asset in the Game Config window and the Inspector. Editor only: the game never " +
                 "uses it and it is not packed into a build. Fill empty ones: Survivor/Editor Previews/Fill Empty.")]
        public EditorPreview PreviewImage;
        EditorPreview IHasEditorPreview.Preview { get => PreviewImage; set => PreviewImage = value; }

        [Header("Tinh anh")]
        [Tooltip("Can come as an elite (big tough copy).")]
        public bool CanBeElite = true;

        [Header("Vùng độc khi chết")]
        [Tooltip("When it dies it leaves a poison pool on the ground that hurts the hero standing in it (PoisonPoolSystem).")]
        public bool LeavesPoison;
        [Tooltip("Radius of the pool (world units). Elites leave one Elite Poison Scale times bigger.")]
        [Min(0.1f)] public float PoisonRadius = 1.1f;
        [Min(1f)] public float PoisonEliteScale = 1.6f;
        [Tooltip("How long the pool stays (seconds), fading out at the end.")]
        [Min(0.2f)] public float PoisonDuration = 4f;
        [Tooltip("Damage to the hero each tick while standing in the pool.")]
        [Min(0f)] public float PoisonDamage = 4f;
        [Tooltip("Seconds between two damage ticks.")]
        [Min(0.05f)] public float PoisonTickInterval = 0.5f;
        [Tooltip("Height / width of the pool (the ground is seen at an angle).")]
        [Range(0.3f, 1f)] public float PoisonSquash = 0.65f;
        public Color PoisonColor = new Color(0.55f, 0.15f, 0.8f, 0.45f);
        [Tooltip("Pulsing rim of the pool.")]
        public Color PoisonEdgeColor = new Color(0.8f, 0.4f, 1f, 0.85f);
        [Tooltip("Bubbles that swell and pop in the pool.")]
        public Color PoisonBubbleColor = new Color(0.88f, 0.62f, 1f, 0.9f);
        [Tooltip("Number of bubbles in a pool.")]
        [Range(0, 12)] public int PoisonBubbles = 6;

        [Header("Chết lăn đi")]
        [Tooltip("On = when killed it does not shatter: the whole body tumbles away the way the killing hit pushed it " +
                 "(away from the hero when the hit has no direction), spinning and hopping, then fades. Only on death: " +
                 "normal hits keep the usual knockback.")]
        public bool DeathRoll;
        [Tooltip("Start speed of the roll (world units / s).")]
        [Min(0f)] public float RollSpeed = 9f;
        [Tooltip("How fast the roll slows down (higher = stops sooner).")]
        [Min(0f)] public float RollFriction = 2.5f;
        [Tooltip("Seconds the body stays before it is gone (fades out over the last third).")]
        [Min(0.1f)] public float RollTime = 1.1f;
        [Tooltip("Turns per world unit rolled (1 = a full turn for every unit).")]
        [Min(0f)] public float RollSpin = 0.6f;
        [Tooltip("Height of the hops while it tumbles, in body radii (0 = slides flat).")]
        [Min(0f)] public float RollHop = 0.35f;
        [Tooltip("Hops per second at full speed.")]
        [Min(0f)] public float RollHopRate = 5f;
        [Tooltip("Random spread of the roll direction (degrees, ±).")]
        [Range(0f, 90f)] public float RollSpread = 15f;

        [Header("Phản ứng khi trúng đòn")]
        [Tooltip("How much it gets pushed back by hits, compared to other enemies (0 = not at all, 1 = normal).")]
        [Min(0f)] public float KnockbackScale = 1f;

        [Header("Va chạm với quái khác")]
        [Tooltip("Weight when it bumps into other enemies (1 = normal; size counts too). Heavier than a neighbour = it " +
                 "shoves that one aside and walks on instead of going around or waiting behind it; lighter = it gets " +
                 "pushed away. E.g. 4 on a fast fish makes it plough through a crowd of crabs. Elites: times Elite " +
                 "Collision Weight Multiplier (_Stats).")]
        [Range(0.1f, 10f)] public float CollisionWeight = 1f;

        [Header("Số sát thương")]
        [Tooltip("Size of the damage numbers on this type, times Enemy Number Scale (PlayerTuning).")]
        [Min(0.1f)] public float NumberScale = 1f;
        [Tooltip("Numbers start this much higher above its center (world units), e.g. for a big body.")]
        public float NumberHeight = 0f;
        [Tooltip("How far around the hit numbers may appear, times Number Spawn Radius (PlayerTuning); bigger body = wider.")]
        [Min(0f)] public float NumberSpread = 1f;
        [Tooltip("On = use Number Color below instead of Enemy Number Color (PlayerTuning).")]
        public bool OwnNumberColor;
        public Color NumberColor = Color.white;

        [Header("Máu")]
        [Tooltip("On = it bleeds Blood Color below. Off = the shared Enemy Color (BloodSettings).")]
        public bool OwnBloodColor;
        public Color BloodColor = new Color(0.8f, 0.1f, 0.1f, 1f);

        [Header("Bắn xa (chỉ dùng nếu loại này bắn xa)")]
        [Tooltip("Distance it tries to keep from the hero (world units): walks in when farther, backs off when closer.")]
        [Min(0.5f)] public float KeepDistance = 5f;
        [Tooltip("Seconds between two shots (each one ± 15% so they don't shoot in sync).")]
        [Min(0.1f)] public float ShotInterval = 2.6f;
        [Tooltip("It only shoots when the hero is within this distance.")]
        [Min(0.5f)] public float ShootRange = 8f;
        [Tooltip("Where shots come out, from the body center in body radii: x = toward the hero (the art faces it), " +
                 "y = up. The squid's snout mouth is about (1.0, 0.11).")]
        public Vector2 MuzzleOffset = new Vector2(0f, -0.12f);
        [Tooltip("How long it puffs up before shooting (a warning you can see), seconds.")]
        [Min(0f)] public float Windup = 0.35f;
        [Tooltip("Shot: speed, hit radius, lifetime.")]
        [Min(0.5f)] public float ShotSpeed = 5.5f;
        [Min(0.02f)] public float ShotRadius = 0.2f;
        [Min(0.1f)] public float ShotLifetime = 3f;
        [Tooltip("Drawn size of the shot (world units).")]
        [Min(0.05f)] public float ShotSize = 0.45f;
        [Tooltip("Color of the shot (and its splash).")]
        public Color ShotColor = new Color(1f, 0.12f, 0.08f, 1f);
        [Tooltip("Glow around the shot (alpha = how strong). It pulses a little.")]
        public Color ShotGlowColor = new Color(1f, 0.2f, 0.1f, 0.4f);
        [Tooltip("Size of the glow compared to the shot.")]
        [Min(1f)] public float ShotGlowSize = 2.2f;
        [Tooltip("Bright center of the shot.")]
        public Color ShotCoreColor = new Color(1f, 0.92f, 0.75f, 1f);

        [Header("Đạn dài (Shot Shape = Lance)")]
        [Tooltip("Ball = round shot that swells at the mouth (squid). Lance = ONE long thin shot (spear, bill, needle) " +
                 "flying straight, drawn along its direction and hurting along its whole length; before it fires a thin " +
                 "warning line shows where it will go.")]
        public EnemyShotShape ShotShape = EnemyShotShape.Ball;
        [Tooltip("Length of the lance (world units).")]
        [Min(0.2f)] public float LanceLength = 2.4f;
        [Tooltip("Width of the lance: drawn and hit width (world units).")]
        [Min(0.02f)] public float LanceWidth = 0.22f;
        [Tooltip("Picture of the lance, pointing right (its width is stretched to Lance Length). Empty = drawn as a " +
                 "glowing bar with Shot Color / Glow / Core.")]
        public Sprite LanceSprite;
        [Tooltip("The warning line follows the hero during the windup, then stops following for this many seconds " +
                 "before the shot (the hero can step out of it). 0 = follows until it fires.")]
        [Min(0f)] public float AimLockTime = 0.3f;
        [Tooltip("Length of the warning line (world units).")]
        [Min(0.5f)] public float TelegraphLength = 10f;
        [Tooltip("Width of the warning line (world units).")]
        [Min(0.01f)] public float TelegraphWidth = 0.07f;
        [Tooltip("Color of the warning line (alpha = how strong at the end of the windup).")]
        public Color TelegraphColor = new Color(1f, 0.15f, 0.1f, 0.6f);

        public static EnemyTypeSettings CreateDefault(EnemyDefinition def)
        {
            var s = CreateInstance<EnemyTypeSettings>();
            s.name = def.Id + "_Settings";
            return s;
        }
    }
}
