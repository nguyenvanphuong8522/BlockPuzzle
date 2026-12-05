using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Art: companion_boltkangaroo_0..3 (idle, sparks on the gloves), 4 = running, 5 = punching, 6 = blink.
    // Fusion of the kangaroo boxer and the storm owl. Every Cooldown seconds it leaves the hero for Rampage Time seconds:
    // runs (very fast) to the nearest enemy, punches it nonstop until it dies, chasing it if it moves, then runs to the
    // next nearest one. Time up: it runs back to its place by the hero. While running a lightning trail follows it;
    // every punch throws electric sparks. Numbers: BoltKangaroo.asset.
    public sealed class BoltKangarooCompanion : Companion
    {
        const int IdleFrames = 4, RunFrame = 4, PunchFrame = 5, BlinkFrame = 6;
        const float IdleFps = 7f, PunchPoseTime = 0.08f, BlinkEvery = 3.5f, BlinkTime = 0.13f;

        enum State { Home, Rampage, Return }

        struct TrailPoint
        {
            public Vector2 Pos;
            public float Age;
            public int Id;
        }

        struct Spark
        {
            public Vector2 At, Dir;
            public float Age;
            public int Seed;
        }

        readonly BoltKangarooData data;
        readonly List<TrailPoint> trail = new List<TrailPoint>(64);
        readonly List<Spark> sparks = new List<Spark>(32);
        readonly List<int> found = new List<int>(16);
        State state = State.Home;
        float timer = 2f;           // cooldown while home
        float rampageLeft;
        float punchTimer;
        float punchPose;
        float trailClock;
        int trailId;
        bool moving;
        int targetIndex = -1, targetId;
        bool facingLeft;
        bool leftHand;
        float flicker;
        int flickerSeed;

        public BoltKangarooCompanion(BoltKangarooData data) : base(data) => this.data = data;

        float Radius => 0.42f * Data.BodyScale;
        public override bool StaysHome => state == State.Home;
        public override float SightRadius(CompanionContext ctx) => state == State.Home ? data.Leash : data.SightRange;
        public override Vector2 SightCenter(CompanionContext ctx) => state == State.Home ? ctx.Player.Position : Position;

        // Seconds of rampage left (0 when it is next to the hero). For tests and debug.
        public float RampageLeft => state == State.Rampage ? rampageLeft : 0f;
        public bool IsRampaging => state == State.Rampage;

        public override void Tick(float dt, CompanionContext ctx)
        {
            punchPose -= dt;
            flicker -= dt;
            if (flicker <= 0f)
            {
                flicker = data.FlickerInterval;
                flickerSeed++;
            }
            AgeEffects(dt);

            var before = Position;
            switch (state)
            {
                case State.Home: TickHome(dt, ctx); break;
                case State.Rampage: TickRampage(dt, ctx); break;
                case State.Return: TickReturn(dt, ctx); break;
            }
            var moved = Position - before;
            moving = moved.sqrMagnitude > 0.0004f && state != State.Home;
            if (Mathf.Abs(moved.x) > 0.001f) facingLeft = moved.x < 0f;
            RecordTrail(dt);
        }

        void TickHome(float dt, CompanionContext ctx)
        {
            timer -= dt;
            if (timer > 0f) return;
            if (!FindTarget(ctx)) return; // nobody around: wait
            state = State.Rampage;
            rampageLeft = data.RampageTime;
            punchTimer = 0f;
            ctx.Effects.Ring(Position, 1.1f, data.GlowColor, 0.3f);
            ctx.Audio.Play(Sfx.Lightning, 0.45f, 0.1f, 0.05f);
        }

        void TickRampage(float dt, CompanionContext ctx)
        {
            rampageLeft -= dt;
            if (rampageLeft <= 0f)
            {
                state = State.Return;
                targetIndex = -1;
                return;
            }

            var enemies = ctx.Enemies;
            if (!TargetValid(ctx) && !FindTarget(ctx))
            {
                // Nobody in sight: wait close to the hero, still crackling.
                var spot = ctx.Player.Position + (Position - ctx.Player.Position).normalized * data.IdleOrbit;
                MoveTo(spot, data.RunSpeed * dt, 0f);
                return;
            }

            var targetPos = enemies.Position[targetIndex];
            var reach = data.PunchReach + enemies.Radius[targetIndex];
            if ((targetPos - Position).magnitude > reach)
            {
                // Chase: it keeps running after the same enemy while it lives.
                MoveTo(targetPos, data.RunSpeed * dt, reach * 0.85f);
                punchTimer = Mathf.Min(punchTimer, 0.02f); // first punch as soon as it arrives
                return;
            }

            facingLeft = targetPos.x < Position.x;
            punchTimer -= dt;
            if (punchTimer > 0f) return;
            punchTimer = data.PunchInterval;
            Punch(ctx, targetPos);
        }

        void Punch(CompanionContext ctx, Vector2 targetPos)
        {
            var enemies = ctx.Enemies;
            var damage = data.Damage * ctx.Player.Stats.Might;
            var dir = targetPos - Position;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : (facingLeft ? Vector2.left : Vector2.right);

            // The target, plus whoever stands right around it.
            enemies.Damage(targetIndex, damage, dir, data.Knockback);
            if (data.PunchSplash > 0f)
            {
                enemies.QueryRadius(targetPos, data.PunchSplash, found);
                foreach (var e in found)
                    if (e != targetIndex) enemies.Damage(e, damage * 0.5f, (enemies.Position[e] - Position).normalized, data.Knockback);
            }

            leftHand = !leftHand;
            punchPose = PunchPoseTime;
            var hit = Vector2.Lerp(Position, targetPos, 0.7f);
            for (var k = 0; k < data.SparksPerPunch; k++)
            {
                var a = Mathf.Atan2(dir.y, dir.x) + Random.Range(-1.1f, 1.1f);
                sparks.Add(new Spark { At = hit, Dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), Seed = Random.Range(0, 100000) });
            }
            ctx.Effects.Burst(hit, 0.35f, data.SparkColor, 0.1f);
            if (data.ScreenShake > 0f) ctx.Shake.Add(data.ScreenShake);
            ctx.Audio.PlayAtPitch(Sfx.Hit, Random.Range(1.3f, 1.6f), 0.35f, 0.05f);
        }

        void TickReturn(float dt, CompanionContext ctx)
        {
            if (!MoveTo(Home, data.ReturnSpeed * dt, 0f)) return;
            Position = Home;
            state = State.Home;
            timer = data.Cooldown * ctx.Player.Stats.Haste;
        }

        // Steps toward `to`, stopping `stopAt` short of it. True once there.
        bool MoveTo(Vector2 to, float step, float stopAt)
        {
            var d = to - Position;
            var distance = d.magnitude;
            if (distance - stopAt <= step)
            {
                if (distance > stopAt) Position += d / distance * (distance - stopAt);
                return true;
            }
            Position += d / distance * step;
            return false;
        }

        bool TargetValid(CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            if (targetIndex < 0) return false;
            // Indexes shift when enemies die (swap-remove), so check the id and look it up again if needed.
            if (targetIndex >= enemies.Count || enemies.Id[targetIndex] != targetId)
            {
                targetIndex = -1;
                for (var i = 0; i < enemies.Count; i++)
                    if (enemies.Id[i] == targetId) { targetIndex = i; break; }
                if (targetIndex < 0) return false;
            }
            if (!enemies.IsAlive(targetIndex)) return false;
            return (enemies.Position[targetIndex] - ctx.Player.Position).sqrMagnitude <= data.Leash * data.Leash;
        }

        // Nearest enemy to itself that is still within the leash around the hero.
        bool FindTarget(CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            targetIndex = -1;
            var leashSq = data.Leash * data.Leash;
            enemies.FindNearest(Position, data.SightRange, 8, found);
            foreach (var e in found)
            {
                if ((enemies.Position[e] - ctx.Player.Position).sqrMagnitude > leashSq) continue;
                targetIndex = e;
                targetId = enemies.Id[e];
                return true;
            }
            return false;
        }

        void RecordTrail(float dt)
        {
            if (!moving) return;
            trailClock -= dt;
            if (trailClock > 0f) return;
            trailClock = data.TrailStep;
            trail.Add(new TrailPoint { Pos = Position, Id = trailId++ });
        }

        void AgeEffects(float dt)
        {
            for (var i = trail.Count - 1; i >= 0; i--)
            {
                var p = trail[i];
                p.Age += dt;
                if (p.Age >= data.TrailTime) trail.RemoveAt(i);
                else trail[i] = p;
            }
            for (var i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.Age += dt;
                if (s.Age >= data.SparkTime) sparks.RemoveAt(i);
                else sparks[i] = s;
            }
        }

        public override void Draw(InstancedRenderer renderer, CompanionContext ctx)
        {
            var keepAlpha = renderer.AlphaScale;
            renderer.AlphaScale = 1f;
            DrawTrail(renderer);
            renderer.AlphaScale = keepAlpha;

            var r = Radius;
            var feet = Position.y - r;
            renderer.Ellipse(RenderLayer.Shadows, new Vector2(Position.x, feet + 0.05f), new Vector2(r * 1.8f, r * 0.55f),
                new Color(0f, 0f, 0f, 0.22f));
            var anim = ctx.Sprites.BoltKangaroo;
            var center = new Vector2(Position.x, Position.y + r * 0.4f);
            if (state != State.Home)
            {
                // Electric aura under it while it is away, so it stands out in a crowd.
                var aura = data.GlowColor;
                aura.a *= 0.35f + 0.15f * Mathf.Sin(Time.time * 30f);
                renderer.AlphaScale = 1f;
                renderer.Streak(RenderLayer.Shadows, center, r * 3.2f, r * 3.2f, 0f, aura);
                renderer.AlphaScale = keepAlpha;
            }
            if (anim != null && anim.Frames.Length > BlinkFrame && anim.Frames[0] != null)
                renderer.Sprite(RenderLayer.World, PickFrame(anim), center, r * 2.8f, Color.white, flipX: facingLeft, sortY: feet);
            else
                renderer.Circle(RenderLayer.World, Position, r, new Color(0.8f, 0.2f, 0.17f), 0f, feet);

            renderer.AlphaScale = 1f;
            DrawSparks(renderer);
            renderer.AlphaScale = keepAlpha;
        }

        Sprite PickFrame(SpriteAnim anim)
        {
            var frames = anim.Frames;
            if (punchPose > 0f) return frames[PunchFrame];
            if (moving) return frames[RunFrame];
            if (state == State.Home && (Time.time + Slot * 1.37f) % BlinkEvery < BlinkTime) return frames[BlinkFrame];
            return frames[(int)((Time.time + Slot * 0.3f) * IdleFps) % IdleFrames];
        }

        // Crackling strands of lightning along the path it ran, thinning and fading with age; the newest end is at it.
        void DrawTrail(InstancedRenderer renderer)
        {
            if (trail.Count == 0) return;
            var count = trail.Count;
            for (var strand = 0; strand < data.TrailStrands; strand++)
            {
                var prev = Point(trail[0], strand, trail.Count > 1 ? trail[1].Pos - trail[0].Pos : Vector2.right);
                for (var j = 1; j <= count; j++)
                {
                    TrailPoint p;
                    Vector2 dir;
                    if (j < count) { p = trail[j]; dir = p.Pos - trail[j - 1].Pos; }
                    else if (moving) { p = new TrailPoint { Pos = Position, Age = 0f, Id = -1 }; dir = Position - trail[count - 1].Pos; }
                    else break;
                    var next = Point(p, strand, dir);
                    var fade = 1f - p.Age / data.TrailTime;
                    var glow = data.GlowColor;
                    glow.a *= fade * (strand == 0 ? 1f : 0.6f);
                    var core = data.CoreColor;
                    core.a *= Mathf.Clamp01(fade * 1.4f);
                    var widthScale = Mathf.Sqrt(fade) * (strand == 0 ? 1f : 0.55f);
                    renderer.Line(RenderLayer.Effects, prev, next, data.TrailGlowWidth * widthScale, glow);
                    renderer.Line(RenderLayer.Effects, prev, next, data.TrailCoreWidth * Mathf.Max(0.3f, widthScale), core);
                    prev = next;
                }
            }
        }

        // A trail point pushed sideways at random (re-rolled every flicker), more the older it is.
        Vector2 Point(in TrailPoint p, int strand, Vector2 dir)
        {
            if (p.Id < 0) return p.Pos;
            var across = dir.sqrMagnitude > 0.000001f ? new Vector2(-dir.y, dir.x).normalized : Vector2.up;
            var h = LightningFx.Hash(p.Id * 73 + strand * 1319 + flickerSeed * 7919) - 0.5f;
            var spread = data.TrailJitter * (0.35f + p.Age / data.TrailTime);
            return p.Pos + across * (h * 2f * spread) + new Vector2(0f, Radius * 0.2f);
        }

        void DrawSparks(InstancedRenderer renderer)
        {
            foreach (var s in sparks)
            {
                var t = s.Age / data.SparkTime;
                var fade = 1f - t;
                var from = s.At + s.Dir * (data.SparkLength * 0.2f * t);
                var to = s.At + s.Dir * (data.SparkLength * (0.5f + 0.5f * t));
                var core = Color.white;
                core.a = fade;
                var glow = data.SparkColor;
                glow.a *= fade * 0.7f;
                LightningFx.Bolt(renderer, RenderLayer.Effects, from, to, 3, data.SparkLength * 0.18f, s.Seed + flickerSeed * 31,
                    0.045f, 0.16f, core, glow);
            }
        }

        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx)
        {
            renderer.Ring(RenderLayer.Overlay, ctx.Player.Position, data.Leash, 0.02f, new Color(1f, 0.55f, 0.2f, 0.4f));
            if (state == State.Rampage)
                renderer.Ring(RenderLayer.Overlay, Position, data.SightRange, 0.02f, new Color(1f, 0.9f, 0.3f, 0.4f));
        }
    }
}
