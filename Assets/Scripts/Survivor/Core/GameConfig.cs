using UnityEngine;

namespace Survivor
{
    // All tuning numbers in one place.
    public sealed class GameConfig
    {
        public readonly float SurviveSeconds = 600f;
        // Portrait game: the camera keeps this much world WIDTH visible on every screen shape
        // (taller phones simply see more above and below). Tuned live in PlayerTuning (Camera View Width).
        public const float DefaultViewWidth = 13f;
        public float BaseViewWidth => tuning != null ? Mathf.Max(4f, tuning.CameraViewWidth) : DefaultViewWidth;
        // Visible width right now: the base width times the crowd zoom (CameraZoom, eased; 1 = no zoom).
        public float ViewWidth => BaseViewWidth * ViewZoom;
        public float ViewZoom = 1f;

        readonly PlayerTuning tuning;
        readonly EnemyStats enemyStats;
        readonly EnemySettings enemySettings;

        public GameConfig() { } // editor tools: code defaults

        // In the game: every normal enemy type reads its numbers live from its own two assets (Resources/Enemies/<Id>/).
        [VContainer.Inject]
        public GameConfig(PlayerTuning tuning, EnemyStats enemyStats, EnemySettings enemySettings)
        {
            this.tuning = tuning;
            this.enemyStats = enemyStats;
            this.enemySettings = enemySettings;
            foreach (var def in Enemies)
                if (!def.IsBoss) def.LoadAssets();
        }

        // Orthographic size (half the visible height) for a screen aspect (width / height).
        public float CameraSizeFor(float aspect) => ViewWidth * 0.5f / Mathf.Max(0.1f, aspect);

        // Spawning
        public int MaxEnemies = 6000; // settable so benchmarks / debug tools can raise it
        // Spawn rate / types: SpawnTimeline phases; horde interval: EnemySettings.asset; HP growth: EnemyStats.asset (code defaults when not linked).
        public float HordeInterval => enemySettings != null ? enemySettings.HordeInterval : 60f;
        public float EnemyHpGrowthPerMinute => enemyStats != null ? enemyStats.HpGrowthPerMinute : 0.35f;
        public readonly float DespawnDistance = 26f;          // enemies further than this are moved back near the player

        // Bosses: which one comes when = Resources/Bosses/BossSchedule.asset; each boss's stats / skills / arena =
        // Resources/Bosses/<Id>/<Id>_Stats.asset and _Settings.asset (see BossRoster).

        // Drops from normal enemies (chance per kill). Bosses always drop a chest.
        public readonly float HealAmount = 30f;

        public readonly float PlayerRadius = 0.45f;
        public readonly float PlayerHurtCooldown = 0.25f;

        // Index = enemy type. SpriteCatalog.Enemies uses the same order (art files enemy0_..., enemy1_...).
        public readonly EnemyDefinition[] Enemies =
        {
            new EnemyDefinition("CuaCon", "Cua Con", hp: 80, speed: 1.7f, damage: 5, radius: 0.32f, xp: 1,
                new Color(1f, 0.42f, 0.29f)),
            new EnemyDefinition("CaBay", "Cá Bay", hp: 50, speed: 3.0f, damage: 4, radius: 0.27f, xp: 1,
                new Color(0.23f, 0.65f, 0.95f)),
            new EnemyDefinition("SuaDoc", "Sứa Độc", hp: 180, speed: 1.5f, damage: 7, radius: 0.33f, xp: 2,
                new Color(0.71f, 0.4f, 0.94f)),
            new EnemyDefinition("SaoBienGai", "Sao Biển Gai", hp: 300, speed: 2.2f, damage: 9, radius: 0.36f, xp: 2,
                new Color(1f, 0.64f, 0.23f)),
            new EnemyDefinition("BachTuoc", "Bạch Tuộc", hp: 600, speed: 1.6f, damage: 12, radius: 0.45f, xp: 4,
                new Color(1f, 0.5f, 0.71f)),
            new EnemyDefinition("OcMuonHon", "Ốc Mượn Hồn", hp: 1500, speed: 1.2f, damage: 16, radius: 0.62f, xp: 8,
                new Color(0.95f, 0.82f, 0.64f)),
            new EnemyDefinition("VuaCua", "Vua Cua Khổng Lồ", hp: 25000, speed: 2.1f, damage: 25, radius: 1.45f, xp: 60,
                new Color(0.91f, 0.2f, 0.23f), isBoss: true),
            // Added after the boss so the older types keep their numbers (drop settings, art file names).
            new EnemyDefinition("MucPhunMuc", "Mực Phun Mực", hp: 240, speed: 1.9f, damage: 6, radius: 0.36f, xp: 3,
                new Color(0.13f, 0.72f, 0.66f), ranged: true),
            // Boss 2 (art enemy8_hammerhead). Bosses: stats / skills in Resources/Bosses/<Id>/, order in BossSchedule.asset.
            new EnemyDefinition("CaMapBua", "Cá Mập Búa", hp: 40000, speed: 2.4f, damage: 30, radius: 1.5f, xp: 90,
                new Color(0.36f, 0.49f, 0.6f), isBoss: true),
            // Boss 3 (art enemy9_mantisshrimp).
            new EnemyDefinition("TomTit", "Tôm Tít Khổng Lồ", hp: 60000, speed: 2.6f, damage: 35, radius: 1.55f, xp: 120,
                new Color(0.18f, 0.66f, 0.43f), isBoss: true),
            // Seagull (art enemy10_seagull): only for the flying swarms that cross the screen (Swarm events in SpawnTimeline).
            new EnemyDefinition("HaiAu", "Hải Âu", hp: 50, speed: 3.0f, damage: 4, radius: 0.3f, xp: 1,
                new Color(0.95f, 0.96f, 0.98f)),
            // Poison spider (art enemy11_spider): leaves a poison pool when it dies (its Settings: Leaves Poison).
            new EnemyDefinition("NhenDoc", "Nhện Độc", hp: 100, speed: 1.8f, damage: 5, radius: 0.34f, xp: 1,
                new Color(0.96f, 0.95f, 1f)),
            // Praying mantis (art enemy12_mantis): numbers and behaviour like the jellyfish; replaces the hermit crab in chapter 2.
            new EnemyDefinition("BoNgua", "Bọ Ngựa", hp: 180, speed: 1.5f, damage: 7, radius: 0.33f, xp: 2,
                new Color(0.45f, 0.82f, 0.3f)),
            // Chapter 2 bosses (Resources/Bosses/<Id>/): skills Đạn tỏa, Vòng đạn xoay, Gọi quái con, Rễ mọc.
            new EnemyDefinition("CayAnThitChua", "Cây Ăn Thịt Chúa", hp: 50000, speed: 1.2f, damage: 30, radius: 1.5f, xp: 100,
                new Color(0.4f, 0.75f, 0.3f), isBoss: true),
            new EnemyDefinition("NamChuaDoc", "Nấm Chúa Độc", hp: 55000, speed: 1.0f, damage: 30, radius: 1.5f, xp: 110,
                new Color(0.62f, 0.35f, 0.85f), isBoss: true),
            // Their minions (summoned): keep their distance and shoot.
            new EnemyDefinition("CayAnThitCon", "Cây Ăn Thịt Con", hp: 300, speed: 1.6f, damage: 6, radius: 0.36f, xp: 2,
                new Color(0.45f, 0.8f, 0.35f), ranged: true),
            new EnemyDefinition("NamCon", "Nấm Con", hp: 300, speed: 1.6f, damage: 6, radius: 0.34f, xp: 2,
                new Color(0.7f, 0.45f, 0.9f), ranged: true),
            // Swordfish (art enemy17_swordfish, lance projectile_swordbill): chapter 3 ranged type, keeps its distance and
            // launches its long bill as ONE lance (its Settings: Shot Shape = Lance).
            new EnemyDefinition("CaKiem", "Cá Kiếm", hp: 280, speed: 1.9f, damage: 7, radius: 0.38f, xp: 3,
                new Color(0.2f, 0.4f, 0.75f), ranged: true),
        };

        // Index of the enemy type with this Id (-1 = none).
        public int TypeOf(string id) => System.Array.FindIndex(Enemies, e => e.Id == id);
    }
}
