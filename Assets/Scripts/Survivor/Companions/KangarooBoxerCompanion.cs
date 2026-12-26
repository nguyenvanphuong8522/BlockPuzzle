using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Art: companion_kangaroo_0..3 (bouncing on its toes), 4 = punching, 5 = blink; projectile_boxingglove (points right).
    // Every Cooldown seconds it punches 1..3 red fists (a combo) at the nearest enemy: each fist flies Fist Reach and
    // hits up to Pierce enemies on its way with a strong push. With Dash To Target on (like the club pig) it first
    // dashes to that enemy, punches from there, waits Stay Time and runs back next to the hero; off = it punches from
    // its place. Numbers: KangarooBoxer.asset.
    public sealed class KangarooBoxerCompanion : Companion
    {
        const int IdleFrames = 4, PunchFrame = 4, BlinkFrame = 5;
        const float IdleFps = 7f, PunchPoseTime = 0.16f, BlinkEvery = 3.3f, BlinkTime = 0.13f, FadeTime = 0.1f;
        const float GloveLead = 0.165f; // red glove center ahead of the picture center, x Fist Size (art is 1.5:1)

        enum State { Home, Dash, Punch, Return }
        State state = State.Home;
        float stateTimer;          // dash: time left; punch: wait after the last fist
        int targetIndex, targetId;
        Vector2 targetPos;

        bool away;                 // this attack dashed out (else it punches from its place, glued to the hero)

        public override bool StaysHome => state == State.Home || (state == State.Punch && !away);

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
        int comboLeft, comboTotal;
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
            TickFists(dt, ctx); // fists keep flying on their own, also while it runs back
            switch (state)
            {
                case State.Home: TickHome(dt, ctx); break;
                case State.Dash: TickDash(dt, ctx); break;
                case State.Punch: TickPunch(dt, ctx); break;
                case State.Return: TickReturn(dt, ctx); break;
            }
        }

        void TickHome(float dt, CompanionContext ctx)
        {
            timer -= dt;
            if (timer > 0f) return;
            ctx.Enemies.FindNearest(Position, data.Range, 1, found);
            if (found.Count == 0) return;
            if (data.DashToTarget)
            {
                targetIndex = found[0];
                targetId = ctx.Enemies.Id[targetIndex];
                targetPos = ctx.Enemies.Position[targetIndex];
                state = State.Dash;
                away = true;
                stateTimer = data.MaxDashTime;
                ctx.Effects.Smoke(Position + new Vector2(0f, -Radius), 0.35f, 0.25f); // kick-off dust
                return;
            }
            // Punching from its place: the cooldown starts with the combo.
            away = false;
            timer = At(data.Cooldown) * ctx.Player.Stats.Haste;
            StartCombo(ctx);
        }

        void TickDash(float dt, CompanionContext ctx)
        {
            // Follow the target while it lives (indexes move when enemies die, so check the id).
            var enemies = ctx.Enemies;
            if (targetIndex < enemies.Count && enemies.Id[targetIndex] == targetId && enemies.IsAlive(targetIndex))
                targetPos = enemies.Position[targetIndex];

            var to = targetPos - Position;
            var distance = to.magnitude;
            if (distance > 0.001f)
            {
                aim = to / distance;
                facingLeft = aim.x < 0f;
            }
            var step = data.DashSpeed * dt;
            if (distance - data.DashStopDistance <= step || (stateTimer -= dt) <= 0f)
            {
                if (distance > data.DashStopDistance) Position += aim * (distance - data.DashStopDistance);
                StartCombo(ctx);
                return;
            }
            Position += aim * step;
        }

        // The whole combo goes at one target: the enemy it dashed to (if still alive), else the nearest one now.
        void StartCombo(CompanionContext ctx)
        {
            state = State.Punch;
            comboTotal = comboLeft = Mathf.Max(1, At(data.Punches));
            comboTimer = 0f;
            var enemies = ctx.Enemies;
            var dashTargetAlive = away && targetIndex < enemies.Count && enemies.Id[targetIndex] == targetId &&
                                  enemies.IsAlive(targetIndex);
            if (!dashTargetAlive)
            {
                enemies.FindNearest(Position, data.Range, 1, found);
                if (found.Count > 0)
                {
                    targetIndex = found[0];
                    targetId = enemies.Id[targetIndex];
                }
            }
            PunchDue(ctx);
        }

        // Every fist whose time has come (Combo Gap 0 = the whole combo in the same frame).
        void PunchDue(CompanionContext ctx)
        {
            while (comboLeft > 0 && comboTimer <= 0f) Punch(ctx);
        }

        void TickPunch(float dt, CompanionContext ctx)
        {
            if (comboLeft > 0)
            {
                comboTimer -= dt;
                PunchDue(ctx);
                return;
            }
            if (!away)
            {
                state = State.Home;
                return;
            }
            // Stay until every fist of the combo has finished flying, then Stay Time more, then run back.
            if (FistsFlying())
            {
                stateTimer = data.StayTime;
                return;
            }
            stateTimer -= dt;
            if (stateTimer <= 0f) state = State.Return;
        }

        bool FistsFlying()
        {
            foreach (var f in fists)
                if (f.Fade < 0f) return true;
            return false;
        }

        void TickReturn(float dt, CompanionContext ctx)
        {
            var toHome = Home - Position;
            var distance = toHome.magnitude;
            var step = data.ReturnSpeed * dt;
            if (distance <= step)
            {
                Position = Home;
                state = State.Home;
                timer = At(data.Cooldown) * ctx.Player.Stats.Haste; // cooldown counts once it is back
                return;
            }
            Position += toHome / distance * step;
            facingLeft = toHome.x < 0f;
        }

        // One fist of the combo, at the combo's target (where it is now; if it died, the fist keeps the last aim).
        // The fists of a combo fan out around that aim, Combo Spread degrees between two neighbouring fists (the fan is
        // centered on the aim), and leave alternately from the left and the right hand.
        void Punch(CompanionContext ctx)
        {
            var index = comboTotal - comboLeft; // 0 = first fist of the combo
            comboLeft--;
            comboTimer += data.ComboGap;
            if (comboLeft == 0) stateTimer = data.StayTime; // after the last fist: stay, then run back
            var enemies = ctx.Enemies;
            if (targetIndex < enemies.Count && enemies.Id[targetIndex] == targetId && enemies.IsAlive(targetIndex))
            {
                var to = enemies.Position[targetIndex] - Position;
                if (to.sqrMagnitude > 0.0001f) aim = to.normalized;
            }
            facingLeft = aim.x < 0f;
            punchPose = PunchPoseTime;

            var turn = (index - (comboTotal - 1) * 0.5f) * data.ComboSpread; // Combo Spread between neighbours
            var dir = (Vector2)(Quaternion.Euler(0f, 0f, turn) * aim);
            var hand = comboTotal > 1 ? (index % 2 == 0 ? -0.5f : 0.5f) * data.HandSpacing : 0f;
            var side = new Vector2(-aim.y, aim.x) * hand;
            fists.Add(new Fist
            {
                Pos = Position + aim * data.LaunchOffset + side, Dir = dir, HitsLeft = Mathf.Max(1, At(data.Pierce))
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
            if (state == State.Dash) // speed streak behind it while dashing
                renderer.Streak(RenderLayer.Effects, Position - aim * 0.6f, 1.2f, 0.35f, Mathf.Atan2(aim.y, aim.x),
                    new Color(1f, 1f, 1f, 0.35f));
            var anim = LevelLook(ctx, ctx.Sprites.Kangaroo);
            if (anim != null && anim.Frames.Length > BlinkFrame && anim.Frames[0] != null)
            {
                renderer.Sprite(RenderLayer.World, PickFrame(anim), new Vector2(Position.x, Position.y + r * 0.4f), r * 2.7f,
                    Color.white, flipX: Facing(facingLeft), sortY: feet);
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
            if (punchPose > 0f || state == State.Dash) return frames[PunchFrame];
            var t = Time.time + Slot * 1.37f;
            if (t % BlinkEvery < BlinkTime) return frames[BlinkFrame];
            return frames[(int)((Time.time + Slot * 0.3f) * IdleFps) % IdleFrames];
        }

        void DrawFists(InstancedRenderer renderer, CompanionContext ctx)
        {
            var glove = LevelWeapon(ctx, ctx.Sprites.BoxingGlove);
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
                // The glove art (96x64, points right) has its cuff on the left: the red glove's center is ~11% of the
                // width ahead of the picture's center. Shift it back so the glove sits on the hit circle (f.Pos).
                if (glove != null)
                    renderer.SpriteRotated(RenderLayer.Projectiles, glove, f.Pos - f.Dir * (GloveLead * data.FistSize), data.FistSize,
                        angle, tint, flipY: f.Dir.x < 0f);
                else
                    renderer.Circle(RenderLayer.Projectiles, f.Pos, data.FistSize * 0.45f, new Color(0.9f, 0.15f, 0.15f, alpha));
            }
        }

        // Debug (F3 "Hiện vùng chém"):
        //   - faint red ring: Range, where it looks for enemies (from its place next to the hero);
        //   - yellow lane: where a fist punched now along its aim would hit (Fist Reach long, 2 x Fist Radius wide),
        //     with the hit circle at its start and end;
        //   - bright circle on every flying fist: its real hit circle (Fist Radius).
        public override void DrawAttackArea(InstancedRenderer renderer, CompanionContext ctx)
        {
            renderer.Ring(RenderLayer.Overlay, Home, data.Range, 0.02f, new Color(1f, 0.4f, 0.3f, 0.4f));

            // One lane per fist of a combo at this level, at its Combo Spread angle and from its hand.
            var lane = new Color(1f, 0.9f, 0.3f, 0.55f);
            var total = Mathf.Max(1, At(data.Punches));
            var across = new Vector2(-aim.y, aim.x);
            for (var i = 0; i < total; i++)
            {
                var turn = (i - (total - 1) * 0.5f) * data.ComboSpread;
                var dir = (Vector2)(Quaternion.Euler(0f, 0f, turn) * aim);
                var hand = total > 1 ? (i % 2 == 0 ? -0.5f : 0.5f) * data.HandSpacing : 0f;
                var start = Position + aim * data.LaunchOffset + across * hand;
                var end = start + dir * data.FistReach;
                var side = new Vector2(-dir.y, dir.x) * data.FistRadius;
                renderer.Line(RenderLayer.Overlay, start + side, end + side, 0.04f, lane);
                renderer.Line(RenderLayer.Overlay, start - side, end - side, 0.04f, lane);
                renderer.Ring(RenderLayer.Overlay, end, data.FistRadius, 0.12f, lane);
            }
            if (data.DashToTarget && state == State.Dash)
                renderer.Ring(RenderLayer.Overlay, targetPos, data.DashStopDistance, 0.03f, new Color(0.4f, 0.8f, 1f, 0.6f));

            foreach (var f in fists)
                if (f.Fade < 0f)
                    renderer.Ring(RenderLayer.Overlay, f.Pos, data.FistRadius, 0.2f, new Color(1f, 0.2f, 0.15f, 0.95f));
        }
    }
}
