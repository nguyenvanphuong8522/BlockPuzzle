using UnityEngine;

namespace Survivor
{
    // Boss skills (all numbers in Assets/Resources/BossSettings.asset). The boss walks toward the hero, and every
    // Boss Skill Interval seconds uses a skill, alternating:
    //   1. Lao (dash): stands still and locks a straight path toward the hero. A two-layer red warning is drawn on
    //      the ground: the light layer is the whole path, the dark layer runs from start to end during the cast.
    //      When it reaches the end the boss dashes along that exact line. Can combo (re-aims before each dash).
    //   2. Quẹt càng (claw swipe): stands still, a red rectangle toward the hero fills from the boss outward
    //      (same two-layer warning as the dash), then the claw sweeps across it and hurts the hero inside. Can combo.
    //   3. Đạn tỏa (bullet burst): winds up, then fires several waves: a full ring, or a fan aimed at the hero
    //      (Burst Angle).
    // Runs right after EnemySystem.Tick and before BossArenaSystem (so the arena wall still stops a dash).
    public sealed class BossSkillSystem
    {
        enum State { Walk, DashCast, Dash, BurstCast, Burst, SwipeCast, Swipe, OrbitForm, OrbitFire, SummonCast, Roots }

        const int SkillCount = 6; // dash, claw swipe, burst, orbit, summon, roots
        const int MaxBullets = 1024;
        const int MaxOrbit = 32;
        const float RootGrowTime = 0.12f, RootSinkTime = 0.25f;

        readonly EnemySystem enemies;
        readonly Player player;
        readonly BossRoster roster;
        BossSettings tuning => roster.Settings; // the boss fighting now (each boss has its own)
        BossStats stats => roster.Stats;
        readonly EffectSystem effects;
        readonly CameraShake shake;
        readonly AudioService audio;
        readonly BossArenaSystem arena;
        readonly SpriteCatalog sprites;

        int bossId = -1;
        State state;
        float timer;
        int nextSkill;            // 0 = dash, 1 = claw swipe, 2 = burst
        Vector2 dashDir = Vector2.right;
        float dashLeft;
        float dashLength;         // planned length (cut at the arena wall)
        bool dashHitsWall;
        float dashCast;           // length of the current warning (first dash / combo dash)
        int dashesLeft;
        int wavesLeft, waveIndex;

        // Claw swipe
        Vector2 swipeDir = Vector2.right;
        float swipeCast;          // length of the current warning (first swing / combo swing)
        int swipesLeft;
        float swipeSide = 1f;     // +1 / -1: which way the claw sweeps
        bool swipeHit;            // the hero was already hit by this swing

        // Boss bullets (structure of arrays, swap-remove).
        readonly Vector2[] bulletPos = new Vector2[MaxBullets];
        readonly Vector2[] bulletVel = new Vector2[MaxBullets];
        readonly float[] bulletLife = new float[MaxBullets];
        readonly float[] bulletDamage = new float[MaxBullets];
        int bulletCount;

        // Vòng đạn xoay: bullets circling the boss (harmless) until fired one by one.
        int orbitCount;           // bullets in the circle now
        int orbitShown;           // how many have popped in so far
        float orbitAngle;         // turn of the whole circle (radians)
        readonly bool[] orbitGone = new bool[MaxOrbit];
        int orbitNext;            // next slot to fire

        // Gọi quái con: ids of the boss's minions (to cap them and to remove them with the boss).
        readonly System.Collections.Generic.List<int> minionIds = new System.Collections.Generic.List<int>(32);
        bool minionsDieWithBoss;

        // Rễ mọc: roots on the ground (warning -> burst -> linger -> sink), independent of the boss state.
        struct Root { public Vector2 Pos; public float Age; public bool Burst; }
        readonly System.Collections.Generic.List<Root> roots = new System.Collections.Generic.List<Root>(16);
        int rootWavesLeft;

        readonly GameStats gameStats;
        readonly GameConfig config;

        public BossSkillSystem(EnemySystem enemies, Player player, BossRoster roster, EffectSystem effects,
            CameraShake shake, AudioService audio, BossArenaSystem arena, SpriteCatalog sprites, GameStats gameStats,
            GameConfig config)
        {
            this.gameStats = gameStats;
            this.config = config;
            this.enemies = enemies;
            this.player = player;
            this.roster = roster;
            this.effects = effects;
            this.shake = shake;
            this.audio = audio;
            this.arena = arena;
            this.sprites = sprites;
        }

        public void Tick(float dt)
        {
            TickBullets(dt);
            TickRoots(dt);

            var b = enemies.BossIndex;
            if (b < 0)
            {
                if (bossId != -1) OnBossGone();
                bossId = -1;
                enemies.BossSpeedScale = 1f;
                return;
            }
            if (enemies.Id[b] != bossId)
            {
                // A new boss: start walking, first skill after a short delay, dash first.
                bossId = enemies.Id[b];
                state = State.Walk;
                timer = tuning.FirstSkillDelay;
                nextSkill = 0;
                orbitCount = 0;
                minionIds.Clear();
                minionsDieWithBoss = tuning.SummonDieWithBoss;
            }

            var pos = enemies.Position[b];
            switch (state)
            {
                case State.Walk:
                    enemies.BossSpeedScale = 1f;
                    timer -= dt;
                    if (timer <= 0f)
                    {
                        timer = 0f;
                        TryStartSkill(pos); // waits (keeps walking) until the hero is at a distance some skill fits
                    }
                    break;

                case State.DashCast:
                    enemies.BossSpeedScale = 0f;
                    timer += dt;
                    if (timer >= dashCast)
                    {
                        state = State.Dash;
                        dashLeft = dashLength;
                        shake.Add(0.25f);
                        audio.PlayAtPitch(Sfx.Slash, 0.55f, 0.9f, 0.05f);
                    }
                    break;

                case State.Dash:
                {
                    enemies.BossSpeedScale = 0f;
                    var step = Mathf.Min(dashLeft, tuning.DashSpeed * dt);
                    var next = pos + dashDir * step;
                    enemies.Position[b] = next;
                    dashLeft -= step;
                    if (Random.value < 0.5f) effects.Smoke(pos - dashDir * enemies.Radius[b] * 0.6f, enemies.Radius[b] * 0.5f, 0.3f);
                    var reach = enemies.Radius[b] + player.Radius;
                    if ((player.Position - next).sqrMagnitude < reach * reach) player.TryHurt(stats.DashDamage);
                    if (dashLeft <= 0f)
                    {
                        if (dashHitsWall) HitWall(next, enemies.Radius[b]);
                        dashesLeft--;
                        if (dashesLeft <= 0) EndSkill();
                        else
                        {
                            // Next dash of the combo: re-aim at the hero, shorter warning.
                            state = State.DashCast;
                            timer = 0f;
                            dashCast = tuning.DashComboCastTime;
                            AimDash(next);
                        }
                    }
                    break;
                }

                case State.SwipeCast:
                    enemies.BossSpeedScale = 0f;
                    timer += dt;
                    if (timer <= tuning.SwipeAimTime) AimSwipe(pos); // still turning toward the hero, then locked
                    if (timer >= swipeCast)
                    {
                        state = State.Swipe;
                        timer = 0f;
                        swipeHit = false;
                        shake.Add(0.2f);
                        audio.PlayAtPitch(Sfx.Slash, 0.7f, 0.9f, 0.08f);
                    }
                    break;

                case State.Swipe:
                {
                    enemies.BossSpeedScale = 0f;
                    timer += dt;
                    var p = Mathf.Clamp01(timer / tuning.SwipeSwingTime);
                    if (!swipeHit && SwipeReachesHero(pos, p))
                    {
                        swipeHit = true;
                        player.TryHurt(stats.SwipeDamage);
                        shake.Add(0.2f);
                    }
                    if (p >= 1f)
                    {
                        swipesLeft--;
                        if (swipesLeft <= 0) EndSkill();
                        else
                        {
                            // Next swing of the combo: the claw comes back the other way.
                            state = State.SwipeCast;
                            timer = 0f;
                            swipeCast = tuning.SwipeComboCastTime;
                            swipeSide = -swipeSide;
                            AimSwipe(pos);
                        }
                    }
                    break;
                }

                case State.BurstCast:
                case State.Burst:
                    enemies.BossSpeedScale = 0f;
                    timer -= dt;
                    if (timer > 0f) break;
                    FireWave(b);
                    wavesLeft--;
                    if (wavesLeft <= 0) EndSkill();
                    else
                    {
                        state = State.Burst;
                        timer = tuning.BurstWaveDelay;
                    }
                    break;

                case State.OrbitForm:
                {
                    enemies.BossSpeedScale = 0f;
                    timer += dt;
                    orbitAngle += tuning.OrbitSpinSpeed * Mathf.Deg2Rad * dt;
                    var form = Mathf.Max(0.0001f, tuning.OrbitFormTime);
                    var shown = Mathf.Min(orbitCount, Mathf.FloorToInt(timer / form * orbitCount) + 1);
                    if (shown > orbitShown)
                    {
                        audio.PlayAtPitch(Sfx.Shoot, 1.4f + 0.05f * shown, 0.25f, 0.02f);
                        orbitShown = shown;
                    }
                    if (timer >= form + tuning.OrbitHoldTime)
                    {
                        state = State.OrbitFire;
                        timer = 0f;
                    }
                    break;
                }

                case State.OrbitFire:
                    enemies.BossSpeedScale = 0f;
                    orbitAngle += tuning.OrbitSpinSpeed * Mathf.Deg2Rad * dt;
                    timer -= dt;
                    if (timer > 0f) break;
                    FireOrbitBullet(pos);
                    timer = tuning.OrbitFireInterval;
                    if (orbitNext >= orbitCount)
                    {
                        orbitCount = 0;
                        EndSkill();
                    }
                    break;

                case State.SummonCast:
                    enemies.BossSpeedScale = 0f;
                    timer -= dt;
                    if (timer > 0f) break;
                    Summon(pos, enemies.Radius[b]);
                    EndSkill();
                    break;

                case State.Roots:
                    enemies.BossSpeedScale = 0f;
                    timer -= dt;
                    if (timer > 0f) break;
                    roots.Add(new Root { Pos = player.Position });
                    audio.PlayAtPitch(Sfx.Cast, 0.6f, 0.35f, 0.05f);
                    rootWavesLeft--;
                    if (rootWavesLeft <= 0) EndSkill(); // the last roots still burst on their own
                    else timer = tuning.RootWaveDelay;
                    break;
            }
        }

        // The boss died (or left): circling bullets vanish, its minions go with it.
        void OnBossGone()
        {
            orbitCount = 0;
            roots.Clear();
            if (!minionsDieWithBoss || minionIds.Count == 0) return;
            for (var i = enemies.Count - 1; i >= 0; i--)
                if (minionIds.Contains(enemies.Id[i]) && enemies.IsAlive(i))
                {
                    effects.Smoke(enemies.Position[i], enemies.Radius[i] * 1.2f, 0.35f);
                    enemies.Damage(i, 1e9f, canCrit: false);
                }
            minionIds.Clear();
        }

        // Minions of this boss still alive (forgets the dead ones).
        int AliveMinions()
        {
            var alive = 0;
            for (var k = minionIds.Count - 1; k >= 0; k--)
            {
                var found = false;
                for (var i = 0; i < enemies.Count; i++)
                    if (enemies.Id[i] == minionIds[k] && enemies.IsAlive(i)) { found = true; break; }
                if (found) alive++;
                else minionIds.RemoveAt(k);
            }
            return alive;
        }

        void Summon(Vector2 bossPos, float bossRadius)
        {
            var type = (int)tuning.SummonEnemy;
            if (type < 0 || type >= config.Enemies.Length || config.Enemies[type].IsBoss) return;
            var room = Mathf.Min(tuning.SummonCount, tuning.SummonMaxAlive - AliveMinions());
            if (room <= 0) return;
            var hp = (1f + gameStats.Elapsed / 60f * config.EnemyHpGrowthPerMinute) * tuning.SummonHpMultiplier;
            var start = Random.Range(0f, Mathf.PI * 2f);
            for (var k = 0; k < room; k++)
            {
                var a = start + k * Mathf.PI * 2f / room;
                var at = bossPos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Mathf.Max(tuning.SummonRadius, bossRadius + 0.6f);
                if (arena.Active) // stay inside the arena walls
                {
                    var c = arena.Center;
                    var half = arena.Half - new Vector2(0.6f, 0.6f);
                    at = new Vector2(Mathf.Clamp(at.x, c.x - half.x, c.x + half.x), Mathf.Clamp(at.y, c.y - half.y, c.y + half.y));
                }
                var before = enemies.Count;
                enemies.Spawn(type, at, hp);
                if (enemies.Count <= before) break;
                minionIds.Add(enemies.Id[enemies.Count - 1]);
                effects.Smoke(at, 0.7f, 0.4f, tuning.SummonColor);
                effects.Ring(at, 0.9f, tuning.SummonColor, 0.3f);
            }
            audio.PlayAtPitch(Sfx.BossSpawn, 1.3f, 0.5f, 0.05f);
        }

        // Next bullet of the circle leaves toward the hero (aimed now), and starts hurting.
        void FireOrbitBullet(Vector2 bossPos)
        {
            while (orbitNext < orbitCount && orbitGone[orbitNext]) orbitNext++;
            if (orbitNext >= orbitCount) return;
            var at = OrbitSlot(bossPos, orbitNext);
            orbitGone[orbitNext] = true;
            orbitNext++;
            if (bulletCount >= MaxBullets) return;
            var toHero = player.Position - at;
            var dir = toHero.sqrMagnitude > 0.0001f ? toHero.normalized : Vector2.right;
            var i = bulletCount++;
            bulletPos[i] = at;
            bulletVel[i] = dir * tuning.OrbitBulletSpeed;
            bulletLife[i] = tuning.BulletLifetime;
            bulletDamage[i] = stats.OrbitDamage;
            audio.PlayAtPitch(Sfx.Shoot, 1.1f, 0.45f, 0.05f);
        }

        Vector2 OrbitSlot(Vector2 bossPos, int slot)
        {
            var a = orbitAngle + slot * Mathf.PI * 2f / Mathf.Max(1, orbitCount);
            return bossPos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * tuning.OrbitRadius;
        }

        // Roots: warning circle fills for Root Warn Time, then the root bursts (hurts the hero inside Root Radius once),
        // stays Root Linger Time and sinks back.
        void TickRoots(float dt)
        {
            if (roots.Count == 0) return;
            var s = tuning;
            for (var k = roots.Count - 1; k >= 0; k--)
            {
                var r = roots[k];
                r.Age += dt;
                if (!r.Burst && r.Age >= s.RootWarnTime)
                {
                    r.Burst = true;
                    var reach = s.RootRadius + player.Radius * 0.5f;
                    if (!player.IsDead && (player.Position - r.Pos).sqrMagnitude <= reach * reach) player.TryHurt(stats.RootDamage);
                    effects.Smoke(r.Pos, s.RootRadius * 0.8f, 0.4f, new Color(0.55f, 0.42f, 0.28f, 0.7f));
                    effects.Ring(r.Pos, s.RootRadius, s.RootColor, 0.25f);
                    shake.Add(0.12f);
                    audio.PlayAtPitch(Sfx.Explode, 1.2f, 0.35f, 0.05f);
                }
                if (r.Age >= s.RootWarnTime + RootGrowTime + s.RootLingerTime + RootSinkTime) roots.RemoveAt(k);
                else roots[k] = r;
            }
        }

        // Skills in turn (dash, claw swipe, bullets), starting from the one after the last used; the first one that is
        // turned on and whose distance range holds the hero is used. None fits: nothing happens (checked again next frame).
        void TryStartSkill(Vector2 bossPos)
        {
            var dist = Vector2.Distance(player.Position, bossPos);
            for (var k = 0; k < SkillCount; k++)
            {
                var skill = (nextSkill + k) % SkillCount;
                if (!CanUse(skill, dist, bossPos)) continue;
                StartSkill(skill, bossPos);
                nextSkill = (skill + 1) % SkillCount;
                return;
            }
        }

        bool CanUse(int skill, float dist, Vector2 bossPos)
        {
            switch (skill)
            {
                case 0:
                    if (!tuning.DashEnabled || dist < tuning.DashMinDistance || dist > tuning.DashMaxDistance) return false;
                    // Pressed against the wall in that direction: no room to dash.
                    return !(tuning.DashStopAtWall && arena.Active &&
                             DistanceToWall(bossPos, (player.Position - bossPos).normalized, enemies.Radius[enemies.BossIndex]) < 1.5f);
                case 1: return tuning.SwipeEnabled && dist >= tuning.SwipeMinDistance && dist <= tuning.SwipeMaxDistance;
                case 2: return tuning.BurstEnabled && dist >= tuning.BurstMinDistance && dist <= tuning.BurstMaxDistance;
                case 3: return tuning.OrbitEnabled && dist >= tuning.OrbitMinDistance && dist <= tuning.OrbitMaxDistance;
                case 4:
                    return tuning.SummonEnabled && dist >= tuning.SummonMinDistance && dist <= tuning.SummonMaxDistance &&
                           AliveMinions() < tuning.SummonMaxAlive;
                default: return tuning.RootsEnabled && dist >= tuning.RootsMinDistance && dist <= tuning.RootsMaxDistance;
            }
        }

        void StartSkill(int skill, Vector2 bossPos)
        {
            if (skill == 0)
            {
                state = State.DashCast;
                timer = 0f;
                dashCast = tuning.DashCastTime;
                dashesLeft = Mathf.Max(1, tuning.DashCombo);
                AimDash(bossPos);
            }
            else if (skill == 1)
            {
                state = State.SwipeCast;
                timer = 0f;
                swipeCast = tuning.SwipeCastTime;
                swipesLeft = Mathf.Max(1, tuning.SwipeCombo);
                swipeSide = Random.value < 0.5f ? 1f : -1f;
                AimSwipe(bossPos);
                audio.PlayAtPitch(Sfx.Cast, 0.8f, 0.6f, 0.1f);
            }
            else if (skill == 2)
            {
                state = State.BurstCast;
                timer = tuning.BurstCastTime;
                wavesLeft = tuning.BurstWaves;
                waveIndex = 0;
                audio.Play(Sfx.Cast, 0.7f, 0.05f, 0.1f);
            }
            else if (skill == 3)
            {
                state = State.OrbitForm;
                timer = 0f;
                orbitCount = Mathf.Clamp(tuning.OrbitBullets, 1, MaxOrbit);
                orbitShown = 0;
                orbitNext = 0;
                for (var k = 0; k < orbitCount; k++) orbitGone[k] = false;
                audio.Play(Sfx.Cast, 0.7f, 0.05f, 0.1f);
            }
            else if (skill == 4)
            {
                state = State.SummonCast;
                timer = tuning.SummonCastTime;
                audio.PlayAtPitch(Sfx.Cast, 0.9f, 0.7f, 0.1f);
            }
            else
            {
                state = State.Roots;
                timer = 0f; // first wave right away
                rootWavesLeft = Mathf.Max(1, tuning.RootWaves);
            }
        }

        // How far the boss (its body, radius r) can go from `from` along `dir` before touching the arena wall.
        float DistanceToWall(Vector2 from, Vector2 dir, float r)
        {
            var c = arena.Center;
            var half = arena.Half;
            var lx = Mathf.Max(0f, half.x - r);
            var ly = Mathf.Max(0f, half.y - r);
            var t = float.MaxValue;
            if (dir.x > 0.0001f) t = Mathf.Min(t, (c.x + lx - from.x) / dir.x);
            else if (dir.x < -0.0001f) t = Mathf.Min(t, (c.x - lx - from.x) / dir.x);
            if (dir.y > 0.0001f) t = Mathf.Min(t, (c.y + ly - from.y) / dir.y);
            else if (dir.y < -0.0001f) t = Mathf.Min(t, (c.y - ly - from.y) / dir.y);
            return Mathf.Max(0f, t);
        }

        // The dashing boss slams into the wall: dust, a shake and a thud.
        void HitWall(Vector2 at, float r)
        {
            var front = at + dashDir * r;
            effects.Smoke(front, r * 0.9f, 0.45f);
            effects.Burst(front, r * 1.2f, tuning.DashFillColor, 0.25f);
            shake.Add(0.45f);
            audio.PlayAtPitch(Sfx.BossSpawn, 0.7f, 0.6f, 0.05f);
        }

        // Locks a straight path toward the hero, cut at the arena wall (the boss stops there, the warning shows where).
        void AimDash(Vector2 bossPos)
        {
            var toHero = player.Position - bossPos;
            dashDir = toHero.sqrMagnitude > 0.0001f ? toHero.normalized : Vector2.right;
            dashLength = tuning.DashDistance;
            dashHitsWall = false;
            if (tuning.DashStopAtWall && arena.Active)
            {
                var toWall = DistanceToWall(bossPos, dashDir, enemies.Radius[enemies.BossIndex]);
                if (toWall < dashLength)
                {
                    dashLength = Mathf.Max(0f, toWall);
                    dashHitsWall = true;
                }
            }
        }

        void AimSwipe(Vector2 bossPos)
        {
            var toHero = player.Position - bossPos;
            if (toHero.sqrMagnitude > 0.0001f) swipeDir = toHero.normalized;
        }

        // Rectangle in front of the boss: from Offset to Offset + Length along swipeDir, Width across.
        Vector2 SwipeAcross => new Vector2(-swipeDir.y, swipeDir.x);

        // Has the claw (swept across the width from one side to the other, progress p 0..1) passed over the hero?
        bool SwipeReachesHero(Vector2 bossPos, float p)
        {
            if (player.IsDead) return false;
            var toHero = player.Position - bossPos;
            var r = player.Radius;
            var along = Vector2.Dot(toHero, swipeDir);
            var near = tuning.SwipeOffset;
            if (along < near - r || along > near + tuning.SwipeLength + r) return false;
            var half = tuning.SwipeWidth * 0.5f;
            var across = Vector2.Dot(toHero, SwipeAcross) * swipeSide; // along the sweep direction
            if (Mathf.Abs(across) > half + r) return false;
            var edge = -half + 2f * half * p; // the claw sweeps from -half to +half
            return across <= edge + r;
        }

        void EndSkill()
        {
            state = State.Walk;
            timer = tuning.SkillInterval;
            enemies.BossSpeedScale = 1f;
        }

        // One wave of bullets. 360 degrees: a full ring, every other wave turned half a step so the gaps change.
        // Less: a fan of Burst Angle degrees centered on the hero (aimed at each wave), bullets edge to edge.
        void FireWave(int b)
        {
            var n = Mathf.Max(3, tuning.BurstBullets);
            var origin = enemies.Position[b];
            float step, offset;
            if (tuning.BurstAngle >= 359.9f)
            {
                step = Mathf.PI * 2f / n;
                offset = (waveIndex % 2 == 1 ? 0.5f : 0f) * step;
            }
            else
            {
                var arc = tuning.BurstAngle * Mathf.Deg2Rad;
                var toHero = player.Position - origin;
                var aim = toHero.sqrMagnitude > 0.0001f ? Mathf.Atan2(toHero.y, toHero.x) : 0f;
                step = arc / (n - 1);
                offset = aim - arc * 0.5f;
            }
            var start = enemies.Radius[b] * 0.8f;
            for (var k = 0; k < n && bulletCount < MaxBullets; k++)
            {
                var a = offset + k * step;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var i = bulletCount++;
                bulletPos[i] = origin + dir * start;
                bulletVel[i] = dir * tuning.BulletSpeed;
                bulletLife[i] = tuning.BulletLifetime;
                bulletDamage[i] = stats.BulletDamage;
            }
            waveIndex++;
            effects.Ring(origin, enemies.Radius[b] * 1.6f, tuning.BulletColor, 0.3f);
            shake.Add(0.15f);
            audio.PlayAtPitch(Sfx.Shoot, 0.6f, 0.7f, 0.05f);
        }

        void TickBullets(float dt)
        {
            var hero = player.Position;
            var reach = player.Radius + tuning.BulletRadius;
            var reachSq = reach * reach;
            for (var i = bulletCount - 1; i >= 0; i--)
            {
                bulletLife[i] -= dt;
                bulletPos[i] += bulletVel[i] * dt;
                var hit = !player.IsDead && (bulletPos[i] - hero).sqrMagnitude < reachSq;
                if (hit)
                {
                    player.TryHurt(bulletDamage[i]);
                    effects.Burst(bulletPos[i], tuning.BulletRadius * 2f, tuning.BulletColor, 0.15f);
                }
                if (!hit && bulletLife[i] > 0f) continue;
                var last = --bulletCount;
                bulletPos[i] = bulletPos[last];
                bulletVel[i] = bulletVel[last];
                bulletLife[i] = bulletLife[last];
                bulletDamage[i] = bulletDamage[last];
            }
        }

        public void Draw(InstancedRenderer renderer)
        {
            var b = enemies.BossIndex;
            if (b >= 0 && b < enemies.Count)
            {
                var pos = enemies.Position[b];
                var radius = enemies.Radius[b];
                if (state == State.DashCast) DrawDashWarning(renderer, pos, radius);
                else if (state == State.SwipeCast || state == State.Swipe) DrawSwipe(renderer, pos);
                else if (state == State.BurstCast)
                {
                    // Wind-up: a ring closing in on the boss.
                    var k = 1f - Mathf.Clamp01(timer / Mathf.Max(0.05f, tuning.BurstCastTime));
                    var c = tuning.BulletColor;
                    c.a = 0.4f + 0.5f * k;
                    renderer.Ring(RenderLayer.Effects, pos, radius * (2.4f - 1.0f * k), 0.1f, c);
                }
                else if (state == State.SummonCast)
                {
                    // Wind-up: a green ring opening out to where the minions will appear, puffs pulsing.
                    var k = 1f - Mathf.Clamp01(timer / Mathf.Max(0.05f, tuning.SummonCastTime));
                    var c = tuning.SummonColor;
                    c.a *= 0.35f + 0.55f * k;
                    renderer.Ring(RenderLayer.Effects, pos, Mathf.Lerp(radius, Mathf.Max(tuning.SummonRadius, radius + 0.6f), k), 0.08f, c);
                }
                if (orbitCount > 0) DrawOrbit(renderer, pos);
            }

            DrawRoots(renderer);

            var color = tuning.BulletColor;
            var r = tuning.BulletRadius;
            var glow = color;
            glow.a = 0.35f;
            var art = tuning.BulletSprite;
            for (var i = 0; i < bulletCount; i++)
            {
                var p = bulletPos[i];
                if (!renderer.IsVisible(p, r * 2f)) continue;
                renderer.Circle(RenderLayer.Projectiles, p, r * 1.7f, glow);
                if (art != null) DrawBulletArt(renderer, art, p, bulletVel[i], Color.white);
                else
                {
                    renderer.Circle(RenderLayer.Projectiles, p, r, color);
                    renderer.Circle(RenderLayer.Projectiles, p, r * 0.45f, new Color(1f, 0.95f, 0.8f));
                }
            }
        }

        void DrawBulletArt(InstancedRenderer renderer, Sprite art, Vector2 at, Vector2 velocity, Color tint)
        {
            var angle = tuning.BulletSpin ? Time.time * 8f : Mathf.Atan2(velocity.y, velocity.x);
            renderer.SpriteRotated(RenderLayer.Projectiles, art, at, tuning.BulletRadius * tuning.BulletSpriteScale, angle, tint);
        }

        // The circle of harmless bullets: they pop in one by one (a small flash), a faint track shows the circle.
        void DrawOrbit(InstancedRenderer renderer, Vector2 bossPos)
        {
            var r = tuning.BulletRadius;
            var track = tuning.BulletColor;
            track.a = 0.18f;
            renderer.Ring(RenderLayer.Shadows, bossPos, tuning.OrbitRadius, 0.03f, track);
            var tint = tuning.OrbitIdleTint;
            var glow = tuning.BulletColor;
            glow.a = 0.25f * tint.a;
            var shown = state == State.OrbitForm ? orbitShown : orbitCount;
            for (var k = 0; k < shown; k++)
            {
                if (orbitGone[k]) continue;
                var at = OrbitSlot(bossPos, k);
                var tangent = new Vector2(-(at - bossPos).y, (at - bossPos).x); // points along the spin
                if (tuning.OrbitSpinSpeed < 0f) tangent = -tangent;
                renderer.Circle(RenderLayer.Projectiles, at, r * 1.6f, glow);
                if (tuning.BulletSprite != null) DrawBulletArt(renderer, tuning.BulletSprite, at, tangent, tint);
                else
                {
                    var c = tuning.BulletColor;
                    c.a *= tint.a;
                    renderer.Circle(RenderLayer.Projectiles, at, r, c);
                }
            }
        }

        // Roots: two-layer warning circle (light = whole area, dark grows from the center), then the root grows out of
        // the ground, stays, and sinks back.
        void DrawRoots(InstancedRenderer renderer)
        {
            var s = tuning;
            foreach (var root in roots)
            {
                if (!renderer.IsVisible(root.Pos, s.RootRadius + s.RootSize)) continue;
                if (!root.Burst)
                {
                    var k = Mathf.Clamp01(root.Age / Mathf.Max(0.05f, s.RootWarnTime));
                    renderer.Ellipse(RenderLayer.Shadows, root.Pos, new Vector2(s.RootRadius * 2f, s.RootRadius * 2f * 0.7f), s.RootWarnColor);
                    if (k > 0.01f)
                        renderer.Ellipse(RenderLayer.Shadows, root.Pos, new Vector2(s.RootRadius * 2f * k, s.RootRadius * 2f * 0.7f * k), s.RootFillColor);
                    // Little dirt bits jumping as it is about to burst.
                    if (k > 0.6f && Random.value < 0.3f)
                        renderer.Circle(RenderLayer.Shadows, root.Pos + Random.insideUnitCircle * s.RootRadius * 0.6f, 0.06f,
                            new Color(0.45f, 0.32f, 0.2f, 0.8f));
                    continue;
                }
                var t = root.Age - s.RootWarnTime;
                float grow;
                if (t < RootGrowTime) grow = t / RootGrowTime;
                else if (t < RootGrowTime + s.RootLingerTime) grow = 1f;
                else grow = 1f - Mathf.Clamp01((t - RootGrowTime - s.RootLingerTime) / RootSinkTime);
                var ease = 1f - (1f - grow) * (1f - grow);
                // Torn ground under it.
                var hole = new Color(0.22f, 0.15f, 0.08f, 0.55f * Mathf.Clamp01(grow * 2f));
                renderer.Ellipse(RenderLayer.Shadows, root.Pos, new Vector2(s.RootRadius * 1.6f, s.RootRadius * 1.1f), hole);
                if (s.RootSprite != null)
                {
                    var h = s.RootSize * Mathf.Max(0.05f, ease);
                    // Grows up from its base (the base stays on the ground).
                    renderer.Sprite(RenderLayer.World, s.RootSprite, root.Pos + new Vector2(0f, h * 0.5f - s.RootRadius * 0.15f), h,
                        Color.white, sortY: root.Pos.y);
                }
                else
                {
                    for (var k = 0; k < 5; k++)
                    {
                        var x = (k - 2) * s.RootRadius * 0.3f;
                        var top = root.Pos + new Vector2(x * 0.6f, s.RootSize * ease * (k % 2 == 0 ? 1f : 0.7f));
                        renderer.Line(RenderLayer.World, root.Pos + new Vector2(x, 0f), top, 0.18f * (1f - Mathf.Abs(k - 2) * 0.2f), s.RootColor);
                    }
                }
            }
        }

        // Claw swipe. Cast: two layers on the ground like the dash (light = whole area, dark = fills from the boss
        // outward). Swing: a bright slash sweeps across the area, leaving a fading trail.
        void DrawSwipe(InstancedRenderer renderer, Vector2 center)
        {
            var length = tuning.SwipeLength;
            var width = tuning.SwipeWidth;
            var near = center + swipeDir * tuning.SwipeOffset;
            var far = near + swipeDir * length;

            if (state == State.SwipeCast)
            {
                var k = Mathf.Clamp01(timer / Mathf.Max(0.05f, swipeCast));
                renderer.Line(RenderLayer.Shadows, near, far, width, tuning.SwipeWarnColor);
                if (k > 0.001f) renderer.Line(RenderLayer.Shadows, near, near + swipeDir * (length * k), width, tuning.SwipeFillColor);
                DrawClaw(renderer, center, near);
                return;
            }

            // Swing: the claw edge sweeps across the width; the part already swept stays as a fading trail.
            var p = Mathf.Clamp01(timer / tuning.SwipeSwingTime);
            var across = SwipeAcross * swipeSide;
            var half = width * 0.5f;
            var edge = -half + width * p;
            var swept = edge + half;
            var trail = tuning.SwipeFillColor;
            trail.a *= 1f - 0.5f * p;
            if (swept > 0.01f)
            {
                var mid = across * ((-half + edge) * 0.5f);
                renderer.Line(RenderLayer.Shadows, near + mid, far + mid, swept, trail);
            }
            var slash = Mathf.Min(width, 0.45f);
            var slashMid = across * (edge - slash * 0.5f);
            renderer.Line(RenderLayer.Effects, near + slashMid - swipeDir * 0.1f, far + slashMid + swipeDir * 0.1f, slash,
                tuning.SwipeSlashColor);
            DrawClaw(renderer, center, near);
        }

        // The big claw: raised on the side it will swing from during the warning (pulled back further and shaking
        // as the warning fills), then swung across the rectangle with the slash, snapping shut halfway.
        void DrawClaw(InstancedRenderer renderer, Vector2 center, Vector2 near)
        {
            if (!tuning.ShowClaw) return;
            var art = sprites.BossClaw;
            if (art == null || art.IsEmpty) return;
            var across = SwipeAcross * swipeSide;    // direction the claw sweeps toward
            Vector2 at, point;
            int frame;
            if (state == State.SwipeCast)
            {
                var k = Mathf.Clamp01(timer / Mathf.Max(0.05f, swipeCast));
                at = center - across * tuning.ClawRaiseDistance + swipeDir * Mathf.Lerp(0.5f, 0.1f, k);
                at += Random.insideUnitCircle * (0.07f * k);                  // trembles before the swing
                point = (swipeDir * Mathf.Lerp(1f, 0.25f, k) - across * Mathf.Lerp(0.3f, 1f, k)).normalized; // wound back
                frame = 0;
            }
            else
            {
                var p = Mathf.Clamp01(timer / tuning.SwipeSwingTime);
                var half = tuning.SwipeWidth * 0.5f;
                at = near + swipeDir * (tuning.SwipeLength * tuning.ClawAlong) + across * (-half + tuning.SwipeWidth * p);
                point = (swipeDir + across * 0.6f).normalized;              // leaning into the swing
                frame = p < 0.5f ? 0 : 1;
            }
            var sprite = art.Frames[Mathf.Min(frame, art.Frames.Length - 1)];
            renderer.SpriteRotated(RenderLayer.Overlay, sprite, at, tuning.ClawSize, Mathf.Atan2(point.y, point.x),
                tuning.ClawTint, swipeSide < 0f);
        }

        // Two layers on the ground along the dash path: light = whole path, dark = progress of the cast.
        void DrawDashWarning(InstancedRenderer renderer, Vector2 from, float radius)
        {
            var width = radius * 2f * tuning.DashWidthScale;
            var length = dashLength;
            var to = from + dashDir * length;
            var k = Mathf.Clamp01(timer / Mathf.Max(0.05f, dashCast));
            renderer.Line(RenderLayer.Shadows, from, to, width, tuning.DashWarnColor);
            if (k > 0.001f) renderer.Line(RenderLayer.Shadows, from, from + dashDir * (length * k), width, tuning.DashFillColor);
        }
    }
}
