using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Archer in a conical straw hat (Archer.asset):
    //   - Normal shot: one arrow flies straight at the nearest enemy (it follows the target while it lives).
    //   - Every Volley Every-th shot: a volley of Volley Arrows curved arrows. Each takes a different enemy around the
    //     archer, nearest first; with fewer enemies than arrows the spare arrows are shared out over the same
    //     enemies again (5 arrows, 2 enemies = 3 + 2). The arrows bend out to the sides in a fan and still land
    //     on their enemy (a curve whose end follows the target).
    public class ArcherCompanion : Companion
    {
        protected readonly ArcherData data;
        public ArcherCompanion(ArcherData data) : base(data) => this.data = data;

        const int MaxVolley = 8;              // most targets a volley can look up at once
        const float MaxFlightTime = 1.6f;     // an arrow that lost its target drops after this
        const float ShotPoseTime = 0.22f;
        const int IdleFrames = 4, ShotFrame = 4, BlinkFrame = 5;
        const float IdleFps = 6f, BlinkEvery = 3.7f, BlinkTime = 0.13f;

        protected float Radius => 0.4f * Data.BodyScale;

        sealed class Arrow
        {
            public Vector2 Start, Position, Direction, TargetPos;
            public int TargetIndex, TargetId;
            public bool Curved;
            public float Bend;      // sideways bulge (world units, signed), curved arrows only
            public float T;         // 0..1 along the curve, curved arrows only
            public float Flight;
            public float Damage;
            public bool Done;       // hit / dropped: only its trail is still fading
            public readonly List<Vector3> Trail = new List<Vector3>(16); // x, y, time it passed there
        }

        readonly List<Arrow> arrows = new List<Arrow>();
        readonly Stack<Arrow> pool = new Stack<Arrow>();
        readonly List<int> found = new List<int>(MaxVolley);
        float timer = 0.5f;
        float clock;          // own time, for the trail points
        int shotCount;
        protected float shotPose;
        protected bool facingLeft;

        public override float SightRadius(CompanionContext ctx) => data.SightRange;

        protected Vector2 BowTip => Position + new Vector2(ShownFacingLeft ? -0.32f : 0.32f, 0.1f) * Data.BodyScale;

        public override void Tick(float dt, CompanionContext ctx)
        {
            shotPose -= dt;
            clock += dt;
            TickShoot(dt, ctx);
            var life = data.TrailLifetime;
            for (var i = arrows.Count - 1; i >= 0; i--)
            {
                var a = arrows[i];
                if (!a.Done)
                {
                    var flying = TickArrow(a, dt, ctx);
                    if (life > 0f) a.Trail.Add(new Vector3(a.Position.x, a.Position.y, clock));
                    a.Done = !flying;
                }
                // Trail points older than Trail Lifetime fade out; a finished arrow stays until its trail is gone.
                while (a.Trail.Count > 0 && clock - a.Trail[0].z > life) a.Trail.RemoveAt(0);
                if (!a.Done || a.Trail.Count > 0) continue;
                pool.Push(a);
                arrows.RemoveAt(i);
            }
        }

        void TickShoot(float dt, CompanionContext ctx)
        {
            timer -= dt;
            if (timer > 0f) return;
            var volley = (shotCount + 1) % Mathf.Max(1, data.VolleyEvery) == 0;
            var count = volley ? Mathf.Clamp(At(data.VolleyArrows), 1, MaxVolley) : 1;
            ctx.Enemies.FindNearest(Position, volley ? data.VolleyRange : data.SightRange, count, found);
            if (found.Count == 0) return;

            timer = At(data.Cooldown) * ctx.Player.Stats.Haste;
            shotCount++;
            shotPose = ShotPoseTime;
            facingLeft = ctx.Enemies.Position[found[0]].x < Position.x;
            var damage = At(data.Damage) * ctx.Player.Stats.Might;

            if (!volley)
            {
                Fire(ctx, found[0], false, 0f, damage);
                ctx.Audio.PlayAtPitch(Sfx.Throw, 1.5f, 0.45f, 0.08f);
                return;
            }

            // Volley: arrow k goes to enemy k % enemies, so spare arrows are shared out over the same enemies again.
            // The bends fan out from one side to the other so arrows to the same enemy take different curves.
            var targets = found.Count;
            for (var k = 0; k < count; k++)
            {
                var side = count == 1 ? 1f : Mathf.Lerp(-1f, 1f, k / (float)(count - 1));
                if (Mathf.Abs(side) < 0.15f) side = k % 2 == 0 ? 0.35f : -0.35f; // the middle one still bends a bit
                Fire(ctx, found[k % targets], true, side, damage * data.VolleyDamageMultiplier);
            }
            ctx.Effects.Ring(BowTip, 0.4f, new Color(1f, 0.9f, 0.5f, 0.8f), 0.18f);
            ctx.Audio.PlayAtPitch(Sfx.Throw, 1.25f, 0.6f, 0.08f);
        }

        void Fire(CompanionContext ctx, int target, bool curved, float side, float damage)
        {
            var a = pool.Count > 0 ? pool.Pop() : new Arrow();
            a.Start = a.Position = BowTip;
            a.TargetIndex = target;
            a.TargetId = ctx.Enemies.Id[target];
            a.TargetPos = ctx.Enemies.Position[target];
            a.Curved = curved;
            a.T = 0f;
            a.Flight = 0f;
            a.Damage = damage;
            a.Done = false;
            a.Trail.Clear();
            if (data.TrailLifetime > 0f) a.Trail.Add(new Vector3(a.Start.x, a.Start.y, clock));
            var to = a.TargetPos - a.Start;
            a.Bend = side * data.CurveAmount * to.magnitude;
            a.Direction = to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.right;
            arrows.Add(a);
        }

        // Returns false when the arrow is done.
        bool TickArrow(Arrow a, float dt, CompanionContext ctx)
        {
            a.Flight += dt;
            var enemies = ctx.Enemies;
            var alive = a.TargetIndex < enemies.Count && enemies.Id[a.TargetIndex] == a.TargetId && enemies.IsAlive(a.TargetIndex);
            if (alive) a.TargetPos = enemies.Position[a.TargetIndex];
            var reach = (alive ? enemies.Radius[a.TargetIndex] : 0f) + 0.1f;

            if (a.Curved)
            {
                // Quadratic curve Start -> control -> target; the control point sits beside the middle of the line.
                var chord = a.TargetPos - a.Start;
                var length = chord.magnitude;
                var normal = length > 0.001f ? new Vector2(-chord.y, chord.x) / length : Vector2.up;
                var control = a.Start + chord * 0.5f + normal * (a.Bend * 2f); // a curve bulges half its control offset
                var arcLength = length + Mathf.Abs(a.Bend) * 1.3f;            // rough length of the bent path
                a.T = Mathf.Min(1f, a.T + data.VolleyArrowSpeed * dt / Mathf.Max(0.5f, arcLength));
                var u = 1f - a.T;
                var previous = a.Position;
                a.Position = u * u * a.Start + 2f * u * a.T * control + a.T * a.T * a.TargetPos;
                var tangent = 2f * u * (control - a.Start) + 2f * a.T * (a.TargetPos - control);
                if (tangent.sqrMagnitude > 0.0001f) a.Direction = tangent.normalized;
                else if ((a.Position - previous).sqrMagnitude > 0f) a.Direction = (a.Position - previous).normalized;
                if (a.T < 1f && (a.TargetPos - a.Position).magnitude > reach)
                    return a.Flight < MaxFlightTime || Drop(a, ctx);
            }
            else
            {
                var to = a.TargetPos - a.Position;
                var dist = to.magnitude;
                var step = data.ArrowSpeed * dt;
                if (dist > reach + step)
                {
                    a.Direction = to / dist;
                    a.Position += a.Direction * step;
                    return a.Flight < MaxFlightTime || Drop(a, ctx);
                }
                a.Position = a.TargetPos;
            }

            if (!alive) return Drop(a, ctx); // target died on the way
            enemies.Damage(a.TargetIndex, a.Damage, a.Direction, data.Knockback);
            ctx.Effects.Burst(a.Position, 0.22f, new Color(1f, 0.9f, 0.6f, 0.9f), 0.1f);
            return false;
        }

        static bool Drop(Arrow a, CompanionContext ctx)
        {
            ctx.Effects.Burst(a.Position, 0.18f, new Color(0.9f, 0.8f, 0.6f, 0.6f), 0.1f);
            return false;
        }

        public override void Draw(InstancedRenderer renderer, CompanionContext ctx)
        {
            var feet = Position.y - Radius;
            renderer.Ellipse(RenderLayer.Shadows, new Vector2(Position.x, feet + 0.05f), new Vector2(Radius * 1.8f, Radius * 0.55f),
                new Color(0f, 0f, 0f, 0.22f));

            var anim = Look(ctx);
            if (anim != null && anim.Frames != null && anim.Frames.Length >= 6 && anim.Frames[0] != null)
                renderer.Sprite(RenderLayer.World, PickFrame(anim), new Vector2(Position.x, Position.y + Radius * 0.45f),
                    Radius * 2.8f, Color.white, flipX: Facing(facingLeft), sortY: feet);
            else
                renderer.Circle(RenderLayer.World, Position, Radius, new Color(0.55f, 0.75f, 0.35f), 0f, feet);

            foreach (var a in arrows)
            {
                DrawTrail(renderer, a);
                if (a.Done) continue;
                var angle = Mathf.Atan2(a.Direction.y, a.Direction.x);
                var sprite = ctx.Sprites.Arrow;
                if (sprite != null)
                {
                    var rect = sprite.rect;
                    var height = data.ArrowSize * rect.height / Mathf.Max(rect.width, rect.height); // size = length
                    renderer.SpriteRotated(RenderLayer.Projectiles, sprite, a.Position, height, angle, Color.white);
                }
                else
                    renderer.Streak(RenderLayer.Projectiles, a.Position, data.ArrowSize, 0.08f, angle, new Color(0.55f, 0.35f, 0.2f));
            }
        }

        // The path the arrow flew over the last Trail Lifetime seconds: newest end full color / width, oldest faded out.
        void DrawTrail(InstancedRenderer renderer, Arrow a)
        {
            var life = data.TrailLifetime;
            if (life <= 0f || data.TrailWidth <= 0f || a.Trail.Count < 2) return;
            for (var k = 1; k < a.Trail.Count; k++)
            {
                var from = a.Trail[k - 1];
                var to = a.Trail[k];
                var fade = Mathf.Clamp01(1f - (clock - to.z) / life);
                if (fade <= 0f) continue;
                var color = data.TrailColor;
                color.a *= fade;
                renderer.Line(RenderLayer.Projectiles, new Vector2(from.x, from.y), new Vector2(to.x, to.y),
                    data.TrailWidth * (0.35f + 0.65f * fade), color);
            }
        }

        // Debug "Hiện vùng đánh đệ tử": straight-shot sight, volley reach.
        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx)
        {
            renderer.Ring(RenderLayer.Overlay, Position, data.VolleyRange, 0.03f, new Color(0.6f, 1f, 0.4f, 0.45f));
        }

        // Its frames (a fusion that shoots the same way has its own look).
        protected virtual SpriteAnim Look(CompanionContext ctx) => LevelLook(ctx, ctx.Sprites.Archer);

        protected virtual Sprite PickFrame(SpriteAnim anim)
        {
            var frames = anim.Frames;
            if (shotPose > 0f) return frames[ShotFrame];
            var t = Time.time + Slot * 1.37f;
            if (t % BlinkEvery < BlinkTime) return frames[BlinkFrame];
            return frames[(int)((Time.time + Slot * 0.3f) * IdleFps) % IdleFrames];
        }
    }
}
