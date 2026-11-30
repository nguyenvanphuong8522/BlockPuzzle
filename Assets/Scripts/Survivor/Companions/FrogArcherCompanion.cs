using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Robin Hood, fusion: slingshot frog + conical-hat archer (FrogArcher.asset).
    //   - Normal attack: exactly the archer's (straight arrows, every N-th shot a curved volley).
    //   - Ultimate every Ult Cooldown seconds (when an enemy is in sight): Ult Waves waves, Ult Wave Gap apart, of
    //     Ult Bullets glowing bolts spread evenly all around. Each bolt fans out, then hunts: it curves after the
    //     nearest enemy it has not hit yet, pierces it and goes on to the next one (see Steer). With no fresh enemy
    //     around it circles the nearest one, hitting it again and again. It fades after Ult Lifetime seconds.
    public sealed class FrogArcherCompanion : ArcherCompanion
    {
        readonly FrogArcherData frog;
        public FrogArcherCompanion(FrogArcherData data) : base(data) => frog = data;

        const int UltFrame = 6;

        sealed class Bolt
        {
            public Vector2 Position, Direction;
            public float Heading;           // radians, turned toward the target at Ult Turn Rate at most
            public float Age, Life, Phase;
            public float OrbitSign;         // +1 / -1: which way it circles an enemy
            public int TargetIndex = -1, TargetId;
            public bool Orbiting;           // no fresh enemy around: circling this one
            public float NextSeek, NextOrbitHit;
            public readonly List<int> HitIds = new List<int>(32);
            public readonly List<Vector3> Trail = new List<Vector3>(32);
            public bool Done;
        }

        readonly List<Bolt> bolts = new List<Bolt>();
        readonly Stack<Bolt> boltPool = new Stack<Bolt>();
        readonly List<int> near = new List<int>(32);
        readonly List<int> seek = new List<int>(64);
        float ultTimer;         // seconds until the ultimate is ready (<= 0 = ready, waiting for an enemy in sight)
        float ultCycle;         // length of the current recharge (first delay, then Ult Cooldown), for the badge
        bool ultStarted;
        int wavesLeft, waveIndex;
        float waveTimer, ultClock, ultPose;
        float aimAngle;

        public override void Tick(float dt, CompanionContext ctx)
        {
            base.Tick(dt, ctx);
            ultClock += dt;
            ultPose -= dt;
            if (!ultStarted)
            {
                ultStarted = true;
                ultTimer = ultCycle = frog.UltFirstDelay;
            }
            TickUlt(dt, ctx);
            TickBolts(dt, ctx);
        }

        void TickUlt(float dt, CompanionContext ctx)
        {
            if (wavesLeft > 0)
            {
                waveTimer -= dt;
                if (waveTimer <= 0f) FireWave(ctx);
                return;
            }
            ultTimer -= dt;
            if (ultTimer > 0f) return;
            // Only when something is in sight; it waits (ready) until then.
            ctx.Enemies.FindNearest(Position, data.SightRange, 1, near);
            if (near.Count == 0) return;
            var to = ctx.Enemies.Position[near[0]] - Position;
            aimAngle = Mathf.Atan2(to.y, to.x);
            facingLeft = to.x < 0f;
            ultTimer = ultCycle = frog.UltCooldown;
            wavesLeft = Mathf.Max(1, frog.UltWaves);
            waveIndex = 0;
            waveTimer = 0f;
            ctx.Effects.Ring(Position, 1.4f, new Color(0.5f, 1f, 0.35f, 0.9f), 0.35f);
            ctx.Audio.PlayAtPitch(Sfx.Cast, 1.2f, 0.8f, 0.05f);
            FireWave(ctx);
        }

        // One ring of bolts all around; each wave is turned half a gap so the waves fill each other's holes.
        void FireWave(CompanionContext ctx)
        {
            var n = Mathf.Max(1, frog.UltBullets);
            var gap = Mathf.PI * 2f / n;
            var start = aimAngle + waveIndex * gap * 0.5f;
            for (var k = 0; k < n; k++)
            {
                var a = start + k * gap;
                var b = boltPool.Count > 0 ? boltPool.Pop() : new Bolt();
                b.Position = BowTip;
                b.Heading = a;
                b.Direction = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                b.Age = 0f;
                b.Life = frog.UltLifetime;
                b.Phase = (k % 2 == 0 ? 0f : Mathf.PI) + waveIndex * 0.7f; // neighbours wiggle opposite ways
                b.OrbitSign = k % 2 == 0 ? 1f : -1f;
                b.TargetIndex = -1;
                b.Orbiting = false;
                b.NextSeek = frog.UltLaunchTime; // fly out in the fan first, then go hunting
                b.NextOrbitHit = 0f;
                b.HitIds.Clear();
                b.Trail.Clear();
                b.Done = false;
                bolts.Add(b);
            }
            waveIndex++;
            wavesLeft--;
            waveTimer = frog.UltWaveGap;
            ultPose = 0.3f;
            shotPose = 0f;
            ctx.Audio.PlayAtPitch(Sfx.Throw, 0.9f, 0.7f, 0.08f);
        }

        void TickBolts(float dt, CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            var damage = frog.UltDamage * ctx.Player.Stats.Might;
            var omega = frog.UltWaveFrequency * Mathf.PI * 2f;
            for (var i = bolts.Count - 1; i >= 0; i--)
            {
                var b = bolts[i];
                if (!b.Done)
                {
                    b.Age += dt;
                    Steer(b, dt, omega, ctx);
                    b.Position += b.Direction * (frog.UltSpeed * dt);

                    // Pierce: hurt every enemy it touches, each once (the one it circles: again every Orbit Hit Interval).
                    enemies.QueryRadius(b.Position, frog.UltHitRadius, near);
                    foreach (var e in near)
                    {
                        var id = enemies.Id[e];
                        var again = b.Orbiting && id == b.TargetId && b.Age >= b.NextOrbitHit;
                        if (b.HitIds.Contains(id) && !again) continue;
                        if (!b.HitIds.Contains(id)) b.HitIds.Add(id);
                        if (b.Orbiting && id == b.TargetId) b.NextOrbitHit = b.Age + frog.UltOrbitHitInterval;
                        enemies.Damage(e, damage, b.Direction, frog.UltKnockback);
                        ctx.Effects.Burst(enemies.Position[e], 0.25f, new Color(0.6f, 1f, 0.45f, 0.9f), 0.1f);
                        if (!b.Orbiting && id == b.TargetId) b.NextSeek = 0f; // got it: pick the next one now
                    }
                    if (frog.UltTrailLifetime > 0f) b.Trail.Add(new Vector3(b.Position.x, b.Position.y, ultClock));
                    if (b.Age >= b.Life)
                    {
                        b.Done = true;
                        ctx.Effects.Burst(b.Position, 0.3f, new Color(0.6f, 1f, 0.45f, 0.7f), 0.15f);
                    }
                }
                while (b.Trail.Count > 0 && ultClock - b.Trail[0].z > frog.UltTrailLifetime) b.Trail.RemoveAt(0);
                if (!b.Done || b.Trail.Count > 0) continue;
                boltPool.Push(b);
                bolts.RemoveAt(i);
            }
        }

        // Smart flight: after the launch fan, each bolt hunts the nearest enemy around it that it has not hit yet,
        // curving toward it (turn speed capped at Ult Turn Rate) with a light wiggle. When every enemy around has been
        // hit already (few enemies), it circles the nearest one at Ult Orbit Radius, hitting it again and again.
        void Steer(Bolt b, float dt, float omega, CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            var alive = b.TargetIndex >= 0 && b.TargetIndex < enemies.Count && enemies.Id[b.TargetIndex] == b.TargetId &&
                        enemies.IsAlive(b.TargetIndex);
            if (b.Age >= frog.UltLaunchTime && (!alive || b.Age >= b.NextSeek))
            {
                PickTarget(b, ctx);
                b.NextSeek = b.Age + 0.15f;
                alive = b.TargetIndex >= 0;
            }

            float desired;
            if (!alive || b.Age < frog.UltLaunchTime)
                desired = b.Heading + Wiggle(b, omega);                       // nothing to chase: keep going
            else
            {
                var to = enemies.Position[b.TargetIndex] - b.Position;
                var dist = Mathf.Max(0.001f, to.magnitude);
                if (b.Orbiting)
                {
                    // Tangent around the enemy, pulled in / pushed out toward the orbit radius.
                    var radial = to / dist;
                    var tangent = new Vector2(-radial.y, radial.x) * b.OrbitSign;
                    var r = Mathf.Max(0.2f, frog.UltOrbitRadius);
                    var aim = tangent + radial * Mathf.Clamp((dist - r) / r, -1f, 1f) * 1.5f;
                    desired = Mathf.Atan2(aim.y, aim.x);
                }
                else desired = Mathf.Atan2(to.y, to.x) + Wiggle(b, omega);
            }
            var maxTurn = frog.UltTurnRate * Mathf.Deg2Rad * dt;
            b.Heading += Mathf.Clamp(Mathf.DeltaAngle(b.Heading * Mathf.Rad2Deg, desired * Mathf.Rad2Deg) * Mathf.Deg2Rad,
                -maxTurn, maxTurn);
            b.Direction = new Vector2(Mathf.Cos(b.Heading), Mathf.Sin(b.Heading));
        }

        float Wiggle(Bolt b, float omega) => Mathf.Sin(b.Age * omega + b.Phase) * frog.UltWiggle * Mathf.Deg2Rad;

        // Nearest enemy within Ult Seek Range not hit by this bolt yet; none left = circle the nearest one.
        void PickTarget(Bolt b, CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            enemies.QueryRadius(b.Position, frog.UltSeekRange, seek);
            int fresh = -1, any = -1;
            float freshSq = float.MaxValue, anySq = float.MaxValue;
            foreach (var e in seek)
            {
                var sq = (enemies.Position[e] - b.Position).sqrMagnitude;
                if (sq < anySq) { anySq = sq; any = e; }
                if (sq < freshSq && !b.HitIds.Contains(enemies.Id[e])) { freshSq = sq; fresh = e; }
            }
            var pick = fresh >= 0 ? fresh : any;
            var orbit = fresh < 0 && any >= 0;
            if (pick < 0)
            {
                b.TargetIndex = -1;
                b.Orbiting = false;
                return;
            }
            if (orbit && (!b.Orbiting || enemies.Id[pick] != b.TargetId)) b.NextOrbitHit = b.Age + frog.UltOrbitHitInterval;
            b.TargetIndex = pick;
            b.TargetId = enemies.Id[pick];
            b.Orbiting = orbit;
        }

        public override void Draw(InstancedRenderer renderer, CompanionContext ctx)
        {
            base.Draw(renderer, ctx);
            DrawUltBar(renderer);
            var life = frog.UltTrailLifetime;
            foreach (var b in bolts)
            {
                if (life > 0f && frog.UltTrailWidth > 0f)
                    for (var k = 1; k < b.Trail.Count; k++)
                    {
                        var p0 = b.Trail[k - 1];
                        var p1 = b.Trail[k];
                        var fade = Mathf.Clamp01(1f - (ultClock - p1.z) / life);
                        if (fade <= 0f) continue;
                        var color = frog.UltTrailColor;
                        color.a *= fade;
                        var width = frog.UltTrailWidth * (0.3f + 0.7f * fade);
                        if (frog.UltTrailOutline > 0f)
                        {
                            // Dark edge under the trail so it reads clearly on top of enemies.
                            var edge = frog.UltTrailOutlineColor;
                            edge.a *= fade;
                            renderer.Line(RenderLayer.Projectiles, new Vector2(p0.x, p0.y), new Vector2(p1.x, p1.y),
                                width + frog.UltTrailOutline * 2f, edge);
                        }
                        renderer.Line(RenderLayer.Projectiles, new Vector2(p0.x, p0.y), new Vector2(p1.x, p1.y), width, color);
                    }
                if (b.Done) continue;
                var fadeOut = Mathf.Clamp01((b.Life - b.Age) / 0.25f); // fades in its last moment
                var glow = frog.UltGlowColor;
                glow.a *= fadeOut;
                if (frog.UltGlowSize > 0f) renderer.Circle(RenderLayer.Projectiles, b.Position, frog.UltGlowSize, glow);
                var angle = Mathf.Atan2(b.Direction.y, b.Direction.x);
                var sprite = ctx.Sprites.Arrow;
                if (sprite != null)
                {
                    var rect = sprite.rect;
                    var height = frog.UltBulletSize * rect.height / Mathf.Max(rect.width, rect.height);
                    renderer.SpriteRotated(RenderLayer.Projectiles, sprite, b.Position, height, angle, new Color(1f, 1f, 1f, fadeOut));
                }
                else
                    renderer.Circle(RenderLayer.Projectiles, b.Position, frog.UltBulletSize * 0.25f, new Color(0.5f, 1f, 0.35f, fadeOut));
            }
        }

        // Countdown bar under its feet (same look as the Monkey King's summon bar): fills up while the ultimate
        // recharges, blinks when it is ready (waiting for an enemy in sight), drains while the waves fire.
        void DrawUltBar(InstancedRenderer renderer)
        {
            if (frog.BarWidth <= 0f) return;
            var center = new Vector2(Position.x, Position.y - Radius + frog.BarOffsetY);
            var size = new Vector2(frog.BarWidth, frog.BarHeight);
            if (frog.BarOutline > 0f)
                renderer.Rect(RenderLayer.Overlay, center, size + new Vector2(frog.BarOutline * 2f, frog.BarOutline * 2f), Color.black);

            float fill;
            var color = frog.BarColor;
            if (wavesLeft > 0)
            {
                // Drains over the waves still to come.
                var waves = Mathf.Max(1, frog.UltWaves);
                fill = Mathf.Clamp01((wavesLeft - 1 + waveTimer / Mathf.Max(0.05f, frog.UltWaveGap)) / waves);
                color = frog.BarReadyColor;
            }
            else
            {
                fill = ultStarted ? 1f - Mathf.Clamp01(ultTimer / Mathf.Max(0.05f, ultCycle)) : 0f;
                if (ultStarted && ultTimer <= 0f)
                    color = Color.Lerp(frog.BarColor, frog.BarReadyColor, 0.5f + 0.5f * Mathf.Sin(Time.time * 14f));
                else if (ultTimer < 1f)
                    color = Color.Lerp(color, Color.white, 0.35f + 0.35f * Mathf.Sin(Time.time * 18f));
            }
            renderer.Bar(RenderLayer.Overlay, center, size, fill, frog.BarBackground, color);
        }

        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx)
        {
            base.DrawAttackArea(renderer, ctx);
            foreach (var b in bolts)
                if (!b.Done) renderer.Ring(RenderLayer.Overlay, b.Position, frog.UltHitRadius, 0.04f, new Color(1f, 0.35f, 0.25f, 0.9f));
        }

        protected override SpriteAnim Look(CompanionContext ctx) => ctx.Sprites.FrogArcher;

        protected override Sprite PickFrame(SpriteAnim anim)
        {
            if (ultPose > 0f && anim.Frames.Length > UltFrame) return anim.Frames[UltFrame];
            return base.PickFrame(anim);
        }
    }
}
