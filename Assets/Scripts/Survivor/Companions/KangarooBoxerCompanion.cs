using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Art: companion_kangaroo_0..3 (bouncing on its toes), 4 = punching, 5 = blink; projectile_boxingglove (points right).
    // Stays next to the hero. Every Cooldown seconds it punches 1..3 red fists (a combo) at the nearest enemy: each fist
    // flies Fist Reach and hits up to Pierce enemies on its way with a strong push. Numbers: KangarooBoxer.asset.
    public sealed class KangarooBoxerCompanion : Companion
    {
        const int IdleFrames = 4, PunchFrame = 4, BlinkFrame = 5;
        const float IdleFps = 7f, PunchPoseTime = 0.16f, BlinkEvery = 3.3f, BlinkTime = 0.13f, FadeTime = 0.1f;

        sealed class Fist
        {
            public Vector2 Pos, Dir;
            public float Traveled, Fade = -1f; // Fade >= 0: done flying, fading out
            public int HitsLeft;
            public readonly List<int> HitIds = new List<int>(4);
        }

        readonly KangarooBoxerData data;
        readonly List<Fist> fists = new List<Fist>(8);
        readonly List<int> found = new List<int>(16);
        float timer = 0.9f;
        int comboLeft;
        float comboTimer;
        float punchPose;
        bool facingLeft;
        Vector2 aim = Vector2.right;

        public KangarooBoxerCompanion(KangarooBoxerData data) : base(data) => this.data = data;

        float Radius => 0.4f * Data.BodyScale;
        public override float SightRadius(CompanionContext ctx) => data.Range;

        public override void Tick(float dt, CompanionContext ctx)
        {
            punchPose -= dt;
            TickFists(dt, ctx);

            if (comboLeft > 0)
            {
                comboTimer -= dt;
                if (comboTimer <= 0f) Punch(ctx);
                return;
            }

            timer -= dt;
            if (timer > 0f) return;
            ctx.Enemies.FindNearest(Position, data.Range, 1, found);
            if (found.Count == 0) return;
            timer = At(data.Cooldown) * ctx.Player.Stats.Haste;
            comboLeft = Mathf.Max(1, At(data.Punches));
            Punch(ctx);
        }

        // One fist of the combo, at the nearest enemy now (it may have moved or died since the combo started).
        void Punch(CompanionContext ctx)
        {
            comboLeft--;
            comboTimer = data.ComboGap;
            ctx.Enemies.FindNearest(Position, data.Range, 1, found);
            if (found.Count > 0)
            {
                var to = ctx.Enemies.Position[found[0]] - Position;
                if (to.sqrMagnitude > 0.0001f) aim = to.normalized;
            }
            facingLeft = aim.x < 0f;
            punchPose = PunchPoseTime;
            // Alternate hands a little to each side.
            var side = new Vector2(-aim.y, aim.x) * (comboLeft % 2 == 0 ? 0.12f : -0.12f);
            fists.Add(new Fist
            {
                Pos = Position + aim * data.LaunchOffset + side, Dir = aim, HitsLeft = Mathf.Max(1, At(data.Pierce))
            });
            ctx.Audio.PlayAtPitch(Sfx.Throw, 1.35f, 0.55f, 0.08f);
        }

        void TickFists(float dt, CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            var damage = At(data.Damage) * ctx.Player.Stats.Might;
            for (var i = fists.Count - 1; i >= 0; i--)
            {
                var f = fists[i];
                if (f.Fade >= 0f)
                {
                    f.Fade += dt;
                    if (f.Fade >= FadeTime) fists.RemoveAt(i);
                    continue;
                }
                var step = data.FistSpeed * dt;
                f.Pos += f.Dir * step;
                f.Traveled += step;
                enemies.QueryRadius(f.Pos, data.FistRadius, found);
                foreach (var e in found)
                {
                    var id = enemies.Id[e];
                    if (f.HitIds.Contains(id)) continue;
                    f.HitIds.Add(id);
                    enemies.Damage(e, damage, f.Dir, data.Knockback);
                    ctx.Effects.Burst(enemies.Position[e], 0.42f, data.HitColor, 0.16f);
                    if (data.ScreenShake > 0f) ctx.Shake.Add(data.ScreenShake);
                    if (--f.HitsLeft <= 0) break;
                }
                if (f.HitsLeft <= 0 || f.Traveled >= data.FistReach)
                {
                    f.Fade = 0f;
                    ctx.Effects.Smoke(f.Pos, 0.3f, 0.2f);
                }
            }
        }

        public override void Draw(InstancedRenderer renderer, CompanionContext ctx)
        {
            var r = Radius;
            var feet = Position.y - r;
            renderer.Ellipse(RenderLayer.Shadows, new Vector2(Position.x, feet + 0.05f), new Vector2(r * 1.8f, r * 0.55f),
                new Color(0f, 0f, 0f, 0.22f));
            var anim = ctx.Sprites.Kangaroo;
            if (anim != null && anim.Frames.Length > BlinkFrame && anim.Frames[0] != null)
            {
                renderer.Sprite(RenderLayer.World, PickFrame(anim), new Vector2(Position.x, Position.y + r * 0.4f), r * 2.7f,
                    Color.white, flipX: facingLeft, sortY: feet);
            }
            else
            {
                renderer.Circle(RenderLayer.World, Position, r, new Color(0.8f, 0.55f, 0.35f), 0f, feet);
            }

            var keepAlpha = renderer.AlphaScale; // effects stay solid when companions are see-through
            renderer.AlphaScale = 1f;
            DrawFists(renderer, ctx);
            renderer.AlphaScale = keepAlpha;
        }

        Sprite PickFrame(SpriteAnim anim)
        {
            var frames = anim.Frames;
            if (punchPose > 0f) return frames[PunchFrame];
            var t = Time.time + Slot * 1.37f;
            if (t % BlinkEvery < BlinkTime) return frames[BlinkFrame];
            return frames[(int)((Time.time + Slot * 0.3f) * IdleFps) % IdleFrames];
        }

        void DrawFists(InstancedRenderer renderer, CompanionContext ctx)
        {
            var glove = ctx.Sprites.BoxingGlove;
            foreach (var f in fists)
            {
                var alpha = f.Fade >= 0f ? 1f - f.Fade / FadeTime : 1f;
                var angle = Mathf.Atan2(f.Dir.y, f.Dir.x);
                var streakLength = Mathf.Min(f.Traveled, 1.3f);
                if (f.Fade < 0f && streakLength > 0.1f)
                {
                    var c = data.StreakColor;
                    renderer.Streak(RenderLayer.Projectiles, f.Pos - f.Dir * streakLength * 0.5f, streakLength,
                        data.FistSize * 0.55f, angle, c);
                }
                var tint = new Color(1f, 1f, 1f, alpha);
                if (glove != null)
                    renderer.SpriteRotated(RenderLayer.Projectiles, glove, f.Pos, data.FistSize, angle, tint, flipY: f.Dir.x < 0f);
                else
                    renderer.Circle(RenderLayer.Projectiles, f.Pos, data.FistSize * 0.45f, new Color(0.9f, 0.15f, 0.15f, alpha));
            }
        }

        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx)
        {
            renderer.Ring(RenderLayer.Overlay, Position, data.Range, 0.02f, new Color(1f, 0.4f, 0.3f, 0.4f));
            renderer.Ring(RenderLayer.Overlay, Position, data.FistReach + data.LaunchOffset, 0.03f, new Color(1f, 0.9f, 0.3f, 0.5f));
        }
    }
}
