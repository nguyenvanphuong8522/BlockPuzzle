using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Spawns normal enemies on a ring just outside the screen, as the SpawnTimeline phases say (types, rate, HP).
    // Also brings in hordes every minute and bosses at fixed times.
    public sealed class EnemySpawner
    {
        readonly GameConfig config;
        readonly EnemySystem enemies;
        readonly Player player;
        readonly GameStats stats;
        readonly AudioService audio;
        readonly PlayerTuning tuning;
        readonly BossRoster bosses;
        readonly ChapterService chapters; // chapter difficulty: spawn rate x Spawn Rate Scale
        readonly SpawnTimeline timeline;  // Phases: which normal enemies and how many per second, by time
        readonly SpawnTelegraphSystem telegraph; // on-screen phases: red X first, then the enemy
        float accumulator;
        float nextHorde;
        int bossesSpawned;
        readonly List<int> phaseSpawned = new List<int>(); // by index in timeline.Phases, for Max Total

        // True during a boss fight: no normal enemies or hordes (boss times still count).
        public bool Paused { get; set; }

        // Off while the scripted timeline (SpawnTimeline "Replace Auto Hordes") takes over.
        public bool AutoHordes { get; set; } = true;

        // The SpawnTimeline phase in force (null = the timeline has no phase). For the debug line.
        public SpawnPhase CurrentPhase { get; private set; }

        // Elapsed time at which the next boss appears, -1 = no boss left.
        public float NextBossTime => bosses.NextTime;

        public EnemySpawner(GameConfig config, EnemySystem enemies, Player player, GameStats stats, AudioService audio,
            PlayerTuning tuning, BossRoster bosses, ChapterService chapters, SpawnTimeline timeline, SpawnTelegraphSystem telegraph)
        {
            this.tuning = tuning;
            this.bosses = bosses;
            this.chapters = chapters;
            this.timeline = timeline;
            this.telegraph = telegraph;
            this.config = config;
            this.enemies = enemies;
            this.player = player;
            this.stats = stats;
            this.audio = audio;
            nextHorde = config.HordeInterval;
            var problems = timeline.Problems(chapters.Current != null ? chapters.Current.SurviveSeconds : 0f);
            if (problems.Count > 0)
                Debug.LogWarning($"SpawnTimeline '{timeline.name}': " + string.Join(" | ", problems), timeline);
        }

        public void Tick(float dt)
        {
            var t = stats.Elapsed;
            if (Paused)
            {
                accumulator = 0f;
                if (t >= nextHorde) nextHorde = t + config.HordeInterval; // no horde right after the fight
                return;
            }
            // Normal enemies come only from the timeline's phases (no phase at that time = none).
            var phase = timeline.PhaseAt(t);
            CurrentPhase = phase;
            if (phase == null) accumulator = 0f; // a rest: no build-up to burst out when the next phase starts
            var phaseIndex = phase != null ? timeline.Phases.IndexOf(phase) : -1;
            accumulator += (phase != null ? phase.RateAt(t) : 0f) * chapters.Current.SpawnRateScale * dt;
            while (accumulator >= 1f)
            {
                accumulator -= 1f;
                var onScreen = phase.Area == SpawnArea.OnScreen;
                if (phase.MaxAlive > 0 && enemies.Count + (onScreen ? telegraph.Count : 0) >= phase.MaxAlive)
                {
                    accumulator = 0f; // full: wait, no burst once some die
                    break;
                }
                if (phase.MaxTotal > 0 && SpawnedIn(phaseIndex) >= phase.MaxTotal)
                {
                    accumulator = 0f; // this phase has spawned all it may
                    break;
                }
                var type = timeline.PickType(t, config);
                if (type < 0)
                {
                    accumulator = 0f; // this phase has no enemy type
                    break;
                }
                if (onScreen) telegraph.Add(type, telegraph.RandomPoint(), HpFor(phase.HpMultiplier), maxAlive: phase.MaxAlive);
                else SpawnOne(type, RandomRingPoint(), phase.HpMultiplier);
                CountSpawn(phaseIndex);
            }

            if (t >= nextHorde)
            {
                nextHorde += config.HordeInterval;
                if (AutoHordes) SpawnHorde(t);
            }

            var bossTime = bosses.NextTime;
            if (bossTime >= 0f && t >= bossTime) SpawnBoss(bosses.TakeNext());
        }

        // Run resume (RunSaveService).
        public void Capture(RunSave r)
        {
            r.SpawnAccumulator = accumulator;
            r.NextHorde = nextHorde;
            r.BossesSpawned = bossesSpawned;
            r.PhaseSpawned = new List<int>(phaseSpawned);
        }

        public void Restore(RunSave r)
        {
            accumulator = r.SpawnAccumulator;
            nextHorde = r.NextHorde;
            bossesSpawned = r.BossesSpawned;
            phaseSpawned.Clear();
            if (r.PhaseSpawned != null) phaseSpawned.AddRange(r.PhaseSpawned);
        }

        // Normal enemies spawned so far by the phase at `index` of timeline.Phases (Max Total).
        int SpawnedIn(int index) => index >= 0 && index < phaseSpawned.Count ? phaseSpawned[index] : 0;

        void CountSpawn(int index)
        {
            if (index < 0) return;
            while (phaseSpawned.Count <= index) phaseSpawned.Add(0);
            phaseSpawned[index]++;
        }

        // Debug: the next boss of the schedule (without using up its turn).
        public void SpawnBoss() => SpawnBoss(bosses.Upcoming ?? bosses.Current);

        public void SpawnBoss(BossRoster.Boss b)
        {
            if (b == null || enemies.BossIndex >= 0) return; // one boss at a time
            // HP, speed and touch damage come from that boss's Stats asset; HP grows with every boss fight.
            var s = b.Stats;
            var hpMultiplier = s.Hp / Mathf.Max(1f, b.Definition.Hp) * (1f + bossesSpawned * s.HpGrowthPerAppearance);
            bossesSpawned++;
            var before = enemies.Count;
            enemies.Spawn(b.Type, RandomRingPoint(), hpMultiplier);
            if (enemies.Count > before)
            {
                enemies.SetSpeedAndDamage(enemies.Count - 1, s.MoveSpeed, s.ContactDamage);
                enemies.SetRadius(enemies.Count - 1, s.Radius);
            }
            audio.Play(Sfx.BossSpawn);
        }

        // Debug / stress test helper.
        public void SpawnBurst(int count)
        {
            for (var i = 0; i < count; i++) SpawnOne(Mathf.Max(0, timeline.PickType(stats.Elapsed, config)), RandomRingPoint());
        }

        // A full circle of enemies closing in from every direction.
        void SpawnHorde(float t)
        {
            var count = 30 + Mathf.RoundToInt(t / 6f);
            var radius = enemies.SpawnRingRadius();
            var typeIndex = timeline.NewestMelee(t, config); // hordes: melee only
            for (var i = 0; i < count; i++)
            {
                var angle = i * Mathf.PI * 2f / count;
                SpawnOne(typeIndex, player.Position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }

        float HpFor(float extraHp) => (1f + stats.Elapsed / 60f * config.EnemyHpGrowthPerMinute) * extraHp;

        void SpawnOne(int typeIndex, Vector2 position, float extraHp = 1f)
        {
            var hpMultiplier = (1f + stats.Elapsed / 60f * config.EnemyHpGrowthPerMinute) * extraHp;
            enemies.Spawn(typeIndex, position, hpMultiplier);
        }

        Vector2 RandomRingPoint()
        {
            var angle = Random.Range(0f, Mathf.PI * 2f);
            return player.Position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * enemies.SpawnRingRadius();
        }
    }
}
