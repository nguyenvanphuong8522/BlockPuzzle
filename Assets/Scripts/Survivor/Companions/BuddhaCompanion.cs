using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Art: companion_buddha_0..3 (0-1 chanting, 2 tap, 3 raising the palm), fx_buddha_palm.
    // Fusion: mace pig + monk (Buddha.asset).
    //   - Normal skill: exactly the monk's (golden rings from the hero; the asset gives them the pig's knockback).
    //   - Ultimate "Ngũ Chỉ Sơn" every Ult Cooldown seconds: picks the thickest crowd near the hero, the palm's shadow
    //     darkens there for Warn Time, then a giant golden palm falls (Drop Time) and slams: Slam Damage to every
    //     enemy within Palm Radius, pushed away from the center. The palm stays pressed for Hold Time, then fades.
    public sealed class BuddhaCompanion : MonkCompanion
    {
        readonly BuddhaData buddha;
        public BuddhaCompanion(BuddhaData data) : base(data) => buddha = data;

        const int PalmFrame = 3;
        enum Phase { Recharge, Warn, Drop, Hold }

        readonly List<int> crowd = new List<int>(256);
        readonly List<int> around = new List<int>(64);
        Phase phase = Phase.Recharge;
        float ultTimer, ultCycle, phaseTime;
        bool ultStarted;
        Vector2 target;

        // Ground cracks of the last slam: segments with where they sit along their crack (0 = center, 1 = tip),
        // so they can spread outward.
        struct Crack { public Vector2 A, B; public float Width, From, To; }
        readonly List<Crack> cracks = new List<Crack>(96);
        Vector2 crackCenter;
        float crackAge = float.MaxValue;

        public override void Tick(float dt, CompanionContext ctx)
        {
            base.Tick(dt, ctx);
            if (crackAge < float.MaxValue) crackAge += dt;
            if (!ultStarted)
            {
                ultStarted = true;
                ultTimer = ultCycle = buddha.UltFirstDelay;
            }
            phaseTime += dt;
            switch (phase)
            {
                case Phase.Recharge:
                    ultTimer -= dt;
                    if (ultTimer <= 0f && PickTarget(ctx)) Enter(Phase.Warn);
                    break;
                case Phase.Warn:
                    if (phaseTime >= buddha.WarnTime) Enter(Phase.Drop);
                    break;
                case Phase.Drop:
                    if (phaseTime >= buddha.DropTime)
                    {
                        Slam(ctx);
                        Enter(Phase.Hold);
                    }
                    break;
                case Phase.Hold:
                    if (phaseTime >= buddha.HoldTime + 0.35f) // hold, then 0.35 s to fade
                    {
                        ultTimer = ultCycle = buddha.UltCooldown;
                        Enter(Phase.Recharge);
                    }
                    break;
            }
        }

        void Enter(Phase next)
        {
            phase = next;
            phaseTime = 0f;
        }

        // The thickest crowd: among the enemies near the hero, the one with the most neighbours within Palm Radius.
        bool PickTarget(CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            enemies.QueryRadius(ctx.Player.Position, buddha.UltRange, crowd);
            if (crowd.Count == 0) return false;
            var step = Mathf.Max(1, crowd.Count / 40); // look at up to ~40 candidates
            var best = -1;
            var bestCount = -1;
            for (var k = 0; k < crowd.Count; k += step)
            {
                var e = crowd[k];
                enemies.QueryRadius(enemies.Position[e], buddha.PalmRadius * 0.8f, around);
                if (around.Count <= bestCount) continue;
                bestCount = around.Count;
                best = e;
            }
            if (best < 0) return false;
            target = enemies.Position[best];
            ctx.Audio.PlayAtPitch(Sfx.Cast, 0.7f, 0.8f, 0.03f);
            return true;
        }

        void Slam(CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            var damage = buddha.SlamDamage * ctx.Player.Stats.Might;
            enemies.QueryRadius(target, buddha.PalmRadius, around);
            foreach (var e in around)
            {
                var away = enemies.Position[e] - target;
                enemies.Damage(e, damage, away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.up, buddha.SlamKnockback);
            }
            ctx.Effects.Ring(target, buddha.PalmRadius * 1.3f, buddha.SlamColor, 0.4f);
            ctx.Effects.Ring(target, buddha.PalmRadius * 0.8f, Color.white, 0.25f);
            ctx.Effects.Smoke(target, buddha.PalmRadius * 0.9f, 0.6f, new Color(0.9f, 0.85f, 0.7f, 0.6f));
            if (buddha.ScreenShake > 0f) ctx.Shake.Add(buddha.ScreenShake, buddha.ShakeDuration);
            if (buddha.GroundCrack) MakeCracks();
            ctx.Audio.PlayAtPitch(Sfx.Explode, 0.6f, 0.9f, 0.03f);
        }

        // Jagged cracks from the impact: CrackBranches main ones spread evenly (with jitter), each a zigzag that
        // thins toward its tip and may fork side cracks.
        void MakeCracks()
        {
            cracks.Clear();
            crackCenter = target;
            crackAge = 0f;
            var n = buddha.CrackBranches;
            var length = buddha.PalmRadius * buddha.CrackLength;
            for (var b = 0; b < n; b++)
            {
                var angle = (b + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / n;
                Branch(Vector2.zero, angle, length * Random.Range(0.75f, 1.1f), buddha.CrackWidth, 0f, 1f, true);
            }
        }

        // One zigzag crack from `start` (relative to the center) going `angle`; its segments cover [from, to] of the
        // spreading time.
        void Branch(Vector2 start, float angle, float length, float width, float from, float to, bool canFork)
        {
            var segments = Random.Range(4, 7);
            var step = length / segments;
            var p = start;
            for (var s = 0; s < segments; s++)
            {
                angle += Random.Range(-0.45f, 0.45f);
                var next = p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * step * Random.Range(0.8f, 1.2f);
                var k0 = (float)s / segments;
                var k1 = (float)(s + 1) / segments;
                cracks.Add(new Crack
                {
                    A = p, B = next, Width = width * Mathf.Lerp(1f, 0.25f, k0),
                    From = Mathf.Lerp(from, to, k0), To = Mathf.Lerp(from, to, k1),
                });
                if (canFork && s > 0 && s < segments - 1 && Random.value < buddha.CrackForkChance)
                {
                    var side = Random.value < 0.5f ? -1f : 1f;
                    Branch(next, angle + side * Random.Range(0.5f, 0.9f), length * Random.Range(0.25f, 0.45f),
                        width * Mathf.Lerp(1f, 0.25f, k1) * 0.7f, Mathf.Lerp(from, to, k1), to, false);
                }
                p = next;
            }
        }

        // Cracks spread out in Crack Spread Time, glow gold for Crack Glow Time, then stay dark and fade out at
        // the end of Crack Duration. Drawn on the ground (under enemies and shadows).
        void DrawCracks(InstancedRenderer renderer)
        {
            if (cracks.Count == 0 || crackAge >= buddha.CrackDuration) return;
            var fade = Mathf.Clamp01((buddha.CrackDuration - crackAge) / Mathf.Min(0.8f, buddha.CrackDuration));
            var reveal = Mathf.Clamp01(crackAge / buddha.CrackSpreadTime);
            var squash = buddha.CrackSquash;

            if (buddha.CraterSize > 0f)
            {
                var cc = buddha.CraterColor;
                cc.a *= fade;
                var cr = buddha.PalmRadius * buddha.CraterSize;
                renderer.Ellipse(RenderLayer.Decorations, crackCenter, new Vector2(cr * 2f, cr * 2f * squash), cc);
            }

            var dark = buddha.CrackColor;
            dark.a *= fade;
            var glowK = buddha.CrackGlowTime > 0f ? 1f - Mathf.Clamp01(crackAge / buddha.CrackGlowTime) : 0f;
            var glow = buddha.CrackGlowColor;
            glow.a *= glowK;
            foreach (var c in cracks)
            {
                if (c.From >= reveal) continue;
                var b = c.To <= reveal ? c.B : Vector2.Lerp(c.A, c.B, (reveal - c.From) / Mathf.Max(0.0001f, c.To - c.From));
                var a = crackCenter + new Vector2(c.A.x, c.A.y * squash);
                var e = crackCenter + new Vector2(b.x, b.y * squash);
                renderer.Line(RenderLayer.Decorations, a, e, c.Width, dark);
                if (glowK > 0f) renderer.Line(RenderLayer.Decorations, a, e, c.Width * 0.4f, glow);
            }
        }

        public override void Draw(InstancedRenderer renderer, CompanionContext ctx)
        {
            base.Draw(renderer, ctx);
            { var keepAlpha = renderer.AlphaScale; renderer.AlphaScale = 1f; DrawCracks(renderer); DrawPalm(renderer, ctx); renderer.AlphaScale = keepAlpha; } // effects stay solid when companions are see-through
            DrawUltBar(renderer);
        }

        void DrawPalm(InstancedRenderer renderer, CompanionContext ctx)
        {
            if (phase == Phase.Recharge) return;
            var r = buddha.PalmRadius;
            var sprite = ctx.Sprites.BuddhaPalm;

            // Shadow + golden warning ring: darken / close in until the palm lands.
            float shadow;
            switch (phase)
            {
                case Phase.Warn: shadow = buddha.WarnTime > 0f ? Mathf.Clamp01(phaseTime / buddha.WarnTime) * 0.8f : 0.8f; break;
                case Phase.Drop: shadow = 0.8f + 0.2f * Mathf.Clamp01(phaseTime / buddha.DropTime); break;
                default: shadow = 1f - Mathf.Clamp01((phaseTime - buddha.HoldTime) / 0.35f); break;
            }
            var sc = buddha.ShadowColor;
            sc.a *= shadow;
            renderer.Ellipse(RenderLayer.Shadows, target, new Vector2(r * 2f, r * 1.3f), sc);
            if (phase == Phase.Warn)
            {
                var ring = buddha.WarnRingColor;
                ring.a *= 0.5f + 0.5f * Mathf.Sin(Time.time * 16f);
                var shrink = Mathf.Lerp(1.25f, 1f, Mathf.Clamp01(phaseTime / Mathf.Max(0.05f, buddha.WarnTime)));
                renderer.Ring(RenderLayer.Effects, target, r * shrink, 0.06f, ring);
                return;
            }

            // The palm: falls from Drop Height, then stays pressed and fades.
            float lift, alpha;
            if (phase == Phase.Drop)
            {
                var t = Mathf.Clamp01(phaseTime / buddha.DropTime);
                lift = (1f - t * t) * buddha.DropHeight; // speeds up as it falls
                alpha = Mathf.Clamp01(t * 3f);
            }
            else
            {
                lift = 0f;
                alpha = 1f - Mathf.Clamp01((phaseTime - buddha.HoldTime) / 0.35f);
            }
            var at = target + new Vector2(0f, lift); // centered on the hit circle (Palm Radius) once it lands
            var tint = new Color(1f, 1f, 1f, alpha);
            // The hand fills about 80% of the picture width: size it so the hand is as wide as the hit circle.
            var height = buddha.PalmFitsRadius && sprite != null
                ? r * 2f / 0.8f * sprite.rect.height / sprite.rect.width
                : buddha.PalmSize;
            // The hand sits a little left of / above the picture center (the thumb is on the left): nudge it back.
            if (sprite != null) at += new Vector2(0.041f * height * sprite.rect.width / sprite.rect.height, -0.033f * height);
            if (sprite != null) renderer.Sprite(RenderLayer.Effects, sprite, at, height, tint);
            else renderer.Circle(RenderLayer.Effects, target, r, new Color(1f, 0.82f, 0.3f, 0.6f * alpha));
        }

        // Countdown bar under its feet (same look as the Monkey King's): fills while recharging, blinks when ready,
        // full and bright while the palm warns / falls.
        void DrawUltBar(InstancedRenderer renderer)
        {
            if (buddha.BarWidth <= 0f) return;
            var r = Radius * Data.BodyScale;
            var center = new Vector2(Position.x, Position.y - r + buddha.BarOffsetY);
            var size = new Vector2(buddha.BarWidth, buddha.BarHeight);
            if (buddha.BarOutline > 0f)
                renderer.Rect(RenderLayer.Overlay, center, size + new Vector2(buddha.BarOutline * 2f, buddha.BarOutline * 2f), Color.black);
            float fill;
            var color = buddha.BarColor;
            if (phase != Phase.Recharge)
            {
                fill = phase == Phase.Hold ? 0f : 1f;
                color = buddha.BarReadyColor;
            }
            else
            {
                fill = ultStarted ? 1f - Mathf.Clamp01(ultTimer / Mathf.Max(0.05f, ultCycle)) : 0f;
                if (ultStarted && ultTimer <= 0f)
                    color = Color.Lerp(buddha.BarColor, buddha.BarReadyColor, 0.5f + 0.5f * Mathf.Sin(Time.time * 14f));
                else if (ultTimer < 1f)
                    color = Color.Lerp(color, Color.white, 0.35f + 0.35f * Mathf.Sin(Time.time * 18f));
            }
            renderer.Bar(RenderLayer.Overlay, center, size, fill, buddha.BarBackground, color);
        }

        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx)
        {
            base.DrawAttackArea(renderer, ctx);
            renderer.Ring(RenderLayer.Overlay, ctx.Player.Position, buddha.UltRange, 0.03f, new Color(1f, 0.85f, 0.3f, 0.35f));
            if (phase != Phase.Recharge)
                renderer.Ring(RenderLayer.Overlay, target, buddha.PalmRadius, 0.04f, new Color(1f, 0.35f, 0.25f, 0.9f));
        }

        protected override SpriteAnim Look(CompanionContext ctx) => ctx.Sprites.Buddha;

        protected override Sprite PickFrame(SpriteAnim anim)
        {
            if ((phase == Phase.Warn || phase == Phase.Drop) && anim.Frames.Length > PalmFrame) return anim.Frames[PalmFrame];
            return base.PickFrame(anim);
        }
    }
}
