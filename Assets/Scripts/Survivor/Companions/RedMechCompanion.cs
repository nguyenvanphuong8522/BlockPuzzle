using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Art: companion_redmech_0..3 (hovering, thrusters flicker), 4 = firing (chest core blazing).
    // Fusion: lightning orb + laser soldier (RedMech.asset). Lasers from the chest core at up to Max Targets enemies at once;
    // each beam keeps its own enemy until it dies or leaves the range, and heats up (more damage) the longer it stays.
    public sealed class RedMechCompanion : Companion
    {
        readonly RedMechData data;
        public RedMechCompanion(RedMechData data) : base(data) => this.data = data;

        float Radius => 0.42f * Data.BodyScale;
        const int IdleFrames = 4, FireFrame = 4;
        const float IdleFps = 8f;

        sealed class Beam
        {
            public int Index, Id;
            public float Time;      // seconds on this enemy (ramp)
            public float Tick;
            public float Delay;     // pause before it turns on
            public float Fade;
            public float Seed;
            public Vector2 Hit;
            public bool Dropped;    // fading out after losing its enemy
        }

        readonly List<Beam> beams = new List<Beam>(32);
        readonly List<int> found = new List<int>(48);
        readonly HashSet<int> taken = new HashSet<int>();
        float soundTimer;
        bool facingLeft;

        public override float SightRadius(CompanionContext ctx) => data.Range;

        Vector2 Body => Position + new Vector2(0f, data.HoverHeight + Mathf.Sin(Time.time * 2.6f + Slot) * data.BobAmount);
        Vector2 Chest => Body + new Vector2(ShownFacingLeft ? -data.ChestOffset.x : data.ChestOffset.x, data.ChestOffset.y) * Data.BodyScale;

        public override void Tick(float dt, CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            var rangeSq = data.Range * data.Range;

            // Keep the beams whose enemy is still alive and in range; the others fade out.
            taken.Clear();
            for (var k = beams.Count - 1; k >= 0; k--)
            {
                var b = beams[k];
                if (b.Dropped)
                {
                    b.Fade -= dt * 8f;
                    if (b.Fade <= 0f) beams.RemoveAt(k);
                    continue;
                }
                if (b.Index >= enemies.Count || enemies.Id[b.Index] != b.Id) b.Index = Find(enemies, b.Id);
                if (b.Index < 0 || !enemies.IsAlive(b.Index) || (enemies.Position[b.Index] - Position).sqrMagnitude > rangeSq)
                {
                    b.Dropped = true;
                    continue;
                }
                taken.Add(b.Id);
            }

            // Fill up to Max Targets with the nearest enemies not targeted yet.
            var active = taken.Count;
            if (active < data.MaxTargets)
            {
                enemies.FindNearest(Position, data.Range, data.MaxTargets + active, found);
                foreach (var e in found)
                {
                    if (active >= data.MaxTargets) break;
                    var id = enemies.Id[e];
                    if (taken.Contains(id)) continue;
                    beams.Add(new Beam { Index = e, Id = id, Delay = data.RetargetDelay, Seed = Random.value * 10f, Hit = enemies.Position[e] });
                    taken.Add(id);
                    active++;
                }
            }

            // Damage and aim.
            var might = ctx.Player.Stats.Might / Mathf.Max(0.2f, ctx.Player.Stats.Haste);
            var sumX = 0f;
            var firing = false;
            foreach (var b in beams)
            {
                if (b.Dropped) continue;
                b.Hit = enemies.Position[b.Index];
                sumX += b.Hit.x - Position.x;
                if (b.Delay > 0f)
                {
                    b.Delay -= dt;
                    continue;
                }
                firing = true;
                b.Fade = Mathf.Min(1f, b.Fade + dt * 8f);
                b.Time += dt;
                b.Tick -= dt;
                if (b.Tick > 0f) continue;
                b.Tick += data.TickInterval;
                if (b.Tick < 0f) b.Tick = 0f;
                var ramp = Mathf.Clamp01(b.Time / data.RampTime);
                var damage = data.Dps * Mathf.Lerp(1f, data.MaxRamp, ramp) * data.TickInterval * might;
                var dir = (b.Hit - Position).normalized;
                enemies.Damage(b.Index, damage, dir, data.Knockback, squashHit: false); // light push, no squash
            }
            if (active > 0) facingLeft = sumX < 0f;

            if (firing)
            {
                soundTimer -= dt;
                if (soundTimer <= 0f)
                {
                    soundTimer = 0.3f;
                    ctx.Audio.PlayAtPitch(Sfx.Shoot, 1.5f, 0.14f, 0.02f);
                }
            }
        }

        static int Find(EnemySystem enemies, int id)
        {
            for (var i = 0; i < enemies.Count; i++)
                if (enemies.Id[i] == id) return i;
            return -1;
        }

        public override void Draw(InstancedRenderer renderer, CompanionContext ctx)
        {
            var feet = Position.y - Radius;
            renderer.Ellipse(RenderLayer.Shadows, new Vector2(Position.x, feet + 0.05f), new Vector2(Radius * 1.8f, Radius * 0.5f),
                new Color(0f, 0f, 0f, 0.22f));
            var firing = false;
            foreach (var b in beams) if (!b.Dropped && b.Delay <= 0f) { firing = true; break; }
            var anim = ctx.Sprites.RedMech;
            if (anim != null && anim.Frames.Length > FireFrame && anim.Frames[0] != null)
            {
                var frame = firing ? anim.Frames[FireFrame] : anim.Frames[(int)((Time.time + Slot * 0.3f) * IdleFps) % IdleFrames];
                renderer.Sprite(RenderLayer.World, frame, Body + new Vector2(0f, Radius * 0.35f), Radius * 2.7f, Color.white,
                    flipX: Facing(facingLeft), sortY: feet);
            }
            else renderer.Circle(RenderLayer.World, Body, Radius, new Color(0.85f, 0.2f, 0.2f), 0f, feet);

            var style = data.BeamStyle;
            var chest = Chest;
            foreach (var b in beams)
                if (b.Fade > 0.01f) LaserBeam.Draw(renderer, style, chest, b.Hit, Mathf.Clamp01(b.Time / data.RampTime), b.Fade, b.Seed);
        }

        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx) =>
            renderer.Ring(RenderLayer.Overlay, Position, data.Range, 0.02f, new Color(1f, 0.35f, 0.3f, 0.4f));
    }
}
