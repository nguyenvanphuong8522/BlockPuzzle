using System;
using MessagePipe;
using UnityEngine;

namespace Survivor
{
    // Poison pools left on the ground by enemy types whose Settings asset has "Leaves Poison" on (the poison spider).
    // A pool swells in, bubbles and pulses, hurts the hero every Poison Tick Interval while the hero stands in it,
    // then fades out after Poison Duration. Numbers and colors come from the dead enemy's type Settings.
    public sealed class PoisonPoolSystem : IDisposable
    {
        const int MaxPools = 64;     // the oldest pool makes room when full
        const float GrowTime = 0.25f;
        const float FadeTime = 0.6f;

        struct Pool
        {
            public Vector2 Position;
            public float Radius, Age, Life;
            public int Type;
            public float Seed;
        }

        readonly GameConfig config;
        readonly Player player;
        readonly IDisposable subscription;
        readonly Pool[] pools = new Pool[MaxPools];
        int count;
        float tickTimer;

        public int Count => count;

        public PoisonPoolSystem(GameConfig config, Player player, ISubscriber<EnemyKilledEvent> killed)
        {
            this.config = config;
            this.player = player;
            subscription = killed.Subscribe(OnKilled);
        }

        void OnKilled(EnemyKilledEvent e)
        {
            if (e.IsBoss || e.Type < 0 || e.Type >= config.Enemies.Length) return;
            var s = config.Enemies[e.Type].Settings;
            if (!s.LeavesPoison) return;
            if (count == MaxPools) RemoveAt(OldestIndex());
            pools[count++] = new Pool
            {
                Position = e.Position,
                Radius = s.PoisonRadius * (e.IsElite ? s.PoisonEliteScale : 1f),
                Life = s.PoisonDuration,
                Type = e.Type,
                Seed = UnityEngine.Random.value * 100f,
            };
        }

        int OldestIndex()
        {
            var best = 0;
            for (var i = 1; i < count; i++)
                if (pools[i].Life - pools[i].Age < pools[best].Life - pools[best].Age) best = i;
            return best;
        }

        void RemoveAt(int i) => pools[i] = pools[--count];

        public void Tick(float dt)
        {
            var hurt = false;
            var damage = 0f;
            var interval = float.MaxValue;
            for (var i = count - 1; i >= 0; i--)
            {
                pools[i].Age += dt;
                if (pools[i].Age >= pools[i].Life)
                {
                    RemoveAt(i);
                    continue;
                }
                var p = pools[i];
                var s = config.Enemies[p.Type].Settings;
                var d = player.Position - p.Position;
                d.y /= s.PoisonSquash;
                var r = p.Radius * Grow(p) + player.Radius * 0.5f;
                if (d.sqrMagnitude > r * r) continue;
                hurt = true;
                damage = Mathf.Max(damage, s.PoisonDamage); // standing in several pools hurts like the worst one
                interval = Mathf.Min(interval, s.PoisonTickInterval);
            }

            if (!hurt)
            {
                tickTimer = 0f; // the first tick comes right when the hero steps in
                return;
            }
            tickTimer -= dt;
            if (tickTimer > 0f) return;
            tickTimer = interval;
            if (damage > 0f) player.TryHurt(damage);
        }

        static float Grow(in Pool p) => Mathf.Clamp01(p.Age / GrowTime);

        // Pools sit on the ground (Shadows layer: under enemies and the hero).
        public void Draw(InstancedRenderer renderer)
        {
            var time = Time.time;
            for (var i = 0; i < count; i++)
            {
                var p = pools[i];
                if (!renderer.IsVisible(p.Position, p.Radius * 1.3f)) continue;
                var s = config.Enemies[p.Type].Settings;
                var fade = Mathf.Clamp01((p.Life - p.Age) / FadeTime);
                var grow = Grow(p);
                var ease = 1f - (1f - grow) * (1f - grow);
                var squash = s.PoisonSquash;
                var wobble = 1f + 0.04f * Mathf.Sin(time * 3f + p.Seed);
                var r = p.Radius * ease * wobble;

                // Body: a darker rim under a lighter center.
                var body = s.PoisonColor;
                body.a *= fade;
                renderer.Ellipse(RenderLayer.Shadows, p.Position, new Vector2(r * 2f, r * 2f * squash), body);
                var core = Color.Lerp(s.PoisonColor, s.PoisonBubbleColor, 0.25f);
                core.a = s.PoisonColor.a * 0.8f * fade;
                renderer.Ellipse(RenderLayer.Shadows, p.Position + new Vector2(0f, r * 0.05f), new Vector2(r * 1.3f, r * 1.3f * squash), core);

                // Pulsing rim.
                var edge = s.PoisonEdgeColor;
                edge.a *= fade * (0.55f + 0.45f * Mathf.Sin(time * 5f + p.Seed));
                DrawEllipseRing(renderer, p.Position, r, squash, Mathf.Max(0.03f, r * 0.06f), edge);

                // Bubbles: each swells at its own spot, pops into a small ring, then appears somewhere else.
                for (var b = 0; b < s.PoisonBubbles; b++)
                {
                    const float Cycle = 1.4f;
                    var phase = time / Cycle + b * 0.37f + p.Seed;
                    var round = Mathf.Floor(phase);
                    var t = phase - round;
                    var h1 = Hash(p.Seed * 13.1f + b * 7.7f + round * 3.3f);
                    var h2 = Hash(p.Seed * 5.3f + b * 2.9f + round * 11.7f);
                    var angle = h1 * Mathf.PI * 2f;
                    var dist = Mathf.Sqrt(h2) * r * 0.7f;
                    var at = p.Position + new Vector2(Mathf.Cos(angle) * dist, Mathf.Sin(angle) * dist * squash);
                    var size = r * (0.08f + 0.07f * Hash(b + p.Seed));
                    var bubble = s.PoisonBubbleColor;
                    if (t < 0.8f)
                    {
                        bubble.a *= fade * Mathf.Clamp01(t * 4f);
                        renderer.Circle(RenderLayer.Shadows, at, size * (0.3f + 0.7f * t / 0.8f), bubble);
                        renderer.Circle(RenderLayer.Shadows, at + new Vector2(-size * 0.3f, size * 0.3f), size * 0.25f * t,
                            new Color(1f, 1f, 1f, 0.6f * fade));
                    }
                    else
                    {
                        var k = (t - 0.8f) / 0.2f; // pop
                        bubble.a *= fade * (1f - k);
                        renderer.Ring(RenderLayer.Shadows, at, size * (1f + k * 0.8f), 0.25f, bubble);
                    }
                }
            }
        }

        // An ellipse outline made of short line pieces (Ring only draws circles).
        static void DrawEllipseRing(InstancedRenderer renderer, Vector2 center, float r, float squash, float width, Color color)
        {
            const int Segments = 28;
            var prev = center + new Vector2(r, 0f);
            for (var k = 1; k <= Segments; k++)
            {
                var a = k * Mathf.PI * 2f / Segments;
                var next = center + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * squash);
                renderer.Line(RenderLayer.Shadows, prev, next, width, color);
                prev = next;
            }
        }

        static float Hash(float x)
        {
            var v = Mathf.Sin(x * 12.9898f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        public void Clear() => count = 0;

        public void Dispose() => subscription.Dispose();
    }
}
