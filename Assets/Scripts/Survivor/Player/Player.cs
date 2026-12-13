using System;
using R3;
using UnityEngine;

namespace Survivor
{
    // Plain C# object: the player is data + logic, drawn by InstancedRenderer like everything else.
    public sealed class Player : IDisposable
    {
        public Vector2 Position { get; set; }
        public Vector2 Facing { get; private set; } = Vector2.right;
        public float Radius { get; }
        public PlayerStats Stats { get; }
        public ReactiveProperty<float> Hp { get; }
        public bool IsDead => Hp.Value <= 0f;
        public float HurtFlash { get; private set; }
        public bool IsMoving { get; private set; }

        // Depth key for the World layer: where the feet touch the ground.
        public float FeetY => Position.y - Radius;

        readonly float hurtCooldown;
        readonly DebugSettings debug;
        readonly SpriteCatalog sprites;
        readonly AudioService audio;
        readonly HapticsService haptics;
        readonly DamageNumberSystem damageNumbers;
        readonly BloodSystem blood;
        readonly ChapterService chapters; // chapter difficulty: damage taken x Damage Taken Scale
        readonly PlayerTuning tuning;
        readonly MapArea map;
        float hurtTimer;

        public Player(GameConfig config, PlayerTuning tuning, DebugSettings debug, SpriteCatalog sprites, AudioService audio,
            HapticsService haptics, DamageNumberSystem damageNumbers, BloodSystem blood,
            ChapterService chapters, TalentService talents, MapArea map, EquipmentService equipment)
        {
            this.map = map;
            Position = map.Start; // the middle of a walled map
            this.damageNumbers = damageNumbers;
            this.blood = blood;
            this.chapters = chapters;
            this.tuning = tuning;
            Stats = new PlayerStats(tuning);
            talents.ApplyTo(Stats); // Home > Cường hóa bonuses, before HP is filled
            equipment.ApplyTo(Stats); // Home > Trang bị: worn gear
            Radius = config.PlayerRadius;
            hurtCooldown = config.PlayerHurtCooldown;
            this.debug = debug;
            this.sprites = sprites;
            this.audio = audio;
            this.haptics = haptics;
            Hp = new ReactiveProperty<float>(Stats.MaxHp);
        }

        public void Tick(Vector2 move, float dt)
        {
            hurtTimer -= dt;
            HurtFlash -= dt;
            // Regeneration (Bình Hồi Phục item): quiet heal, no plus-sign effect.
            if (Stats.HpRegen > 0f && !IsDead && Hp.Value < Stats.MaxHp)
                Hp.Value = Mathf.Min(Stats.MaxHp, Hp.Value + Stats.HpRegen * dt);
            IsMoving = move.sqrMagnitude >= 0.0001f;
            TickMoveArrow(move, dt);
            if (!IsMoving) return;
            if (move.sqrMagnitude > 1f) move.Normalize();
            Position = map.Bounds.Confine(Position, Position + move * Stats.MoveSpeed * dt, Radius); // map walls
            Facing = move.normalized;
        }

        // Direction arrow (PlayerTuning > Mũi tên hướng đi): eases toward the walking direction, fades in / out.
        float arrowAngle; // degrees, 0 = right
        float arrowAlpha;

        void TickMoveArrow(Vector2 move, float dt)
        {
            if (dt <= 0f) return;
            var fade = dt / Mathf.Max(0.01f, tuning.MoveArrowFadeTime);
            arrowAlpha = Mathf.MoveTowards(arrowAlpha, IsMoving ? 1f : 0f, fade);
            if (!IsMoving) return;
            var target = Mathf.Atan2(move.y, move.x) * Mathf.Rad2Deg;
            arrowAngle = arrowAlpha <= fade + 0.001f
                ? target // was hidden: appear already pointing the right way
                : Mathf.LerpAngle(arrowAngle, target, 1f - Mathf.Exp(-tuning.MoveArrowTurnSharpness * dt));
        }

        void DrawMoveArrow(InstancedRenderer renderer)
        {
            if (!tuning.MoveArrow || arrowAlpha <= 0.01f || sprites.UiArrow == null) return;
            var rad = arrowAngle * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            var center = Position + new Vector2(0f, tuning.MoveArrowCenterY);
            var color = tuning.MoveArrowColor;
            color.a *= arrowAlpha;
            renderer.SpriteRotated(tuning.MoveArrowOnTop ? RenderLayer.Overlay : RenderLayer.Shadows, sprites.UiArrow,
                center + dir * tuning.MoveArrowDistance, tuning.MoveArrowSize, rad, color);
        }

        // Run resume (RunSaveService): puts the hero back where and how it was.
        public void Restore(Vector2 position, Vector2 facing, float hp)
        {
            Position = position;
            if (facing.sqrMagnitude > 0.0001f) Facing = facing.normalized;
            Hp.Value = Mathf.Clamp(hp, 1f, Stats.MaxHp);
        }

        // Seconds since HP reached 0 (counted by TickDeath while GameController plays the death animation).
        public float DeathTime { get; private set; }

        // Replaces Tick once dead: no movement, no regen, only the death animation clock.
        public void TickDeath(float dt)
        {
            HurtFlash -= dt;
            IsMoving = false;
            DeathTime += dt;
        }

        // Back from the dead (revive popup): HP to a fraction of max, a moment of invulnerability, the heal effect.
        public void Revive(float hpFraction, float invulnerableSeconds)
        {
            DeathTime = 0f;
            HurtFlash = 0f;
            Hp.Value = Mathf.Clamp(Stats.MaxHp * hpFraction, 1f, Stats.MaxHp);
            hurtTimer = Mathf.Max(hurtTimer, invulnerableSeconds);
            PlayHealEffect();
        }

        // Short invulnerability after each hit so a crowd can't drain HP in one frame.
        public void TryHurt(float damage)
        {
            if (hurtTimer > 0f || IsDead) return;
            // Armor (Giáp item): takes less damage, never below 1 so a hit always counts.
            var reduction = Stats.DamageReduction; // items, capped by their Cap
            damage = Mathf.Max(1f, damage * chapters.Current.DamageTakenScale * (1f - reduction) * (1f - Stats.Defense));
            hurtTimer = hurtCooldown;
            HurtFlash = 0.12f;
            audio.Play(Sfx.Hurt, 0.6f, 0.08f, 0.2f);
            haptics.PlayHit(); // phone / gamepad vibration (also in god mode, so it can be tuned)
            blood.Hero(Position, Radius); // enemy touch or shot (also in god mode)
            damageNumbers.SpawnHurt(Position + new Vector2(0.75f, Radius * 1.2f), damage); // red number, beside the marker (also in god mode)
            if (debug.GodMode || debug.SessionGodMode) return; // still flashes, so you can see you were hit
            Hp.Value = Mathf.Max(0f, Hp.Value - damage);
        }

        public void Heal(float amount)
        {
            if (IsDead) return; // no coming back during the death animation
            Hp.Value = Mathf.Min(Stats.MaxHp, Hp.Value + amount);
            PlayHealEffect();
        }

        // ---- Heal effect: plus signs floating up around the hero. Positions are stored RELATIVE to the hero
        // (like child objects), so they keep following while the hero runs. Settings in PlayerTuning. ----
        const int MaxHealFx = 64;
        readonly Vector2[] healFxOffset = new Vector2[MaxHealFx];
        readonly float[] healFxStart = new float[MaxHealFx];
        readonly float[] healFxSpeed = new float[MaxHealFx];
        readonly float[] healFxPhase = new float[MaxHealFx];
        int healFxNext;

        void PlayHealEffect()
        {
            var n = Mathf.Min(tuning.HealFxCount, MaxHealFx);
            for (var k = 0; k < n; k++)
            {
                var i = healFxNext;
                healFxNext = (healFxNext + 1) % MaxHealFx;
                // Spread around the body, starting low; each one a little late so they rise as a stream.
                healFxOffset[i] = new Vector2(UnityEngine.Random.Range(-1f, 1f) * tuning.HealFxSpread, UnityEngine.Random.Range(-0.6f, 0.2f));
                healFxStart[i] = Time.time + k * 0.03f;
                healFxSpeed[i] = tuning.HealFxRise * UnityEngine.Random.Range(0.75f, 1.25f);
                healFxPhase[i] = UnityEngine.Random.Range(0f, 6.28f);
            }
        }

        void DrawHealEffect(InstancedRenderer renderer)
        {
            var life = tuning.HealFxDuration;
            var now = Time.time;
            var brush = renderer.Brush(RenderLayer.Effects, sprites.HealPlus);
            for (var i = 0; i < MaxHealFx; i++)
            {
                var age = now - healFxStart[i];
                if (age < 0f || age > life || healFxStart[i] == 0f) continue;
                var t = age / life;
                var local = healFxOffset[i] + new Vector2(Mathf.Sin(healFxPhase[i] + age * 6f) * 0.08f, healFxSpeed[i] * age);
                var at = Position + local; // follows the hero
                var pop = t < 0.15f ? t / 0.15f : 1f;                   // grow in
                var size = tuning.HealFxSize * pop * (1f - 0.3f * t);
                var tint = tuning.HealFxTint;
                tint.a *= t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;       // fade out
                if (brush.IsValid) renderer.Draw(brush, at, size, tint);
                else
                {
                    var green = new Color(0.3f, 0.85f, 0.4f, tint.a);
                    renderer.Rect(RenderLayer.Effects, at, new Vector2(size, size * 0.3f), green);
                    renderer.Rect(RenderLayer.Effects, at, new Vector2(size * 0.3f, size), green);
                }
            }
        }

        public void IncreaseMaxHp(float amount)
        {
            Stats.Add(HeroStat.Hp, StatLayer.Run, amount);
            Heal(amount);
        }

        const float BlinkEvery = 3.5f, BlinkTime = 0.13f;

        // hero_idle_0..3 loop, last frame = blink. Falls back to a walk frame if the idle art is missing.
        Sprite IdleFrame()
        {
            var idle = sprites.PlayerIdle;
            if (idle == null || idle.IsEmpty || idle.Frames.Length < 2)
                return sprites.Player.Frames[sprites.Player.Frames.Length > 1 ? 1 : 0];
            var loop = idle.Frames.Length - 1;
            if (Time.time % BlinkEvery < BlinkTime) return idle.Frames[loop];
            return idle.Frames[(int)(Time.time * idle.Fps) % loop];
        }

        // Death animation, t = 0..1 over PlayerTuning.DeathDuration: a small hop with a white flash, then the hero tips
        // over towards where it faced (pivot on the feet), lies there blinking and fades out. Eyes closed = the idle
        // blink frame. HP bar and marker are not drawn.
        void DrawDeath(InstancedRenderer renderer)
        {
            var t = Mathf.Clamp01(DeathTime / Mathf.Max(0.01f, tuning.DeathDuration));
            const float HopEnd = 0.18f, FallEnd = 0.45f, FadeStart = 0.55f;
            var hop = t < HopEnd ? Mathf.Sin(t / HopEnd * Mathf.PI) * Radius * 0.35f : 0f;
            var fall = t < HopEnd ? 0f : Mathf.Clamp01((t - HopEnd) / (FallEnd - HopEnd));
            fall = 1f - (1f - fall) * (1f - fall);                                   // ease out
            if (t > FallEnd && t < FallEnd + 0.08f) hop = Mathf.Sin((t - FallEnd) / 0.08f * Mathf.PI) * Radius * 0.08f; // little bounce on landing
            var alpha = t < FadeStart ? 1f : 1f - (t - FadeStart) / (1f - FadeStart);
            if (t > FadeStart && (int)((t - FadeStart) * 18f) % 2 == 1) alpha *= 0.35f; // blinking while it fades
            var flash = t < HopEnd || HurtFlash > 0f ? 1f : 0f;

            renderer.Ellipse(RenderLayer.Shadows, Position + new Vector2(0f, -Radius * 0.9f),
                new Vector2(Radius * (1.8f + 0.8f * fall), Radius * 0.6f), new Color(0f, 0f, 0f, 0.25f * alpha));
            if (alpha <= 0.001f) return;

            var left = Facing.x < 0f;
            var tint = new Color(1f, 1f, 1f, alpha);
            if (sprites.Player != null && !sprites.Player.IsEmpty)
            {
                var idle = sprites.PlayerIdle;
                var frame = idle != null && !idle.IsEmpty && idle.Frames.Length >= 2 ? idle.Frames[idle.Frames.Length - 1] // eyes shut
                    : sprites.Player.Frames[0];
                var height = Radius * 2f * sprites.SpriteScale;
                var feet = Position + new Vector2(0f, Radius * 0.35f - height * 0.5f + hop);
                var angle = (left ? 1f : -1f) * fall * Mathf.PI * 0.5f;         // tips over towards where it faced
                var center = feet + new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * (height * 0.5f);
                // SpriteRotated has no flipX: rotating by 180 degrees + flipY is the same as a horizontal mirror.
                renderer.SpriteRotated(RenderLayer.World, frame, center, height, left ? angle + Mathf.PI : angle, tint,
                    flipY: left, flash: flash, sortY: FeetY);
            }
            else
            {
                renderer.Circle(RenderLayer.World, Position + new Vector2(0f, hop), Radius * (1f - 0.3f * fall),
                    new Color(0.35f, 0.75f, 1f, alpha), flash, FeetY);
            }
            DrawHealEffect(renderer);
        }

        public void Draw(InstancedRenderer renderer)
        {
            if (IsDead)
            {
                DrawDeath(renderer);
                return;
            }
            var flash = HurtFlash > 0f ? 1f : 0f;
            renderer.Ellipse(RenderLayer.Shadows, Position + new Vector2(0f, -Radius * 0.9f), new Vector2(Radius * 1.8f, Radius * 0.6f),
                new Color(0f, 0f, 0f, 0.25f));
            DrawMoveArrow(renderer);
            if (sprites.Player != null && !sprites.Player.IsEmpty)
            {
                // Walk cycle while moving, breathing idle loop (with a blink now and then) when standing still.
                var frame = IsMoving ? sprites.Player.Frame(Time.time) : IdleFrame();
                renderer.Sprite(RenderLayer.World, frame, Position + new Vector2(0f, Radius * 0.35f),
                    Radius * 2f * sprites.SpriteScale, Color.white, flipX: Facing.x < 0f, flash: flash, sortY: FeetY);
            }
            else
            {
                renderer.Circle(RenderLayer.World, Position, Radius, new Color(0.35f, 0.75f, 1f), flash, FeetY);
                renderer.Circle(RenderLayer.World, Position + Facing * Radius * 0.55f, Radius * 0.28f, Color.white, 0f, FeetY - 0.001f);
            }

            if (debug.ShowPickupRange)
            {
                var r = Stats.MagnetRadius;
                renderer.Circle(RenderLayer.Shadows, Position, r, new Color(0.3f, 0.8f, 1f, 0.12f));
                renderer.Ring(RenderLayer.Overlay, Position, r, 0.04f, new Color(0.3f, 0.8f, 1f, 0.9f));
            }

            if (debug.GodMode)
                renderer.Ring(RenderLayer.Overlay, Position, Radius * 1.5f, 0.12f, new Color(1f, 0.85f, 0.3f, 0.7f));

            DrawHpBar(renderer);
            DrawHealEffect(renderer);

            DrawMarker(renderer);
        }

        // HP bar under the feet: black outline, dark background, fill colored by how much HP is left
        // (green / orange / red, thresholds and colors in PlayerTuning).
        void DrawHpBar(InstancedRenderer renderer)
        {
            var fill = Mathf.Clamp01(Hp.Value / Stats.MaxHp);
            var size = new Vector2(tuning.HpBarWidth, tuning.HpBarHeight);
            var center = Position + new Vector2(0f, -Radius - 0.25f);
            var o = tuning.HpBarOutline;
            if (o > 0f) renderer.Rect(RenderLayer.Overlay, center, size + new Vector2(o * 2f, o * 2f), tuning.HpBarOutlineColor);
            var color = fill <= tuning.HpBarLowBelow ? tuning.HpBarLowColor
                : fill <= tuning.HpBarMidBelow ? tuning.HpBarMidColor
                : tuning.HpBarHighColor;
            renderer.Bar(RenderLayer.Overlay, center, size, fill, tuning.HpBarBackground, color);
        }

        // Blue upside-down triangle bobbing over the head: "this one is you".
        void DrawMarker(InstancedRenderer renderer)
        {
            var at = Position + new Vector2(0f, tuning.MarkerHeight + Mathf.Sin(Time.time * 4f) * 0.06f);
            if (sprites.HeroMarker != null)
                renderer.Sprite(RenderLayer.Overlay, sprites.HeroMarker, at, tuning.MarkerSize, tuning.MarkerTint);
            else
                renderer.Circle(RenderLayer.Overlay, at, tuning.MarkerSize * 0.4f, tuning.MarkerTint);
        }

        public void Dispose() => Hp.Dispose();
    }
}
