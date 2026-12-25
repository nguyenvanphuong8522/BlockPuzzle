using System;
using System.Collections.Generic;
using MessagePipe;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Survivor
{
    // All enemies live in parallel arrays (structure of arrays): no GameObject, Collider or Rigidbody.
    // Index i in every array is the same enemy. Removal swaps the last enemy into the hole.
    //
    // Per frame:
    //   1. Burst job builds the spatial grid.
    //   2. Burst parallel job moves every enemy (chase + separation + knockback), using all CPU cores.
    //      Enemies outside the screen update every other frame and skip separation.
    //   3. Burst job: hit flash, strongest contact damage, boss lookup. Main thread only runs the boss ability.
    // On WebGL the jobs simply run on the main thread with the same results.
    public sealed class EnemySystem : IDisposable
    {
        public const float MaxRadius = 1.3f;
        const int InitialCapacity = 1024;

        public int Count { get; private set; }

        // Read by weapons and projectiles (main thread, while no job is running).
        public NativeArray<Vector2> Position;
        public NativeArray<float> Hp;
        public NativeArray<float> Radius;
        public int[] Id = new int[InitialCapacity]; // unique per spawn, survives index swaps

        // Job data
        NativeArray<Vector2> positionNext;
        NativeArray<Vector2> knockback;
        NativeArray<Vector2> knockbackNext;
        // Separation push of the last frame (smoothed, Separation Smoothing), double-buffered like knockback.
        NativeArray<Vector2> sepPush;
        NativeArray<Vector2> sepPushNext;
        // Way a walking enemy is heading (unit; zero = not set yet: takes the wanted way at once). It turns toward the
        // way it wants to go at EnemySettings Turn Speed. Double-buffered like knockback.
        NativeArray<Vector2> heading;
        NativeArray<Vector2> headingNext;
        NativeArray<float> moveSpeed; // base speed x current multiplier (bosses charge)
        NativeArray<float> weight;    // collision weight (<Id>_Settings Collision Weight), refilled every frame
        float[] typeWeight, eliteWeight;
        NativeArray<float> flash;     // hit flash timer
        NativeArray<float> squash;    // hit squash timer (only when the hit did not kill)
        NativeArray<float> damage;
        NativeArray<byte> isBoss;
        NativeArray<float> contactDamage; // [0] = strongest enemy touching the player this frame
        NativeArray<int> bossFound;       // [0] = index of a living boss, or -1
        NativeArray<Vector2> fly;         // flyer (swarm): fixed velocity; zero = normal enemy chasing the hero
        NativeArray<float> keep;          // ranged enemy: distance it keeps from the hero (sign = circling side); 0 = melee
        NativeArray<byte> elite;          // 1 = elite (EliteSystem), drawn tinted

        // Main-thread-only data
        float[] maxHp = new float[InitialCapacity];
        float[] speed = new float[InitialCapacity];
        int[] xp = new int[InitialCapacity];
        int[] type = new int[InitialCapacity];
        float[] flyTime = new float[InitialCapacity];   // flyers: seconds left before they leave the map
        float[] slowTime = new float[InitialCapacity];  // seconds of slow left (lightning orb), 0 = normal speed
        float[] slowFactor = new float[InitialCapacity]; // speed multiplier while slowed (0.5 = half speed)
        bool anySlowed;
        int flyerCount;

        // Ranged enemies: seconds until the next shot (EnemyBulletSystem counts it down and fires).
        public float[] ShootTimer = new float[InitialCapacity];
        // Lance shooters: direction of the next shot (follows the hero during the windup, then locks; EnemyBulletSystem).
        public Vector2[] ShotAim = new Vector2[InitialCapacity];
        public bool IsRanged(int i) => keep[i] != 0f;
        // Elite: a bigger, tougher copy of a normal enemy (EliteSystem). Tinted and with its own health bar.
        public bool IsElite(int i) => elite[i] != 0;
        public int TypeOf(int i) => type[i];
        public float MaxHp(int i) => maxHp[i];

        readonly GameConfig config;
        readonly Player player;
        readonly IPublisher<EnemyKilledEvent> killedPublisher;
        readonly EnemyDeathSystem deaths;
        readonly DamageNumberSystem damageNumbers;
        readonly BloodSystem blood;
        readonly BossRoster bosses;    // the boss's hit flash rule (its Settings)
        readonly ChapterService chapters; // chapter difficulty: every enemy's HP x Enemy Hp Scale
        readonly DebugSettings debug;      // "Hiện bán kính quái"
        readonly EnemyDrawer drawer;
        readonly AudioService audio;
        readonly EnemySettings tuning; // ranged / elite look / squash / knockback rules
        readonly MapArea map;          // the chapter's walls: spawn points inside, nobody walks out
        readonly SpatialGrid grid = new SpatialGrid(1f);
        // Separation reads at most (2 x MaxCellRange + 1)^2 cells around an enemy (7x7 = keep up to 3 cells apart).
        const int MaxCellRange = 3;
        readonly NativeArray<int2> cellOrder = BuildCellOrder(MaxCellRange);
        readonly CrowdFlowField flowField = new CrowdFlowField(); // which way round the crowd (EnemySettings flow field)
        readonly List<int> candidates = new List<int>(128);
        readonly List<int> dead = new List<int>(128);
        // Direction of the killing blow per dead index (for types that roll away on death). Valid until RemoveDead.
        readonly Dictionary<int, Vector2> killPush = new Dictionary<int, Vector2>(32);
        readonly DamageTracker damageTracker; // per-companion damage totals (pause DPS table)
        int nextId = 1;
        int frame;

        // Current boss, for the HUD health bar. BossIndex is -1 when no boss is alive.
        public int BossIndex { get; private set; } = -1;
        // Multiplies the boss walking speed (1 = normal, 0 = stands still). Set by BossSkillSystem.
        public float BossSpeedScale { get; set; } = 1f;
        public float BossHpRatio => BossIndex >= 0 ? Mathf.Clamp01(Hp[BossIndex] / maxHp[BossIndex]) : 0f;
        public string BossName => BossIndex >= 0 ? NameOf(type[BossIndex]) : "";

        // Translated enemy name (Localization.csv "enemy.<Id>"), the code name when there is none.
        public string NameOf(int typeIndex) => Loc.Get("enemy." + config.Enemies[typeIndex].Id, config.Enemies[typeIndex].Name);

        public EnemySystem(GameConfig config, Player player, IPublisher<EnemyKilledEvent> killedPublisher,
            DamageNumberSystem damageNumbers, EnemyDrawer drawer, AudioService audio, EnemyDeathSystem deaths, EnemySettings tuning,
            BloodSystem blood, BossRoster bosses, ChapterService chapters, DebugSettings debug, MapArea map,
            DamageTracker damageTracker)
        {
            this.damageTracker = damageTracker;
            this.map = map;
            this.tuning = tuning;
            this.deaths = deaths;
            this.config = config;
            this.player = player;
            this.killedPublisher = killedPublisher;
            this.damageNumbers = damageNumbers;
            this.blood = blood;
            this.bosses = bosses;
            this.chapters = chapters;
            this.debug = debug;
            this.drawer = drawer;
            this.audio = audio;

            Position = new NativeArray<Vector2>(InitialCapacity, Allocator.Persistent);
            Hp = new NativeArray<float>(InitialCapacity, Allocator.Persistent);
            Radius = new NativeArray<float>(InitialCapacity, Allocator.Persistent);
            positionNext = new NativeArray<Vector2>(InitialCapacity, Allocator.Persistent);
            knockback = new NativeArray<Vector2>(InitialCapacity, Allocator.Persistent);
            knockbackNext = new NativeArray<Vector2>(InitialCapacity, Allocator.Persistent);
            sepPush = new NativeArray<Vector2>(InitialCapacity, Allocator.Persistent);
            sepPushNext = new NativeArray<Vector2>(InitialCapacity, Allocator.Persistent);
            heading = new NativeArray<Vector2>(InitialCapacity, Allocator.Persistent);
            headingNext = new NativeArray<Vector2>(InitialCapacity, Allocator.Persistent);
            moveSpeed = new NativeArray<float>(InitialCapacity, Allocator.Persistent);
            weight = new NativeArray<float>(InitialCapacity, Allocator.Persistent);
            flash = new NativeArray<float>(InitialCapacity, Allocator.Persistent);
            squash = new NativeArray<float>(InitialCapacity, Allocator.Persistent);
            damage = new NativeArray<float>(InitialCapacity, Allocator.Persistent);
            isBoss = new NativeArray<byte>(InitialCapacity, Allocator.Persistent);
            contactDamage = new NativeArray<float>(1, Allocator.Persistent);
            bossFound = new NativeArray<int>(1, Allocator.Persistent);
            fly = new NativeArray<Vector2>(InitialCapacity, Allocator.Persistent);
            keep = new NativeArray<float>(InitialCapacity, Allocator.Persistent);
            elite = new NativeArray<byte>(InitialCapacity, Allocator.Persistent);
        }

        public bool IsAlive(int i) => Hp[i] > 0f;

        public void Spawn(int typeIndex, Vector2 position, float hpMultiplier) => Spawn(typeIndex, position, hpMultiplier, true);

        // keepInMap = false: exactly at `position` (flyers that cross the walls).
        void Spawn(int typeIndex, Vector2 position, float hpMultiplier, bool keepInMap)
        {
            var def = config.Enemies[typeIndex];
            if (Count >= config.MaxEnemies && !def.IsBoss) return;
            if (Count == Position.Length) Grow();

            // Walled map: a point beyond a wall moves inside, still off screen (MapArea.SpawnPointFor).
            if (keepInMap) position = map.SpawnPointFor(position, player.Position, def.Radius);

            var i = Count++;
            Position[i] = position;
            Hp[i] = maxHp[i] = def.Hp * hpMultiplier * chapters.Current.EnemyHpScale;
            Radius[i] = def.Radius;
            Id[i] = nextId++;
            knockback[i] = Vector2.zero;
            sepPush[i] = Vector2.zero;
            heading[i] = Vector2.zero;
            speed[i] = def.IsBoss ? def.Speed : def.Speed * UnityEngine.Random.Range(0.9f, 1.1f);
            moveSpeed[i] = speed[i];
            damage[i] = def.Damage;
            xp[i] = def.Xp;
            type[i] = typeIndex;
            isBoss[i] = (byte)(def.IsBoss ? 1 : 0);
            flash[i] = 0f;
            squash[i] = 0f;
            fly[i] = Vector2.zero;
            // Ranged: keeps its distance, circling one way or the other (random side per enemy).
            keep[i] = def.IsRanged ? def.Settings.KeepDistance * (UnityEngine.Random.value < 0.5f ? -1f : 1f) : 0f;
            ShootTimer[i] = def.IsRanged ? UnityEngine.Random.Range(0.6f, 1f) * def.Settings.ShotInterval : 0f;
            ShotAim[i] = Vector2.down;
            elite[i] = 0;
            slowTime[i] = 0f;
            slowFactor[i] = 1f;
        }

        // Slows enemy i to `factor` of its speed (0.5 = half) for `seconds`. A stronger or longer slow wins.
        public void Slow(int i, float factor, float seconds)
        {
            if (i < 0 || i >= Count || seconds <= 0f) return;
            factor = Mathf.Clamp01(factor);
            if (slowTime[i] <= 0f || factor < slowFactor[i]) slowFactor[i] = factor;
            slowTime[i] = Mathf.Max(slowTime[i], seconds);
            anySlowed = true;
            ApplySpeed(i);
        }

        public bool IsSlowed(int i) => i >= 0 && i < Count && slowTime[i] > 0f;

        void ApplySpeed(int i)
        {
            var s = speed[i] * (i == BossIndex ? BossSpeedScale : 1f);
            moveSpeed[i] = slowTime[i] > 0f ? s * slowFactor[i] : s;
        }

        // Counts the slows down and sets the walking speed of the slowed enemies for the next frame.
        void TickSlows(float dt)
        {
            anySlowed = false;
            for (var i = 0; i < Count; i++)
            {
                if (slowTime[i] <= 0f) continue;
                slowTime[i] -= dt;
                if (slowTime[i] <= 0f)
                {
                    slowTime[i] = 0f;
                    slowFactor[i] = 1f;
                }
                else anySlowed = true;
                ApplySpeed(i);
            }
        }

        // Overrides the walking speed and touch damage of enemy i (the boss uses BossStats).
        public void SetSpeedAndDamage(int i, float newSpeed, float newDamage)
        {
            speed[i] = newSpeed;
            moveSpeed[i] = newSpeed;
            damage[i] = newDamage;
        }

        public void SetRadius(int i, float radius) => Radius[i] = radius;

        // Which way its art faces, same rule as the drawer (EnemyDrawer): flyers their flight, others the hero, and
        // right above / below the hero (Facing Dead Zone) a fixed side by id.
        public bool FacesLeft(int i)
        {
            var fx = fly[i].x;
            if (fx != 0f) return fx < 0f;
            var dx = Position[i].x - player.Position.x;
            return Mathf.Abs(dx) < tuning.FacingDeadZone ? (Id[i] & 1) == 1 : dx > 0f;
        }

        // Body radius from the assets: the type's <Id>_Stats Radius (bosses: their BossStats Radius), elites bigger.
        float BaseRadius(int i)
        {
            var t = type[i];
            var def = config.Enemies[t];
            if (def.IsBoss) return bosses.FindType(t)?.Stats?.Radius ?? def.Radius;
            var r = def.Radius;
            if (elite[i] != 0 && def.Stats != null) r *= def.Stats.EliteSizeMultiplier;
            return r;
        }

        void RefreshRadii()
        {
            for (var i = 0; i < Count; i++) Radius[i] = BaseRadius(i);
        }

        // Cell offsets for the neighbour search, square ring by square ring (the first (2k+1)^2 are exactly the square of
        // range k), nearest first inside a ring, each cell followed by its opposite so a cut-short scan stays even.
        static NativeArray<int2> BuildCellOrder(int maxRange)
        {
            var list = new List<int2> { int2.zero };
            for (var ring = 1; ring <= maxRange; ring++)
            {
                var half = new List<int2>();
                for (var x = -ring; x <= ring; x++)
                for (var y = -ring; y <= ring; y++)
                    if (math.max(math.abs(x), math.abs(y)) == ring && (x > 0 || (x == 0 && y > 0)))
                        half.Add(new int2(x, y));
                half.Sort((a, b) => math.lengthsq(a).CompareTo(math.lengthsq(b)));
                foreach (var o in half)
                {
                    list.Add(o);
                    list.Add(-o);
                }
            }
            var array = new NativeArray<int2>(list.Count, Allocator.Persistent);
            for (var i = 0; i < list.Count; i++) array[i] = list[i];
            return array;
        }

        // Biggest radius among the enemies out now, the boss left out (the neighbour search reaches far enough for it;
        // with the boss in, every enemy would read 7x7 cells during a boss fight. The boss still reads far itself).
        float MaxRadiusAlive()
        {
            var max = 0f;
            for (var i = 0; i < Count; i++) if (i != BossIndex && Radius[i] > max) max = Radius[i];
            return max;
        }

        // Collision weight of each enemy, from its type's <Id>_Settings, times Elite Collision Weight Multiplier
        // (<Id>_Stats) for an elite. Bosses: 1, their size already makes them heavy.
        void RefreshWeights()
        {
            var types = config.Enemies.Length;
            if (typeWeight == null || typeWeight.Length != types)
            {
                typeWeight = new float[types];
                eliteWeight = new float[types];
            }
            for (var t = 0; t < types; t++)
            {
                var def = config.Enemies[t];
                typeWeight[t] = def.IsBoss || def.Settings == null ? 1f : Mathf.Max(0.1f, def.Settings.CollisionWeight);
                eliteWeight[t] = typeWeight[t] * (def.IsBoss || def.Stats == null ? 1f : Mathf.Max(0.1f, def.Stats.EliteCollisionWeightMultiplier));
            }
            for (var i = 0; i < Count; i++) weight[i] = elite[i] != 0 ? eliteWeight[type[i]] : typeWeight[type[i]];
        }

        // Each type's drawn sprite height (Sprite Height in <Id>_Stats / BossStats, 0 = from the radius) for the drawer.
        void RefreshLooks()
        {
            for (var t = 0; t < config.Enemies.Length; t++)
            {
                var def = config.Enemies[t];
                if (def.IsBoss)
                {
                    var bs = bosses.FindType(t)?.Stats;
                    drawer.SetTypeLook(t, bs != null ? bs.SpriteHeight : 0f, 1f);
                }
                else
                {
                    var s = def.Stats;
                    drawer.SetTypeLook(t, s != null ? s.SpriteHeight : 0f, s != null ? s.EliteSizeMultiplier : 1f);
                }
            }
        }

        // Radius the enemy's art is drawn at (death animation, effects that follow the art).
        public float VisualRadius(int i) => drawer.VisualRadius(type[i], elite[i] != 0, Radius[i]);

        // Swarm member: flies in a straight line at `velocity` (ignores the hero) and quietly leaves the map after
        // `life` seconds (no reward). It still hurts the hero on contact and can be killed like any enemy.
        public void SpawnFlyer(int typeIndex, Vector2 position, float hpMultiplier, Vector2 velocity, float life)
        {
            var before = Count;
            Spawn(typeIndex, position, hpMultiplier, !map.FlyersCrossWalls);
            if (Count == before) return; // enemy cap reached
            var i = Count - 1;
            fly[i] = velocity;
            flyTime[i] = life;
            flyerCount++;
        }

        // Elite: a bigger, tougher copy of a normal enemy (numbers: EnemySettings "Quái tinh anh"). Returns its index,
        // or -1 when the enemy cap is reached.
        public int SpawnElite(int typeIndex, Vector2 position, float hpMultiplier)
        {
            var before = Count;
            var es = config.Enemies[typeIndex].Stats; // this type's elite multipliers
            Spawn(typeIndex, position, hpMultiplier * es.EliteHpMultiplier);
            if (Count == before) return -1;
            var i = Count - 1;
            elite[i] = 1;
            Radius[i] *= es.EliteSizeMultiplier;
            damage[i] *= es.EliteDamageMultiplier;
            speed[i] *= es.EliteSpeedMultiplier;
            moveSpeed[i] = speed[i];
            xp[i] = Mathf.RoundToInt(xp[i] * es.EliteXpMultiplier);
            return i;
        }

        public void Tick(float dt)
        {
            deaths.Tick(dt);
            if (Application.isEditor) RefreshRadii(); // edited Radius (<Id>_Stats) applies to enemies already out
            RefreshLooks(); // drawn sprite heights (live-tunable)
            RefreshWeights(); // collision weights (live-tunable)
            frame++;
            var ringRadius = SpawnRingRadius();
            var visibleRadius = ringRadius - 1.5f; // half diagonal of the screen

            var positions = Position.Reinterpret<float2>();
            var viewCenter = map.CameraCenter(player.Position);
            var viewHalf = map.HalfView;
            flowField.Update(dt, tuning, player.Position, map.Bounds, positions, Radius, Hp, fly.Reinterpret<float2>(), Count);
            var build = grid.ScheduleBuild(positions, Count, default);
            var move = new MoveJob
            {
                Pos = positions,
                KnockIn = knockback.Reinterpret<float2>(),
                PushIn = sepPush.Reinterpret<float2>(),
                HeadIn = heading.Reinterpret<float2>(),
                Hp = Hp,
                Radius = Radius,
                MoveSpeed = moveSpeed,
                Weight = weight,
                Fly = fly.Reinterpret<float2>(),
                Keep = keep,
                KeepSlack = Mathf.Max(0.05f, tuning.RangedDistanceSlack),
                StrafeSpeed = tuning.RangedStrafeSpeed,
                RetreatSpeed = tuning.RangedRetreatSpeed,
                BucketStart = grid.BucketStart,
                Items = grid.Items,
                PosOut = positionNext.Reinterpret<float2>(),
                KnockOut = knockbackNext.Reinterpret<float2>(),
                PushOut = sepPushNext.Reinterpret<float2>(),
                HeadOut = headingNext.Reinterpret<float2>(),
                TurnSpeed = tuning.TurnSpeed * Mathf.Deg2Rad,
                TurnVariation = Mathf.Clamp01(tuning.TurnSpeedVariation),
                PushSmoothing = tuning.SeparationSmoothing > 0f ? 1f - Mathf.Exp(-dt / tuning.SeparationSmoothing) : 1f,
                Player = player.Position,
                Dt = dt,
                DecayNear = Mathf.Exp(-tuning.KnockbackDecay * dt),
                DecayFar = Mathf.Exp(-tuning.KnockbackDecay * 2f * dt),
                InverseStunSpeed = tuning.KnockbackStunSpeed > 0.01f ? 1f / tuning.KnockbackStunSpeed : 0f,
                RingRadius = ringRadius,
                // Never closer than the spawn ring + a margin, so a wide camera can't make enemies despawn as they spawn.
                DespawnSq = Mathf.Pow(Mathf.Max(config.DespawnDistance, ringRadius + 8f), 2f),
                FarSq = visibleRadius * visibleRadius,
                InverseCellSize = grid.InverseCellSize,
                SeparationScale = tuning.SeparationScale,
                SeparationStrength = tuning.SeparationStrength,
                SeparationMaxSpeed = tuning.SeparationMaxSpeed,
                CrowdSlide = tuning.CrowdSlide,
                StopAtHero = tuning.StopAtHero,
                HeroPushWeight = tuning.HeroPushWeight,
                IsBoss = isBoss,
                Elite = elite,
                Flow = flowField.Flow,
                FlowSize = flowField.Size,
                FlowOrigin = flowField.Origin,
                FlowStrength = tuning.FlowStrength,
                FlowNearHero = tuning.FlowNearHero,
                EliteStraight = tuning.EliteGoStraight,
                BossStraight = tuning.BossGoStraight,
                MaxNeighborScan = Mathf.Max(1, tuning.SeparationMaxNeighbors),
                MaxRadiusAlive = MaxRadiusAlive(),
                CellOrder = cellOrder,
                MaxOverlaps = Mathf.Max(1, tuning.SeparationMaxOverlaps),
                PlayerRadius = player.Radius,
                Parity = frame & 1,
                Map = map.Bounds,
                ConfineFlyers = !map.FlyersCrossWalls,
                ViewMin = viewCenter - viewHalf,
                ViewMax = viewCenter + viewHalf,
            }.Schedule(Count, 64, build);
            var post = new PostJob
            {
                Pos = positionNext.Reinterpret<float2>(), // the job above wrote the new positions here
                Hp = Hp, Radius = Radius, Damage = damage, IsBoss = isBoss, Flash = flash, Squash = squash,
                Player = player.Position, PlayerRadius = player.Radius, Dt = dt, Count = Count,
                ContactDamage = contactDamage, BossFound = bossFound,
            }.Schedule(move);
            post.Complete();

            (Position, positionNext) = (positionNext, Position);
            (knockback, knockbackNext) = (knockbackNext, knockback);
            (sepPush, sepPushNext) = (sepPushNext, sepPush);
            (heading, headingNext) = (headingNext, heading);

            BossIndex = bossFound[0];
            // Boss walking speed for the next frame; BossSkillSystem stops it while casting / moves it itself while dashing.
            if (BossIndex >= 0) moveSpeed[BossIndex] = speed[BossIndex] * BossSpeedScale;
            if (anySlowed) TickSlows(dt);
            if (contactDamage[0] > 0f) player.TryHurt(contactDamage[0]);

            // Flyers whose time is up leave the map (no reward, no kill).
            if (flyerCount > 0)
                for (var i = Count - 1; i >= 0; i--)
                {
                    if (fly[i] == Vector2.zero) continue;
                    flyTime[i] -= dt;
                    if (flyTime[i] <= 0f && Hp[i] > 0f) RemoveAt(i);
                }
        }

        // Single-threaded Burst pass over all enemies: hit flash, strongest contact damage, boss lookup.
        [BurstCompile(CompileSynchronously = true)]
        struct PostJob : IJob
        {
            [ReadOnly] public NativeArray<float2> Pos;
            [ReadOnly] public NativeArray<float> Hp;
            [ReadOnly] public NativeArray<float> Radius;
            [ReadOnly] public NativeArray<float> Damage;
            [ReadOnly] public NativeArray<byte> IsBoss;
            public NativeArray<float> Flash;
            public NativeArray<float> Squash;
            public NativeArray<float> ContactDamage;
            public NativeArray<int> BossFound;
            public float2 Player;
            public float PlayerRadius, Dt;
            public int Count;

            public void Execute()
            {
                var contact = 0f;
                var boss = -1;
                for (var i = 0; i < Count; i++)
                {
                    if (Hp[i] <= 0f) continue;
                    Flash[i] = Flash[i] - Dt;
                    Squash[i] = math.max(0f, Squash[i] - Dt);
                    if (IsBoss[i] != 0) boss = i;
                    var reach = Radius[i] + PlayerRadius;
                    if (math.lengthsq(Pos[i] - Player) < reach * reach) contact = math.max(contact, Damage[i]);
                }
                ContactDamage[0] = contact;
                BossFound[0] = boss;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Fast)]
        struct MoveJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float2> Pos;
            [ReadOnly] public NativeArray<float2> KnockIn;
            [ReadOnly] public NativeArray<float> Hp;
            [ReadOnly] public NativeArray<float> Radius;
            [ReadOnly] public NativeArray<float> MoveSpeed;
            [ReadOnly] public NativeArray<float> Weight;
            [ReadOnly] public NativeArray<float2> Fly;
            [ReadOnly] public NativeArray<float> Keep;
            public float KeepSlack, StrafeSpeed, RetreatSpeed;
            [ReadOnly] public NativeArray<int> BucketStart;
            [ReadOnly] public NativeArray<int> Items;
            [WriteOnly] public NativeArray<float2> PosOut;
            [WriteOnly] public NativeArray<float2> KnockOut;
            [ReadOnly] public NativeArray<float2> PushIn;  // last frame's separation push (per frame of Dt)
            [WriteOnly] public NativeArray<float2> PushOut;
            public float PushSmoothing; // share of the new push taken each frame (1 = no smoothing)
            [ReadOnly] public NativeArray<float2> HeadIn;  // last frame's heading (EnemySystem.heading)
            [WriteOnly] public NativeArray<float2> HeadOut;
            public bool EliteStraight, BossStraight; // EnemySettings "Elite / boss đi thẳng": skip the flow field and turn limit
            public float TurnSpeed, TurnVariation; // radians per second; how much each enemy's speed differs (share)

            public float2 Player;
            public float Dt, DecayNear, DecayFar, RingRadius, DespawnSq, FarSq, InverseCellSize;
            public float SeparationScale, SeparationStrength, SeparationMaxSpeed; // EnemySettings "Giãn cách quái"
            public float CrowdSlide, PlayerRadius;
            public bool StopAtHero;
            public float HeroPushWeight;        // EnemySettings Hero Push Weight (0 = the hero walks through enemies)
            // Enemies touching the hero stop (and are pushed back to) this share of radius + hero radius: still inside
            // touch range (radius + hero radius), so touch damage works.
            const float HeroTouchShare = 0.85f;
            [ReadOnly] public NativeArray<byte> IsBoss;
            [ReadOnly] public NativeArray<byte> Elite; // elites ignore the flow field: straight at the hero, shoving others aside
            [ReadOnly] public NativeArray<float2> Flow; // CrowdFlowField
            public int FlowSize;
            public int2 FlowOrigin;
            public float FlowStrength, FlowNearHero;
            public int MaxNeighborScan, MaxOverlaps; // EnemySettings Separation Max Neighbors / Max Overlaps
            public float MaxRadiusAlive;             // biggest enemy radius out now: how far the neighbour search reaches
            [ReadOnly] public NativeArray<int2> CellOrder; // cell offsets nearest first (see BuildCellOrder)
            public float InverseStunSpeed; // while being pushed fast, the enemy stops walking toward the hero
            public int Parity;
            public MapBounds Map;           // walls (MapArea); an endless axis never stops anyone
            public bool ConfineFlyers;
            public float2 ViewMin, ViewMax; // what the camera shows: enemies brought back from far away appear off it

            public void Execute(int i)
            {
                var p = Pos[i];
                var kb = KnockIn[i];
                if (Hp[i] <= 0f)
                {
                    PosOut[i] = p;
                    KnockOut[i] = kb;
                    PushOut[i] = float2.zero;
                    HeadOut[i] = float2.zero;
                    return;
                }

                // Flyer (swarm): straight line at its own velocity: no chasing, no wrap-around, no separation.
                var fv = Fly[i];
                if (fv.x != 0f || fv.y != 0f)
                {
                    kb *= DecayNear;
                    var next = p + (fv + kb) * Dt;
                    PosOut[i] = ConfineFlyers ? Map.Confine(p, next, Radius[i]) : next;
                    KnockOut[i] = kb;
                    PushOut[i] = float2.zero;
                    HeadOut[i] = float2.zero;
                    return;
                }

                var toPlayer = Player - p;
                var distSq = math.lengthsq(toPlayer);

                // Too far behind: bring it back on the other side of the player instead of letting it walk forever.
                if (distSq > DespawnSq)
                {
                    PosOut[i] = Map.SpawnPoint(Player + toPlayer * (RingRadius * math.rsqrt(distSq)), ViewMin, ViewMax,
                        Radius[i] + 0.5f);
                    KnockOut[i] = float2.zero;
                    PushOut[i] = float2.zero;
                    HeadOut[i] = float2.zero;
                    return;
                }

                // Off screen: update every other frame with a double step, and skip separation (nobody sees it).
                var far = distSq > FarSq;
                if (far && ((i + Parity) & 1) == 1)
                {
                    PosOut[i] = p;
                    KnockOut[i] = kb;
                    PushOut[i] = PushIn[i];
                    HeadOut[i] = HeadIn[i];
                    return;
                }
                var step = far ? Dt * 2f : Dt;
                kb *= far ? DecayFar : DecayNear;

                var dist = math.sqrt(distSq);
                var velocity = dist > 0.001f ? toPlayer * (MoveSpeed[i] / dist) : float2.zero;
                var keepSigned = Keep[i];
                var isBoss = IsBoss[i] != 0;
                // Melee walkers; a boss only when Boss Go Straight is off (then it goes round crowds like the rest).
                var walker = keepSigned == 0f && (!isBoss || !BossStraight) && dist > 0.001f;
                var head = float2.zero;
                if (walker)
                {
                    var straight = toPlayer / dist;
                    var want = straight;
                    // Flow field (CrowdFlowField): the turn round crowds and walls at this spot, applied to the straight
                    // way and blended in from Flow Near Hero outwards.
                    var isElite = Elite[i] != 0 && EliteStraight; // straight at the hero, no way round anything
                    if (FlowStrength > 0f && dist > FlowNearHero && !isElite)
                    {
                        var turned = CrowdFlowField.Turn(straight, CrowdFlowField.Sample(Flow, FlowSize, FlowOrigin, p));
                        var share = FlowStrength * math.saturate((dist - FlowNearHero) / math.max(FlowNearHero, 0.5f));
                        want = math.normalizesafe(math.lerp(straight, turned, share), straight);
                    }
                    // Turn toward it at Turn Speed (each enemy a little faster or slower; up to 4x near the hero so they
                    // keep up with him), instead of the whole crowd snapping round when the field changes.
                    head = HeadIn[i];
                    if (TurnSpeed <= 0f || isElite || (head.x == 0f && head.y == 0f)) head = want;
                    else
                    {
                        var near = math.max(FlowNearHero, 0.5f);
                        var boost = 1f + 3f * math.saturate((2f * near - dist) / near);
                        var spread = 1f + TurnVariation * (math.hash(new uint2((uint)i, 0x9E3779B9u)) * (2f / uint.MaxValue) - 1f);
                        var maxTurn = TurnSpeed * spread * boost * step;
                        var angle = math.atan2(head.x * want.y - head.y * want.x, math.dot(head, want));
                        var turn = math.clamp(angle, -maxTurn, maxTurn);
                        math.sincos(turn, out var sin, out var cos);
                        head = math.normalizesafe(CrowdFlowField.Turn(head, new float2(cos, sin)), want);
                    }
                    velocity = head * MoveSpeed[i];
                }
                HeadOut[i] = head;
                if (keepSigned != 0f && dist > 0.001f)
                {
                    // Ranged: walk in when too far, back off when too close, circle the hero inside the comfort zone.
                    var keepDist = math.abs(keepSigned);
                    var dir = toPlayer / dist;
                    var along = math.clamp((dist - keepDist) / KeepSlack, -1f, 1f);   // +1 = come closer, -1 = back off
                    var tangent = new float2(-dir.y, dir.x) * math.sign(keepSigned);
                    var strafe = (1f - math.abs(along)) * StrafeSpeed;
                    var walk = along > 0f ? along : along * RetreatSpeed;
                    velocity = (dir * walk + tangent * strafe) * MoveSpeed[i];
                }
                else if (StopAtHero && dist > 0.001f)
                {
                    // Touching the hero: stop walking into him (still overlapping a little, so touch damage works).
                    // Without this the front row keeps pushing in and the crowd behind shakes.
                    var stop = (Radius[i] + PlayerRadius) * HeroTouchShare;
                    velocity *= math.saturate((dist - stop) / 0.15f);
                }
                velocity *= math.saturate(1f - math.length(kb) * InverseStunSpeed); // knocked back: no chasing
                var push = far ? float2.zero : Separation(i, p, ref velocity);

                // Smooth crowd: the push of one frame is capped (Separation Max Speed), so packed enemies drift apart
                // instead of being shoved back and forth every frame (that is the shaking you see in a dense crowd).
                push *= SeparationStrength;
                var pushLen = math.length(push);
                var maxPush = SeparationMaxSpeed * step;
                if (SeparationMaxSpeed > 0f && pushLen > maxPush) push *= maxPush / pushLen;
                // Smoothed over a few frames (Separation Smoothing): a heavy enemy ploughing through lighter ones pushes
                // them on one frame and not the next, so without this they shake back and forth instead of moving aside.
                var pushVelocity = math.lerp(PushIn[i], push / step, PushSmoothing);
                PushOut[i] = pushVelocity;
                var moved = p + (velocity + kb + pushVelocity) * step + HeroPush(i, p);
                PosOut[i] = Map.Confine(p, moved, Radius[i]); // stopped by the map walls
                KnockOut[i] = kb;
            }

            // The hero walking into an enemy shoves it out of his way (not the boss), back to where enemies stop on their
            // own (HeroTouchShare: still touching, so touch damage works). How much of the way it moves in one frame:
            // hero weight (hero radius x Hero Push Weight) against its weight (radius x Collision Weight), so a heavy
            // elite barely moves and the hero ends up inside it, like walking through.
            float2 HeroPush(int i, float2 p)
            {
                if (HeroPushWeight <= 0f || IsBoss[i] != 0) return float2.zero;
                var away = p - Player;
                var keep = (Radius[i] + PlayerRadius) * HeroTouchShare;
                var sq = math.lengthsq(away);
                if (sq >= keep * keep) return float2.zero;
                var len = math.sqrt(sq);
                var dir = len > 0.0001f ? away / len : new float2((i & 1) == 0 ? 1f : -1f, 0f);
                var heroWeight = PlayerRadius * HeroPushWeight;
                var share = heroWeight / (heroWeight + Radius[i] * Weight[i]);
                return dir * ((keep - len) * share);
            }

            // Push away from overlapping neighbours in the cells around the enemy: 3x3 normally; 5x5 or 7x7 while big
            // enemies are out (the distance to keep, from this one's radius + the biggest radius alive, is more than a
            // cell). With only 3x3, two big enemies (Ốc Mượn Hồn, radius 0.83, keep ~1.7 apart) often saw each other
            // one way only: one got pushed, the other not, and next frame the other way round, so they shook ~7 px.
            // Capped (Separation Max Neighbors, scaled by the cells read / Max Overlaps), so a dense crowd stays cheap.
            // Cells are read nearest first (own cell, then ring by ring, opposite ones in turn): when the cap cuts the
            // scan short in a packed crowd, what was seen is the closest neighbours from every side, not one corner
            // (that one-sided push packed crowds into lumps).
            // Also "slides": walking into a neighbour that is (almost) touching, the part of the walk that goes into it
            // is removed (Crowd Slide), so it goes around or waits behind instead of shoving every frame, unless it is
            // heavier than that neighbour (Collision Weight): then it shoves it aside.
            float2 Separation(int i, float2 p, ref float2 velocity)
            {
                var push = float2.zero;
                var r = Radius[i];
                var unstoppable = (EliteStraight && Elite[i] != 0) || (BossStraight && IsBoss[i] != 0);
                var cx = SpatialGrid.Cell(p.x, InverseCellSize);
                var cy = SpatialGrid.Cell(p.y, InverseCellSize);
                var reach = (r + MaxRadiusAlive) * SeparationScale * 1.1f; // farthest neighbour that can matter (slide distance)
                var range = math.clamp((int)math.ceil(reach * InverseCellSize - 0.001f), 1, MaxCellRange);
                var cells = (2 * range + 1) * (2 * range + 1);
                var maxScan = MaxNeighborScan * cells / 9;
                int scanned = 0, overlaps = 0;
                for (var c = 0; c < cells; c++)
                {
                    var o = CellOrder[c];
                    var b = SpatialGrid.Hash(cx + o.x, cy + o.y);
                    var end = BucketStart[b + 1];
                    for (var k = BucketStart[b]; k < end; k++)
                    {
                        if (++scanned > maxScan || overlaps >= MaxOverlaps) return push;
                        var j = Items[k];
                        if (j == i) continue;
                        var d = p - Pos[j];
                        var rj = Radius[j];
                        var minDist = (r + rj) * SeparationScale;
                        var slideDist = minDist * 1.1f; // start sliding just before they touch
                        var sq = math.lengthsq(d);
                        if (sq >= slideDist * slideDist) continue;
                        if (sq < 0.000001f)
                        {
                            overlaps++;
                            push += new float2((i & 1) == 0 ? 0.01f : -0.01f, 0.01f);
                            continue;
                        }
                        var len = math.sqrt(sq);
                        var toNeighbour = -d / len;
                        // Weight = size x Collision Weight (<Id>_Settings).
                        var wi = r * Weight[i];
                        var wj = rj * Weight[j];
                        // A straight-walking elite is not held up by lighter enemies at all (no sliding round them, no push
                        // from them): they get out of its way (their own push, computed from their side).
                        if (unstoppable && wj < wi) continue;
                        var into = math.dot(velocity, toNeighbour);
                        // Going around / waiting only for a neighbour at least as heavy: a heavier enemy keeps walking
                        // into a lighter one (twice as heavy: half of it), and the push below moves that one aside.
                        if (into > 0f) velocity -= toNeighbour * (into * CrowdSlide * math.saturate(wj / wi));
                        if (len >= minDist) continue;
                        overlaps++;
                        // Each side moves by its share of the overlap: the heavier neighbour pushes harder, so small
                        // enemies can't shove a boss around. (Equal weights: the same as before weights existed.)
                        push += d * ((minDist - len) / len * math.min(1f, 2f * wj / (wi + wj)) / SeparationScale);
                    }
                }
                return push;
            }
        }

        // squashHit = false: no squash (continuous damage such as a laser beam, which would keep it twitching).
        // canCrit = false: never critical (scripted kills such as a boss clearing the field). Otherwise the hit can crit
        // (PlayerStats.CritChance), dealing CritDamage times the amount, with a bigger yellow number.
        public void Damage(int i, float amount, Vector2 knockDirection = default, float knockForce = 0f, bool squashHit = true,
            bool canCrit = true)
        {
            if (Hp[i] <= 0f) return;
            var crit = canCrit && UnityEngine.Random.value < player.Stats.CritChance;
            if (crit) amount *= player.Stats.CritDamage;
            damageTracker.Record(Mathf.Min(amount, Hp[i])); // what really landed, not the overkill
            Hp[i] -= amount;
            var boss = isBoss[i] != 0;
            // White for Hit Flash Time, then at least Hit Flash Gap seconds of normal look before it can flash again, so
            // a stream of hits blinks instead of keeping it white. One timer: white while above the gap (EnemyDrawer).
            // Boss: its BossSettings; elites / normal enemies: EnemySettings "Chớp trắng khi trúng đòn".
            float flashTime, flashGap;
            if (boss)
            {
                var b = bosses.FindType(type[i])?.Settings;
                flashTime = b != null ? b.HitFlashTime : 0f;
                flashGap = b != null ? b.HitFlashGap : 0f;
            }
            else if (elite[i] != 0) { flashTime = tuning.EliteHitFlashTime; flashGap = tuning.EliteHitFlashGap; }
            else { flashTime = tuning.HitFlashTime; flashGap = tuning.HitFlashGap; }
            if (flashTime > 0f && flash[i] <= 0f) flash[i] = flashTime + flashGap;
            damageNumbers.Spawn(Position[i], amount, boss, type[i], crit, Id[i], elite[i] != 0); // id + elite: hits may merge
            // Blood flies the way the hit pushes it (or away from the hero when the hit has no direction).
            blood.Enemy(Position[i], Radius[i], type[i], knockDirection.sqrMagnitude > 0.0001f ? knockDirection : Position[i] - player.Position);
            audio.Play(Sfx.Hit, 0.35f, 0.15f, 0.06f);
            if (Hp[i] <= 0f)
            {
                dead.Add(i); // killing blow: no knockback, it shatters where it stands (or rolls away: DeathRoll)
                killPush[i] = knockDirection.sqrMagnitude > 0.0001f ? knockDirection.normalized : Vector2.zero;
                return;
            }
            // Survived the hit: a quick squash (EnemySettings "Co rúm khi trúng đòn"), and a push back.
            if (squashHit) squash[i] = tuning.HitSquashTime;
            // Survived the hit: pushed back (bosses ignore it). Capped so fast weapons can't launch it across the map.
            var def = config.Enemies[type[i]];
            knockForce *= def.Settings.KnockbackScale; // per type (its Settings)
            if (elite[i] != 0) knockForce *= def.Stats != null ? def.Stats.EliteKnockbackMultiplier : 0.25f; // elites barely budge (per type)
            if (fly[i] != Vector2.zero) knockForce *= tuning.SwarmKnockbackMultiplier; // flying swarms keep their shape
            if (!boss && knockForce > 0f)
            {
                var kb = (Vector2)knockback[i] + knockDirection * (knockForce * tuning.KnockbackStrength);
                knockback[i] = Vector2.ClampMagnitude(kb, tuning.KnockbackMaxSpeed);
            }
        }

        // Boss fight starts: every non-boss enemy shatters and is removed, without rewards or kill count.
        public void ClearAllButBoss()
        {
            for (var i = Count - 1; i >= 0; i--)
            {
                if (isBoss[i] != 0) continue;
                if (Hp[i] > 0f) deaths.Add(Position[i], VisualRadius(i), type[i], Id[i], false);
                RemoveAt(i); // swap-remove from the end, so the loop stays valid (BossIndex is kept up to date)
            }
            dead.Clear();
            killPush.Clear();
        }

        // Hero revived: living enemies within `radius` are shoved straight away from `center` (a knockback that fades;
        // the nearer, the stronger). Not the boss.
        public void PushAway(Vector2 center, float radius, float speed)
        {
            if (radius <= 0f || speed <= 0f) return;
            for (var i = 0; i < Count; i++)
            {
                if (isBoss[i] != 0 || Hp[i] <= 0f) continue;
                var d = Position[i] - center;
                var dist = d.magnitude;
                if (dist >= radius) continue;
                var dir = dist > 0.001f ? d / dist : UnityEngine.Random.insideUnitCircle.normalized;
                knockback[i] = dir * (speed * (1f - 0.5f * dist / radius));
            }
        }

        // Debug: kills every enemy (they still drop their rewards).
        public void KillAll()
        {
            for (var i = 0; i < Count; i++)
            {
                if (Hp[i] <= 0f) continue;
                Hp[i] = 0f;
                dead.Add(i);
            }
        }

        // ---- Run resume (RunSaveService) ----

        // Every living enemy with what makes it itself, packed as binary (hit flash, knockback and slows are left out:
        // they last a moment). Types are written as an index into r.EnemyTypes (their GameConfig ids).
        public void Capture(RunSave r)
        {
            r.EnemyTypes.Clear();
            var typeSlot = new Dictionary<int, int>();
            using var stream = new System.IO.MemoryStream(Count * 56 + 16);
            using var w = new System.IO.BinaryWriter(stream);
            var n = 0;
            for (var i = 0; i < Count; i++)
            {
                if (Hp[i] <= 0f) continue;
                if (!typeSlot.TryGetValue(type[i], out var slot))
                {
                    slot = r.EnemyTypes.Count;
                    typeSlot[type[i]] = slot;
                    r.EnemyTypes.Add(config.Enemies[type[i]].Id);
                }
                w.Write((short)slot);
                w.Write(Position[i].x); w.Write(Position[i].y);
                w.Write(Hp[i]); w.Write(maxHp[i]); w.Write(Radius[i]);
                w.Write(speed[i]); w.Write(damage[i]); w.Write(keep[i]);
                w.Write(fly[i].x); w.Write(fly[i].y); w.Write(flyTime[i]); w.Write(ShootTimer[i]);
                w.Write(xp[i]);
                w.Write(elite[i]);
                n++;
            }
            w.Flush();
            r.EnemyCount = n;
            r.EnemiesPacked = Convert.ToBase64String(stream.GetBuffer(), 0, (int)stream.Length);
        }

        // Puts the saved enemies back exactly (no map fitting, no random speed). Unknown types are skipped.
        public void Restore(RunSave r)
        {
            if (string.IsNullOrEmpty(r.EnemiesPacked) || r.EnemyCount <= 0) return;
            var types = new int[r.EnemyTypes.Count];
            for (var k = 0; k < types.Length; k++) types[k] = config.TypeOf(r.EnemyTypes[k]);
            using var reader = new System.IO.BinaryReader(new System.IO.MemoryStream(Convert.FromBase64String(r.EnemiesPacked)));
            for (var n = 0; n < r.EnemyCount; n++)
            {
                var slot = reader.ReadInt16();
                var pos = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                float hp = reader.ReadSingle(), max = reader.ReadSingle(), radius = reader.ReadSingle();
                float spd = reader.ReadSingle(), dmg = reader.ReadSingle(), keepAt = reader.ReadSingle();
                var flyVelocity = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                float flyLeft = reader.ReadSingle(), shoot = reader.ReadSingle();
                var xpValue = reader.ReadInt32();
                var isElite = reader.ReadByte();

                var t = slot >= 0 && slot < types.Length ? types[slot] : -1;
                if (t < 0) continue;
                var def = config.Enemies[t];
                if (Count >= config.MaxEnemies && !def.IsBoss) continue;
                if (Count == Position.Length) Grow();
                var i = Count++;
                Position[i] = pos;
                maxHp[i] = max;
                Hp[i] = hp;
                Radius[i] = radius;
                Id[i] = nextId++;
                knockback[i] = Vector2.zero;
                sepPush[i] = Vector2.zero;
                heading[i] = Vector2.zero;
                speed[i] = spd;
                moveSpeed[i] = spd;
                damage[i] = dmg;
                xp[i] = xpValue;
                type[i] = t;
                isBoss[i] = (byte)(def.IsBoss ? 1 : 0);
                if (def.IsBoss) BossIndex = i;
                flash[i] = 0f;
                squash[i] = 0f;
                fly[i] = flyVelocity;
                if (flyVelocity != Vector2.zero) flyerCount++;
                flyTime[i] = flyLeft;
                keep[i] = keepAt;
                ShootTimer[i] = shoot;
                ShotAim[i] = Vector2.down;
                elite[i] = isElite;
                slowTime[i] = 0f;
                slowFactor[i] = 1f;
            }
        }

        // Deaths are applied after all weapons ran this frame, so indices stay valid while weapons iterate.
        public void RemoveDead()
        {
            if (dead.Count == 0) return;
            dead.Sort();
            for (var k = dead.Count - 1; k >= 0; k--) // highest index first keeps the swap-remove correct
            {
                var i = dead[k];
                killedPublisher.Publish(new EnemyKilledEvent(Position[i], xp[i], config.Enemies[type[i]].IsBoss, type[i], elite[i] != 0));
                killPush.TryGetValue(i, out var push);
                deaths.Add(Position[i], VisualRadius(i), type[i], Id[i], isBoss[i] != 0, push); // death animation, at the drawn size
                if (i == BossIndex) BossIndex = -1;
                RemoveAt(i);
            }
            dead.Clear();
            killPush.Clear();
        }

        void RemoveAt(int i)
        {
            if (fly[i] != Vector2.zero) flyerCount--;
            var last = --Count;
            if (i == last) return;
            if (BossIndex == last) BossIndex = i;
            Position[i] = Position[last];
            Hp[i] = Hp[last];
            Radius[i] = Radius[last];
            Id[i] = Id[last];
            knockback[i] = knockback[last];
            sepPush[i] = sepPush[last];
            heading[i] = heading[last];
            moveSpeed[i] = moveSpeed[last];
            maxHp[i] = maxHp[last];
            speed[i] = speed[last];
            damage[i] = damage[last];
            xp[i] = xp[last];
            type[i] = type[last];
            flash[i] = flash[last];
            squash[i] = squash[last];
            isBoss[i] = isBoss[last];
            fly[i] = fly[last];
            keep[i] = keep[last];
            elite[i] = elite[last];
            ShootTimer[i] = ShootTimer[last];
            ShotAim[i] = ShotAim[last];
            flyTime[i] = flyTime[last];
            slowTime[i] = slowTime[last];
            slowFactor[i] = slowFactor[last];
        }

        // Alive enemies whose body touches the circle.
        public void QueryRadius(Vector2 center, float radius, List<int> results)
        {
            grid.Query(center, radius + MaxRadius, candidates);
            results.Clear();
            foreach (var i in candidates)
            {
                if (i >= Count || Hp[i] <= 0f) continue;
                var reach = radius + Radius[i];
                if ((Position[i] - center).sqrMagnitude <= reach * reach) results.Add(i);
            }
        }

        // The k closest alive enemies within range, closest first.
        public void FindNearest(Vector2 center, float range, int k, List<int> results)
        {
            results.Clear();
            var maxSq = range * range;
            Span<float> bestSq = stackalloc float[8];
            k = Mathf.Min(k, 8);
            for (var i = 0; i < Count; i++)
            {
                if (Hp[i] <= 0f) continue;
                var sq = (Position[i] - center).sqrMagnitude;
                if (sq > maxSq) continue;

                var pos = results.Count;
                while (pos > 0 && bestSq[pos - 1] > sq) pos--;
                if (pos >= k) continue;

                if (results.Count < k) results.Add(0);
                for (var s = results.Count - 1; s > pos; s--)
                {
                    results[s] = results[s - 1];
                    bestSq[s] = bestSq[s - 1];
                }
                results[pos] = i;
                bestSq[pos] = sq;
            }
        }

        // Up to count random alive enemies within range (used by lightning).
        public void PickRandom(Vector2 center, float range, int count, List<int> results)
        {
            results.Clear();
            if (Count == 0) return;
            var maxSq = range * range;
            for (var attempt = 0; attempt < count * 10 && results.Count < count; attempt++)
            {
                var i = UnityEngine.Random.Range(0, Count);
                if (Hp[i] <= 0f || results.Contains(i)) continue;
                if ((Position[i] - center).sqrMagnitude <= maxSq) results.Add(i);
            }
        }

        // Living normal enemies (boss not counted) within `radius` of `center`.
        public int CountNear(Vector2 center, float radius)
        {
            var maxSq = radius * radius;
            var n = 0;
            for (var i = 0; i < Count; i++)
                if (i != BossIndex && Hp[i] > 0f && (Position[i] - center).sqrMagnitude <= maxSq) n++;
            return n;
        }

        public float SpawnRingRadius()
        {
            var aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 9f / 16f;
            var halfWidth = config.ViewWidth * 0.5f;
            var halfHeight = config.CameraSizeFor(aspect);
            return Mathf.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight) + 1.5f;
        }

        public void Draw(InstancedRenderer renderer)
        {
            var bossLook = BossIndex >= 0 ? bosses.FindType(type[BossIndex])?.Settings : null;
            drawer.Draw(renderer, Position, Radius, flash, BossIndex, bossLook != null ? bossLook.HitFlashGap : 0f,
                bossLook != null ? bossLook.HitFlashStrength : 1f,
                new Vector2(tuning.HitFlashGap, tuning.HitFlashStrength), new Vector2(tuning.EliteHitFlashGap, tuning.EliteHitFlashStrength),
                squash,
                tuning.HitSquashTime, tuning.HitSquashAmount,
                type, Id, Count, player.Position.x, fly, elite, tuning.EliteTint, tuning.FacingDeadZone);
            deaths.Draw(renderer);
            if (debug.ShowEnemyRadius) DrawRadii(renderer);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (debug.ShowFlowField) flowField.DrawDebug(renderer, tuning, player.Position);
#endif
        }

        // Debug "Hiện bán kính quái": each enemy's body radius as a ring (boss red, elites orange, others yellow).
        void DrawRadii(InstancedRenderer renderer)
        {
            var v = renderer.ViewRect;
            for (var i = 0; i < Count; i++)
            {
                var p = Position[i];
                var r = Radius[i];
                if (p.x + r < v.x || p.x - r > v.z || p.y + r < v.y || p.y - r > v.w) continue;
                var c = isBoss[i] != 0 ? new Color(1f, 0.25f, 0.25f, 0.9f)
                    : elite[i] != 0 ? new Color(1f, 0.6f, 0.2f, 0.9f) : new Color(1f, 0.95f, 0.3f, 0.8f);
                renderer.Ring(RenderLayer.Overlay, p, r, Mathf.Clamp01(0.05f / Mathf.Max(0.05f, r)), c);
            }
        }

        void Grow()
        {
            var size = Position.Length * 2;
            GrowNative(ref Position, size);
            GrowNative(ref Hp, size);
            GrowNative(ref Radius, size);
            GrowNative(ref positionNext, size);
            GrowNative(ref knockback, size);
            GrowNative(ref knockbackNext, size);
            GrowNative(ref sepPush, size);
            GrowNative(ref sepPushNext, size);
            GrowNative(ref heading, size);
            GrowNative(ref headingNext, size);
            GrowNative(ref moveSpeed, size);
            GrowNative(ref weight, size);
            GrowNative(ref flash, size);
            GrowNative(ref squash, size);
            GrowNative(ref damage, size);
            GrowNative(ref isBoss, size);
            GrowNative(ref fly, size);
            GrowNative(ref keep, size);
            GrowNative(ref elite, size);
            Array.Resize(ref Id, size);
            Array.Resize(ref flyTime, size);
            Array.Resize(ref slowTime, size);
            Array.Resize(ref slowFactor, size);
            Array.Resize(ref ShootTimer, size);
            Array.Resize(ref ShotAim, size);
            Array.Resize(ref maxHp, size);
            Array.Resize(ref speed, size);
            Array.Resize(ref xp, size);
            Array.Resize(ref type, size);
        }

        void GrowNative<T>(ref NativeArray<T> array, int size) where T : struct
        {
            var bigger = new NativeArray<T>(size, Allocator.Persistent);
            NativeArray<T>.Copy(array, bigger, Count);
            array.Dispose();
            array = bigger;
        }

        public void Dispose()
        {
            grid.Dispose();
            cellOrder.Dispose();
            flowField.Dispose();
            Position.Dispose();
            Hp.Dispose();
            Radius.Dispose();
            positionNext.Dispose();
            knockback.Dispose();
            knockbackNext.Dispose();
            sepPush.Dispose();
            sepPushNext.Dispose();
            heading.Dispose();
            headingNext.Dispose();
            moveSpeed.Dispose();
            weight.Dispose();
            flash.Dispose();
            squash.Dispose();
            damage.Dispose();
            isBoss.Dispose();
            contactDamage.Dispose();
            bossFound.Dispose();
            fly.Dispose();
            keep.Dispose();
            elite.Dispose();
        }
    }
}
