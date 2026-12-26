using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Art: companion_lightningorb_0..3 (crackling idle), 4 = bright flash when it strikes.
    // A floating orb of lightning. Every Cooldown seconds it strikes the nearest enemies in Range all at once
    // (Targets per level): each bolt hurts and slows its enemy (EnemySystem.Slow). With Chain on, each of those bolts
    // then jumps Chain Jumps more times, each to the nearest enemy not struck yet. Numbers: LightningOrb.asset.
    public sealed class LightningOrbCompanion : Companion
    {
        readonly LightningOrbData data;
        public LightningOrbCompanion(LightningOrbData data) : base(data) => this.data = data;

        const int IdleFrames = 4, FlashFrame = 4;
        const float IdleFps = 8f, FlashTime = 0.15f;
        float Radius => 0.38f * Data.BodyScale;

        struct Bolt
        {
            public Vector2 From, To;
            public float Age;
            public int Seed;
        }

        readonly List<Bolt> bolts = new List<Bolt>(16);
        readonly List<int> found = new List<int>(16);
        readonly HashSet<int> slowedIds = new HashSet<int>();
        float timer = 1.2f;
        float flash;
        float flicker;
        int flickerSeed;

        public override float SightRadius(CompanionContext ctx) => data.Range;

        // The orb floats above its spot, bobbing.
        Vector2 OrbCenter => Position + new Vector2(0f, data.HoverHeight + Mathf.Sin(Time.time * 3f + Slot) * data.BobAmount);
        public override Vector2 SightCenter(CompanionContext ctx) => OrbCenter;

        public override void Tick(float dt, CompanionContext ctx)
        {
            flash -= dt;
            flicker -= dt;
            if (flicker <= 0f)
            {
                flicker = data.FlickerInterval;
                flickerSeed++;
            }
            for (var i = bolts.Count - 1; i >= 0; i--)
            {
                var b = bolts[i];
                b.Age += dt;
                if (b.Age >= data.BoltTime) bolts.RemoveAt(i);
                else bolts[i] = b;
            }

            timer -= dt;
            if (timer > 0f) return;
            var origin = OrbCenter;
            ctx.Enemies.FindNearest(origin, data.Range, Mathf.Max(1, At(data.Targets)), found);
            if (found.Count == 0) return;
            timer = At(data.Cooldown) * ctx.Player.Stats.Haste;
            Strike(origin, ctx);
        }

        readonly List<(int index, int id, Vector2 pos, Vector2 from, float damage)> targets =
            new List<(int, int, Vector2, Vector2, float)>(32);
        readonly HashSet<int> struckIds = new HashSet<int>();
        readonly List<int> near = new List<int>(32);

        void Strike(Vector2 origin, CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            var damage = At(data.Damage) * ctx.Player.Stats.Might;
            var slow = At(data.SlowFactor);
            var slowTime = At(data.SlowDuration);

            // Read every target first: a kill swap-removes and would shift the indexes of the others.
            // One bolt from the orb to each of the nearest enemies; with Chain on, each bolt then jumps on.
            targets.Clear();
            struckIds.Clear();
            foreach (var e in found)
            {
                targets.Add((e, enemies.Id[e], enemies.Position[e], origin, damage));
                struckIds.Add(enemies.Id[e]);
            }
            if (data.Chain)
            {
                var jumps = Mathf.Max(0, At(data.ChainJumps));
                var firstCount = targets.Count;
                for (var b = 0; b < firstCount; b++)
                {
                    var last = targets[b];
                    for (var j = 0; j < jumps; j++)
                    {
                        var next = NearestNotStruck(enemies, last.pos);
                        if (next < 0) break;
                        var t = (next, enemies.Id[next], enemies.Position[next], last.pos, last.damage * data.ChainDamageFalloff);
                        targets.Add(t);
                        struckIds.Add(t.Item2);
                        last = t;
                    }
                }
            }

            foreach (var t in targets)
                bolts.Add(new Bolt { From = t.from, To = t.pos, Seed = Random.Range(0, 100000) });
            foreach (var t in targets)
            {
                var i = FindById(enemies, t.index, t.id);
                if (i < 0) continue;
                enemies.Slow(i, slow, slowTime);
                slowedIds.Add(t.id);
                var push = t.pos - t.from;
                enemies.Damage(i, t.damage, push.sqrMagnitude > 0.0001f ? push.normalized : Vector2.up, 0.5f);
                ctx.Effects.Burst(t.pos, 0.45f, data.GlowColor, 0.15f);
            }
            flash = FlashTime;
            if (data.ScreenShake > 0f) ctx.Shake.Add(data.ScreenShake);
            ctx.Audio.PlayAtPitch(Sfx.Shoot, 1.6f, 0.6f, 0.08f);
        }

        // The enemy at `index` if it is still the same one (`id`), else searched by id (indexes shift on removals).
        static int FindById(EnemySystem enemies, int index, int id)
        {
            if (index < enemies.Count && enemies.Id[index] == id) return index;
            for (var i = 0; i < enemies.Count; i++)
                if (enemies.Id[i] == id) return i;
            return -1;
        }

        // Chain mode: the nearest enemy within Chain Range of `from` that no bolt of this strike has hit yet (-1 = none).
        int NearestNotStruck(EnemySystem enemies, Vector2 from)
        {
            enemies.QueryRadius(from, data.ChainRange, near);
            var best = -1;
            var bestSq = float.MaxValue;
            foreach (var e in near)
            {
                if (!enemies.IsAlive(e) || struckIds.Contains(enemies.Id[e])) continue;
                var sq = (enemies.Position[e] - from).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = e; }
            }
            return best;
        }

        public override void Draw(InstancedRenderer renderer, CompanionContext ctx)
        {
            var center = OrbCenter;
            var feet = Position.y - Radius;
            renderer.Ellipse(RenderLayer.Shadows, new Vector2(Position.x, feet + 0.05f), new Vector2(Radius * 1.6f, Radius * 0.45f),
                new Color(0f, 0f, 0f, 0.2f));
            var anim = LevelLook(ctx, ctx.Sprites.LightningOrb);
            if (anim != null && anim.Frames.Length > FlashFrame && anim.Frames[0] != null)
            {
                var frame = flash > 0f ? anim.Frames[FlashFrame] : anim.Frames[(int)((Time.time + Slot * 0.3f) * IdleFps) % IdleFrames];
                renderer.Sprite(RenderLayer.World, frame, center, Radius * 2.8f, Color.white, sortY: feet);
            }
            else
            {
                renderer.Circle(RenderLayer.World, center, Radius, new Color(0.5f, 0.8f, 1f), 0f, feet);
            }

            // Effects stay solid when companions are see-through (Settings > companion opacity).
            var keepAlpha = renderer.AlphaScale;
            renderer.AlphaScale = 1f;
            DrawBolts(renderer);
            if (data.ShowSlowSparks) DrawSlowSparks(renderer, ctx);
            renderer.AlphaScale = keepAlpha;
        }

        void DrawBolts(InstancedRenderer renderer)
        {
            foreach (var b in bolts)
            {
                var fade = 1f - b.Age / data.BoltTime;
                var glow = data.GlowColor;
                glow.a *= fade;
                var core = data.BoltColor;
                core.a *= Mathf.Clamp01(fade * 1.5f);
                var seed = b.Seed + flickerSeed * 7919;
                var n = data.BoltSegments;
                var dir = b.To - b.From;
                var across = new Vector2(-dir.y, dir.x).normalized;
                var prev = b.From;
                for (var k = 1; k <= n; k++)
                {
                    var t = (float)k / n;
                    var next = Vector2.Lerp(b.From, b.To, t);
                    if (k < n) next += across * ((Hash(seed + k) - 0.5f) * 2f * data.BoltJitter * Mathf.Sin(t * Mathf.PI));
                    renderer.Line(RenderLayer.Effects, prev, next, data.GlowWidth, glow);
                    renderer.Line(RenderLayer.Effects, prev, next, data.BoltWidth, core);
                    prev = next;
                }
                renderer.Circle(RenderLayer.Effects, b.To, data.GlowWidth * 1.4f * fade, glow);
            }
        }

        // Crackling sparks over the enemies it slowed, while the slow lasts.
        void DrawSlowSparks(InstancedRenderer renderer, CompanionContext ctx)
        {
            if (slowedIds.Count == 0) return;
            var enemies = ctx.Enemies;
            var still = 0;
            for (var i = 0; i < enemies.Count; i++)
            {
                if (!slowedIds.Contains(enemies.Id[i])) continue;
                if (!enemies.IsSlowed(i)) continue;
                still++;
                var p = enemies.Position[i];
                var r = enemies.Radius[i];
                if (!renderer.IsVisible(p, r * 2f)) continue;
                var seed = enemies.Id[i] * 31 + flickerSeed;
                for (var k = 0; k < 2; k++)
                {
                    var a = Hash(seed + k * 13) * Mathf.PI * 2f;
                    var s = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.8f + new Vector2(0f, r * 0.3f);
                    var e = s + new Vector2(Hash(seed + k * 5) - 0.5f, Hash(seed + k * 9) - 0.5f) * r * 0.9f;
                    renderer.Line(RenderLayer.Effects, s, e, 0.04f, data.SparkColor);
                }
            }
            if (still == 0) slowedIds.Clear();
        }

        static float Hash(int x)
        {
            unchecked
            {
                var h = (uint)x * 2654435761u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFF) / 65535f;
            }
        }

        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx) =>
            renderer.Ring(RenderLayer.Overlay, OrbCenter, data.Range, 0.02f, new Color(0.5f, 0.85f, 1f, 0.4f));
    }
}
