using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Plays the scripted enemy timeline (Assets/Resources/SpawnTimeline.asset): at each event's second it warns
    // (text + an arrow on the screen edge it comes from), then spawns its formation: a circle closing in, a wall,
    // a dense group, or enemies scattered around. Runs on top of the normal trickle of enemies (EnemySpawner).
    // The game clock stops during boss fights, so nothing here happens while a boss is alive.
    public sealed class TimelineSystem
    {
        sealed class State
        {
            public float NextTime;
            public int Fired;
            public bool Done;
            public bool Warned;
            public Vector2 Side; // unit vector from the hero toward where they come from
        }

        // Enemies of one event that appear over a few seconds (Spawn Over Seconds).
        sealed class Stream
        {
            public TimelineEvent Event;
            public int Type;
            public float Hp;
            public readonly List<Vector2> Offsets = new List<Vector2>(); // from the hero at spawn time
            public Vector2 Velocity;
            public float Life;
            public int Next;
            public float Timer;
            public float Interval;
        }

        readonly SpawnTimeline timeline;
        readonly EnemySystem enemies;
        readonly EnemySpawner spawner;
        readonly Player player;
        readonly GameStats stats;
        readonly GameConfig config;
        readonly AudioService audio;
        readonly FloatingTextSystem floatingText;
        readonly EnemySettings shared;        // swarm shape and speed (Đàn quái bay ngang)
        readonly SpawnTelegraphSystem telegraph; // on-screen events: red X first, then the enemy
        readonly MapArea map;
        readonly List<State> states = new List<State>();
        readonly List<Stream> streams = new List<Stream>();

        // For the HUD: the next directional event that is warning right now.
        public bool WarningActive { get; private set; }
        public Vector2 WarningDirection { get; private set; }
        public float WarningProgress { get; private set; }

        public TimelineSystem(SpawnTimeline timeline, EnemySystem enemies, EnemySpawner spawner, Player player,
            GameStats stats, GameConfig config, AudioService audio, FloatingTextSystem floatingText,
            EnemySettings shared, SpawnTelegraphSystem telegraph, MapArea map)
        {
            this.timeline = timeline;
            this.enemies = enemies;
            this.spawner = spawner;
            this.player = player;
            this.stats = stats;
            this.config = config;
            this.audio = audio;
            this.floatingText = floatingText;
            this.shared = shared;
            this.telegraph = telegraph;
            this.map = map;
            foreach (var e in timeline.Events) states.Add(new State { NextTime = e.Time });
        }

        public void Tick(float dt)
        {
            spawner.AutoHordes = !(timeline.Enabled && timeline.ReplaceAutoHordes);
            WarningActive = false;
            if (!timeline.Enabled || player.IsDead || enemies.BossIndex >= 0) return;

            var t = stats.Elapsed;
            var soonest = float.MaxValue;
            for (var i = 0; i < timeline.Events.Count && i < states.Count; i++)
            {
                var e = timeline.Events[i];
                var s = states[i];
                if (s.Done) continue;

                if (!s.Warned && t >= s.NextTime - e.WarningTime)
                    Warn(e, s);

                if (t >= s.NextTime)
                {
                    Fire(e, s);
                    s.Fired++;
                    s.Warned = false;
                    if (e.RepeatEvery > 0f && (e.RepeatTimes == 0 || s.Fired <= e.RepeatTimes)) s.NextTime += e.RepeatEvery;
                    else s.Done = true;
                    continue;
                }

                // Arrow for the soonest wall / cluster being warned about.
                if (s.Warned && ShowsUI(e) && HasDirection(e) && s.NextTime < soonest)
                {
                    soonest = s.NextTime;
                    WarningActive = true;
                    WarningDirection = s.Side;
                    WarningProgress = e.WarningTime > 0f ? 1f - (s.NextTime - t) / e.WarningTime : 1f;
                }
            }

            TickStreams(dt);
        }

        bool ShowsUI(TimelineEvent e) => timeline.ShowWarnings && e.ShowWarningUI;

        static bool HasDirection(TimelineEvent e) =>
            e.Pattern == TimelinePattern.Wall || e.Pattern == TimelinePattern.Cluster || e.Pattern == TimelinePattern.Swarm;

        void Warn(TimelineEvent e, State s)
        {
            s.Warned = true;
            s.Side = PickSide(e.Side);
            if (ShowsUI(e) && !string.IsNullOrEmpty(e.Announce)) floatingText.Show(Loc.Text(e.Announce), e.AnnounceColor);
            if (e.WarningSound && e.WarningTime > 0f) audio.PlayAtPitch(Sfx.BossSpawn, 1.6f, 0.45f, 0.1f);
        }

        // Distance from the hero, along `dir`, to a line just past the screen's rectangle (the view's support distance
        // plus the usual spawn margin): the same moment of entry for a side (half width / half height) and a corner
        // (half diagonal). Spread across `dir` (wall, swarm width) stays off screen too.
        float OutsideView(Vector2 dir)
        {
            var half = map.HalfView;
            return Mathf.Abs(dir.x) * half.x + Mathf.Abs(dir.y) * half.y + SpawnMargin;
        }

        const float SpawnMargin = 1.5f; // same gap past the view as EnemySystem.SpawnRingRadius

        // Direction from the hero toward a corner of the screen (sx, sy = -1 / 1). The screen is tall, so this is
        // steeper than 45 degrees: they really come out of the corner.
        static Vector2 Corner(float sx, float sy)
        {
            var cam = Camera.main;
            var aspect = cam != null ? cam.aspect : 9f / 16f;
            return new Vector2(sx * aspect, sy).normalized;
        }

        static Vector2 PickSide(TimelineSide side)
        {
            switch (side)
            {
                case TimelineSide.Top: return Vector2.up;
                case TimelineSide.Bottom: return Vector2.down;
                case TimelineSide.Left: return Vector2.left;
                case TimelineSide.Right: return Vector2.right;
                case TimelineSide.LeftOrRight: return Random.value < 0.5f ? Vector2.left : Vector2.right;
                case TimelineSide.TopOrBottom: return Random.value < 0.5f ? Vector2.up : Vector2.down;
                case TimelineSide.TopLeft: return Corner(-1f, 1f);
                case TimelineSide.TopRight: return Corner(1f, 1f);
                case TimelineSide.BottomLeft: return Corner(-1f, -1f);
                case TimelineSide.BottomRight: return Corner(1f, -1f);
                case TimelineSide.AnyCorner:
                    return Corner(Random.value < 0.5f ? -1f : 1f, Random.value < 0.5f ? -1f : 1f);
                default:
                    var a = Random.Range(0f, Mathf.PI * 2f);
                    return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
        }

        int ResolveType(TimelineEnemy enemy)
        {
            if (enemy == TimelineEnemy.Auto) return timeline.NewestMelee(stats.Elapsed, config); // newest melee type of the current phase
            var type = Mathf.Clamp((int)enemy, 0, config.Enemies.Length - 1);
            return config.Enemies[type].IsBoss ? 0 : type;
        }

        void Fire(TimelineEvent e, State s)
        {
            if (!s.Warned) s.Side = PickSide(e.Side);
            var stream = new Stream
            {
                Event = e,
                Type = ResolveType(e.Enemy),
                Hp = (1f + stats.Elapsed / 60f * config.EnemyHpGrowthPerMinute) * e.HpMultiplier,
            };
            var side = s.Side;
            var along = new Vector2(-side.y, side.x);
            // Off screen. Groups with a direction (wall, cluster, swarm) start just past the screen's edge in that
            // direction: the view is a tall rectangle, so a circle would put top / bottom groups much closer than side
            // ones, and groups fired together would come into view at different moments. Encircle / scatter keep the circle.
            var ring = enemies.SpawnRingRadius();
            var edge = HasDirection(e) ? OutsideView(side) : ring;
            var dist = e.Distance > 0f ? e.Distance : edge;
            var onScreen = e.SpawnsOnScreen;
            var minDist = shared.OnScreenMinDistance;
            if (onScreen)
            {
                // Inside the view: the ring / wall / group starts just past the hero's no-spawn circle (or at Distance if
                // set). Each spot is fitted onto the screen when it spawns (SpawnTelegraphSystem.FitOnScreen).
                var half = map.HalfView - Vector2.one * shared.OnScreenEdgeMargin;
                var fit = Mathf.Max(minDist, Mathf.Min(half.x, half.y));
                dist = e.Distance > 0f ? Mathf.Max(minDist, e.Distance)
                    : e.Pattern == TimelinePattern.Encircle ? fit : minDist + 1f;
            }

            switch (e.Pattern)
            {
                case TimelinePattern.Encircle:
                {
                    var start = Random.Range(0f, Mathf.PI * 2f);
                    for (var k = 0; k < e.Count; k++)
                    {
                        var a = start + k * Mathf.PI * 2f / e.Count;
                        stream.Offsets.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * dist);
                    }
                    break;
                }
                case TimelinePattern.Wall:
                {
                    for (var r = 0; r < e.Rows; r++)
                    for (var k = 0; k < e.Count; k++)
                    {
                        var x = (k - (e.Count - 1) * 0.5f) * e.Spacing + (r % 2) * e.Spacing * 0.5f; // rows staggered
                        stream.Offsets.Add(side * (dist + r * e.Spacing) + along * x);
                    }
                    stream.Life = (dist * 2f + e.Rows * e.Spacing + 2f) / e.MarchSpeed;
                    break;
                }
                case TimelinePattern.Cluster:
                {
                    var spread = e.Spacing * Mathf.Sqrt(e.Count) * 0.5f;
                    var center = side * (dist + spread);
                    for (var k = 0; k < e.Count; k++)
                        stream.Offsets.Add(center + Random.insideUnitCircle * spread);
                    stream.Life = (dist * 2f + spread * 2f + 2f) / e.MarchSpeed;
                    break;
                }
                case TimelinePattern.Swarm:
                {
                    // Like the automatic swarm: a flock from Side straight across the hero and out the other side.
                    // Shape and speed: EnemySettings "Đàn quái bay ngang".
                    var aim = along * (Random.Range(-1f, 1f) * shared.SwarmAimOffset);
                    var startDistance = edge + 1f;
                    var depth = shared.SwarmDepth;
                    if (shared.SwarmFormation)
                    {
                        // A tight block: rows across the path, every other row shifted half a gap (honeycomb), the
                        // last row centred. The front row is the one nearest the screen.
                        var gap = config.Enemies[stream.Type].Radius * 2f * shared.SwarmSpacing;
                        var rowGap = gap * 0.866f;
                        var cols = Mathf.Max(1, shared.SwarmColumns);
                        var rows = (e.Count + cols - 1) / cols;
                        depth = (rows - 1) * rowGap;
                        for (var k = 0; k < e.Count; k++)
                        {
                            var row = k / cols;
                            var inRow = Mathf.Min(cols, e.Count - row * cols);
                            var x = (k % cols - (inRow - 1) * 0.5f) * gap + (row % 2 == 1 ? gap * 0.25f : -gap * 0.25f);
                            stream.Offsets.Add(aim + side * (startDistance + row * rowGap) + along * x);
                        }
                    }
                    else
                        for (var k = 0; k < e.Count; k++)
                            stream.Offsets.Add(aim + side * (startDistance + Random.Range(0f, depth))
                                               + along * (Random.Range(-0.5f, 0.5f) * shared.SwarmWidth));
                    stream.Life = (startDistance * 2f + depth + 2f) / Mathf.Max(0.5f, shared.SwarmSpeed);
                    stream.Velocity = -side * shared.SwarmSpeed;
                    break;
                }
                default: // Scatter
                    for (var k = 0; k < e.Count; k++)
                    {
                        if (onScreen && e.Distance <= 0f)
                        {
                            stream.Offsets.Add(telegraph.RandomPoint() - player.Position); // anywhere on the screen
                            continue;
                        }
                        var a = Random.Range(0f, Mathf.PI * 2f);
                        stream.Offsets.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * dist);
                    }
                    break;
            }

            if (e.Pattern != TimelinePattern.Swarm) stream.Velocity = -side * e.MarchSpeed;
            stream.Interval = e.SpawnOverSeconds > 0f ? e.SpawnOverSeconds / Mathf.Max(1, stream.Offsets.Count) : 0f;
            if (stream.Interval <= 0f)
                while (stream.Next < stream.Offsets.Count) SpawnNext(stream);
            else
                streams.Add(stream);
            audio.PlayAtPitch(Sfx.Wave, 1.1f, 0.6f, 0.1f);
        }

        void TickStreams(float dt)
        {
            for (var i = streams.Count - 1; i >= 0; i--)
            {
                var s = streams[i];
                s.Timer -= dt;
                while (s.Timer <= 0f && s.Next < s.Offsets.Count)
                {
                    SpawnNext(s);
                    s.Timer += s.Interval;
                }
                if (s.Next >= s.Offsets.Count) streams.RemoveAt(i);
            }
        }

        void SpawnNext(Stream s)
        {
            var e = s.Event;
            var pos = player.Position + s.Offsets[s.Next++];
            var marches = e.Pattern == TimelinePattern.Swarm ||
                          e.March && (e.Pattern == TimelinePattern.Wall || e.Pattern == TimelinePattern.Cluster);
            if (e.SpawnsOnScreen) telegraph.Add(s.Type, telegraph.FitOnScreen(pos), s.Hp, e.Elite);
            else if (e.Elite && !marches) enemies.SpawnElite(s.Type, pos, s.Hp);
            else if (marches)
            {
                // A swarm in formation flies at one speed (keeps its shape); the others spread out a little.
                var keepShape = e.Pattern == TimelinePattern.Swarm && shared.SwarmFormation;
                enemies.SpawnFlyer(s.Type, pos, s.Hp, keepShape ? s.Velocity : s.Velocity * Random.Range(0.97f, 1.03f), s.Life);
            }
            else enemies.Spawn(s.Type, pos, s.Hp);
        }

        // ---- Run resume (RunSaveService) ----

        public void Capture(RunSave r)
        {
            r.TimelineEvents.Clear();
            foreach (var s in states)
                r.TimelineEvents.Add(new RunTimelineEventSave
                {
                    NextTime = s.NextTime, Fired = s.Fired, Done = s.Done, Warned = s.Warned, SideX = s.Side.x, SideY = s.Side.y
                });
            r.TimelineStreams.Clear();
            foreach (var s in streams)
            {
                var save = new RunTimelineStreamSave
                {
                    Event = timeline.Events.IndexOf(s.Event), Type = config.Enemies[s.Type].Id, Hp = s.Hp,
                    VelX = s.Velocity.x, VelY = s.Velocity.y, Life = s.Life, Timer = s.Timer, Interval = s.Interval, Next = s.Next
                };
                foreach (var o in s.Offsets)
                {
                    save.Offsets.Add(o.x);
                    save.Offsets.Add(o.y);
                }
                r.TimelineStreams.Add(save);
            }
        }

        // Events are matched by position in SpawnTimeline.Events (the same asset, same game version).
        public void Restore(RunSave r)
        {
            for (var i = 0; i < states.Count && i < r.TimelineEvents.Count; i++)
            {
                var s = states[i];
                var e = r.TimelineEvents[i];
                s.NextTime = e.NextTime;
                s.Fired = e.Fired;
                s.Done = e.Done;
                s.Warned = e.Warned;
                s.Side = new Vector2(e.SideX, e.SideY);
            }
            streams.Clear();
            foreach (var save in r.TimelineStreams)
            {
                var type = config.TypeOf(save.Type);
                if (save.Event < 0 || save.Event >= timeline.Events.Count || type < 0) continue;
                var stream = new Stream
                {
                    Event = timeline.Events[save.Event], Type = type, Hp = save.Hp, Velocity = new Vector2(save.VelX, save.VelY),
                    Life = save.Life, Timer = save.Timer, Interval = save.Interval, Next = save.Next
                };
                for (var k = 0; k + 1 < save.Offsets.Count; k += 2)
                    stream.Offsets.Add(new Vector2(save.Offsets[k], save.Offsets[k + 1]));
                if (stream.Next < stream.Offsets.Count) streams.Add(stream);
            }
        }

        // Debug: the next event warns now and starts after its warning. Pressing again takes the one after it
        // (events already about to start are skipped).
        // Debug: fires a made-up event right now (no warning), as if it were in the timeline.
        public void FireNow(TimelineEvent e) => Fire(e, new State());

        public string TriggerNext()
        {
            var best = -1;
            for (var i = 0; i < states.Count && i < timeline.Events.Count; i++)
            {
                var st = states[i];
                if (st.Done || st.NextTime <= stats.Elapsed + timeline.Events[i].WarningTime + 0.01f) continue;
                if (best < 0 || st.NextTime < states[best].NextTime) best = i;
            }
            if (best < 0) return "hết sự kiện";
            var e = timeline.Events[best];
            var s = states[best];
            s.NextTime = stats.Elapsed + e.WarningTime;
            s.Warned = false;
            return e.Note;
        }
    }
}
