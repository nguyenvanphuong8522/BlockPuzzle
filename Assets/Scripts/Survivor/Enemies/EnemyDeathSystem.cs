using UnityEngine;

namespace Survivor
{
    // Death effect for every enemy: its sprite shatters into small pieces (a 3x3 grid, 4x4 for bosses) that
    // burst outward, spin, fall with gravity and fade. Played after the enemy is removed from EnemySystem, so it
    // no longer moves, hits or blocks anything. Purely cosmetic, stored in flat arrays.
    // When too many pieces are alive at once (huge area kills), new deaths just vanish like before.
    // Types with DeathRoll (EnemyTypeSettings > Chết lăn đi) do not shatter: the whole body tumbles away along the
    // killing blow, spinning and hopping, then fades.
    public sealed class EnemyDeathSystem
    {
        const int MaxPieces = 8000;
        const int Grid = 3, BossGrid = 4;
        const float Life = 0.45f, BossLife = 0.9f;
        const float FlashTime = 0.05f;
        const float Gravity = 9f;          // world units / s^2, pulls pieces down
        const float BurstSpeed = 2.6f;     // outward speed, scaled by the enemy's size
        const float UpKick = 2.2f;         // extra upward speed so pieces arc up then fall

        readonly GameConfig config;
        readonly SpriteCatalog sprites;
        readonly InstancedRenderer renderer;
        readonly Player player;
        readonly EffectSystem effects;
        readonly CameraShake shake;

        int count;
        readonly Vector2[] position = new Vector2[MaxPieces];
        readonly Vector2[] velocity = new Vector2[MaxPieces];
        readonly Vector2[] size = new Vector2[MaxPieces];
        readonly Vector4[] uv = new Vector4[MaxPieces];
        readonly float[] angle = new float[MaxPieces];
        readonly float[] spin = new float[MaxPieces];
        readonly float[] age = new float[MaxPieces];
        readonly float[] life = new float[MaxPieces];
        readonly float[] groundY = new float[MaxPieces];   // pieces stop falling a bit below the enemy's feet
        readonly bool[] mirror = new bool[MaxPieces];
        readonly Texture[] texture = new Texture[MaxPieces];
        readonly Color[] color = new Color[MaxPieces];      // white for sprite pieces, type color for circle pieces
        // Rolling bodies (EnemyTypeSettings > Chết lăn đi): one piece = the whole picture, no gravity.
        readonly bool[] roll = new bool[MaxPieces];
        readonly float[] friction = new float[MaxPieces];
        readonly float[] hop = new float[MaxPieces];       // hop height (world units) at full speed
        readonly float[] hopRate = new float[MaxPieces];
        readonly float[] hopPhase = new float[MaxPieces];  // advances with the distance rolled
        readonly float[] startSpeed = new float[MaxPieces];

        public int Count => count;

        public EnemyDeathSystem(GameConfig config, SpriteCatalog sprites, InstancedRenderer renderer, Player player,
            EffectSystem effects, CameraShake shake)
        {
            this.config = config;
            this.sprites = sprites;
            this.renderer = renderer;
            this.player = player;
            this.effects = effects;
            this.shake = shake;
        }

        // Called by EnemySystem for each enemy that died this frame. It shatters in the walk frame it died in.
        // push = direction of the killing blow (zero = unknown: away from the hero); only used by rolling types.
        public void Add(Vector2 at, float radius, int enemyType, int enemyId, bool isBoss, Vector2 push = default)
        {
            var settings = enemyType < config.Enemies.Length ? config.Enemies[enemyType].Settings : null;
            var rolls = !isBoss && settings != null && settings.DeathRoll;
            var n = rolls ? 1 : isBoss ? BossGrid : Grid;
            if (count + n * n > MaxPieces) return;
            if (!renderer.IsVisible(at, radius * 3f)) return; // off screen: nothing to see

            var anim = enemyType < sprites.Enemies.Length ? sprites.Enemies[enemyType] : null;
            var hasSprite = anim != null && !anim.IsEmpty;
            var mirrored = at.x > player.Position.x; // same rule as EnemyDrawer: sprites face the hero
            var lifetime = isBoss ? BossLife : Life;

            // Size and center of the whole picture, matching how EnemyDrawer draws it.
            Vector2 full, center;
            Vector4 spriteUv = new Vector4(0f, 0f, 1f, 1f);
            Texture tex = null;
            if (hasSprite)
            {
                // Same frame formula as EnemyDrawer, so it breaks apart in the exact pose it had.
                var frame = anim.Frames[((int)(Time.time * anim.Fps) + enemyId % 7) % anim.Frames.Length];
                var height = radius * 2f * sprites.SpriteScale;
                full = new Vector2(height * frame.rect.width / frame.rect.height, height);
                center = at + new Vector2(0f, radius * 0.3f);
                spriteUv = renderer.SpriteUv(frame);
                // Only the visible part of the picture (the atlas trims transparent borders).
                var trim = renderer.SpriteTrim(frame);
                center += new Vector2(trim.x * full.x * (mirrored ? -1f : 1f), trim.y * full.y);
                full = new Vector2(full.x * trim.z, full.y * trim.w);
                tex = frame.texture;
            }
            else
            {
                full = new Vector2(radius * 2f, radius * 2f);
                center = at;
            }

            var piece = full / n;
            var tint = hasSprite ? Color.white : config.Enemies[enemyType].Color;
            var speedScale = Mathf.Sqrt(radius / 0.35f);
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var i = count++;
                // Piece offset from the picture center (mirrored pictures mirror their pieces too).
                var local = new Vector2((x + 0.5f) / n - 0.5f, (y + 0.5f) / n - 0.5f);
                var offset = new Vector2(local.x * full.x * (mirrored ? -1f : 1f), local.y * full.y);

                position[i] = center + offset;
                var outward = offset.sqrMagnitude > 0.0001f ? offset.normalized : Random.insideUnitCircle.normalized;
                velocity[i] = (outward * BurstSpeed * Random.Range(0.7f, 1.3f) + new Vector2(0f, UpKick * Random.Range(0.6f, 1.2f)))
                              * speedScale;
                size[i] = piece;
                uv[i] = new Vector4(spriteUv.x + spriteUv.z * x / n, spriteUv.y + spriteUv.w * y / n, spriteUv.z / n, spriteUv.w / n);
                angle[i] = 0f;
                spin[i] = Random.Range(-12f, 12f);
                age[i] = 0f;
                life[i] = lifetime * Random.Range(0.8f, 1.15f);
                groundY[i] = at.y - radius - Random.Range(0f, 0.25f);
                mirror[i] = mirrored;
                texture[i] = tex;
                color[i] = tint;
                roll[i] = rolls;
                if (rolls) StartRoll(i, at, settings, push);
            }

            if (isBoss)
            {
                shake.Add(0.5f);
                effects.Burst(at, radius * 2.2f, new Color(1f, 1f, 1f, 0.7f), 0.4f);
            }
        }

        // The whole body tumbles away along the killing blow (away from the hero when it has no direction).
        void StartRoll(int i, Vector2 at, EnemyTypeSettings s, Vector2 push)
        {
            var dir = push.sqrMagnitude > 0.0001f ? push.normalized : at - player.Position;
            if (dir.sqrMagnitude < 0.0001f) dir = Random.insideUnitCircle;
            dir = Quaternion.Euler(0f, 0f, Random.Range(-s.RollSpread, s.RollSpread)) * dir.normalized;
            var speed = s.RollSpeed * Random.Range(0.85f, 1.15f);
            velocity[i] = dir * speed;
            startSpeed[i] = Mathf.Max(0.01f, speed);
            friction[i] = s.RollFriction;
            // Rolling right turns clockwise (negative angle); straight up / down still spins a little.
            var side = Mathf.Abs(dir.x) > 0.2f ? -Mathf.Sign(dir.x) : (Random.value < 0.5f ? -1f : 1f);
            spin[i] = side * s.RollSpin * Mathf.PI * 2f; // radians per world unit rolled
            hop[i] = s.RollHop * size[i].y * 0.5f;
            hopRate[i] = s.RollHopRate;
            hopPhase[i] = 0f;
            life[i] = s.RollTime;
        }

        public void Tick(float dt)
        {
            for (var i = count - 1; i >= 0; i--)
            {
                age[i] += dt;
                if (age[i] >= life[i])
                {
                    RemoveAt(i);
                    continue;
                }

                if (roll[i])
                {
                    velocity[i] *= Mathf.Exp(-friction[i] * dt);
                    var step = velocity[i].magnitude * dt;
                    position[i] += velocity[i] * dt;
                    angle[i] += spin[i] * step;
                    hopPhase[i] += Mathf.PI * hopRate[i] * dt * Mathf.Min(1f, velocity[i].magnitude / startSpeed[i]);
                    continue;
                }

                velocity[i].y -= Gravity * dt;
                position[i] += velocity[i] * dt;
                angle[i] += spin[i] * dt;
                if (position[i].y < groundY[i])
                {
                    // Land: a small bounce, then slide to a stop.
                    position[i].y = groundY[i];
                    velocity[i] = new Vector2(velocity[i].x * 0.5f, -velocity[i].y * 0.3f);
                    spin[i] *= 0.5f;
                }
            }
        }

        void RemoveAt(int i)
        {
            var last = --count;
            position[i] = position[last];
            velocity[i] = velocity[last];
            size[i] = size[last];
            uv[i] = uv[last];
            angle[i] = angle[last];
            spin[i] = spin[last];
            age[i] = age[last];
            life[i] = life[last];
            groundY[i] = groundY[last];
            mirror[i] = mirror[last];
            texture[i] = texture[last];
            color[i] = color[last];
            roll[i] = roll[last];
            friction[i] = friction[last];
            hop[i] = hop[last];
            hopRate[i] = hopRate[last];
            hopPhase[i] = hopPhase[last];
            startSpeed[i] = startSpeed[last];
            texture[last] = null;
        }

        public void Draw(InstancedRenderer target)
        {
            // All enemy sprites normally share one atlas texture: reuse its brush instead of a lookup per piece.
            Texture brushTexture = null;
            var brush = default(InstancedRenderer.SpriteBrush);
            for (var i = 0; i < count; i++)
            {
                var t = age[i] / life[i];
                var c = color[i];
                c.a *= t < 0.55f ? 1f : 1f - (t - 0.55f) / 0.45f;
                var flash = age[i] < FlashTime ? 1f : 0f;
                var s = size[i] * (t < 0.6f ? 1f : 1f - (t - 0.6f) * 1.2f);   // shrink a little at the end
                var p = position[i];
                if (roll[i])
                {
                    // Rolling body: full size, fades over the last third, hops while it still moves fast.
                    c = color[i];
                    c.a *= t < 0.66f ? 1f : 1f - (t - 0.66f) / 0.34f;
                    s = size[i];
                    p.y += Mathf.Abs(Mathf.Sin(hopPhase[i])) * hop[i] * Mathf.Min(1f, velocity[i].magnitude / startSpeed[i]);
                }

                var tex = texture[i];
                if (!ReferenceEquals(tex, null)) // plain reference check: Unity's "!= null" asks the engine every time
                {
                    if (!ReferenceEquals(tex, brushTexture))
                    {
                        brushTexture = tex;
                        brush = target.Brush(RenderLayer.Effects, tex);
                    }
                    // Mirroring a piece = rotate half a turn and flip vertically.
                    var a = mirror[i] ? Mathf.PI + angle[i] : angle[i];
                    target.DrawRotated(brush, uv[i], p, new Vector2(s.x, mirror[i] ? -s.y : s.y), a, c, flash);
                }
                else
                {
                    target.Rect(RenderLayer.Effects, p, s, c);
                }
            }
        }
    }
}
