using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Art: companion_stormowl_0..3 (hovering, wings flapping), 4 = calling the storm (wings up, glowing), 5 = blink.
    // A little thunder god. Every Cooldown seconds it calls Strikes bolts from the sky. Each bolt lands on an enemy near
    // the hero (so it always hits) and hurts everything in its blast. Spots are drawn at random among candidates, with
    // crowded spots weighing more, and bolts of one volley keep Min Spacing apart: it looks like wild lightning but
    // still finds the crowds. Numbers: StormOwl.asset.
    public sealed class StormOwlCompanion : Companion
    {
        const int IdleFrames = 4, CastFrame = 4, BlinkFrame = 5;
        const float IdleFps = 8f, CastPoseTime = 0.45f, BlinkEvery = 3.9f, BlinkTime = 0.13f;

        struct Strike
        {
            public Vector2 At;
            public int TargetId;    // the enemy it was aimed at: the bolt follows it during the warning
            public float Delay;     // seconds before the warning mark appears
            public float Warn;      // warning time left
            public float Age;       // after landing, drives the drawing (-1 = not landed yet)
            public float Radius;
            public int Seed;
        }

        readonly StormOwlData data;
        readonly List<Strike> strikes = new List<Strike>(16);
        readonly List<int> found = new List<int>(64);
        readonly List<int> pool = new List<int>(64);
        readonly List<float> weights = new List<float>(64);
        readonly List<Vector2> chosen = new List<Vector2>(8);
        float timer = 1.4f;
        float castPose;
        float flicker;
        int flickerSeed;

        public StormOwlCompanion(StormOwlData data) : base(data) => this.data = data;

        float Radius => 0.38f * Data.BodyScale;
        Vector2 Body => Position + new Vector2(0f, data.HoverHeight + Mathf.Sin(Time.time * 2.6f + Slot) * data.BobAmount);
        public override float SightRadius(CompanionContext ctx) => data.Range;
        public override Vector2 SightCenter(CompanionContext ctx) => ctx.Player.Position;

        public override void Tick(float dt, CompanionContext ctx)
        {
            castPose -= dt;
            flicker -= dt;
            if (flicker <= 0f)
            {
                flicker = 0.05f;
                flickerSeed++;
            }
            TickStrikes(dt, ctx);

            timer -= dt;
            if (timer > 0f) return;
            if (!PlanVolley(ctx)) return; // nobody around: try again next frame
            timer = At(data.Cooldown) * ctx.Player.Stats.Haste;
            castPose = CastPoseTime;
        }

        // Picks the landing spots of one volley. False when there is no enemy in range.
        bool PlanVolley(CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            var center = ctx.Player.Position;
            enemies.PickRandom(center, data.Range, data.Candidates, pool);
            if (pool.Count == 0) return false;

            var radius = At(data.BlastRadius);
            // Weight of each candidate = (enemies in its blast) ^ Crowd Preference.
            weights.Clear();
            foreach (var e in pool)
            {
                enemies.QueryRadius(enemies.Position[e], radius, found);
                weights.Add(Mathf.Pow(Mathf.Max(1, found.Count), data.CrowdPreference));
            }

            chosen.Clear();
            var count = Mathf.Max(1, At(data.Strikes));
            var delay = 0f;
            var spacingSq = data.MinSpacing * data.MinSpacing;
            for (var n = 0; n < count && pool.Count > 0; n++)
            {
                var pick = WeightedPick();
                var e = pool[pick];
                var at = enemies.Position[e];
                strikes.Add(new Strike
                {
                    At = at, TargetId = enemies.Id[e], Delay = delay, Warn = data.WarnTime, Age = -1f, Radius = radius,
                    Seed = Random.Range(0, 100000)
                });
                chosen.Add(at);
                delay += Random.Range(data.StrikeGap.x, Mathf.Max(data.StrikeGap.x, data.StrikeGap.y));
                // Drop the candidates too close to this bolt; when that leaves nobody, allow close spots again
                // (few enemies left: better to hit twice than to waste the bolt).
                for (var i = pool.Count - 1; i >= 0; i--)
                {
                    if ((enemies.Position[pool[i]] - at).sqrMagnitude >= spacingSq) continue;
                    pool.RemoveAt(i);
                    weights.RemoveAt(i);
                }
                if (pool.Count == 0 && n + 1 < count)
                {
                    enemies.PickRandom(center, data.Range, data.Candidates, pool);
                    weights.Clear();
                    foreach (var _ in pool) weights.Add(1f);
                }
            }
            return true;
        }

        int WeightedPick()
        {
            var total = 0f;
            foreach (var w in weights) total += w;
            var roll = Random.Range(0f, total);
            for (var i = 0; i < weights.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0f) return i;
            }
            return weights.Count - 1;
        }

        void TickStrikes(float dt, CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            for (var i = strikes.Count - 1; i >= 0; i--)
            {
                var s = strikes[i];
                if (s.Age >= 0f)
                {
                    s.Age += dt;
                    if (s.Age >= data.BoltTime) { strikes.RemoveAt(i); continue; }
                    strikes[i] = s;
                    continue;
                }
                if (s.Delay > 0f) { s.Delay -= dt; strikes[i] = s; continue; }

                // During the warning the mark follows its enemy, so the bolt still lands on it.
                var target = FindById(enemies, s.TargetId);
                if (target >= 0) s.At = enemies.Position[target];
                s.Warn -= dt;
                if (s.Warn > 0f) { strikes[i] = s; continue; }

                s.Age = 0f;
                strikes[i] = s;
                Land(s, ctx);
            }
        }

        void Land(in Strike s, CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            var damage = At(data.Damage) * ctx.Player.Stats.Might;
            enemies.QueryRadius(s.At, s.Radius, found);
            foreach (var e in found)
            {
                var push = enemies.Position[e] - s.At;
                enemies.Damage(e, damage, push.sqrMagnitude > 0.0001f ? push.normalized : Vector2.up, 1.5f);
            }
            ctx.Effects.Ring(s.At, s.Radius, data.BlastColor, 0.25f);
            ctx.Effects.Burst(s.At, s.Radius * 0.6f, data.BlastColor, 0.2f);
            if (data.ScreenShake > 0f) ctx.Shake.Add(data.ScreenShake);
            ctx.Audio.Play(Sfx.Lightning, 0.55f, 0.15f, 0.05f);
        }

        static int FindById(EnemySystem enemies, int id)
        {
            for (var i = 0; i < enemies.Count; i++)
                if (enemies.Id[i] == id && enemies.IsAlive(i)) return i;
            return -1;
        }

        public override void Draw(InstancedRenderer renderer, CompanionContext ctx)
        {
            var r = Radius;
            var feet = Position.y - r;
            renderer.Ellipse(RenderLayer.Shadows, new Vector2(Position.x, feet + 0.05f), new Vector2(r * 1.6f, r * 0.45f),
                new Color(0f, 0f, 0f, 0.2f));
            var anim = LevelLook(ctx, ctx.Sprites.StormOwl);
            if (anim != null && anim.Frames.Length > BlinkFrame && anim.Frames[0] != null)
                renderer.Sprite(RenderLayer.World, PickFrame(anim), Body, r * 2.9f, Color.white, sortY: feet);
            else
                renderer.Circle(RenderLayer.World, Body, r, new Color(0.55f, 0.5f, 0.85f), 0f, feet);

            var keepAlpha = renderer.AlphaScale;
            renderer.AlphaScale = 1f;
            DrawStrikes(renderer);
            renderer.AlphaScale = keepAlpha;
        }

        Sprite PickFrame(SpriteAnim anim)
        {
            var frames = anim.Frames;
            if (castPose > 0f) return frames[CastFrame];
            if ((Time.time + Slot * 1.37f) % BlinkEvery < BlinkTime) return frames[BlinkFrame];
            return frames[(int)((Time.time + Slot * 0.3f) * IdleFps) % IdleFrames];
        }

        void DrawStrikes(InstancedRenderer renderer)
        {
            foreach (var s in strikes)
            {
                if (s.Age < 0f)
                {
                    if (s.Delay > 0f) continue;
                    // Warning: a shrinking ring where it will land.
                    var t = data.WarnTime > 0f ? 1f - s.Warn / data.WarnTime : 1f;
                    var warn = data.GlowColor;
                    warn.a *= 0.4f + 0.6f * t;
                    renderer.Ring(RenderLayer.Effects, s.At, s.Radius * (1.3f - 0.3f * t), 0.12f, warn);
                    continue;
                }

                var fade = 1f - s.Age / data.BoltTime;
                var glow = data.GlowColor;
                glow.a *= fade;
                var core = data.BoltColor;
                core.a *= Mathf.Clamp01(fade * 1.6f);
                var seed = s.Seed + flickerSeed * 7919;
                var sky = s.At + new Vector2((LightningFx.Hash(s.Seed) - 0.5f) * 2.5f, data.SkyHeight);
                var segments = data.BoltSegments;
                LightningFx.Bolt(renderer, RenderLayer.Effects, sky, s.At, segments, data.BoltJitter, seed,
                    data.BoltWidth, data.GlowWidth, core, glow);
                // Forks breaking off the main bolt toward the ground.
                for (var k = 0; k < data.Forks; k++)
                {
                    var from = LightningFx.PointOn(sky, s.At, segments, data.BoltJitter, seed,
                        2 + (int)(LightningFx.Hash(s.Seed + k * 31) * (segments - 3)));
                    var side = LightningFx.Hash(s.Seed + k * 53) < 0.5f ? -1f : 1f;
                    var to = from + new Vector2(side * (0.8f + LightningFx.Hash(seed + k) * 1.2f), -1.2f - LightningFx.Hash(seed + k * 3));
                    LightningFx.Bolt(renderer, RenderLayer.Effects, from, to, 4, data.BoltJitter * 0.5f, seed + k * 101,
                        data.BoltWidth * 0.6f, data.GlowWidth * 0.5f, core, glow);
                }
                // Flash on the ground where it landed.
                var flash = data.BlastColor;
                flash.a *= fade * 0.6f;
                renderer.Circle(RenderLayer.Effects, s.At, s.Radius * (0.6f + 0.4f * (1f - fade)), flash);
            }
        }

        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx) =>
            renderer.Ring(RenderLayer.Overlay, ctx.Player.Position, data.Range, 0.02f, new Color(0.7f, 0.65f, 1f, 0.4f));
    }
}
