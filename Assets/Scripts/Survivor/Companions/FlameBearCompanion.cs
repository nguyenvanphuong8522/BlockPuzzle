using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Art: companion_flamebear_0..5 (0-3 idle, 4 blink, 5 firing) + weapon_flamethrower + fx_fire_* (the flame puffs).
    // Fusion companion (bear hunter + Chi Pheo at max level): a tipsy bear with a flamethrower. While an enemy is in
    // range it turns the nozzle toward the nearest one and sprays a cone of fire; every enemy inside the cone takes
    // Dps damage, ticked every Tick Interval. No burning patches on the ground: only the cone hurts.
    // Every number and the card text: Assets/Resources/Upgrades/Companions/FlameBear.asset.
    public sealed class FlameBearCompanion : Companion
    {
        const float Radius = 0.4f;
        const int IdleFrames = 4, BlinkFrame = 4, FiringFrame = 5;
        const float IdleFps = 6f, BlinkEvery = 3.2f, BlinkTime = 0.13f;
        const float GripFraction = 0.3f;   // where the paws hold the gun, from its back end (0..1 of its length)
        const float PuffTravelTime = 0.32f; // seconds a flame puff takes to reach the end of the cone
        const int MaxPuffs = 320;
        const byte Outer = 0, Core = 1, Ember = 2; // puff kinds

        readonly FlameBearData data;
        readonly List<int> found = new List<int>(1);
        readonly List<int> inRange = new List<int>(64);
        Vector2 aim = Vector2.right;
        float ignite;      // 0 = not spraying, 1 = flame at full length
        float tickTimer, puffTimer, soundTimer;

        // Flame puffs, in world space so they trail a little when the nozzle sweeps.
        readonly Vector2[] puffPos = new Vector2[MaxPuffs];
        readonly Vector2[] puffVel = new Vector2[MaxPuffs];
        readonly float[] puffAge = new float[MaxPuffs];
        readonly float[] puffLife = new float[MaxPuffs];
        readonly int[] puffFrame = new int[MaxPuffs];
        readonly byte[] puffKind = new byte[MaxPuffs];
        int puffCount;
        float coreTimer, emberTimer;

        public FlameBearCompanion(FlameBearData data) : base(data) => this.data = data;

        public override float SightRadius(CompanionContext ctx) => data.Range;

        bool Firing => ignite > 0f;
        bool AimsLeft => aim.x < 0f;
        float Body => Radius * data.BodyScale;
        float GunLength(CompanionContext ctx)
        {
            var s = ctx.Sprites.Flamethrower;
            return s != null ? data.GunSize * s.rect.width / s.rect.height : data.GunSize * 3f;
        }
        Vector2 Hands => Position + new Vector2(ShownFacingLeft ? -0.2f : 0.2f, -0.04f) * data.BodyScale;
        Vector2 GunCenter(CompanionContext ctx) => Hands + aim * ((0.5f - GripFraction) * GunLength(ctx));
        Vector2 Nozzle(CompanionContext ctx) => GunCenter(ctx) + aim * (GunLength(ctx) * 0.48f);

        public override void Tick(float dt, CompanionContext ctx)
        {
            UpdatePuffs(dt);

            ctx.Enemies.FindNearest(Position, data.Range, 1, found);
            if (found.Count == 0)
            {
                ignite = 0f;
                tickTimer = 0f;
                return;
            }

            var want = (ctx.Enemies.Position[found[0]] - Position).normalized;
            var a = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            var b = Mathf.Atan2(want.y, want.x) * Mathf.Rad2Deg;
            a = Mathf.MoveTowardsAngle(a, b, data.AimTurnSpeed * dt) * Mathf.Deg2Rad;
            aim = new Vector2(Mathf.Cos(a), Mathf.Sin(a));

            ignite = data.IgniteTime <= 0f ? 1f : Mathf.Min(1f, ignite + dt / data.IgniteTime);
            SpawnPuffs(dt, ctx);

            soundTimer -= dt;
            if (soundTimer <= 0f)
            {
                soundTimer = data.SoundEvery;
                ctx.Audio.PlayAtPitch(Sfx.Cast, data.SoundPitch * Random.Range(0.92f, 1.08f), 0.3f, 0.03f);
            }

            if (ignite < 1f) return;
            // Faster with Haste (cooldown multiplier, lower = faster), like the other continuous attacks.
            var interval = data.TickInterval * Mathf.Max(0.2f, ctx.Player.Stats.Haste);
            tickTimer -= dt;
            while (tickTimer <= 0f)
            {
                tickTimer += interval;
                Burn(ctx, data.Dps * data.TickInterval * ctx.Player.Stats.Might);
            }
        }

        // Every enemy inside the cone (its edge counts) takes one tick of damage.
        void Burn(CompanionContext ctx, float damage)
        {
            var origin = Nozzle(ctx);
            var half = data.ConeAngle * 0.5f;
            var enemies = ctx.Enemies;
            enemies.QueryRadius(origin, data.Range, inRange); // bodies touching the range circle
            foreach (var e in inRange)
            {
                if (!enemies.IsAlive(e)) continue;
                var to = enemies.Position[e] - origin;
                var dist = to.magnitude;
                var r = enemies.Radius[e];
                if (dist - r > data.Range) continue;
                var slack = dist > 0.001f ? Mathf.Atan2(r, dist) * Mathf.Rad2Deg : 180f;
                if (Vector2.Angle(aim, to) > half + slack) continue;
                enemies.Damage(e, damage, dist > 0.001f ? to / dist : aim, data.Knockback, squashHit: false);
            }
        }

        // Three kinds of puffs: big outer flames over the whole cone, a bright inner jet down its middle, and sparks
        // that fly a little past the flame and drift up.
        void SpawnPuffs(float dt, CompanionContext ctx)
        {
            var origin = Nozzle(ctx);
            var speed = data.Range / PuffTravelTime * 1.15f; // a bit faster: the drag below slows the puffs
            var half = data.ConeAngle * 0.5f;
            // A growing flame is shorter until it is fully lit.
            var reach = Mathf.Max(0.25f, ignite);
            Emit(ref puffTimer, data.FlamesPerSecond, dt, Outer, origin, half * 0.85f, speed, PuffTravelTime * reach);
            Emit(ref coreTimer, data.CorePerSecond, dt, Core, origin, half * 0.3f, speed * 1.1f, PuffTravelTime * 0.7f * reach);
            Emit(ref emberTimer, data.EmbersPerSecond, dt, Ember, origin, half * 1.1f, speed * 0.8f, PuffTravelTime * 1.8f * reach);
        }

        void Emit(ref float timer, float perSecond, float dt, byte kind, Vector2 origin, float halfSpread, float speed, float life)
        {
            if (perSecond <= 0f) return;
            timer -= dt;
            var every = 1f / perSecond;
            while (timer <= 0f)
            {
                timer += every;
                if (puffCount == MaxPuffs) continue;
                var spread = Random.Range(-halfSpread, halfSpread) * Mathf.Deg2Rad;
                float c = Mathf.Cos(spread), s = Mathf.Sin(spread);
                var dir = new Vector2(aim.x * c - aim.y * s, aim.x * s + aim.y * c);
                var i = puffCount++;
                puffPos[i] = origin;
                puffVel[i] = dir * speed * Random.Range(0.85f, 1.1f);
                puffAge[i] = 0f;
                puffLife[i] = life * Random.Range(0.85f, 1.05f);
                puffFrame[i] = Random.Range(0, 8);
                puffKind[i] = kind;
            }
        }

        void UpdatePuffs(float dt)
        {
            for (var i = puffCount - 1; i >= 0; i--)
            {
                puffAge[i] += dt;
                if (puffAge[i] >= puffLife[i])
                {
                    var last = --puffCount;
                    puffPos[i] = puffPos[last];
                    puffVel[i] = puffVel[last];
                    puffAge[i] = puffAge[last];
                    puffLife[i] = puffLife[last];
                    puffFrame[i] = puffFrame[last];
                    puffKind[i] = puffKind[last];
                    continue;
                }
                // Flames slow down and rise as they burn out; sparks drift up more.
                var drag = puffKind[i] == Ember ? 0.8f : 1.2f;
                puffVel[i] *= 1f - Mathf.Min(1f, drag * dt);
                puffVel[i].y += (puffKind[i] == Ember ? 2.5f : 1.6f) * dt;
                puffPos[i] += puffVel[i] * dt;
            }
        }

        public override void Draw(InstancedRenderer renderer, CompanionContext ctx)
        {
            var r = Body;
            var feet = Position.y - r;
            renderer.Ellipse(RenderLayer.Shadows, new Vector2(Position.x, feet + 0.05f), new Vector2(r * 1.9f, r * 0.55f),
                new Color(0f, 0f, 0f, 0.22f));

            var anim = ctx.Sprites.FlameBear;
            if (anim != null && !anim.IsEmpty)
                renderer.Sprite(RenderLayer.World, PickFrame(anim), new Vector2(Position.x, Position.y + r * 0.4f),
                    r * 2.6f, Color.white, flipX: Facing(AimsLeft), sortY: feet);
            else
                renderer.Circle(RenderLayer.World, Position, r, new Color(0.56f, 0.37f, 0.23f), 0f, feet);

            var angle = Mathf.Atan2(aim.y, aim.x);
            var gun = ctx.Sprites.Flamethrower;
            if (gun != null)
                renderer.SpriteRotated(RenderLayer.World, gun, GunCenter(ctx), data.GunSize, angle, Color.white,
                    flipY: AimsLeft, sortY: feet - 0.01f);
            else
                renderer.Streak(RenderLayer.World, GunCenter(ctx), GunLength(ctx), data.GunSize * 0.4f, angle,
                    new Color(0.35f, 0.38f, 0.45f));

            DrawFlames(renderer, ctx);
        }

        void DrawFlames(InstancedRenderer renderer, CompanionContext ctx)
        {
            var fire = ctx.Sprites.Fire;
            var hasFire = fire != null && !fire.IsEmpty;
            var now = Time.time;
            var nozzle = Nozzle(ctx);
            var angle = Mathf.Atan2(aim.y, aim.x);

            // Warm glow under the whole cone (shapes draw before sprites on a layer, so it stays underneath).
            if (Firing && data.GlowAlpha > 0f)
            {
                var flicker = 0.85f + 0.15f * Mathf.Sin(now * 23f) * Mathf.Sin(now * 7.3f);
                var length = data.Range * ignite;
                var width = 2f * length * Mathf.Tan(data.ConeAngle * 0.5f * Mathf.Deg2Rad) * 0.5f;
                var glow = data.TipTint;
                glow.a = data.GlowAlpha * flicker;
                renderer.Streak(RenderLayer.Effects, nozzle + aim * (length * 0.55f), length * 1.15f, width, angle, glow);
                var inner = data.CoreTint;
                inner.a = data.GlowAlpha * 1.4f * flicker;
                renderer.Streak(RenderLayer.Effects, nozzle + aim * (length * 0.3f), length * 0.65f, width * 0.35f, angle, inner);
            }

            // Outer flames first, the bright inner jet on top of them.
            for (var pass = Outer; pass <= Core; pass++)
                for (var i = 0; i < puffCount; i++)
                {
                    if (puffKind[i] != pass) continue;
                    var t = Mathf.Clamp01(puffAge[i] / Mathf.Max(0.01f, puffLife[i]));
                    var pulse = 1f + data.Flicker * Mathf.Sin(puffAge[i] * 38f + puffFrame[i] * 1.7f);
                    var size = Mathf.Lerp(data.FlameSize.x, data.FlameSize.y, Mathf.Sqrt(t)) * pulse;
                    if (pass == Core) size *= 0.55f;
                    var tint = FlameColor(pass == Core ? t * 0.6f : t);
                    if (pass == Core) tint.a = Mathf.Min(1f, tint.a * 1.1f);
                    if (hasFire)
                    {
                        // The flame sprite points up (base at the bottom): turn it to point along its flight.
                        var vel = puffVel[i];
                        var spin = Mathf.Atan2(vel.y, vel.x) - Mathf.PI * 0.5f;
                        var frame = fire.Frames[(puffFrame[i] + (int)(puffAge[i] * fire.Fps)) % fire.Frames.Length];
                        renderer.SpriteRotated(RenderLayer.Effects, frame, puffPos[i], size, spin, tint);
                    }
                    else renderer.Circle(RenderLayer.Effects, puffPos[i], size * 0.4f, tint);
                }

            // Sparks: small hot dots above the flames, blinking out at the end.
            for (var i = 0; i < puffCount; i++)
            {
                if (puffKind[i] != Ember) continue;
                var t = Mathf.Clamp01(puffAge[i] / Mathf.Max(0.01f, puffLife[i]));
                var c = Color.Lerp(data.CoreTint, data.TipTint, t);
                c.a = (1f - t) * (0.7f + 0.3f * Mathf.Sin(puffAge[i] * 60f + puffFrame[i]));
                renderer.Circle(RenderLayer.Overlay, puffPos[i], Mathf.Lerp(0.1f, 0.04f, t), c);
            }

            if (Firing)
            {
                var flash = 0.16f + 0.04f * Mathf.Sin(now * 41f);
                renderer.Circle(RenderLayer.Effects, nozzle + aim * 0.08f, flash * 1.8f, new Color(1f, 0.6f, 0.2f, 0.45f));
                renderer.Circle(RenderLayer.Effects, nozzle + aim * 0.08f, flash, new Color(1f, 0.97f, 0.75f, 0.95f));
            }
        }

        // Hot white-yellow at the nozzle -> orange (Flame Tint) -> deep red at the tip, fading out over the last 30%.
        Color FlameColor(float t)
        {
            var c = t < 0.35f
                ? Color.Lerp(data.CoreTint, data.FlameTint, t / 0.35f)
                : Color.Lerp(data.FlameTint, data.TipTint, (t - 0.35f) / 0.65f);
            c.a *= t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
            return c;
        }

        Sprite PickFrame(SpriteAnim anim)
        {
            var frames = anim.Frames;
            if (Firing && frames.Length > FiringFrame) return frames[FiringFrame];
            if (frames.Length <= BlinkFrame) return frames[0];
            var t = Time.time + Slot * 1.37f;
            if (t % BlinkEvery < BlinkTime) return frames[BlinkFrame];
            return frames[(int)((Time.time + Slot * 0.3f) * IdleFps) % IdleFrames];
        }
    }
}
