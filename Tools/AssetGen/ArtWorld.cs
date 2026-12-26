// Grounds (seamless tiles) and the props standing on them (see ArtGen.cs for the job list, ArtCanvas.cs for the canvas).
// Written for the C# 5 compiler that ships with Windows (csc.exe), so no newer syntax here.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static partial class ArtGen
{
    // ---------- seamless noise ----------

    static float Hash01(int x, int y, int seed)
    {
        unchecked
        {
            var h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }

    // Smooth noise 0..1 that repeats every `period` cells.
    static float Noise(float x, float y, int period, int seed)
    {
        int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        int x0 = ((ix % period) + period) % period, x1 = (x0 + 1) % period;
        int y0 = ((iy % period) + period) % period, y1 = (y0 + 1) % period;
        float a = Hash01(x0, y0, seed), b = Hash01(x1, y0, seed), c = Hash01(x0, y1, seed), d = Hash01(x1, y1, seed);
        return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
    }

    // u, v in 0..1 over the tile; `cells` = cells of the first octave.
    static float Fbm(float u, float v, int cells, int octaves, int seed)
    {
        float sum = 0, amp = 0.5f, total = 0;
        for (var o = 0; o < octaves; o++)
        {
            sum += Noise(u * cells, v * cells, cells, seed + o * 17) * amp;
            total += amp;
            cells *= 2;
            amp *= 0.5f;
        }
        return sum / total;
    }

    static float Step01(float a, float b, float x)
    {
        return Smooth01((x - a) / (b - a));
    }

    // Draws something at a random place of the tile, again on the other side when it crosses an edge.
    static void Tiled(Canvas c, int size, float x, float y, float reach, float angle, float scale, Action draw)
    {
        for (var ox = -1; ox <= 1; ox++)
            for (var oy = -1; oy <= 1; oy++)
            {
                float px = x + ox * size, py = y + oy * size;
                if (px < -reach || py < -reach || px > size + reach || py > size + reach) continue;
                var saved = c.G.Save();
                c.G.TranslateTransform(px, py);
                c.G.RotateTransform(angle);
                c.G.ScaleTransform(scale, scale);
                draw();
                c.G.Restore(saved);
            }
    }

    static void SaveGround(Canvas c, string name)
    {
        var path = Path.Combine(dir, "Ground", name + ".png");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using (var rgb = new Bitmap(c.Bitmap.Width, c.Bitmap.Height, PixelFormat.Format24bppRgb))
        {
            using (var g = Graphics.FromImage(rgb)) g.DrawImageUnscaled(c.Bitmap, 0, 0);
            rgb.Save(path, ImageFormat.Png);
        }
    }

    const int GroundSize = 1024;

    // ---------- Beach: warm sand with wind ripples, pale drifts, pebbles and shells ----------
    static void Sand()
    {
        const int size = GroundSize;
        using (var c = new Canvas(size, size, 1.5f))
        {
            Color low = Paint.Hex("DFA867"), mid = Paint.Hex("EBBB74"), high = Paint.Hex("F8D592");
            c.Pixels((x, y) =>
            {
                float u = x / size, v = y / size;
                var warp = Fbm(u, v, 4, 3, 5);
                var drift = Fbm(u + warp * 0.08f, v + warp * 0.12f, 3, 4, 21);
                // Ripples run left to right and bend with the drifts; they fade in and out in patches.
                var phase = v * 26f + (Fbm(u, v, 3, 3, 9) - 0.5f) * 7f;
                var wave = phase - (float)Math.Floor(phase);
                var ripple = wave < 0.72f ? wave / 0.72f : (1f - wave) / 0.28f;       // slow rise, quick fall
                var patch = Step01(0.42f, 0.66f, Fbm(u, v, 5, 2, 33));
                var t = Step01(0.32f, 0.70f, drift) + (ripple - 0.5f) * 0.42f * patch + (Hash01((int)x, (int)y, 3) - 0.5f) * 0.09f;
                return t < 0.5f ? Paint.Mix(low, mid, Math.Max(0f, t * 2f)) : Paint.Mix(mid, high, Math.Min(1f, t * 2f - 1f));
            });
            var rnd = new Random(42);
            // Grains: dark and light specks
            for (var i = 0; i < 900; i++)
            {
                float x = rnd.Next(size), y = rnd.Next(size), r = 1f + (float)rnd.NextDouble() * 1.7f;
                var col = rnd.Next(3) == 0 ? Color.FromArgb(190, 255, 240, 205) : Color.FromArgb(120, 176, 112, 66);
                Wrapped(c.G, col, x, y, r, r * 0.85f, size);
            }
            c.ShadowStrength = 0.55f;
            Color[] stones = { Paint.Hex("C9A27C"), Paint.Hex("B98F78"), Paint.Hex("E3C6A0"), Paint.Hex("A9908E") };
            for (var i = 0; i < 34; i++)
            {
                var r = 4f + (float)rnd.NextDouble() * 6f;
                var col = stones[rnd.Next(stones.Length)];
                Tiled(c, size, rnd.Next(size), rnd.Next(size), 20, rnd.Next(360), 1f, () =>
                {
                    c.Glow(1, 3, r * 1.7f, r * 1.4f, Color.FromArgb(120, 130, 70, 50));
                    c.Patch(Paint.Smooth(-r, 0, -r * 0.4f, -r * 0.75f, r * 0.7f, -r * 0.6f, r, r * 0.1f, r * 0.3f, r * 0.75f, -r * 0.7f, r * 0.6f), col);
                });
            }
            Color[] shells = { Paint.Hex("FFE3D2"), Paint.Hex("FFC9B4"), Paint.Hex("F6E4C4"), Paint.Hex("F2C6D2") };
            for (var i = 0; i < 9; i++)
            {
                var col = shells[i % shells.Length];
                Tiled(c, size, rnd.Next(size), rnd.Next(size), 30, rnd.Next(360), 0.8f + (float)rnd.NextDouble() * 0.5f, () =>
                {
                    c.Glow(1, 4, 19, 16, Color.FromArgb(130, 130, 70, 50));
                    c.Patch(Paint.Smooth(-13, 0, -9, -10, 0, -13, 9, -10, 13, 0, 4, 10, -4, 10), col);
                    for (var k = -2; k <= 2; k++) c.Line(Paint.Shadow(col, 0.55f), 1.3f, k * 1.2f, 8, k * 4.6f, -9 + Math.Abs(k) * 2f);
                });
            }
            SaveGround(c, "ground_sand");
        }
    }

    // Where the jungle grass is worn down to the soil: small patches with ragged edges.
    static float Bare(float u, float v)
    {
        float a = Fbm(u, v, 12, 2, 31) - 0.5f, b = Fbm(u, v, 12, 2, 57) - 0.5f;
        return Fbm(u + a * 0.12f, v + b * 0.12f, 9, 2, 91) * 0.8f + Fbm(u, v, 40, 2, 17) * 0.2f;
    }

    // ---------- Jungle: lush grass with mossy light, trodden soil, clover, leaves and tiny flowers ----------
    static void JungleGround()
    {
        const int size = GroundSize;
        using (var c = new Canvas(size, size, 1.5f))
        {
            Color low = Paint.Hex("3A8A42"), mid = Paint.Hex("4FA342"), high = Paint.Hex("74BC49"), soil = Paint.Hex("8A6238"), soilLight = Paint.Hex("A87B48");
            c.Pixels((x, y) =>
            {
                float u = x / size, v = y / size;
                var warp = Fbm(u, v, 4, 3, 50);
                var t = Step01(0.30f, 0.72f, Fbm(u + warp * 0.1f, v + warp * 0.1f, 4, 4, 71)) + (Hash01((int)(x / 2), (int)(y / 2), 8) - 0.5f) * 0.10f;
                var grass = t < 0.5f ? Paint.Mix(low, mid, Math.Max(0f, t * 2f)) : Paint.Mix(mid, high, Math.Min(1f, t * 2f - 1f));
                var bare = Step01(0.63f, 0.71f, Bare(u, v));
                if (bare <= 0f) return grass;
                return Paint.Mix(grass, Paint.Mix(soil, soilLight, Fbm(u, v, 24, 2, 4)), bare * 0.85f);
            });
            var rnd = new Random(7);
            // Grass tufts, sorted by y so nearer ones overlap farther ones
            var tufts = new List<float[]>();
            for (var i = 0; i < 1100; i++) tufts.Add(new[] { rnd.Next(size), rnd.Next(size), (float)rnd.NextDouble(), (float)rnd.NextDouble() });
            tufts.Sort((a, b) => a[1].CompareTo(b[1]));
            foreach (var tf in tufts)
            {
                float u = tf[0] / size, v = tf[1] / size;
                var warp = Fbm(u, v, 4, 3, 50);
                if (Bare(u, v) > 0.665f) continue;
                var light = Step01(0.30f, 0.72f, Fbm(u + warp * 0.1f, v + warp * 0.1f, 4, 4, 71));
                var col = Paint.Mix(Paint.Hex("3C9040"), Paint.Hex("9ADB58"), Math.Min(1f, light * 0.75f + tf[2] * 0.3f));
                var h = 9f + tf[3] * 10f;
                Tiled(c, size, tf[0], tf[1], 24, 0, 1f, () =>
                {
                    for (var k = -1; k <= 1; k++)
                        using (var p = Paint.Spike(k * 3.4f - 1.7f, 0, k * 3.4f + 1.7f, 0, k * (5f + tf[2] * 4f), -h * (k == 0 ? 1f : 0.74f), 0f))
                            c.FillFlat(p, k == 0 ? col : Paint.Mix(col, Paint.Hex("2F7A3E"), 0.32f));
                });
            }
            // Pebbles, fallen leaves, small flowers
            for (var i = 0; i < 18; i++)
            {
                var r = 5f + (float)rnd.NextDouble() * 6f;
                Tiled(c, size, rnd.Next(size), rnd.Next(size), 24, rnd.Next(360), 1f, () =>
                {
                    c.Glow(1, 3, r * 1.7f, r * 1.4f, Color.FromArgb(150, 20, 50, 30));
                    c.Patch(Paint.Smooth(-r, 0, -r * 0.4f, -r * 0.75f, r * 0.7f, -r * 0.6f, r, r * 0.1f, r * 0.3f, r * 0.75f, -r * 0.7f, r * 0.6f), Paint.Hex("9DA79A"));
                });
            }
            Color[] leaves = { Paint.Hex("D9A441"), Paint.Hex("C97B36"), Paint.Hex("B7C94A"), Paint.Hex("5FB04A") };
            for (var i = 0; i < 46; i++)
            {
                var col = leaves[rnd.Next(leaves.Length)];
                Tiled(c, size, rnd.Next(size), rnd.Next(size), 24, rnd.Next(360), 0.7f + (float)rnd.NextDouble() * 0.5f, () =>
                {
                    c.Glow(1, 2, 16, 9, Color.FromArgb(110, 20, 50, 30));
                    c.Patch(Paint.Smooth(-13, 0, -2, -6, 13, 0, -2, 6), col);
                    c.Line(Paint.Shadow(col, 0.7f), 1.2f, -11, 0, 10, 0);
                });
            }
            Color[] petals = { Paint.Hex("FFF4D8"), Paint.Hex("FFC5DC"), Paint.Hex("FFE27A") };
            for (var i = 0; i < 26; i++)
            {
                var col = petals[rnd.Next(petals.Length)];
                Tiled(c, size, rnd.Next(size), rnd.Next(size), 14, rnd.Next(360), 0.8f + (float)rnd.NextDouble() * 0.4f, () =>
                {
                    c.Glow(0, 1.5f, 9, 9, Color.FromArgb(120, 20, 60, 30));
                    for (var k = 0; k < 5; k++)
                    {
                        var p = Polar(0, 0, 3.6f, k * 72);
                        c.FillFlat(Paint.Ellipse(p.X, p.Y, 2.7f, 2.7f), col);
                    }
                    c.FillFlat(Paint.Ellipse(0, 0, 2f, 2f), Paint.Hex("F29A2E"));
                });
            }
            SaveGround(c, "ground_jungle");
        }
    }

    // ---------- Beach props ----------

    static void SandMound(Canvas c, float cx, float cy, float rx, float ry)
    {
        c.Patch(Paint.Ellipse(cx, cy, rx, ry), Paint.Hex("F0C683"), Matter.Matte);
    }

    static void Palm()
    {
        using (var c = new Canvas(256, 256, 3.4f))
        {
            SandMound(c, 116, 244, 46, 9);
            // Curved trunk made of rings
            for (var i = 0; i < 11; i++)
            {
                var t = i / 10f;
                float x = 112 + t * t * 34, y = 238 - t * 138, w = 17 - t * 5;
                c.Add(Paint.Poly(x - w * 0.86f, y + 9, x + w * 0.86f, y + 9, x + w * 1.08f, y - 8, x - w * 1.08f, y - 8), i % 2 == 0 ? Paint.Hex("C98748") : Paint.Hex("DB9C58"));
            }
            c.Flush();
            const float tx = 148, ty = 92;
            var back = Paint.Hex("1E9A56");
            var leaf = Paint.Hex("35C65A");
            // Fronds: arching blades with a notched lower edge and a bright rib
            Action<float, float, float, Color> frond = (ex, ey, lift, col) =>
            {
                float dx = ex - tx, dy = ey - ty;
                var up = new List<PointF>();
                var down = new List<PointF>();
                const int n = 9;
                for (var i = 0; i <= n; i++)
                {
                    var t = i / (float)n;
                    float x = tx + dx * t, y = ty + dy * t * t - lift * (float)Math.Sin(t * Math.PI) * 1f;
                    // Direction along the rib and the side of it that hangs down
                    float ax = dx, ay = 2 * dy * t - lift * (float)(Math.Cos(t * Math.PI) * Math.PI);
                    var al = (float)Math.Sqrt(ax * ax + ay * ay);
                    ax /= al; ay /= al;
                    float sx = -ay, sy = ax;
                    if (dx < 0) { sx = -sx; sy = -sy; }
                    var w = 14f * (float)Math.Sin(Math.Min(1f, t * 1.2f + 0.14f) * Math.PI * 0.96) + 1.2f;
                    up.Add(new PointF(x - sx * w * 0.75f, y - sy * w * 0.75f));
                    // Leaflets: a point swept towards the tip, then a short cut back to the rib
                    down.Insert(0, new PointF(x + sx * w * 0.55f, y + sy * w * 0.55f));
                    if (i < n) down.Insert(0, new PointF(x + sx * w * 1.25f + ax * al / n * 0.9f, y + sy * w * 1.25f + ay * al / n * 0.9f));
                }
                up.AddRange(down);
                var p = new GraphicsPath();
                p.AddPolygon(up.ToArray());
                c.Add(p, col);
                c.Flush();
                c.Line(Paint.Light(col, 0.9f), 2.6f, tx + dx * 0.08f, ty + dy * 0.01f - lift * 0.25f, tx + dx * 0.35f, ty + dy * 0.12f - lift * 0.89f, tx + dx * 0.65f, ty + dy * 0.42f - lift * 0.89f, tx + dx * 0.92f, ty + dy * 0.85f - lift * 0.25f);
            };
            frond(66, 66, 34, back);
            frond(228, 72, 36, back);
            frond(40, 128, 46, leaf);
            frond(248, 132, 46, leaf);
            frond(92, 164, 26, back);
            frond(206, 166, 26, back);
            frond(112, 34, 14, leaf);
            frond(186, 32, 14, leaf);
            c.Add(Paint.Ellipse(138, 104, 11, 11), Paint.Hex("8C4F2A"), Matter.Shiny);
            c.Add(Paint.Ellipse(160, 105, 11, 11), Paint.Hex("8C4F2A"), Matter.Shiny);
            c.Add(Paint.Ellipse(149, 114, 11, 11), Paint.Hex("A2602F"), Matter.Shiny);
            c.Flush();
            c.Save(P("deco_palm"));
        }
    }

    static void Rock()
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var stone = Paint.Hex("8FA3C8");
            SandMound(c, 64, 108, 56, 11);
            c.Add(Paint.Smooth(70, 106, 74, 66, 92, 58, 112, 74, 116, 104, 92, 110), Paint.Shadow(stone, 0.25f));
            c.Flush();
            c.Add(Paint.Smooth(12, 104, 18, 60, 40, 30, 68, 34, 86, 66, 88, 104, 50, 112), stone);
            c.Flush();
            // Flat top plane and cracks
            c.Patch(Paint.Smooth(28, 58, 42, 38, 62, 38, 72, 54, 54, 64, 38, 66), Paint.Hex("C3D2EE"));
            c.Line(Paint.Shadow(stone, 1f), 2.4f, 58, 74, 52, 86, 58, 98);
            c.Line(Paint.Shadow(stone, 1f), 2f, 52, 86, 44, 90);
            // Seaweed and a little shell
            c.Add(Paint.Spike(12, 112, 24, 112, 8, 82, 0.2f), Paint.Hex("2EBE6E"));
            c.Add(Paint.Spike(20, 113, 32, 113, 30, 84, -0.2f), Paint.Hex("4FDB7C"));
            c.Flush();
            c.Add(Paint.Smooth(84, 106, 88, 96, 97, 92, 106, 96, 110, 106, 101, 114, 93, 114), Paint.Hex("FFB5A0"));
            c.Flush();
            for (var k = -1; k <= 1; k++) c.Line(Paint.Hex("E0705E"), 1.6f, 97 + k * 2, 111, 97 + k * 7, 98 + Math.Abs(k) * 2);
            c.Save(P("deco_rock"));
        }
    }

    static void BeachGrass()
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            SandMound(c, 64, 112, 44, 10);
            Color a = Paint.Hex("4CC95E"), b = Paint.Hex("2C9E54"), d = Paint.Hex("8FE25A");
            c.Add(Paint.Spike(40, 112, 54, 112, 8, 62, 0.22f), b);
            c.Add(Paint.Spike(74, 112, 88, 112, 120, 60, -0.22f), b);
            c.Add(Paint.Spike(46, 112, 60, 112, 34, 24, 0.10f), a);
            c.Add(Paint.Spike(68, 112, 82, 112, 96, 26, -0.10f), a);
            c.Flush();
            c.Add(Paint.Spike(55, 114, 73, 114, 66, 8, 0.04f), d);
            c.Add(Paint.Spike(42, 114, 56, 114, 20, 86, 0.2f), d);
            c.Add(Paint.Spike(72, 114, 86, 114, 108, 86, -0.2f), a);
            c.Flush();
            // Hibiscus
            for (var k = 0; k < 5; k++)
            {
                var p = Polar(84, 92, 9, k * 72 - 90);
                c.Add(Paint.Ellipse(p.X, p.Y, 7.4f, 7.4f), Paint.Hex("FF4F84"));
            }
            c.Flush();
            c.Add(Paint.Ellipse(84, 92, 4, 4), Paint.Hex("FFD23A"));
            c.FlushThin(0.5f);
            c.Save(P("deco_beachgrass"));
        }
    }

    static void Shells()
    {
        using (var c = new Canvas(128, 80, 2.8f))
        {
            // Conch
            c.Add(Paint.Smooth(12, 52, 26, 30, 50, 24, 66, 40, 60, 60, 34, 66), Paint.Hex("FFC79A"));
            c.Add(Paint.Spike(54, 28, 64, 50, 84, 30, 0f), Paint.Hex("FF9E72"));
            c.Flush();
            c.Patch(Paint.Smooth(20, 54, 32, 42, 50, 44, 46, 58, 32, 62), Paint.Hex("FF7F8E"));
            c.Line(Paint.Hex("E08050"), 2f, 40, 28, 52, 34, 58, 48);
            // Scallops
            c.Add(Paint.Smooth(76, 62, 80, 48, 92, 42, 104, 48, 108, 62, 98, 72, 86, 72), Paint.Hex("B78CFF"));
            c.Flush();
            for (var k = -2; k <= 2; k++) c.Line(Paint.Hex("7C4FDB"), 1.7f, 92 + k * 1.6f, 69, 92 + k * 5.4f, 50 + Math.Abs(k) * 2);
            c.Add(Paint.Ellipse(118, 68, 5, 4.4f), Paint.Hex("FFE9C8"));
            c.Add(Paint.Ellipse(68, 70, 4, 3.6f), Paint.Hex("9FD8FF"));
            c.Flush();
            c.Save(P("deco_shells"));
        }
    }

    static void SandCastle()
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var sand = Paint.Hex("F5C878");
            var shade = Paint.Hex("E3A957");
            c.Matter = Matter.Cloth;
            c.Bevel = 9;
            SandMound(c, 64, 114, 60, 11);
            Action<float, float, float, float> tower = (x, top, w, bottom) =>
            {
                c.Add(Paint.Poly(x - w * 0.46f, top, x + w * 0.46f, top, x + w * 0.56f, bottom, x - w * 0.56f, bottom), sand);
                for (var k = -1; k <= 1; k++) c.Add(Paint.RoundRect(x + k * w * 0.36f - w * 0.14f, top - 9, w * 0.28f, 14, 2), sand);
                c.Flush();
            };
            tower(64, 46, 34, 104);
            c.Add(Paint.RoundRect(26, 76, 76, 34, 4), shade);
            c.Flush();
            tower(24, 66, 26, 112);
            tower(104, 66, 26, 112);
            var door = new GraphicsPath();
            door.AddArc(53, 80, 22, 24, 180, 180);
            door.AddLine(75, 111, 53, 111);
            door.CloseFigure();
            c.FillFlat(door, Paint.Hex("7A3F2A"));
            c.FillFlat(Paint.RoundRect(60, 56, 8, 13, 4), Paint.Hex("7A3F2A"));
            c.FillFlat(Paint.RoundRect(20.5f, 78, 7, 11, 3.5f), Paint.Hex("7A3F2A"));
            c.FillFlat(Paint.RoundRect(100.5f, 78, 7, 11, 3.5f), Paint.Hex("7A3F2A"));
            // Flag
            c.Bevel = 0;
            c.Limb(Paint.Hex("E9EEF8"), 3f, 64, 38, 64, 10);
            c.Add(Paint.Smooth(66, 9, 78, 6, 94, 13, 80, 20, 66, 22), Paint.Hex("FF4050"));
            c.Flush();
            c.Save(P("deco_sandcastle"));
        }
    }

    static void Umbrella()
    {
        using (var c = new Canvas(256, 256, 3.6f))
        {
            SandMound(c, 128, 240, 44, 10);
            c.Limb(Paint.Hex("F1E3CB"), 9, 128, 238, 128, 60);
            // Towel
            c.Bevel = 8;
            c.Add(Paint.Poly(150, 226, 236, 214, 250, 236, 160, 248), Paint.Hex("35C6E8"));
            c.Flush();
            c.Fill(Paint.Poly(168, 223, 182, 221, 193, 244, 178, 246), Color.White);
            c.Fill(Paint.Poly(200, 219, 214, 217, 226, 239, 211, 241), Color.White);
            c.Bevel = 0;
            // Canopy with stripes and a scalloped edge
            var canopy = new GraphicsPath();
            canopy.AddBezier(16, 128, 34, 30, 222, 30, 240, 128);
            for (var i = 0; i < 6; i++)
            {
                float x1 = 240 - i * 37.33f, x0 = x1 - 37.33f;
                canopy.AddBezier(x1, 128, x1 - 8, 146, x0 + 8, 146, x0, 128);
            }
            canopy.CloseFigure();
            c.Add(canopy, Paint.Hex("FF4A55"));
            c.Flush();
            for (var i = 0; i < 6; i += 2)
            {
                float a = 16 + (i + 0) * 37.33f, b = a + 37.33f;
                var s = new GraphicsPath();
                s.AddBezier(128, 56, 128 + (a - 128) * 0.62f, 66, a, 98, a, 128);
                s.AddBezier(a, 128, a + 8, 146, b - 8, 146, b, 128);
                s.AddBezier(b, 128, b, 98, 128 + (b - 128) * 0.62f, 66, 128, 56);
                s.CloseFigure();
                c.Fill(s, Paint.Hex("FFF4E2"));
            }
            c.Add(Paint.Ellipse(128, 52, 9, 9), Paint.Hex("FFC928"), Matter.Shiny);
            c.Flush();
            c.Shine(86, 78, 26, 8, 130);
            c.Save(P("deco_umbrella"));
        }
    }

    static void Barrel()
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            SandMound(c, 64, 114, 48, 10);
            var wood = Paint.Hex("C97B3A");
            c.Add(Paint.Smooth(34, 26, 64, 20, 94, 26, 104, 66, 94, 108, 64, 114, 34, 108, 24, 66), wood);
            c.Flush();
            foreach (var x in new[] { 44f, 64f, 84f }) c.Line(Paint.Shadow(wood, 0.9f), 2.2f, 64 + (x - 64) * 0.85f, 30, 64 + (x - 64) * 1.25f, 66, 64 + (x - 64) * 0.85f, 108);
            c.Limb(Paint.Hex("8FA0C4"), 6.5f, 29, 44, 64, 50, 99, 44);
            c.Limb(Paint.Hex("8FA0C4"), 6.5f, 29, 90, 64, 97, 99, 90);
            c.Add(Paint.Ellipse(64, 25, 31, 9), Paint.Hex("9B5626"));
            c.Flush();
            // Treasure peeking out
            foreach (var g in new[] { new[] { 48f, 22f }, new[] { 64f, 18f }, new[] { 80f, 22f }, new[] { 57f, 25f }, new[] { 72f, 25f } }) c.Add(Paint.Ellipse(g[0], g[1], 9, 7), Paint.Hex("FFC928"), Matter.Shiny);
            c.FlushThin(0.7f);
            Skull(c, 64, 71, 0.9f);
            c.Save(P("deco_barrel"));
        }
    }

    // Small painted skull (flat decal).
    static void Skull(Canvas c, float x, float y, float s)
    {
        var bone = Paint.Hex("FFF1D6");
        c.Fill(Paint.Ellipse(x, y - 2 * s, 12 * s, 10 * s), bone);
        c.Fill(Paint.RoundRect(x - 6.5f * s, y + 3 * s, 13 * s, 9 * s, 3 * s), bone);
        c.FillFlat(Paint.Ellipse(x - 5 * s, y - 1 * s, 3.4f * s, 3.8f * s), Paint.Ink);
        c.FillFlat(Paint.Ellipse(x + 5 * s, y - 1 * s, 3.4f * s, 3.8f * s), Paint.Ink);
        c.FillFlat(Paint.Poly(x - 1.6f * s, y + 5 * s, x + 1.6f * s, y + 5 * s, x, y + 2.4f * s), Paint.Ink);
    }

    // ---------- Jungle props ----------

    static void JungleArt()
    {
        JungleGround();
        JungleTree();
        JungleFern();
        JungleMushrooms();
        JungleStump();
        JungleMossRock();
        JungleFlytrap();
        JungleWeb();
        JungleLeaves();
        JungleFlowers();
    }

    static void JungleTree()
    {
        using (var c = new Canvas(256, 256, 3.4f))
        {
            var bark = Paint.Hex("9A5E34");
            c.Add(Paint.Smooth(100, 130, 108, 196, 74, 246, 104, 240, 128, 250, 152, 240, 184, 246, 150, 196, 158, 130), bark);
            c.Flush();
            c.Line(Paint.Shadow(bark, 0.9f), 3f, 120, 232, 118, 196, 122, 160);
            c.Line(Paint.Shadow(bark, 0.9f), 3f, 138, 230, 140, 196, 136, 166);
            Color dark = Paint.Hex("1B7F48"), mid = Paint.Hex("2FAE4B"), light = Paint.Hex("6BDB4C");
            foreach (var e in new[] { new[] { 62f, 128f, 44f }, new[] { 194f, 128f, 44f }, new[] { 108f, 142f, 40f }, new[] { 152f, 142f, 40f } }) c.Add(Paint.Ellipse(e[0], e[1], e[2], e[2] * 0.84f), dark);
            c.Flush();
            foreach (var e in new[] { new[] { 70f, 92f, 42f }, new[] { 186f, 92f, 42f }, new[] { 128f, 104f, 46f } }) c.Add(Paint.Ellipse(e[0], e[1], e[2], e[2] * 0.84f), mid);
            c.Flush();
            foreach (var e in new[] { new[] { 104f, 56f, 42f }, new[] { 154f, 58f, 40f }, new[] { 130f, 40f, 34f } }) c.Add(Paint.Ellipse(e[0], e[1], e[2], e[2] * 0.84f), light);
            c.Flush();
            // Leaf marks on the canopy, fruits
            var rnd = new Random(5);
            for (var i = 0; i < 26; i++)
            {
                float x = 50 + (float)rnd.NextDouble() * 156, y = 30 + (float)rnd.NextDouble() * 112;
                if (y < 56 && Math.Abs(x - 128) > 46) continue;
                var up = y < 74;
                c.Fill(Paint.Smooth(x - 8, y, x, y - 5, x + 8, y, x, y + 4), Paint.Alpha(up ? Paint.Hex("A6F268") : y < 112 ? Paint.Hex("5CD05A") : Paint.Hex("2C9E54"), 200));
            }
            foreach (var p in new[] { new[] { 74f, 106f }, new[] { 176f, 112f }, new[] { 124f, 86f }, new[] { 112f, 150f }, new[] { 200f, 140f } })
            {
                c.Add(Paint.Ellipse(p[0], p[1], 9, 9), Paint.Hex("FF5A3C"), Matter.Shiny);
                c.FlushThin(0.8f);
            }
            c.Save(P("deco_jungle_tree"));
        }
    }

    static void JungleFern()
    {
        using (var c = new Canvas(128, 128, 2.6f))
        {
            // Each frond: a rib with leaflets on both sides
            float[][] fronds = { new[] { 6f, 84f, 40f }, new[] { 122f, 84f, 40f }, new[] { 22f, 36f, 14f }, new[] { 106f, 36f, 14f }, new[] { 64f, 8f, 0f } };
            var n = 0;
            foreach (var f in fronds)
            {
                var col = n++ < 2 ? Paint.Hex("1F9A50") : n == 5 ? Paint.Hex("6BE05A") : Paint.Hex("38BF55");
                float dx = f[0] - 64, dy = f[1] - 116;
                for (var i = 1; i <= 7; i++)
                {
                    var t = i / 7.5f;
                    float x = 64 + dx * t, y = 116 + dy * t - f[2] * (float)Math.Sin(t * Math.PI);
                    float tx = dx, ty = dy - f[2] * (float)(Math.Cos(t * Math.PI) * Math.PI);
                    var l = (float)Math.Sqrt(tx * tx + ty * ty);
                    tx /= l; ty /= l;
                    var len = 19f * (1.05f - t * 0.72f);
                    foreach (var s in new[] { -1f, 1f })
                        c.Add(Paint.Spike(x - tx * 4.5f, y - ty * 4.5f, x + tx * 4.5f, y + ty * 4.5f, x + tx * len * 0.55f - ty * s * len, y + ty * len * 0.55f + tx * s * len, 0f), col);
                }
                c.Add(Paint.Spike(64 + dx * 0.86f - 4, 116 + dy * 0.86f, 64 + dx * 0.86f + 4, 116 + dy * 0.86f, f[0], f[1], 0f), col);
                c.Flush();
            }
            c.Save(P("deco_jungle_fern"));
        }
    }

    static void Toadstool(Canvas c, float x, float bottom, float w, float h, Color cap)
    {
        c.Add(Paint.Smooth(x - w * 0.16f, bottom - h * 0.6f, x + w * 0.16f, bottom - h * 0.6f, x + w * 0.22f, bottom - 2, x, bottom + 2, x - w * 0.22f, bottom - 2), Paint.Hex("FFECCB"));
        c.Flush();
        var top = bottom - h;
        c.Add(Paint.Smooth(x - w * 0.5f, bottom - h * 0.46f, x - w * 0.36f, top + h * 0.14f, x, top, x + w * 0.36f, top + h * 0.14f, x + w * 0.5f, bottom - h * 0.46f, x, bottom - h * 0.36f), cap, Matter.Shiny);
        c.Flush();
        foreach (var s in new[] { new[] { -0.24f, 0.28f, 0.09f }, new[] { 0.08f, 0.16f, 0.10f }, new[] { 0.29f, 0.40f, 0.07f }, new[] { -0.02f, 0.44f, 0.06f } })
            c.Patch(Paint.Ellipse(x + s[0] * w, top + s[1] * h, s[2] * w, s[2] * w * 0.82f), Paint.Hex("FFF6E4"));
    }

    static void JungleMushrooms()
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            Toadstool(c, 50, 114, 70, 94, Paint.Hex("FF3B3B"));
            Toadstool(c, 94, 117, 48, 60, Paint.Hex("FF8A1E"));
            Toadstool(c, 24, 119, 32, 36, Paint.Hex("A445FF"));
            c.Add(Paint.Spike(62, 119, 72, 119, 58, 98, 0.1f), Paint.Hex("3FC454"));
            c.Add(Paint.Spike(68, 119, 78, 119, 76, 94, -0.1f), Paint.Hex("6BE05A"));
            c.Flush();
            c.Save(P("deco_jungle_mushrooms"));
        }
    }

    static void JungleStump()
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var bark = Paint.Hex("A5642F");
            c.Add(Paint.Smooth(32, 46, 96, 46, 98, 92, 120, 116, 88, 112, 64, 119, 40, 112, 8, 116, 30, 92), bark);
            c.Flush();
            c.Line(Paint.Shadow(bark, 0.9f), 2.6f, 46, 64, 45, 84, 36, 104);
            c.Line(Paint.Shadow(bark, 0.9f), 2.6f, 66, 66, 66, 108);
            c.Line(Paint.Shadow(bark, 0.9f), 2.6f, 84, 64, 85, 86, 94, 104);
            c.Add(Paint.Ellipse(64, 45, 34, 14), Paint.Hex("FFD797"));
            c.Flush();
            using (var pen = new Pen(Paint.Hex("D6924E"), 2.4f)) for (var r = 1; r <= 3; r++) c.G.DrawEllipse(pen, 64 - r * 8, 45 - r * 3.2f, r * 16, r * 6.4f);
            // Moss dripping from the rim, little mushrooms
            c.Add(Paint.Smooth(28, 48, 40, 56, 58, 60, 56, 70, 48, 66, 44, 80, 36, 68, 28, 66), Paint.Hex("5BCB4C"));
            c.Flush();
            Toadstool(c, 98, 92, 26, 26, Paint.Hex("FF5A3C"));
            c.Add(Paint.Spike(76, 42, 82, 42, 70, 16, 0.2f), Paint.Hex("6BE05A"));
            c.Add(Paint.Spike(79, 42, 85, 42, 98, 20, -0.2f), Paint.Hex("3FC454"));
            c.Flush();
            c.Save(P("deco_jungle_stump"));
        }
    }

    static void JungleMossRock()
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var stone = Paint.Hex("8A9CB8");
            c.Add(Paint.Smooth(78, 112, 82, 80, 98, 70, 114, 82, 120, 108, 98, 115), Paint.Shadow(stone, 0.25f));
            c.Flush();
            c.Add(Paint.Smooth(10, 108, 16, 66, 40, 36, 72, 38, 94, 68, 98, 106, 54, 117), stone);
            c.Flush();
            c.Line(Paint.Shadow(stone, 1f), 2.4f, 62, 84, 56, 96, 62, 108);
            c.Add(Paint.Smooth(14, 72, 26, 44, 48, 32, 72, 36, 92, 62, 84, 76, 74, 66, 64, 80, 52, 68, 38, 84, 28, 70), Paint.Hex("55C94A"));
            c.Flush();
            c.Patch(Paint.Ellipse(48, 46, 13, 7), Paint.Hex("A2EE5E"));
            for (var k = 0; k < 5; k++)
            {
                var p = Polar(74, 52, 5, k * 72 - 90);
                c.Add(Paint.Ellipse(p.X, p.Y, 4.2f, 4.2f), Paint.Hex("FFF1F6"));
            }
            c.FlushThin(0.6f);
            c.FillFlat(Paint.Ellipse(74, 52, 2.6f, 2.6f), Paint.Hex("FFC028"));
            c.Save(P("deco_jungle_mossrock"));
        }
    }

    // Pitcher plants: harmless looking cousins of the flytrap enemy, so the player does not take them for one.
    static void JungleFlytrap()
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            Action<float, float, float, Color> pitcher = (x, bottom, s, col) =>
            {
                c.Add(Paint.Smooth(x - 15 * s, bottom - 62 * s, x + 15 * s, bottom - 62 * s, x + 17 * s, bottom - 28 * s, x + 6 * s, bottom, x - 6 * s, bottom, x - 17 * s, bottom - 28 * s), col);
                c.Flush();
                c.Add(Paint.Ellipse(x, bottom - 62 * s, 18 * s, 8 * s), Paint.Hex("FF4F84"));
                c.Flush();
                c.FillFlat(Paint.Ellipse(x, bottom - 61 * s, 12 * s, 4.6f * s), Paint.Hex("5A1038"));
                c.Add(Paint.Smooth(x - 12 * s, bottom - 72 * s, x - 4 * s, bottom - 90 * s, x + 16 * s, bottom - 92 * s, x + 12 * s, bottom - 74 * s), Paint.Hex("FF7FA4"));
                c.Flush();
            };
            c.Add(Paint.Spike(54, 112, 66, 120, 8, 100, 0.2f), Paint.Hex("2FA64A"));
            c.Add(Paint.Spike(66, 120, 76, 112, 120, 100, -0.2f), Paint.Hex("2FA64A"));
            c.Flush();
            pitcher(90, 112, 0.76f, Paint.Hex("8BDC4C"));
            pitcher(48, 116, 1.08f, Paint.Hex("5FCB4A"));
            c.Save(P("deco_jungle_flytrap"));
        }
    }

    static void JungleWeb()
    {
        using (var c = new Canvas(128, 128, 0f))
        {
            const float cx = 64, cy = 64;
            var pts = new PointF[9][];
            for (var k = 0; k < 9; k++)
            {
                pts[k] = new PointF[6];
                for (var r = 0; r < 6; r++)
                {
                    var a = (k % 8) * 45 + 11 + (k % 8 % 3) * 5;
                    var p = Polar(0, 0, r * 11.4f, a);
                    pts[k][r] = new PointF(cx + p.X, cy + p.Y * 0.86f);
                }
            }
            for (var pass = 0; pass < 2; pass++)
                using (var pen = new Pen(pass == 0 ? Color.FromArgb(110, 40, 30, 70) : Color.FromArgb(245, 250, 250, 255), pass == 0 ? 3.6f : 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    for (var k = 0; k < 8; k++)
                    {
                        c.G.DrawLine(pen, new PointF(cx, cy), pts[k][5]);
                        for (var r = 1; r < 5; r++)
                        {
                            PointF a = pts[k][r], b = pts[k + 1][r];
                            var m = new PointF((a.X + b.X) / 2 * 0.86f + cx * 0.14f, (a.Y + b.Y) / 2 * 0.86f + cy * 0.14f);
                            c.G.DrawBezier(pen, a, m, m, b);
                        }
                    }
            foreach (var d in new[] { pts[1][3], pts[4][2], pts[6][4] })
            {
                c.Glow(d.X, d.Y, 7, 7, Color.FromArgb(220, 130, 225, 255));
                c.FillFlat(Paint.Ellipse(d.X, d.Y, 2.6f, 2.6f), Color.White);
            }
            c.Save(P("deco_jungle_web"));
        }
    }

    static void JungleLeaves()
    {
        using (var c = new Canvas(128, 128, 2.4f))
        {
            Color[] colors = { Paint.Hex("FFA21E"), Paint.Hex("B9D93C"), Paint.Hex("F2602E"), Paint.Hex("5FC94A"), Paint.Hex("FFC93A") };
            var rnd = new Random(3);
            for (var i = 0; i < 10; i++)
            {
                float x = 30 + (float)rnd.NextDouble() * 68, y = 44 + (float)rnd.NextDouble() * 44;
                var st = c.G.Save();
                c.G.TranslateTransform(x, y);
                c.G.RotateTransform((float)rnd.NextDouble() * 360f);
                var col = colors[i % colors.Length];
                c.Add(Paint.Smooth(-19, 0, -4, -10, 19, 0, -4, 10), col);
                c.Flush();
                c.Line(Paint.Shadow(col, 0.8f), 1.7f, -15, 0, 14, 0);
                c.Line(Paint.Shadow(col, 0.8f), 1.3f, -6, 0, -1, -6);
                c.Line(Paint.Shadow(col, 0.8f), 1.3f, -2, 0, 4, 5);
                c.G.Restore(st);
            }
            c.Save(P("deco_jungle_leaves"));
        }
    }

    static void JungleFlowers()
    {
        using (var c = new Canvas(128, 128, 2.4f))
        {
            foreach (var l in new[] { new[] { 20f, 96f }, new[] { 108f, 94f }, new[] { 40f, 40f }, new[] { 96f, 38f }, new[] { 64f, 108f }, new[] { 12f, 62f }, new[] { 118f, 64f } })
                c.Add(Paint.Spike(64 - (l[1] - 68) * 0.14f, 68 + (l[0] - 64) * 0.14f, 64 + (l[1] - 68) * 0.14f, 68 - (l[0] - 64) * 0.14f, l[0], l[1], 0.1f), Paint.Hex("35B356"));
            c.Flush();
            Color[] petals = { Paint.Hex("FF4F9A"), Paint.Hex("FFB31E"), Paint.Hex("A65BFF"), Paint.Hex("FF5A4A") };
            float[][] at = { new[] { 40f, 62f, 1.15f }, new[] { 82f, 54f, 1.25f }, new[] { 66f, 84f, 1.1f }, new[] { 98f, 82f, 0.85f } };
            for (var i = 0; i < 4; i++)
            {
                float x = at[i][0], y = at[i][1], s = at[i][2];
                for (var k = 0; k < 6; k++)
                {
                    var p = Polar(x, y, 9.5f * s, k * 60 + i * 20);
                    c.Add(Paint.Ellipse(p.X, p.Y, 7 * s, 6.6f * s), petals[i]);
                }
                c.Flush();
                c.Add(Paint.Ellipse(x, y, 4.8f * s, 4.6f * s), Paint.Hex("FFE45A"));
                c.FlushThin(0.5f);
            }
            c.Save(P("deco_jungle_flowers"));
        }
    }

    // ---------- Experience pearl: a cut crystal in near white, tinted by the game ----------
    static void Pearl()
    {
        using (var c = new Canvas(64, 64, 2.6f))
        {
            // Rounded crystal: six facets around a bright table
            var o = new PointF[6];
            var n = new PointF[6];
            for (var i = 0; i < 6; i++)
            {
                o[i] = Polar(32, 32, 25, i * 60 - 90);
                n[i] = Polar(32, 31, 13.5f, i * 60 - 90);
            }
            var shape = new GraphicsPath();
            shape.AddPolygon(o);
            using (var pen = new Pen(Paint.Ink, 6.4f) { LineJoin = LineJoin.Round }) c.G.DrawPath(pen, shape);
            int[] tone = { 232, 200, 176, 196, 240, 255 };
            for (var i = 0; i < 6; i++)
            {
                var j = (i + 1) % 6;
                c.FillFlat(Paint.Poly(o[i].X, o[i].Y, o[j].X, o[j].Y, n[j].X, n[j].Y, n[i].X, n[i].Y), Color.FromArgb(255, tone[i], Math.Min(255, tone[i] + 6), Math.Min(255, tone[i] + 14)));
            }
            var table = new GraphicsPath();
            table.AddPolygon(n);
            c.Gradient(table, Color.White, Color.FromArgb(255, 205, 214, 232), 60f);
            using (var pen = new Pen(Color.FromArgb(200, 255, 255, 255), 1.3f) { LineJoin = LineJoin.Round })
            {
                c.G.DrawPath(pen, table);
                for (var i = 0; i < 6; i++) c.G.DrawLine(pen, o[i], n[i]);
            }
            c.FillFlat(Paint.Star(23, 20, 8, 1.8f, 4, 0), Color.White);
            c.Save(P("pickup_pearl"));
        }
    }
}
