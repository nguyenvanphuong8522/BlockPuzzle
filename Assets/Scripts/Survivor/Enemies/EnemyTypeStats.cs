using UnityEngine;

namespace Survivor
{
    // Stats of ONE enemy type (numbers for balancing): Assets/Resources/Enemies/<Id>/<Id>_Stats.asset.
    // How that type behaves is in <Id>_Settings.asset next to it. Live-tunable in Play mode (applies to enemies
    // spawned after the change). Rules shared by every type are in EnemyStats.asset / EnemySettings.asset.
    [CreateAssetMenu(menuName = "Survivor/Enemy Type Stats", fileName = "Enemy_Stats")]
    public sealed class EnemyTypeStats : ScriptableObject, IHasEditorPreview
    {
        [Header("Editor")]
        [Tooltip("Picture shown for this asset in the Game Config window and the Inspector. Editor only: the game never " +
                 "uses it and it is not packed into a build. Fill empty ones: Survivor/Editor Previews/Fill Empty.")]
        public EditorPreview PreviewImage;
        EditorPreview IHasEditorPreview.Preview { get => PreviewImage; set => PreviewImage = value; }

        [Header("Chỉ số")]
        [Tooltip("Health at the start of the run (grows over time: EnemyStats Hp Growth Per Minute).")]
        [Min(1f)] public float Hp = 100f;
        [Tooltip("Walking speed (world units / second).")]
        [Min(0f)] public float Speed = 1.5f;
        [Tooltip("Damage when it touches the hero.")]
        [Min(0f)] public float Damage = 5f;
        [Tooltip("Body size for collisions (world units): hits, touching the hero, keeping apart. Does not change the art " +
                 "when Sprite Height is set (debug \"Hiện bán kính quái\" shows it).")]
        [Min(0.05f)] public float Radius = 0.35f;
        [Tooltip("Drawn height of its art (world units), independent of Radius. 0 = from Radius (Radius x 2 x Sprite " +
                 "Scale in SpriteCatalog). Elites are drawn Elite Size Multiplier times bigger. Applies live.")]
        [Min(0f)] public float SpriteHeight;

        [Header("Khi là tinh anh (hệ số so với con thường)")]
        [Min(0.1f)] public float EliteHpMultiplier = 15f;
        [Min(0f)] public float EliteDamageMultiplier = 1.5f;
        [Min(0.1f)] public float EliteSpeedMultiplier = 0.9f;
        [Tooltip("Bigger: drawn size and hit size.")]
        [Min(0.5f)] public float EliteSizeMultiplier = 1.8f;
        [Tooltip("Experience × this.")]
        [Min(1f)] public float EliteXpMultiplier = 5f;
        [Tooltip("How much it gets pushed back by hits, times the normal one (0 = not at all, 1 = like a normal " +
                 "enemy of this type). Stacks with Knockback Scale in _Settings.")]
        [Range(0f, 2f)] public float EliteKnockbackMultiplier = 0.25f;
        [Tooltip("Collision Weight (_Settings) times this when it is an elite: how hard it shoves other enemies aside. " +
                 "Its bigger size (Elite Size Multiplier) already makes it heavier; 1 = only that.")]
        [Range(0.1f, 10f)] public float EliteCollisionWeightMultiplier = 1f;

        [Header("Bắn xa (chỉ dùng nếu loại này bắn xa)")]
        [Tooltip("Damage of one shot.")]
        [Min(0f)] public float ShotDamage = 8f;

        [Header("Đồ rơi khi chết")]
        [Tooltip("What it drops when it dies; every line is rolled on its own. Empty = the defaults: a gem with its " +
                 "experience, a magnet 0.15%, a drumstick 0.4%. Sizes and glow of the drops: EnemyDropSettings.")]
        public DropReward[] Rewards = new DropReward[0];

        // Code defaults of a type (used when its asset is missing, and to create it).
        public static EnemyTypeStats CreateDefault(EnemyDefinition def)
        {
            var s = CreateInstance<EnemyTypeStats>();
            s.name = def.Id + "_Stats";
            s.Hp = def.DefaultHp;
            s.Speed = def.DefaultSpeed;
            s.Damage = def.DefaultDamage;
            s.Radius = def.DefaultRadius;
            return s;
        }
    }
}
