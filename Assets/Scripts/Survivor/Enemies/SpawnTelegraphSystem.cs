using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // On-screen spawns (SpawnTimeline: Area = On screen). A red X blinks on the ground at the exact spot for
    // EnemySettings.TelegraphDelay seconds, then the enemy appears there. Spots are inside the current view (it follows
    // the crowd zoom: MapArea.HalfView), inside the map walls and never closer to the hero than OnScreenMinDistance.
    // Ticked by GameController with the other spawners, so pause / level-up freeze it; cleared while a boss is alive
    // (no normal enemies during a boss fight). Pending spawns are not kept in a run save (they are under a second).
    public sealed class SpawnTelegraphSystem
    {
        struct Pending
        {
            public int Type;
            public Vector2 Position;
            public float Hp;
            public bool Elite;
            public float Timer;
            public int MaxAlive; // 0 = no cap; checked again when it really spawns
        }

        readonly EnemySystem enemies;
        readonly Player player;
        readonly MapArea map;
        readonly EnemySettings settings;
        readonly List<Pending> pending = new List<Pending>();
        float clock;

        public SpawnTelegraphSystem(EnemySystem enemies, Player player, MapArea map, EnemySettings settings)
        {
            this.enemies = enemies;
            this.player = player;
            this.map = map;
            this.settings = settings;
        }

        // Enemies announced but not spawned yet (counted with the living ones for Max Alive).
        public int Count => pending.Count;

        // A free spot on the screen: inside the view (minus the edge margin), inside the walls, far enough from the hero.
        public Vector2 RandomPoint()
        {
            var hero = player.Position;
            var center = map.CameraCenter(hero);
            var half = ViewHalf();
            var min = settings.OnScreenMinDistance;
            for (var k = 0; k < 20; k++)
            {
                var p = center + new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));
                if ((p - hero).sqrMagnitude < min * min) continue;
                if (map.HasWalls && !map.Bounds.Contains(p, 0.6f)) continue;
                return p;
            }
            return FitOnScreen(hero + Random.insideUnitCircle.normalized * min);
        }

        // Moves a wanted spot onto the screen and out of the hero's no-spawn circle.
        public Vector2 FitOnScreen(Vector2 p)
        {
            var hero = player.Position;
            var center = map.CameraCenter(hero);
            var half = ViewHalf();
            p = Clamp(p, center, half);
            var min = settings.OnScreenMinDistance;
            var d = p - hero;
            if (d.sqrMagnitude < min * min)
            {
                var dir = d.sqrMagnitude > 0.0001f ? d.normalized : Random.insideUnitCircle.normalized;
                p = Clamp(hero + dir * min, center, half);
                // Pushed against the screen edge and still too close (tiny view): try the opposite side.
                if ((p - hero).sqrMagnitude < min * min * 0.8f) p = Clamp(hero - dir * min, center, half);
            }
            return p;
        }

        public void Add(int type, Vector2 position, float hp, bool elite = false, int maxAlive = 0)
        {
            if (settings.TelegraphDelay <= 0f)
            {
                SpawnNow(type, position, hp, elite, maxAlive);
                return;
            }
            pending.Add(new Pending
            {
                Type = type, Position = position, Hp = hp, Elite = elite, MaxAlive = maxAlive, Timer = settings.TelegraphDelay
            });
        }

        public void Tick(float dt)
        {
            if (enemies.BossIndex >= 0)
            {
                pending.Clear();
                return;
            }
            clock += dt;
            for (var i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i];
                p.Timer -= dt;
                if (p.Timer > 0f)
                {
                    pending[i] = p;
                    continue;
                }
                pending.RemoveAt(i);
                SpawnNow(p.Type, p.Position, p.Hp, p.Elite, p.MaxAlive);
            }
        }

        void SpawnNow(int type, Vector2 position, float hp, bool elite, int maxAlive)
        {
            if (maxAlive > 0 && enemies.Count >= maxAlive) return;
            if (elite) enemies.SpawnElite(type, position, hp);
            else enemies.Spawn(type, position, hp);
        }

        // Red X on the ground, blinking, a little bigger right before the enemy appears.
        public void Draw(InstancedRenderer renderer)
        {
            if (pending.Count == 0) return;
            var rate = settings.TelegraphBlinkRate;
            var on = rate <= 0f || Mathf.Repeat(clock * rate, 1f) < 0.6f;
            var color = settings.TelegraphColor;
            color.a *= on ? settings.TelegraphBlinkOnOpacity : settings.TelegraphBlinkOffOpacity;
            if (color.a <= 0.001f) return;
            var delay = Mathf.Max(0.01f, settings.TelegraphDelay);
            var width = settings.TelegraphThickness;
            foreach (var p in pending)
            {
                var grow = 0.8f + 0.2f * (1f - Mathf.Clamp01(p.Timer / delay));
                var h = settings.TelegraphSize * 0.5f * grow * 0.7071f; // half the diagonal on each axis
                renderer.Line(RenderLayer.Shadows, p.Position + new Vector2(-h, -h), p.Position + new Vector2(h, h), width, color);
                renderer.Line(RenderLayer.Shadows, p.Position + new Vector2(-h, h), p.Position + new Vector2(h, -h), width, color);
            }
        }

        Vector2 ViewHalf()
        {
            var half = map.HalfView - Vector2.one * settings.OnScreenEdgeMargin;
            return new Vector2(Mathf.Max(0.5f, half.x), Mathf.Max(0.5f, half.y));
        }

        static Vector2 Clamp(Vector2 p, Vector2 center, Vector2 half) =>
            new Vector2(Mathf.Clamp(p.x, center.x - half.x, center.x + half.x), Mathf.Clamp(p.y, center.y - half.y, center.y + half.y));
    }
}
