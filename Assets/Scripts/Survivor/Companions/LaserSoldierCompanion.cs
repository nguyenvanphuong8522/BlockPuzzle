using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Art: companion_lasersoldier_0..3 (idle), 4 (blink); weapon_laserrifle (points right).
    // Locks the nearest enemy in range and keeps a blue-white laser on it until it dies. Damage ramps up the longer the
    // beam stays on the same enemy (Max Ramp after Ramp Time). An enemy leaving the range is dropped for the nearest
    // other one. Numbers: LaserSoldier.asset.
    public sealed class LaserSoldierCompanion : Companion
    {
        readonly LaserSoldierData data;
        public LaserSoldierCompanion(LaserSoldierData data) : base(data) => this.data = data;

        float Radius => 0.4f * Data.BodyScale;
        const int IdleFrames = 4, BlinkFrame = 4;
        const float IdleFps = 6f, BlinkEvery = 3.1f, BlinkTime = 0.13f;

        readonly List<int> found = new List<int>(1);
        int targetIndex = -1, targetId = -1;
        float beamTime;       // seconds on the current target (drives the ramp)
        float tickTimer;
        float retarget;       // pause before turning on a new target
        float soundTimer;
        float beamFade;       // 0..1, beam fades in/out
        Vector2 aim = Vector2.right;
        Vector2 hitPoint;

        public override float SightRadius(CompanionContext ctx) => At(data.Range);

        bool AimsLeft => aim.x < 0f;
        Vector2 Hands => Position + new Vector2(ShownFacingLeft ? -0.17f : 0.17f, -0.02f) * Data.BodyScale;
        Vector2 GunCenter => Hands + aim * data.GripOffset;
        Vector2 Muzzle => GunCenter + aim * data.MuzzleOffset;
        bool Firing => targetIndex >= 0 && retarget <= 0f;
        float Ramp => Mathf.Clamp01(beamTime / Mathf.Max(0.05f, At(data.RampTime)));

        public override void Tick(float dt, CompanionContext ctx)
        {
            var enemies = ctx.Enemies;
            var range = At(data.Range);

            // Still the same enemy, alive and in range? Otherwise pick the nearest one.
            if (targetIndex >= 0)
            {
                if (targetIndex >= enemies.Count || enemies.Id[targetIndex] != targetId) targetIndex = Find(enemies, targetId);
                if (targetIndex >= 0 && (!enemies.IsAlive(targetIndex) ||
                                         (enemies.Position[targetIndex] - Position).sqrMagnitude > range * range))
                    targetIndex = -1;
            }
            if (targetIndex < 0)
            {
                enemies.FindNearest(Position, range, 1, found);
                if (found.Count > 0)
                {
                    targetIndex = found[0];
                    targetId = enemies.Id[targetIndex];
                    beamTime *= data.KeepRampOnSwitch;
                    retarget = data.RetargetDelay;
                    tickTimer = 0f;
                }
                else beamTime = 0f;
            }

            beamFade = Mathf.MoveTowards(beamFade, Firing ? 1f : 0f, dt * 8f);
            if (targetIndex < 0) return;

            var targetPos = enemies.Position[targetIndex];
            var want = targetPos - Muzzle;
            if (want.sqrMagnitude > 0.0001f)
            {
                var a = Mathf.Atan2(aim.y, aim.x);
                var b = Mathf.Atan2(want.y, want.x);
                a = Mathf.MoveTowardsAngle(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg, data.AimTurnSpeed * 57.3f * dt) * Mathf.Deg2Rad;
                aim = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            hitPoint = targetPos;

            if (retarget > 0f)
            {
                retarget -= dt;
                return;
            }

            beamTime += dt;
            tickTimer -= dt;
            if (tickTimer <= 0f)
            {
                var interval = data.TickInterval;
                tickTimer += interval;
                if (tickTimer < 0f) tickTimer = 0f;
                var multiplier = Mathf.Lerp(1f, At(data.MaxRamp), Ramp);
                var damage = At(data.Dps) * multiplier * interval * ctx.Player.Stats.Might / Mathf.Max(0.2f, ctx.Player.Stats.Haste);
                var dir = (targetPos - Position).normalized;
                enemies.Damage(targetIndex, damage, dir, data.Knockback, squashHit: false); // light push, no squash
            }
            soundTimer -= dt;
            if (soundTimer <= 0f)
            {
                soundTimer = 0.28f;
                ctx.Audio.PlayAtPitch(Sfx.Shoot, 1.8f + Ramp * 0.6f, 0.12f, 0.02f);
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
            renderer.Ellipse(RenderLayer.Shadows, new Vector2(Position.x, feet + 0.05f), new Vector2(Radius * 1.8f, Radius * 0.55f),
                new Color(0f, 0f, 0f, 0.22f));
            var anim = LevelLook(ctx, ctx.Sprites.LaserSoldier);
            if (anim != null && anim.Frames.Length > BlinkFrame && anim.Frames[0] != null)
                renderer.Sprite(RenderLayer.World, PickFrame(anim), new Vector2(Position.x, Position.y + Radius * 0.4f),
                    Radius * 2.6f, Color.white, flipX: Facing(AimsLeft), sortY: feet);
            else
                renderer.Circle(RenderLayer.World, Position, Radius, new Color(0.35f, 0.55f, 0.35f), 0f, feet);

            var angle = Mathf.Atan2(aim.y, aim.x);
            if (ctx.Sprites.LaserRifle != null)
                renderer.SpriteRotated(RenderLayer.World, LevelWeapon(ctx, ctx.Sprites.LaserRifle), GunCenter, data.GunSize, angle, Color.white,
                    flipY: AimsLeft, sortY: feet - 0.01f);
            else
                renderer.Streak(RenderLayer.World, GunCenter, 0.5f, 0.12f, angle, new Color(0.85f, 0.88f, 0.95f));

            // The beam stays solid when companions are see-through (only bodies fade).
            if (beamFade > 0.01f) DrawBeam(renderer);
        }

        Sprite PickFrame(SpriteAnim anim)
        {
            var t = Time.time + Slot * 1.37f;
            if (t % BlinkEvery < BlinkTime) return anim.Frames[BlinkFrame];
            return anim.Frames[(int)((Time.time + Slot * 0.3f) * IdleFps) % IdleFrames];
        }

        void DrawBeam(InstancedRenderer renderer) => LaserBeam.Draw(renderer, data.BeamStyle, Muzzle, hitPoint, Ramp, beamFade);

        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx) =>
            renderer.Ring(RenderLayer.Overlay, Position, At(data.Range), 0.02f, new Color(0.3f, 0.65f, 1f, 0.4f));
    }
}
