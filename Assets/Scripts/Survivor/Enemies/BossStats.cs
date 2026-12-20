using UnityEngine;

namespace Survivor
{
    // Stats of ONE boss (numbers for balancing): Assets/Resources/Bosses/<Id>/<Id>_Stats.asset - health, speed, damage.
    // How it behaves (when it uses which skill, cast times, sizes, colors) is in <Id>_Settings.asset next to it.
    [CreateAssetMenu(menuName = "Survivor/Boss Stats", fileName = "BossStats")]
    public sealed class BossStats : ScriptableObject, IHasEditorPreview
    {
        [Header("Editor")]
        [Tooltip("Picture shown for this asset in the Game Config window and the Inspector. Editor only: the game never " +
                 "uses it and it is not packed into a build. Fill empty ones: Survivor/Editor Previews/Fill Empty.")]
        public EditorPreview PreviewImage;
        EditorPreview IHasEditorPreview.Preview { get => PreviewImage; set => PreviewImage = value; }

        [Header("Máu")]
        [Tooltip("HP of the first boss.")]
        [Min(1f)] public float Hp = 100000f;
        [Tooltip("Extra HP for each later boss: 0.6 = +60% per appearance (2nd boss = 1.6x, 3rd = 2.2x).")]
        [Min(0f)] public float HpGrowthPerAppearance = 0.6f;

        [Header("Kích thước")]
        [Tooltip("Body radius for collisions (world units): hits, touching the hero, arena wall. Applies live in the Editor.")]
        [Min(0.1f)] public float Radius = 1.4f;
        [Tooltip("Drawn height of its art (world units), independent of Radius. 0 = from Radius (Radius x 2 x Sprite " +
                 "Scale in SpriteCatalog). Applies live.")]
        [Min(0f)] public float SpriteHeight;

        [Header("Di chuyển")]
        [Tooltip("Walking speed (world units / second).")]
        [Min(0f)] public float MoveSpeed = 2.1f;

        [Header("Sát thương")]
        [Tooltip("Damage when the hero touches the boss.")]
        [Min(0f)] public float ContactDamage = 25f;
        [Tooltip("Lao tới: damage when the dashing boss runs into the hero.")]
        [Min(0f)] public float DashDamage = 25f;
        [Tooltip("Quẹt càng: damage of one swing.")]
        [Min(0f)] public float SwipeDamage = 20f;
        [Tooltip("Đạn tỏa: damage of one bullet.")]
        [Min(0f)] public float BulletDamage = 15f;
        [Tooltip("Vòng đạn xoay: damage of one bullet once it is fired at the hero (harmless while circling).")]
        [Min(0f)] public float OrbitDamage = 15f;
        [Tooltip("Rễ mọc: damage when a root bursts out under the hero.")]
        [Min(0f)] public float RootDamage = 20f;
        [Tooltip("Damage when the hero touches the arena wall.")]
        [Min(0f)] public float ArenaWallDamage = 12f;

        [Header("Đồ rơi khi chết")]
        [Tooltip("What it drops when it dies; every line is rolled on its own. Empty = the defaults: a boss chest and " +
                 "a gem with its experience. Gem: a line of gems (or the arena fence, see _Settings). Sizes: EnemyDropSettings.")]
        public DropReward[] Rewards = new DropReward[0];

        public static BossStats LoadOrDefault()
        {
            var stats = Resources.Load<BossStats>("BossStats");
            return stats != null ? stats : CreateInstance<BossStats>();
        }
    }
}
