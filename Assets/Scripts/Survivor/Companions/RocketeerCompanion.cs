using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Art: companion_rocketeer_0..5 (0-3 idle, 4 firing, 5 blink), projectile_rocket, fx_boom_0..3.
    // Fusion: turtle mage + Chi Pheo (Rocketeer.asset). Every Cooldown it fires Rockets red-and-white rockets, each
    // at another nearby enemy (spare ones land around the same enemies). A rocket climbs in an arc (Arc Height, top
    // at Apex At, bending sideways by Side Curve), nose-dives onto the spot and explodes: Damage to every enemy within
    // Blast Radius, pushed away from the center; then the ground there burns (Leave Fire) like Chi Pheo's bottles.
    public sealed class RocketeerCompanion : Companion
    {
        const float FirePoseTime = 0.3f;
        const int IdleFrames = 4, FireFrame = 4, BlinkFrame = 5;
        const float IdleFps = 5f, BlinkEvery = 3.9f, BlinkTime = 0.13f;

        sealed class Rocket
        {
            public Vector2 From, To, Side;
            public float T, Duration, Delay, Bend, Damage, Radius;
            public Vector2 Drawn, Direction;   // where it is drawn (with its height) and where it points
            public bool Done;
            public readonly List<Vector3> Trail = new List<Vector3>(48);
        }

        sealed class Boom
        {
            public Vector2 At;
            public float Radius, Age;
        }

        readonly RocketeerData data;
        readonly List<int> found = new List<int>(8);
        readonly List<int> hits = new List<int>(64);
        readonly List<Rocket> rockets = new List<Rocket>();
        readonly Stack<Rocket> pool = new Stack<Rocket>();
        readonly List<Boom> booms = new List<Boom>();

        // Burning ground left by a blast (same look and rules as Chi Pheo's fire patch).
        sealed class Patch
        {
            public Vector2 Center;
            public float Radius, Dps, Life, Age, Tick;
            public readonly Vector2[] Offsets = new Vector2[30];
            public readonly float[] Phase = new float[30];
        }

        readonly List<Patch> patches = new List<Patch>();
        readonly Stack<Patch> patchPool = new Stack<Patch>();
        float timer = 0.8f;
        float firePose, clock;
        bool facingLeft;

        public RocketeerCompanion(RocketeerData data) : base(data) => this.data = data;

        float Radius => 0.4f * Data.BodyScale;
        Vector2 Muzzle => Position + new Vector2(ShownFacingLeft ? -0.42f : 0.42f, 0.42f) * Data.BodyScale;

        public override float SightRadius(CompanionContext ctx) => data.SightRange;

        public override void Tick(float dt, CompanionContext ctx)
        {
            firePose -= dt;
            clock += dt;
            TickFire(dt, ctx);
            TickRockets(dt, ctx);
            TickPatches(dt, ctx);
            for (var i = booms.Count - 1; i >= 0; i--)
            {
                booms[i].Age += dt;
                if (booms[i].Age >= Mathf.Max(data.ExplosionTime, data.ScorchTime)) booms.RemoveAt(i);
            }
        }

        void TickFire(float dt, CompanionContext ctx)
        {
            timer -= dt;
            if (timer > 0f) return;
            var n = Mathf.Clamp(At(data.Rockets), 1, 8);
            ctx.Enemies.FindNearest(Position, data.SightRange, n, found);
            if (found.Count == 0) return;

            timer = At(data.Cooldown) * ctx.Player.Stats.Haste;
            facingLeft = ctx.Enemies.Position[found[0]].x < Position.x;
            var damage = At(data.Damage) * ctx.Player.Stats.Might;
            var radius = At(data.BlastRadius) * ctx.Player.Stats.Area;
            for (var k = 0; k < n; k++)
            {
                var target = ctx.Enemies.Position[found[k % found.Count]];
                if (k >= found.Count) target += Random.insideUnitCircle * radius * 0.8f; // fewer enemies: spread around
                Launch(target, k, damage, radius);
            }
        }

        void Launch(Vector2 target, int k, float damage, float radius)
        {
            var r = pool.Count > 0 ? pool.Pop() : new Rocket();
            r.From = Muzzle;
            r.To = target;
            var chord = r.To - r.From;
            var dist = chord.magnitude;
            r.Side = dist > 0.001f ? new Vector2(-chord.y, chord.x) / dist : Vector2.up;
            r.Bend = (k % 2 == 0 ? 1f : -1f) * data.SideCurve * dist;
            var lo = Mathf.Min(data.FlightTime.x, data.FlightTime.y);
            var hi = Mathf.Max(data.FlightTime.x, data.FlightTime.y);
            r.Duration = Mathf.Clamp(dist / Mathf.Max(0.1f, data.FlightSpeed), lo, hi);
            r.Delay = k * data.VolleyGap;
            r.T = 0f;
            r.Damage = damage;
            r.Radius = radius;
            r.Done = false;
            r.Trail.Clear();
            r.Drawn = r.From;
            r.Direction = new Vector2(ShownFacingLeft ? -0.5f : 0.5f, 0.85f).normalized;
            rockets.Add(r);
        }

        // Height above the ground at t (0..1): rises to Arc Height at Apex At, then dives back to 0.
        float Height(float t)
        {
            var a = data.ApexAt;
            return t < a
                ? data.ArcHeight * Mathf.Sin(t / a * Mathf.PI * 0.5f)
                : data.ArcHeight * Mathf.Cos((t - a) / (1f - a) * Mathf.PI * 0.5f);
        }

        Vector2 GroundAt(Rocket r, float t) => Vector2.Lerp(r.From, r.To, t) + r.Side * (Mathf.Sin(t * Mathf.PI) * r.Bend);
        Vector2 DrawnAt(Rocket r, float t) => GroundAt(r, t) + new Vector2(0f, Height(t));

        void TickRockets(float dt, CompanionContext ctx)
        {
            for (var i = rockets.Count - 1; i >= 0; i--)
            {
                var r = rockets[i];
                if (!r.Done)
                {
                    if (r.Delay > 0f)
                    {
                        r.Delay -= dt;
                        if (r.Delay <= 0f)
                        {
                            firePose = FirePoseTime;
                            ctx.Effects.Smoke(r.From, 0.35f, 0.3f);
                            ctx.Audio.PlayAtPitch(Sfx.Throw, 0.7f, 0.55f, 0.06f);
                        }
                        continue;
                    }
                    r.T = Mathf.Min(1f, r.T + dt / Mathf.Max(0.05f, r.Duration));
                    var now = DrawnAt(r, r.T);
                    var ahead = DrawnAt(r, Mathf.Min(1f, r.T + 0.02f)) - now;
                    if (ahead.sqrMagnitude > 0.000001f) r.Direction = ahead.normalized;
                    r.Drawn = now;
                    if (data.TrailLifetime > 0f) r.Trail.Add(new Vector3(now.x, now.y, clock));
                    if (r.T >= 1f)
                    {
                        r.Done = true;
                        Explode(ctx, r);
                    }
                }
                while (r.Trail.Count > 0 && clock - r.Trail[0].z > data.TrailLifetime) r.Trail.RemoveAt(0);
                if (!r.Done || r.Trail.Count > 0) continue;
                pool.Push(r);
                rockets.RemoveAt(i);
            }
        }

        void Explode(CompanionContext ctx, Rocket r)
        {
            ctx.Enemies.QueryRadius(r.To, r.Radius, hits);
            foreach (var e in hits)
            {
                var away = ctx.Enemies.Position[e] - r.To;
                ctx.Enemies.Damage(e, r.Damage, away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.up, data.Knockback);
            }
            booms.Add(new Boom { At = r.To, Radius = r.Radius, Age = 0f });
            if (data.LeaveFire) Ignite(ctx, r.To, r.Radius * data.FireRadiusScale);
            ctx.Effects.Burst(r.To, r.Radius * 1.05f, new Color(1f, 0.5f, 0.15f), 0.25f);
            ctx.Effects.Ring(r.To, r.Radius, new Color(1f, 0.85f, 0.5f), 0.25f);
            ctx.Effects.Smoke(r.To + new Vector2(0f, 0.3f), r.Radius * 0.8f, 0.6f);
            if (data.ScreenShake > 0f) ctx.Shake.Add(data.ScreenShake);
            ctx.Audio.PlayAtPitch(Sfx.Explode, 1.1f, 0.5f, 0.06f);
        }

        void Ignite(CompanionContext ctx, Vector2 at, float radius)
        {
            var p = patchPool.Count > 0 ? patchPool.Pop() : new Patch();
            p.Center = at;
            p.Radius = radius;
            p.Dps = At(data.FireDps) * ctx.Player.Stats.Might;
            p.Life = At(data.FireDuration);
            p.Age = 0f;
            p.Tick = data.FireTickInterval;
            var n = Mathf.Clamp(data.Flames, 1, p.Offsets.Length);
            for (var k = 0; k < n; k++)
            {
                // Spread over the patch (sqrt for an even fill), flattened like the ground.
                var a = Random.Range(0f, Mathf.PI * 2f);
                var d = Mathf.Sqrt(Random.value) * radius * 0.85f;
                p.Offsets[k] = new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d * 0.6f);
                p.Phase[k] = Random.Range(0f, 10f);
            }
            patches.Add(p);
        }

        void TickPatches(float dt, CompanionContext ctx)
        {
            for (var i = patches.Count - 1; i >= 0; i--)
            {
                var p = patches[i];
                p.Age += dt;
                p.Tick -= dt;
                while (p.Tick <= 0f && p.Age <= p.Life)
                {
                    p.Tick += data.FireTickInterval;
                    ctx.Enemies.QueryRadius(p.Center, p.Radius, hits);
                    var damage = p.Dps * data.FireTickInterval;
                    foreach (var e in hits) ctx.Enemies.Damage(e, damage);
                }
                if (p.Age < p.Life) continue;
                patches.RemoveAt(i);
                patchPool.Push(p);
            }
        }

        // ---------------- Drawing ----------------

        void DrawPatches(InstancedRenderer renderer, CompanionContext ctx)
        {
            var fire = ctx.Sprites.Fire;
            foreach (var p in patches)
            {
                // Grows in fast, fades out over the last Fire Fade Time.
                var grow = Mathf.Clamp01(p.Age / 0.15f);
                var fade = Mathf.Clamp01((p.Life - p.Age) / data.FireFadeTime);
                var a = grow * fade;
                var size = new Vector2(p.Radius * 2f, p.Radius * 1.2f) * (0.7f + 0.3f * grow);
                var glow = data.FireGroundGlow;
                glow.a *= a * (0.85f + 0.15f * Mathf.Sin(Time.time * 9f + p.Center.x));
                renderer.Ellipse(RenderLayer.Shadows, p.Center, size * 0.92f, glow);

                if (fire == null || fire.IsEmpty) continue;
                var n = Mathf.Clamp(data.Flames, 1, p.Offsets.Length);
                var flameH = data.FlameSize * Mathf.Lerp(0.8f, 1.25f, Mathf.InverseLerp(1f, 2f, p.Radius));
                for (var k = 0; k < n; k++)
                {
                    var off = p.Offsets[k];
                    var ph = p.Phase[k];
                    var frame = fire.Frames[(int)((Time.time + ph) * fire.Fps) % fire.Frames.Length];
                    var h = flameH * (0.75f + 0.25f * Mathf.Sin(Time.time * 7f + ph)) * grow * Mathf.Lerp(0.3f, 1f, fade);
                    var basePos = p.Center + off;
                    var tint = data.FlameTint;
                    tint.a *= a;
                    // Base at the bottom of the sprite: lift its center by half its height. Sorted with the world.
                    renderer.Sprite(RenderLayer.World, frame, basePos + new Vector2(0f, h * 0.5f), h, tint, sortY: basePos.y);
                }
            }
        }

        public override void Draw(InstancedRenderer renderer, CompanionContext ctx)
        {
            { var keepAlpha = renderer.AlphaScale; renderer.AlphaScale = 1f; DrawPatches(renderer, ctx); renderer.AlphaScale = keepAlpha; } // effects stay solid when companions are see-through
            { var keepAlpha = renderer.AlphaScale; renderer.AlphaScale = 1f; DrawBooms(renderer, ctx); renderer.AlphaScale = keepAlpha; } // effects stay solid when companions are see-through

            var feet = Position.y - Radius;
            renderer.Ellipse(RenderLayer.Shadows, new Vector2(Position.x, feet + 0.05f), new Vector2(Radius * 1.8f, Radius * 0.55f),
                new Color(0f, 0f, 0f, 0.22f));
            var anim = ctx.Sprites.Rocketeer;
            if (anim != null && anim.Frames != null && anim.Frames.Length >= 6 && anim.Frames[0] != null)
                renderer.Sprite(RenderLayer.World, PickFrame(anim), new Vector2(Position.x, Position.y + Radius * 0.45f),
                    Radius * 2.8f, Color.white, flipX: Facing(facingLeft), sortY: feet);
            else
                renderer.Circle(RenderLayer.World, Position, Radius, new Color(0.85f, 0.2f, 0.18f), 0f, feet);

            { var keepAlpha = renderer.AlphaScale; renderer.AlphaScale = 1f; DrawRockets(renderer, ctx); renderer.AlphaScale = keepAlpha; } // effects stay solid when companions are see-through
        }

        void DrawRockets(InstancedRenderer renderer, CompanionContext ctx)
        {
            var sprite = ctx.Sprites.Rocket;
            foreach (var r in rockets)
            {
                // Smoke trail behind it (fades with age).
                if (data.TrailLifetime > 0f && data.TrailWidth > 0f)
                    for (var k = 1; k < r.Trail.Count; k++)
                    {
                        var p0 = r.Trail[k - 1];
                        var p1 = r.Trail[k];
                        var fade = Mathf.Clamp01(1f - (clock - p1.z) / data.TrailLifetime);
                        if (fade <= 0f) continue;
                        var c = data.TrailColor;
                        c.a *= fade;
                        renderer.Line(RenderLayer.Projectiles, new Vector2(p0.x, p0.y), new Vector2(p1.x, p1.y),
                            data.TrailWidth * (0.4f + 0.9f * (1f - fade)), c); // puffs widen as they fade
                    }
                if (r.Done || r.Delay > 0f) continue;

                // Landing mark on the ground and the rocket's shadow.
                if (data.ShowLandingMark)
                    renderer.Ring(RenderLayer.Shadows, r.To, r.Radius * (0.55f + 0.45f * r.T), 0.06f, data.LandingMarkColor);
                var ground = GroundAt(r, r.T);
                renderer.Ellipse(RenderLayer.Shadows, ground, new Vector2(0.4f, 0.14f) * (0.6f + 0.4f * r.T), new Color(0f, 0f, 0f, 0.25f));

                var angle = Mathf.Atan2(r.Direction.y, r.Direction.x);
                var flicker = 0.85f + 0.3f * Mathf.Sin(clock * 50f + r.Bend);
                renderer.Circle(RenderLayer.Projectiles, r.Drawn - r.Direction * (data.RocketSize * 0.55f), 0.13f * flicker, data.ExhaustColor);
                if (sprite != null)
                {
                    var rect = sprite.rect;
                    var height = data.RocketSize * rect.height / Mathf.Max(rect.width, rect.height); // size = length
                    renderer.SpriteRotated(RenderLayer.Projectiles, sprite, r.Drawn, height, angle, Color.white);
                }
                else
                    renderer.Streak(RenderLayer.Projectiles, r.Drawn, data.RocketSize, 0.16f, angle, new Color(0.95f, 0.3f, 0.25f));
            }
        }

        void DrawBooms(InstancedRenderer renderer, CompanionContext ctx)
        {
            var anim = ctx.Sprites.Boom;
            var hasArt = anim != null && anim.Frames != null && anim.Frames.Length >= 4 && anim.Frames[0] != null;
            foreach (var b in booms)
            {
                // Scorch mark on the ground, fading out.
                if (data.ScorchTime > 0f && data.Scorch.a > 0f && b.Age < data.ScorchTime)
                {
                    var s = data.Scorch;
                    s.a *= 1f - b.Age / data.ScorchTime;
                    renderer.Ellipse(RenderLayer.Shadows, b.At, new Vector2(b.Radius * 1.4f, b.Radius * 0.8f), s);
                }
                if (b.Age >= data.ExplosionTime) continue;
                var t = b.Age / data.ExplosionTime;
                if (hasArt)
                {
                    var frame = anim.Frames[Mathf.Min(3, (int)(t * 4f))];
                    var grow = Mathf.Lerp(0.6f, 1.05f, Mathf.Min(1f, t * 3f));
                    var alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                    renderer.Sprite(RenderLayer.Effects, frame, b.At + new Vector2(0f, b.Radius * 0.15f), b.Radius * 2.1f * grow,
                        new Color(1f, 1f, 1f, alpha));
                }
                else
                    renderer.Circle(RenderLayer.Effects, b.At, b.Radius * Mathf.Min(1f, t * 3f), new Color(1f, 0.45f, 0.1f, 0.6f * (1f - t)));
            }
        }

        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx)
        {
            foreach (var r in rockets)
                if (!r.Done) renderer.Ring(RenderLayer.Overlay, r.To, r.Radius, 0.04f, new Color(1f, 0.35f, 0.25f, 0.9f));
            foreach (var p in patches)
                renderer.Ring(RenderLayer.Overlay, p.Center, p.Radius, 0.04f, new Color(1f, 0.6f, 0.1f, 0.8f));
        }

        Sprite PickFrame(SpriteAnim anim)
        {
            var frames = anim.Frames;
            if (firePose > 0f) return frames[FireFrame];
            var t = Time.time + Slot * 1.37f;
            if (t % BlinkEvery < BlinkTime) return frames[BlinkFrame];
            return frames[(int)((Time.time + Slot * 0.3f) * IdleFps) % IdleFrames];
        }
    }
}
