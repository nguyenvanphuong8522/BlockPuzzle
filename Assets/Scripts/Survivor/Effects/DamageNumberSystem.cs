using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Floating damage numbers. Capped, because area weapons can hit hundreds of enemies in one frame.
    // Hits on one enemy can merge into one number (EnemySettings "Số sát thương: gộp"): for Merge Window seconds after a
    // number appears, more hits on that enemy add into it (with a small pop) instead of spraying new numbers.
    public sealed class DamageNumberSystem
    {
        const int MaxAlive = 400;
        const float PopTime = 0.12f;

        readonly DebugSettings debug;

        int count;
        readonly Vector2[] position = new Vector2[MaxAlive];
        readonly Vector2[] velocity = new Vector2[MaxAlive];
        readonly float[] value = new float[MaxAlive];  // float, so many small merged hits don't lose their fractions
        readonly float[] age = new float[MaxAlive];
        readonly byte[] kind = new byte[MaxAlive]; // KindNormal, KindBig (boss), KindHurt (the hero lost HP)
        readonly float[] scale = new float[MaxAlive];  // size, from the hit enemy type / boss / hero settings
        readonly Color[] color = new Color[MaxAlive];
        readonly long[] mergeKey = new long[MaxAlive]; // NoMerge, or the enemy (and crit or not) it collects hits for
        readonly bool[] isCrit = new bool[MaxAlive];
        readonly float[] pop = new float[MaxAlive];    // seconds left of the "a hit was added" pop
        readonly Dictionary<long, int> open = new Dictionary<long, int>(); // merge key -> number still collecting
        const byte KindNormal = 0, KindBig = 1, KindHurt = 2;
        const long NoMerge = -1;

        // Shared numbers (fly speed, lifetime, hero damage...) come from PlayerTuning; size, height, spread and color
        // per enemy type (<Id>_Settings "Số sát thương") and per boss (<Id>_Settings). Merging: EnemySettings. All live-tunable.
        readonly PlayerTuning tuning;
        readonly EnemySettings enemySettings;
        readonly BossRoster roster;
        readonly GameConfig config;

        public DamageNumberSystem(DebugSettings debug, PlayerTuning tuning, EnemySettings enemySettings, BossRoster roster, GameConfig config)
        {
            this.debug = debug;
            this.tuning = tuning;
            this.enemySettings = enemySettings;
            this.roster = roster;
            this.config = config;
        }

        // Damage dealt to an enemy of `type` (index in GameConfig.Enemies; -1 = unknown: shared look). crit = a critical
        // hit: Crit Number Color and Crit Number Scale times bigger (PlayerTuning > Chí mạng). target = the enemy's
        // unique id (EnemySystem.Id; -1 = never merge), elite = it is an elite: both decide whether its hits merge.
        public void Spawn(Vector2 at, float amount, bool isBig = false, int type = -1, bool crit = false, int target = -1, bool elite = false)
        {
            if (!debug.ShowDamageNumbers) return;
            var key = MergeKey(target, isBig, elite, crit);
            if (isBig)
            {
                var b = (type >= 0 ? roster.FindType(type) : null)?.Settings ?? roster.Settings;
                if (b != null)
                {
                    Add(at, amount, KindBig, b.NumberHeight, b.NumberSpread, b.NumberScale * CritScale(crit), crit ? tuning.CritNumberColor : b.NumberColor,
                        key, crit);
                    return;
                }
            }
            var s = type >= 0 && type < config.Enemies.Length && !config.Enemies[type].IsBoss ? config.Enemies[type].Settings : null;
            if (s != null)
                Add(at, amount, KindNormal, s.NumberHeight, s.NumberSpread, tuning.EnemyNumberScale * s.NumberScale * CritScale(crit),
                    crit ? tuning.CritNumberColor : s.OwnNumberColor ? s.NumberColor : tuning.EnemyNumberColor, key, crit);
            else
                Add(at, amount, KindNormal, 0f, 1f, tuning.EnemyNumberScale * CritScale(crit), crit ? tuning.CritNumberColor : tuning.EnemyNumberColor,
                    key, crit);
        }

        float CritScale(bool crit) => crit ? tuning.CritNumberScale : 1f;

        // Which open number this hit may add into: one per enemy, crits apart unless Merge Crits. NoMerge = its own number.
        long MergeKey(int target, bool isBoss, bool elite, bool crit)
        {
            if (target < 0) return NoMerge;
            var mode = enemySettings.MergeNumbers;
            var merges = mode == DamageNumberMerge.AllEnemies
                         || (mode == DamageNumberMerge.BossAndElite && (isBoss || elite))
                         || (mode == DamageNumberMerge.BossOnly && isBoss);
            if (!merges) return NoMerge;
            return (long)target * 2 + (crit && !enemySettings.MergeCrits ? 1 : 0);
        }

        // Damage the hero took. Always shown (even with enemy damage numbers turned off). Never merged.
        public void SpawnHurt(Vector2 at, float amount) =>
            Add(at + new Vector2(0f, 0.3f), amount, KindHurt, 0f, 1f, tuning.HurtNumberScale, tuning.HurtNumberColor, NoMerge, false);

        void Add(Vector2 at, float amount, byte numberKind, float height, float spread, float size, Color tint, long key, bool crit)
        {
            // A number of this enemy still collecting: add into it.
            if (key != NoMerge && open.TryGetValue(key, out var m))
            {
                if (age[m] < enemySettings.MergeWindow)
                {
                    value[m] += amount;
                    pop[m] = PopTime;
                    if (crit && !isCrit[m]) // a crit merged in (Merge Crits): it becomes a crit number
                    {
                        isCrit[m] = true;
                        color[m] = tint;
                        scale[m] = Mathf.Max(scale[m], size);
                    }
                    return;
                }
                open.Remove(key); // done collecting: it flies off, this hit starts a new one
            }
            if (count >= MaxAlive) return;
            var i = count++;
            // Appear somewhere in the fan above the hit and fly outward along the same direction.
            var half = tuning.NumberSpreadDegrees * 0.5f;
            var angle = (90f + UnityEngine.Random.Range(-half, half)) * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var dist = tuning.NumberSpawnRadius * spread * Mathf.Sqrt(UnityEngine.Random.value); // even spread over the area
            position[i] = at + new Vector2(0f, tuning.NumberStartLift + height) + dir * dist;
            velocity[i] = dir * tuning.NumberFlySpeed * (numberKind == KindHurt ? tuning.HurtNumberSpeedScale : 1f)
                          * UnityEngine.Random.Range(0.85f, 1.15f);
            value[i] = amount;
            age[i] = 0f;
            kind[i] = numberKind;
            scale[i] = size;
            color[i] = tint;
            mergeKey[i] = key;
            isCrit[i] = crit;
            pop[i] = 0f;
            if (key != NoMerge) open[key] = i;
        }

        public void Tick(float dt)
        {
            var lifetime = tuning.NumberLifetime;
            var slow = tuning.NumberFlyDrag > 0f ? Mathf.Exp(-tuning.NumberFlyDrag * dt) : 1f;
            for (var i = count - 1; i >= 0; i--)
            {
                age[i] += dt;
                if (pop[i] > 0f) pop[i] -= dt;
                position[i] += velocity[i] * dt;
                velocity[i] *= slow;
                if (age[i] < lifetime) continue;
                var last = --count;
                // Swap-remove: keep the open-number index in step.
                if (mergeKey[i] != NoMerge && open.TryGetValue(mergeKey[i], out var oi) && oi == i) open.Remove(mergeKey[i]);
                if (last != i && mergeKey[last] != NoMerge && open.TryGetValue(mergeKey[last], out var ol) && ol == last)
                    open[mergeKey[last]] = i;
                position[i] = position[last];
                velocity[i] = velocity[last];
                value[i] = value[last];
                age[i] = age[last];
                kind[i] = kind[last];
                scale[i] = scale[last];
                color[i] = color[last];
                mergeKey[i] = mergeKey[last];
                isCrit[i] = isCrit[last];
                pop[i] = pop[last];
            }
        }

        public void Draw(InstancedRenderer renderer)
        {
            Span<int> digits = stackalloc int[10];
            // Looked up once per frame, not once per digit (texture size is a call into the engine).
            var brush = renderer.Brush(RenderLayer.Text, DigitFont.Texture);
            var aspect = DigitFont.Aspect;
            for (var i = 0; i < count; i++)
            {
                var n = 0;
                var v = Mathf.Max(1, Mathf.RoundToInt(value[i]));
                do
                {
                    digits[n++] = v % 10;
                    v /= 10;
                } while (v > 0 && n < digits.Length);

                var t = age[i] / Mathf.Max(0.01f, tuning.NumberLifetime);
                var height = tuning.NumberBaseHeight * scale[i] * (t < 0.15f ? 1f + (0.15f - t) * 3f : 1f); // small pop-in
                if (pop[i] > 0f) height *= 1f + (enemySettings.MergePop - 1f) * (pop[i] / PopTime); // a hit was just added
                var width = height * aspect * 0.8f; // letters overlap their outline a little
                var tint = color[i];
                tint.a *= t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;

                var startX = position[i].x - (n - 1) * width / 2f;
                for (var k = 0; k < n; k++)
                {
                    var digit = digits[n - 1 - k];
                    renderer.Draw(brush, DigitFont.Uv(digit),
                        new Vector2(startX + k * width, position[i].y), new Vector2(height * aspect, height), tint);
                }
            }
        }
    }
}
