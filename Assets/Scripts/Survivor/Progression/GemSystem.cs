using System;
using MessagePipe;
using UnityEngine;

namespace Survivor
{
    // Experience gems on the floor. RewardDropSystem decides when enemies drop them (EnemyDropSettings).
    // Pickup animation (tuned in GemPickupSettings): Resting -> BackOff (jump away) -> Fly (into the player) -> collected.
    public sealed class GemSystem : IDisposable
    {
        const float StreakWindow = 0.4f;   // pickups closer together than this continue the streak
        const int MaxStreakSteps = 12;     // pitch rises a semitone per pickup, up to one octave

        const byte Resting = 0, BackOff = 1, Fly = 2;

        readonly GameConfig config;
        readonly Player player;
        readonly PlayerProgress progress;
        readonly SpriteCatalog sprites;
        readonly AudioService audio;
        readonly GemPickupSettings pickup;

        int count;
        Vector2[] position = new Vector2[256];
        int[] value = new int[256];
        byte[] state = new byte[256];
        float[] timer = new float[256];
        Vector2[] start = new Vector2[256];   // where the current phase started
        Vector2[] away = new Vector2[256];    // back-off direction (away from the player)
        int streak;
        float lastPickupTime = -1f;

        public int Count => count;
        public int Max => pickup.MaxGems; // GemPickupSettings > Max Gems

        public GemSystem(GameConfig config, Player player, PlayerProgress progress, SpriteCatalog sprites,
            AudioService audio, GemPickupSettings pickup)
        {
            this.config = config;
            this.player = player;
            this.progress = progress;
            this.sprites = sprites;
            this.audio = audio;
            this.pickup = pickup;
        }

        // A gem with `xp` experience where an enemy died.
        //   - Merge Radius: a resting gem already (almost) on that spot takes the experience instead (a crowd dying in
        //     one place makes one bigger gem, not a pile). merge = false for patterns laid out on purpose (boss trail).
        //   - Max Gems reached: room is made far away instead: the resting gem farthest from the hero (an old pile left
        //     behind) is folded into its nearest neighbour, so the new gem still appears right here.
        public void Spawn(Vector2 at, int xp, bool merge = true)
        {
            if (merge && pickup.MergeRadius > 0f)
            {
                var near = NearestResting(at, pickup.MergeRadius * pickup.MergeRadius, -1);
                if (near >= 0)
                {
                    value[near] += xp;
                    return;
                }
            }
            if (count >= pickup.MaxGems && !MakeRoomFarAway())
            {
                // Nothing left to fold (every gem is flying to the hero): put it into the nearest one, or add it anyway.
                var near = NearestResting(at, float.MaxValue, -1);
                if (near >= 0)
                {
                    value[near] += xp;
                    return;
                }
            }
            if (count == position.Length) Grow();
            var i = count++;
            position[i] = at;
            value[i] = xp;
            state[i] = Resting;
        }

        // Run resume (RunSaveService): every gem with its animation state (flying ones keep flying to the hero).
        // Packed as binary (Base64) like the enemies: there can be hundreds.
        public void Capture(RunSave r)
        {
            using var stream = new System.IO.MemoryStream(count * 33 + 16);
            using var w = new System.IO.BinaryWriter(stream);
            for (var i = 0; i < count; i++)
            {
                w.Write(position[i].x); w.Write(position[i].y);
                w.Write(value[i]);
                w.Write(state[i]);
                w.Write(timer[i]);
                w.Write(start[i].x); w.Write(start[i].y);
                w.Write(away[i].x); w.Write(away[i].y);
            }
            w.Flush();
            r.GemCount = count;
            r.GemsPacked = System.Convert.ToBase64String(stream.GetBuffer(), 0, (int)stream.Length);
        }

        public void Restore(RunSave r)
        {
            count = 0;
            if (string.IsNullOrEmpty(r.GemsPacked) || r.GemCount <= 0) return;
            using var reader = new System.IO.BinaryReader(new System.IO.MemoryStream(System.Convert.FromBase64String(r.GemsPacked)));
            for (var n = 0; n < r.GemCount; n++)
            {
                if (count == position.Length) Grow();
                var i = count++;
                position[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                value[i] = reader.ReadInt32();
                state[i] = reader.ReadByte();
                timer[i] = reader.ReadSingle();
                start[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                away[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            }
        }

        // Index of the resting gem nearest to `at` within sqrt(maxSq) (skipping `except`), or -1.
        int NearestResting(Vector2 at, float maxSq, int except)
        {
            var nearest = -1;
            var best = maxSq;
            for (var k = 0; k < count; k++)
            {
                if (k == except || state[k] != Resting) continue; // gems flying to the hero are about to be collected
                var d = (position[k] - at).sqrMagnitude;
                if (d > best) continue;
                best = d;
                nearest = k;
            }
            return nearest;
        }

        // Frees one slot: the resting gem farthest from the hero gives its experience to its nearest neighbour (in the
        // same far-away pile) and disappears. Returns false when there is nothing to fold.
        bool MakeRoomFarAway()
        {
            var hero = player.Position;
            var far = -1;
            var farSq = -1f;
            for (var k = 0; k < count; k++)
            {
                if (state[k] != Resting) continue;
                var d = (position[k] - hero).sqrMagnitude;
                if (d <= farSq) continue;
                farSq = d;
                far = k;
            }
            if (far < 0) return false;
            var neighbour = NearestResting(position[far], float.MaxValue, far);
            if (neighbour < 0) return false;
            value[neighbour] += value[far];
            RemoveAt(far);
            return true;
        }

        // Boss reward: the experience as a wavy line of gems ("a trail") starting where the boss died and running away
        // from the hero, so the hero walks along it collecting. Starts just outside the magnet range, so it is not
        // sucked in at once. totalXp is split over the gems.
        public void SpawnTrail(Vector2 from, Vector2 hero, int totalXp, int pieces, float spacing = 0.45f)
        {
            pieces = Mathf.Clamp(pieces, 1, Mathf.Max(1, totalXp));
            var dir = from - hero;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up;
            var side = new Vector2(-dir.y, dir.x);
            // First gem a bit beyond the magnet radius from the hero (or at the boss if it is further).
            var start = hero + dir * Mathf.Max((from - hero).magnitude, player.Stats.MagnetRadius + 0.6f);
            for (var k = 0; k < pieces; k++)
            {
                var wave = Mathf.Sin(k * 0.55f) * 0.9f;    // gentle S-shape
                var xp = totalXp / pieces + (k < totalXp % pieces ? 1 : 0);
                if (xp > 0) Spawn(start + dir * (k * spacing) + side * wave, xp, false);
            }
        }

        // Boss reward: the experience as gems lined up along a rectangle (the arena fence), one every `spacing`
        // world units, so they form a fence of gems around the arena.
        public void SpawnRectangle(Vector2 center, Vector2 size, int totalXp, float spacing)
        {
            if (totalXp <= 0 || size.x <= 0f || size.y <= 0f) return;
            var perimeter = 2f * (size.x + size.y);
            var pieces = Mathf.Clamp(Mathf.RoundToInt(perimeter / Mathf.Max(0.2f, spacing)), 4, totalXp);
            var step = perimeter / pieces;
            var half = size * 0.5f;
            for (var k = 0; k < pieces; k++)
            {
                // Walk the outline from the top-left corner, clockwise.
                var d = k * step;
                Vector2 p;
                if (d < size.x) p = new Vector2(-half.x + d, half.y);
                else if ((d -= size.x) < size.y) p = new Vector2(half.x, half.y - d);
                else if ((d -= size.y) < size.x) p = new Vector2(half.x - d, -half.y);
                else p = new Vector2(-half.x, -half.y + (d - size.x));
                var xp = totalXp / pieces + (k < totalXp % pieces ? 1 : 0);
                if (xp > 0) Spawn(center + p, xp, false);
            }
        }

        // Debug / tuning helper: a ring of gems just inside the magnet radius, so the pickup animation plays at once.
        public void SpawnTestRing(int amount)
        {
            var radius = player.Stats.MagnetRadius * 0.9f;
            for (var k = 0; k < amount; k++)
            {
                var a = k * Mathf.PI * 2f / amount;
                Spawn(player.Position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, 1, false);
            }
        }

        // Pulls every gem on the map to the player (magnet pickup).
        public void AttractAll()
        {
            for (var i = 0; i < count; i++)
                if (state[i] == Resting) Begin(i);
        }

        int[] magnetOrder = new int[256];
        float[] magnetDistance = new float[256];

        // Magnet (pickup or level-up card): pulls gems nearest first until they hold enough experience for
        // `maxLevels` more levels (EnemyDropSettings > Magnet Max Levels; gems already flying in count too; 0 = no cap).
        // `screens` > 0 = only gems inside an area the shape of the screen, that many times the view (Magnet Limit By
        // Screen); 0 = the whole map. The rest stay on the ground.
        public void AttractMagnet(float maxLevels, float screens = 0f)
        {
            var limited = screens > 0f;
            var half = Vector2.zero;
            if (limited)
            {
                var cam = Camera.main;
                var aspect = cam != null ? cam.aspect : 9f / 16f;
                half = new Vector2(config.ViewWidth * 0.5f, config.CameraSizeFor(aspect)) * screens;
            }
            if (maxLevels <= 0f)
            {
                if (limited) AttractInRect(player.Position, half);
                else AttractAll();
                return;
            }
            var budget = progress.XpForLevels(maxLevels);
            var resting = 0;
            for (var i = 0; i < count; i++)
            {
                if (state[i] != Resting)
                {
                    budget -= value[i]; // already on its way
                    continue;
                }
                if (limited)
                {
                    var d = position[i] - player.Position;
                    if (Mathf.Abs(d.x) > half.x || Mathf.Abs(d.y) > half.y) continue;
                }
                if (magnetOrder.Length <= resting)
                {
                    Array.Resize(ref magnetOrder, magnetOrder.Length * 2);
                    Array.Resize(ref magnetDistance, magnetDistance.Length * 2);
                }
                magnetOrder[resting] = i;
                magnetDistance[resting] = (position[i] - player.Position).sqrMagnitude;
                resting++;
            }
            if (budget <= 0 || resting == 0) return;
            Array.Sort(magnetDistance, magnetOrder, 0, resting);
            for (var k = 0; k < resting && budget > 0; k++)
            {
                var i = magnetOrder[k];
                budget -= value[i];
                Begin(i);
            }
        }

        // Pulls the gems inside a rectangle (center +- halfSize); the others stay on the ground.
        public void AttractInRect(Vector2 center, Vector2 halfSize)
        {
            for (var i = 0; i < count; i++)
            {
                if (state[i] != Resting) continue;
                var d = position[i] - center;
                if (Mathf.Abs(d.x) <= halfSize.x && Mathf.Abs(d.y) <= halfSize.y) Begin(i);
            }
        }

        public void Tick(float dt)
        {
            var playerPos = player.Position;
            var magnetSq = player.Stats.MagnetRadius * player.Stats.MagnetRadius;

            for (var i = count - 1; i >= 0; i--)
            {
                switch (state[i])
                {
                    case Resting:
                        if ((playerPos - position[i]).sqrMagnitude <= magnetSq) Begin(i);
                        break;

                    case BackOff:
                    {
                        timer[i] += dt;
                        var t = pickup.BackDuration > 0f ? Mathf.Clamp01(timer[i] / pickup.BackDuration) : 1f;
                        position[i] = start[i] + away[i] * (pickup.BackDistance * pickup.Back(t));
                        if (t >= 1f)
                        {
                            state[i] = Fly;
                            timer[i] = 0f;
                            start[i] = position[i];
                        }
                        break;
                    }

                    case Fly:
                    {
                        timer[i] += dt;
                        var t = Mathf.Clamp01(timer[i] / pickup.FlyDuration);
                        // Target is the player's current position, so the gem still lands if the player moves.
                        position[i] = Vector2.LerpUnclamped(start[i], playerPos, pickup.Fly(t));
                        if (t >= 1f)
                        {
                            progress.AddXp(value[i]);
                            PlayPickupSound();
                            RemoveAt(i);
                        }
                        break;
                    }
                }
            }
        }

        void Begin(int i)
        {
            var dir = position[i] - player.Position;
            away[i] = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.up;
            start[i] = position[i];
            timer[i] = 0f;
            state[i] = BackOff;
        }

        // Each pickup in quick succession plays a semitone higher: collecting a pile sounds like a little melody.
        void PlayPickupSound()
        {
            var now = Time.time;
            if (now - lastPickupTime < 0.035f) return; // several gems in one frame: one sound, one step
            streak = now - lastPickupTime < StreakWindow ? Mathf.Min(streak + 1, MaxStreakSteps) : 0;
            lastPickupTime = now;
            audio.PlayAtPitch(Sfx.Gem, Mathf.Pow(2f, streak / 12f), 1f, 0f);
        }

        void RemoveAt(int i)
        {
            var last = --count;
            position[i] = position[last];
            value[i] = value[last];
            state[i] = state[last];
            timer[i] = timer[last];
            start[i] = start[last];
            away[i] = away[last];
        }

        // Drawn by a Burst job (GemDrawer): culling + instance data for every gem in one pass.
        readonly GemDrawer drawer = new GemDrawer(256);

        public void Draw(InstancedRenderer renderer) =>
            drawer.Draw(renderer, sprites.Gem, position, value, count, pickup.GrowPerDouble, pickup.MaxGrow);

        void Grow()
        {
            var size = position.Length * 2;
            Array.Resize(ref position, size);
            Array.Resize(ref value, size);
            Array.Resize(ref state, size);
            Array.Resize(ref timer, size);
            Array.Resize(ref start, size);
            Array.Resize(ref away, size);
        }

        public void Dispose() => drawer.Dispose();
    }
}
