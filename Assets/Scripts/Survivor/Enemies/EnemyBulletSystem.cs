using UnityEngine;

namespace Survivor
{
    // Ranged enemies (EnemyDefinition.IsRanged, e.g. the ink squid): they keep their distance (EnemySystem move job)
    // and shoot at the hero. Before each shot a ball swells at its mouth for Windup seconds (a visible warning),
    // then flies straight at where the hero was. A shot that touches the hero hurts him.
    // Lance shooters (Settings Shot Shape = Lance, e.g. the swordfish) fire ONE long thin shot instead: during the windup a
    // thin warning line follows the hero, locks Aim Lock Time before the shot, then the lance flies along it and hurts
    // the hero anywhere along its length (distance from the hero to the lance's segment).
    // Numbers: each ranged type's own assets (<Id>_Settings "Bắn xa": timing / range / look, <Id>_Stats: Shot Damage);
    // "only shoot when on screen" is shared (EnemySettings).
    public sealed class EnemyBulletSystem
    {
        const int MaxBullets = 512;

        readonly EnemySystem enemies;
        readonly Player player;
        readonly GameConfig config;
        readonly EnemySettings tuning;
        readonly EffectSystem effects;
        readonly AudioService audio;
        readonly InstancedRenderer renderer;  // visible area (last frame), for "only shoot when on screen"

        readonly Vector2[] pos = new Vector2[MaxBullets];
        readonly Vector2[] vel = new Vector2[MaxBullets];
        readonly float[] life = new float[MaxBullets];
        readonly int[] kind = new int[MaxBullets]; // enemy type that shot it (its look / damage)
        int count;

        public EnemyBulletSystem(EnemySystem enemies, Player player, GameConfig config, EnemySettings tuning,
            EffectSystem effects, AudioService audio, InstancedRenderer renderer)
        {
            this.renderer = renderer;
            this.enemies = enemies;
            this.player = player;
            this.config = config;
            this.tuning = tuning;
            this.effects = effects;
            this.audio = audio;
        }

        EnemyDefinition TypeOf(int enemy) => config.Enemies[enemies.TypeOf(enemy)];

        // Where its shots come out: the type's Muzzle Offset (body radii), x mirrored to the side the art faces
        // (sprites face right and flip to face the hero; flyers face their flight).
        Vector2 Mouth(int i)
        {
            var p = enemies.Position[i];
            var r = enemies.VisualRadius(i); // the mouth is on the art
            var offset = TypeOf(i).Settings.MuzzleOffset;
            var facing = enemies.FacesLeft(i) ? -1f : 1f;
            return p + new Vector2(offset.x * facing * r, offset.y * r);
        }

        bool CanShoot(int i, EnemyTypeSettings s)
        {
            var p = enemies.Position[i];
            var range = s.ShootRange;
            if ((p - player.Position).sqrMagnitude > range * range) return false;
            if (!tuning.RangedOnlyOnScreen) return true;
            var v = renderer.ViewRect;
            return p.x >= v.x && p.x <= v.z && p.y >= v.y && p.y <= v.w;
        }

        public void Tick(float dt)
        {
            // Shooters: count down; fire when the timer runs out (the windup is drawn in the last Windup seconds).
            if (!player.IsDead)
                for (var i = 0; i < enemies.Count; i++)
                {
                    if (!enemies.IsRanged(i) || !enemies.IsAlive(i)) continue;
                    var def = TypeOf(i);
                    var s = def.Settings;
                    var t = enemies.ShootTimer[i] - dt;
                    // Out of range: hold the shot just before the windup, so it only swells when it can shoot.
                    if (t <= s.Windup && !CanShoot(i, s)) t = Mathf.Max(t, s.Windup + 0.01f);
                    // Lance: the aim follows the hero until Aim Lock Time before the shot.
                    if (s.ShotShape == EnemyShotShape.Lance && t > s.AimLockTime)
                        enemies.ShotAim[i] = AimAtHero(Mouth(i));
                    if (t <= 0f)
                    {
                        Fire(i, enemies.TypeOf(i), s);
                        t = s.ShotInterval * Random.Range(0.85f, 1.15f);
                    }
                    enemies.ShootTimer[i] = t;
                }

            // Shots
            for (var i = count - 1; i >= 0; i--)
            {
                var def = config.Enemies[kind[i]];
                var s = def.Settings;
                pos[i] += vel[i] * dt;
                life[i] -= dt;
                var lance = s.ShotShape == EnemyShotShape.Lance;
                var reach = player.Radius + (lance ? s.LanceWidth * 0.5f : s.ShotRadius);
                var near = lance ? ClosestOnLance(i, s, player.Position) : pos[i];
                if (!player.IsDead && (near - player.Position).sqrMagnitude <= reach * reach)
                {
                    player.TryHurt(def.Stats.ShotDamage);
                    effects.Burst(near, s.ShotSize * 1.4f, s.ShotColor, 0.2f);
                    RemoveAt(i);
                    continue;
                }
                if (life[i] <= 0f)
                {
                    var at = lance ? pos[i] + vel[i].normalized * s.LanceLength * 0.5f : pos[i];
                    effects.Ring(at, s.ShotSize * 0.8f, s.ShotColor, 0.2f);
                    RemoveAt(i);
                }
            }
        }

        void Fire(int i, int type, EnemyTypeSettings s)
        {
            if (count >= MaxBullets) return;
            var from = Mouth(i);
            var lance = s.ShotShape == EnemyShotShape.Lance;
            var dir = lance ? enemies.ShotAim[i] : AimAtHero(from);
            var k = count++;
            // A lance starts with its tail at the mouth (pos = its center).
            pos[k] = lance ? from + dir * s.LanceLength * 0.5f : from;
            vel[k] = dir * s.ShotSpeed;
            life[k] = s.ShotLifetime;
            kind[k] = type;
            effects.Burst(from, s.ShotSize, s.ShotColor, 0.15f);
            audio.PlayAtPitch(Sfx.Sling, 0.6f, 0.4f, 0.08f);
        }

        Vector2 AimAtHero(Vector2 from)
        {
            var dir = player.Position - from;
            return dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.down;
        }

        // Point of lance i closest to p (the lance is the segment of Lance Length through pos along its flight).
        Vector2 ClosestOnLance(int i, EnemyTypeSettings s, Vector2 p)
        {
            var d = vel[i].sqrMagnitude > 0.0001f ? vel[i].normalized : Vector2.down;
            var half = s.LanceLength * 0.5f;
            var along = Mathf.Clamp(Vector2.Dot(p - pos[i], d), -half, half);
            return pos[i] + d * along;
        }

        void RemoveAt(int i)
        {
            var last = --count;
            pos[i] = pos[last];
            vel[i] = vel[last];
            life[i] = life[last];
            kind[i] = kind[last];
        }

        // Boss fight starts / run ends: remove every shot.
        public void Clear() => count = 0;

        public void Draw(InstancedRenderer renderer)
        {
            // Windup: a ball swelling at the mouth of every shooter about to fire.
            for (var i = 0; i < enemies.Count; i++)
            {
                if (!enemies.IsRanged(i) || !enemies.IsAlive(i)) continue;
                var s = TypeOf(i).Settings;
                if (s.Windup <= 0f) continue;
                var t = enemies.ShootTimer[i];
                if (t > s.Windup) continue;
                var k = 1f - Mathf.Clamp01(t / s.Windup);
                if (s.ShotShape == EnemyShotShape.Lance)
                {
                    DrawTelegraph(renderer, s, Mouth(i), enemies.ShotAim[i], k, t <= s.AimLockTime);
                    continue;
                }
                var wobble = 1f + 0.12f * Mathf.Sin(Time.time * 40f);
                DrawShot(renderer, s, Mouth(i), s.ShotSize * Mathf.Lerp(0.2f, 0.85f, k) * wobble, 1f, i);
            }

            for (var i = 0; i < count; i++)
            {
                var s = config.Enemies[kind[i]].Settings;
                var size = s.ShotSize;
                var fade = Mathf.Clamp01(life[i] / 0.25f);
                if (s.ShotShape == EnemyShotShape.Lance)
                {
                    DrawLance(renderer, s, pos[i], vel[i], fade);
                    continue;
                }
                // A short glowing trail behind the shot.
                var back = -vel[i].normalized;
                DrawShot(renderer, s, pos[i] + back * size * 0.6f, size * 0.55f, 0.45f * fade, i);
                DrawShot(renderer, s, pos[i] + back * size * 1.05f, size * 0.3f, 0.25f * fade, i);
                DrawShot(renderer, s, pos[i], size, fade, i);
            }
        }

        // Warning before a lance: a thin line from the mouth along the aim, fading in over the windup; once the aim is
        // locked it gets brighter, wider and blinks.
        static void DrawTelegraph(InstancedRenderer renderer, EnemyTypeSettings s, Vector2 from, Vector2 dir, float k, bool locked)
        {
            var color = s.TelegraphColor;
            var blink = locked ? 0.7f + 0.3f * Mathf.Sin(Time.time * 50f) : 1f;
            color.a *= Mathf.Lerp(0.25f, locked ? 1f : 0.7f, k) * blink;
            var width = s.TelegraphWidth * (locked ? 1.4f : Mathf.Lerp(0.5f, 1f, k));
            var to = from + dir * s.TelegraphLength;
            var glow = color;
            glow.a *= 0.3f;
            renderer.Line(RenderLayer.Effects, from, to, width * 3f, glow);
            renderer.Line(RenderLayer.Effects, from, to, width, color);
        }

        // A lance in flight: a faint streak behind it, then its picture stretched to Lance Length along its flight
        // (or a glowing bar when it has none).
        static void DrawLance(InstancedRenderer renderer, EnemyTypeSettings s, Vector2 center, Vector2 vel, float alpha)
        {
            var dir = vel.sqrMagnitude > 0.0001f ? vel.normalized : Vector2.down;
            var half = s.LanceLength * 0.5f;
            var tail = center - dir * half;
            var tip = center + dir * half;
            var glow = s.ShotGlowColor;
            glow.a *= alpha;
            renderer.Line(RenderLayer.Effects, tail - dir * s.LanceLength * 0.6f, tip, s.LanceWidth * s.ShotGlowSize * 0.6f, glow);
            if (s.LanceSprite != null)
            {
                var r = s.LanceSprite.rect;
                var height = s.LanceLength * r.height / Mathf.Max(1f, r.width);
                renderer.SpriteRotated(RenderLayer.Effects, s.LanceSprite, center, height, Mathf.Atan2(dir.y, dir.x),
                    new Color(1f, 1f, 1f, alpha));
                return;
            }
            var body = s.ShotColor;
            body.a *= alpha;
            renderer.Line(RenderLayer.Effects, tail, tip, s.LanceWidth, body);
            var core = s.ShotCoreColor;
            core.a *= alpha;
            renderer.Line(RenderLayer.Effects, tail + dir * s.LanceWidth, tip, s.LanceWidth * 0.4f, core);
        }

        // Glowing shot: soft pulsing glow, colored ball, bright center (the type's Shot Color / Glow / Core).
        static void DrawShot(InstancedRenderer renderer, EnemyTypeSettings s, Vector2 at, float size, float alpha, int seed)
        {
            var r = size * 0.5f;
            var pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 14f + seed);
            var glow = s.ShotGlowColor;
            glow.a *= alpha;
            renderer.Circle(RenderLayer.Effects, at, r * s.ShotGlowSize * pulse, glow);
            glow.a *= 0.8f;
            renderer.Circle(RenderLayer.Effects, at, r * (1f + (s.ShotGlowSize - 1f) * 0.5f) * pulse, glow);
            var body = s.ShotColor;
            body.a *= alpha;
            renderer.Circle(RenderLayer.Effects, at, r, body);
            var core = s.ShotCoreColor;
            core.a *= alpha;
            renderer.Circle(RenderLayer.Effects, at, r * 0.45f, core);
        }
    }
}
