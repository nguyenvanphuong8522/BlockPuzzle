// The normal enemies and the chapter 2 bosses. Written for C# 5 (see ArtGen.cs).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

static partial class ArtGen
{
    static Matter Wet { get { return new Matter { Gloss = 0.8f, Rim = 0.8f, Relief = 1f }; } }

    static void Spots(Canvas c, Color color, params float[] xyr)
    {
        for (var i = 0; i + 2 < xyr.Length; i += 3) c.Fill(Paint.Ellipse(xyr[i], xyr[i + 1], xyr[i + 2], xyr[i + 2] * 0.82f), color);
    }

    // ---------- Flying fish: blue body, big rainbow wings ----------
    static void FlyingFish(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            c.Fit(0.96f, 70, 64);
            c.Matter = Wet;
            var up = f == 0;
            var body = Paint.Hex("1E8CFF");
            // Far wing, tail
            c.Add(up ? Paint.Spike(58, 56, 80, 54, 60, 10, 0.16f) : Paint.Spike(58, 58, 80, 58, 56, 38, 0.2f), Paint.Hex("7C5CFF"));
            c.Add(Paint.Spike(34, 60, 34, 70, 3, 42, 0.18f), Paint.Hex("FFB52E"));
            c.Add(Paint.Spike(34, 64, 34, 74, 5, 92, -0.18f), Paint.Hex("FF8A1E"));
            c.Flush();
            c.Add(Paint.Smooth(26, 66, 44, 50, 72, 44, 100, 50, 116, 64, 102, 80, 72, 87, 44, 80), body);
            c.Flush();
            c.Patch(Paint.Smooth(40, 76, 66, 74, 96, 74, 110, 70, 98, 81, 70, 86, 48, 82), Paint.Hex("EAFBFF"));
            Spots(c, Paint.Hex("7FD4FF"), 52, 58, 3, 62, 52, 2.4f, 60, 63, 2.2f, 44, 64, 2);
            c.Shine(78, 51, 14, 3.6f, 150);
            // Near wing with bright ribs
            var wing = up ? Paint.Smooth(66, 66, 48, 48, 26, 16, 44, 18, 66, 32, 84, 60) : Paint.Smooth(66, 66, 44, 74, 22, 102, 44, 106, 68, 96, 86, 72);
            c.Add(wing, Paint.Hex("2BE0E8"));
            c.Flush();
            for (var i = 0; i < 3; i++)
                if (up) c.Line(Paint.Hex(i == 1 ? "FFE45C" : "D6FFFF"), 2.4f, 70 + i * 4, 58 - i * 1.5f, 52 + i * 7, 40 - i * 2, 36 + i * 8, 23 + i * 3);
                else c.Line(Paint.Hex(i == 1 ? "FFE45C" : "D6FFFF"), 2.4f, 70 + i * 4, 74 + i * 1.5f, 50 + i * 8, 86 + i * 2, 34 + i * 9, 100 - i * 2);
            c.Eye(97, 60, 8, 8.6f, 0.6f, 0.1f);
            c.Brow(84, 48, 104, 52);
            c.Laugh(106, 72, 11, 5);
            c.Save(P("enemy1_flyfish_" + f));
        }
    }

    // ---------- Jelly: glowing violet bell, frilly tentacles ----------
    static void Jelly(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            c.Matter = Wet;
            var squash = new[] { 0f, 4f, -3f }[f];
            var wave = new[] { 0f, 5f, -5f }[f];
            c.Glow(64, 56, 62, 54, Color.FromArgb(120, 214, 110, 255));
            string[] tones = { "FF7AD8", "FFA6E8", "FF7AD8", "FFA6E8", "FF7AD8" };
            for (var i = 0; i < 5; i++)
            {
                var x = 38 + i * 13f;
                var w = i % 2 == 0 ? wave : -wave;
                c.Limb(Paint.Hex(tones[i]), 6.5f, x, 66, x + w, 82, x - w, 98 - squash, x + w * 0.6f + (i - 2) * 2, 114 - squash);
            }
            var dome = new GraphicsPath();
            float s = squash;
            dome.AddArc(20 - s, 16 + s, 88 + s * 2, 88 - s * 2, 180, 180);
            dome.AddCurve(new[]
            {
                new PointF(108 + s, 60), new PointF(100, 73), new PointF(88, 66), new PointF(76, 76), new PointF(64, 68),
                new PointF(52, 76), new PointF(40, 66), new PointF(28, 73), new PointF(20 - s, 60)
            }, 0.55f);
            dome.CloseFigure();
            c.Add(dome, Paint.Hex("A24DFF"));
            c.Flush();
            c.Patch(Paint.Smooth(26 - s, 60, 40, 57, 64, 62, 88, 57, 102 + s, 60, 97, 68, 88, 63, 76, 71, 64, 64, 52, 71, 40, 63, 31, 68), Paint.Hex("FF7AD8"));
            Spots(c, Paint.Hex("E3BCFF"), 86, 32 + s, 5, 94, 42 + s, 3, 38, 40 + s, 3.4f, 74, 23 + s, 3);
            c.Shine(50, 30 + s, 13, 7, 200);
            c.Eye(52, 50, 7.4f, 8.6f, 0.2f, 0.3f);
            c.Eye(78, 50, 7.4f, 8.6f, -0.1f, 0.3f);
            c.Brow(42, 38, 58, 42);
            c.Brow(88, 38, 72, 42);
            c.Save(P("enemy2_jelly_" + f));
        }
    }

    // ---------- Starfish ----------
    static void Starfish(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            c.Matter = Wet;
            var rot = -90f + (f == 0 ? -8f : 8f);
            using (var star = new GraphicsPath())
            {
                var pts = new PointF[10];
                for (var i = 0; i < 10; i++)
                {
                    var a = (rot + i * 36) * Math.PI / 180;
                    var r = i % 2 == 0 ? 57 : 32;
                    pts[i] = new PointF(64 + (float)Math.Cos(a) * r, 68 + (float)Math.Sin(a) * r);
                }
                star.AddClosedCurve(pts, 0.42f);
                c.Add((GraphicsPath)star.Clone(), Paint.Hex("FF9A1F"));
                c.Flush();
            }
            // Rows of studs down every arm
            for (var k = 0; k < 5; k++)
            {
                var a = (rot + k * 72) * Math.PI / 180;
                for (var i = 0; i < 4; i++)
                {
                    float r = 26 + i * 8.2f, s = 4.2f - i * 0.75f;
                    c.Patch(Paint.Ellipse(64 + (float)Math.Cos(a) * r, 68 + (float)Math.Sin(a) * r, s, s), Paint.Hex(i % 2 == 0 ? "FFE36A" : "FF5E3A"));
                }
            }
            c.Eye(54, 64, 8.2f, 9.4f, 0.25f, 0.2f);
            c.Eye(75, 64, 8.2f, 9.4f, -0.15f, 0.2f);
            c.Brow(43, 50, 60, 56);
            c.Brow(86, 50, 69, 56);
            c.Laugh(64.5f, 77, 17, 7.5f);
            c.Save(P("enemy3_starfish_" + f));
        }
    }

    // ---------- Octopus: pink, spotted, suckers on the curled arms ----------
    static void Octopus(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            c.Fit(0.94f, 64, 122);
            c.Matter = Wet;
            var color = Paint.Hex("FF4F9E");
            var pale = Paint.Hex("FFC2DE");
            var w = new[] { 0f, 5f, -5f }[f];
            foreach (var i in new[] { 0, 4, 1, 3, 2 })
            {
                var x = 38 + i * 13f;
                var d = i - 2;
                var s = i % 2 == 0 ? w : -w;
                float x1 = x + d * 7 + s, x2 = x + d * 11 + s * 0.5f, x3 = x + d * 13 - Math.Sign(d) * -5 - s * 0.6f;
                c.Limb(i % 2 == 0 ? color : Paint.Hex("F0388A"), 11, x, 72, x1, 92, x2, 108, x3, 116);
                for (var k = 0; k < 3; k++) c.Fill(Paint.Ellipse(x + (x1 - x) * (0.7f + k * 0.12f) + k * d * 2.5f, 90 + k * 9, 2.4f, 2f), pale);
            }
            c.Add(Paint.Smooth(26, 54, 32, 26, 64, 11, 96, 26, 102, 54, 90, 80, 64, 87, 38, 80), color);
            c.Flush();
            Spots(c, Paint.Hex("FF9CCB"), 84, 28, 6, 93, 42, 3.8f, 74, 20, 3, 36, 42, 3.6f, 40, 31, 2.4f);
            c.Shine(52, 24, 13, 7, 180);
            c.Eye(51, 54, 9, 10.6f, 0.25f, 0.2f);
            c.Eye(78, 54, 9, 10.6f, -0.05f, 0.2f);
            c.Brow(39, 38, 58, 44);
            c.Brow(90, 38, 71, 44);
            c.Blush(38, 68);
            c.Blush(91, 68);
            using (var p = Paint.Ellipse(64.5f, 74, 6, 5.4f)) c.FillFlat(p, Paint.Ink);
            using (var p = Paint.Ellipse(64.5f, 74.4f, 4, 3.4f)) c.FillFlat(p, Paint.Hex("8E1240"));
            c.Save(P("enemy4_octopus_" + f));
        }
    }

    // ---------- Hermit crab: painted spiral shell ----------
    static void Hermit(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            c.Fit(0.95f, 62, 122);
            c.Matter = Wet;
            var leg = f == 0 ? 0f : 3f;
            var body = Paint.Hex("FF6A2E");
            c.Limb(body, 6, 34, 92, 21, 100 + leg, 15, 115 + leg * 0.5f);
            c.Limb(body, 6, 48, 98, 42, 108 - leg, 38, 118 - leg * 0.5f);
            c.Limb(body, 6, 64, 102, 62, 112 + leg * 0.5f, 58, 119);
            // Shell: a fat cone with a spiral ridge
            c.Add(Paint.Smooth(42, 90, 42, 54, 62, 24, 92, 14, 116, 34, 121, 68, 108, 98, 76, 108), Paint.Hex("2BB7C9"));
            c.Flush();
            c.Patch(Paint.Smooth(50, 88, 50, 58, 68, 36, 90, 30, 106, 44, 109, 68, 98, 90, 74, 98), Paint.Hex("FFE2A8"));
            c.Patch(Paint.Smooth(60, 84, 60, 62, 74, 46, 90, 44, 99, 56, 98, 72, 88, 86, 73, 90), Paint.Hex("FF7F6A"));
            c.Patch(Paint.Smooth(70, 78, 70, 64, 80, 56, 89, 60, 90, 70, 82, 80), Paint.Hex("FFE2A8"));
            c.Patch(Paint.Ellipse(80.5f, 69, 5, 6), Paint.Hex("FF7F6A"));
            foreach (var p in new[] { new[] { 60f, 24f }, new[] { 86f, 13f }, new[] { 110f, 24f }, new[] { 121f, 52f } })
            {
                c.Add(Paint.Ellipse(p[0], p[1], 6, 6), Paint.Hex("FFC93A"));
                c.Flush();
            }
            // Head, big claw, eye stalks
            c.Limb(body, 5, 30, 78, 25, 56);
            c.Limb(body, 5, 42, 76, 45, 54);
            c.Add(Paint.Ellipse(38, 86, 20, 15), body);
            c.Flush();
            c.Limb(body, 7, 26, 92, 18, 90);
            c.Add(Paint.Pie(14, 82, 13, 236 + (f == 0 ? 0 : 12), 360 - (f == 0 ? 52 : 28)), body);
            c.Flush();
            c.Shine(12, 88, 4, 2.4f, 140);
            c.Eye(24, 50, 8, 9, -0.3f, 0.2f);
            c.Eye(46, 48, 8, 9, -0.4f, 0.2f);
            c.Brow(13, 38, 31, 43);
            c.Brow(56, 37, 40, 42);
            c.Laugh(36, 85, 14, 6);
            c.Save(P("enemy5_hermit_" + f));
        }
    }

    // ---------- Cannon squid ----------
    static void Squid(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            c.Fit(0.96f, 64, 122);
            c.Matter = Wet;
            var color = Paint.Hex("10C2A8");
            var dark = Paint.Hex("0A8F9A");
            var gold = Paint.Hex("FFC02E");
            var w = new[] { 0f, 5f, -5f }[f];
            for (var i = 0; i < 5; i++)
            {
                var x = 31 + i * 11f;
                var sway = i % 2 == 0 ? w : -w;
                c.Limb(i % 2 == 0 ? dark : color, 8, x, 82, x + sway * 0.6f, 98, x - sway * 0.4f, 110, x + sway + (i - 2) * 2, 120);
            }
            // Mantle: tall pointed body with side fins
            c.Add(Paint.Spike(34, 24, 28, 46, 5, 26, -0.16f), dark);
            c.Add(Paint.Spike(74, 24, 80, 46, 103, 26, 0.16f), dark);
            c.Add(Paint.Smooth(54, 3, 74, 22, 86, 46, 86, 70, 74, 90, 34, 90, 22, 70, 22, 46, 34, 22), color);
            c.Flush();
            Spots(c, Paint.Hex("8CF5DC"), 64, 20, 4.2f, 72, 31, 3, 58, 11, 2.4f, 34, 34, 3);
            c.Shine(42, 26, 6, 12, 170);
            // Cannon snout with gold bands
            var puff = f == 0 ? 0f : 2f;
            c.Limb(dark, 21, 54, 71, 80, 72, 100, 73);
            c.Flush();
            c.Line(gold, 5, 74, 62.5f, 75, 72, 74, 81.5f);
            c.Add(Paint.Ellipse(107, 73, 11 + puff, 17 + puff), gold);
            c.Flush();
            using (var p = Paint.Ellipse(109, 73, 6.5f + puff * 0.6f, 11 + puff * 0.8f)) { c.FillFlat(p, Paint.Hex("0B2A3A")); }
            c.Glow(110, 76, 6, 9, Color.FromArgb(150, 120, 70, 255));
            c.Eye(40, 49, 8.6f, 10, 0.55f, 0.2f);
            c.Eye(66, 49, 8.6f, 10, 0.45f, 0.2f);
            c.Brow(28, 34, 47, 40);
            c.Brow(79, 34, 60, 40);
            c.Save(P("enemy7_squid_" + f));
        }
    }

    // ---------- Swordfish ----------
    static void Swordfish(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            c.Fit(0.95f, 64, 64);
            c.Matter = Wet;
            var back = Paint.Hex("3557F0");
            var dark = Paint.Hex("5A2FD0");
            var sway = f == 0 ? -5f : 5f;
            var fin = f == 0 ? 0f : 4f;
            c.Add(Paint.Spike(28, 58, 24, 70, 1, 32 + sway, 0.2f), dark);
            c.Add(Paint.Spike(24, 64, 28, 76, 3, 100 + sway, -0.2f), dark);
            c.Add(Paint.Spike(40, 54, 76, 50, 42, 8, 0.14f), dark);
            c.Add(Paint.Spike(52, 76, 68, 78, 40, 106 + fin, -0.16f), dark);
            c.Flush();
            for (var i = 0; i < 3; i++) c.Line(Paint.Hex("A58BFF"), 2f, 52 + i * 7, 48 - i, 48 + i * 4, 30 + i * 3);
            // Golden blade
            c.Matter = Matter.Shiny;
            c.Add(Paint.Poly(88, 55, 128, 57, 88, 69), Paint.Hex("FFD24A"));
            c.Flush();
            c.Line(Paint.Hex("FFF6CC"), 2f, 94, 60, 120, 58);
            c.Matter = Wet;
            c.Add(Paint.Smooth(18, 66, 36, 50, 62, 43, 88, 48, 102, 60, 90, 77, 62, 85, 36, 80), back);
            c.Flush();
            c.Patch(Paint.Smooth(32, 75, 58, 72, 82, 73, 97, 67, 86, 78, 60, 84, 40, 80), Paint.Hex("EAF2FF"));
            c.Line(Paint.Hex("7FA0FF"), 3f, 32, 61, 52, 54, 68, 53);
            c.Shine(66, 49, 12, 3.4f, 150);
            c.Eye(84, 59, 8, 8.8f, 0.55f, 0.1f);
            c.Brow(70, 46, 91, 51);
            c.Line(Paint.Ink, 2.4f, 83, 73, 92, 71);
            c.Save(P("enemy17_swordfish_" + f));
        }
    }

    // ---------- Poison spider (enemy type 11): pale fur, violet venom marks, leaves a poison pool ----------
    static void Spider(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var white = Paint.Hex("EDE6FF");
            var purple = Paint.Hex("A02BF0");
            var venom = Paint.Hex("8CFF3A");
            var step = f == 0 ? 4f : -4f;
            foreach (var m in new[] { -1f, 1f })
                for (var i = 0; i < 4; i++)
                {
                    var lift = (i % 2 == 0 ? step : -step) * m * -1f;
                    float y = 64 + i * 7, kx = 64 + m * (47 + i * 2), ky = 34 + i * 11 + lift, fx = 64 + m * (58 - i * 4), fy = 80 + i * 12 - lift * 0.5f;
                    c.Limb(i % 2 == 0 ? white : Paint.Hex("CDBBF5"), 6.5f, 64 + m * 24, y, kx, ky);
                    c.Limb(purple, 5, kx, ky, fx, fy);
                    c.Fill(Paint.Ellipse(kx, ky, 3.6f, 3.6f), venom);
                }
            // Abdomen behind, then the head
            c.Add(Paint.Smooth(34, 50, 44, 26, 64, 18, 84, 26, 94, 50, 82, 68, 46, 68), purple);
            c.Flush();
            c.Patch(Paint.Poly(54, 26, 74, 26, 66, 38, 75, 50, 53, 50, 62, 38), venom);
            c.Shine(48, 32, 6, 5, 150);
            c.Add(Paint.Smooth(28, 78, 38, 54, 64, 47, 90, 54, 100, 78, 88, 102, 64, 109, 40, 102), white);
            c.Flush();
            Spots(c, purple, 51, 57, 3.2f, 64, 54, 3.4f, 77, 57, 3.2f);
            c.Eye(49, 76, 10, 11, 0.25f, 0.2f);
            c.Eye(79, 76, 10, 11, -0.2f, 0.2f);
            c.Brow(36, 60, 57, 66);
            c.Brow(92, 60, 71, 66);
            c.Add(Paint.Spike(54, 94, 63, 95, 59, 110, 0.1f), purple);
            c.Add(Paint.Spike(65, 95, 74, 94, 69, 110, -0.1f), purple);
            c.Flush();
            c.Fill(Paint.Ellipse(59, 109, 2.4f, 3), venom);
            c.Blush(38, 90);
            c.Blush(90, 90);
            c.Save(P("enemy11_spider_" + f));
        }
    }

    // ---------- Praying mantis (enemy type 12) ----------
    static void Mantis(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            c.Matter = Wet;
            var green = Paint.Hex("5FD02A");
            var dark = Paint.Hex("2E9E3A");
            var blade = Paint.Hex("FFE04A");
            var swing = f == 0 ? 0f : 7f;
            var step = f == 0 ? 3f : -3f;
            foreach (var m in new[] { -1f, 1f })
            {
                c.Limb(dark, 5, 64 + m * 10, 92, 64 + m * 32, 94 + step * m, 64 + m * 40, 116);
                c.Limb(dark, 5, 64 + m * 8, 100, 64 + m * 21, 106 - step * m, 64 + m * 25, 119);
            }
            // Folded wings, abdomen, thorax
            c.Add(Paint.Spike(52, 76, 60, 92, 34, 112, -0.2f), Paint.Hex("9BEA5A"));
            c.Add(Paint.Spike(76, 76, 68, 92, 94, 112, 0.2f), Paint.Hex("9BEA5A"));
            c.Add(Paint.Smooth(64, 74, 78, 84, 80, 102, 64, 120, 48, 102, 50, 84), green);
            c.Flush();
            c.Patch(Paint.Smooth(64, 82, 72, 90, 72, 104, 64, 113, 56, 104, 56, 90), Paint.Hex("DBFF9A"));
            for (var i = 0; i < 3; i++) c.Line(dark, 1.8f, 57, 91 + i * 7, 64, 93 + i * 7, 71, 91 + i * 7);
            c.Limb(green, 12, 64, 64, 64, 80);
            // Scythe arms
            foreach (var m in new[] { -1f, 1f })
            {
                c.Limb(green, 8, 64 + m * 7, 70, 64 + m * 28, 72 + swing * 0.5f, 64 + m * 37, 54 + swing);
                c.Add(Paint.Smooth(64 + m * 32, 58 + swing, 64 + m * 34, 38 + swing, 64 + m * 50, 26 + swing, 64 + m * 52, 44 + swing, 64 + m * 43, 72 + swing, 64 + m * 34, 90 + swing, 64 + m * 38, 70 + swing), blade);
                c.Flush();
                for (var i = 0; i < 3; i++)
                    c.Fill(Paint.Poly(64 + m * (36 + i * 0.6f), 58 + i * 7 + swing, 64 + m * (36 + i * 0.6f), 64 + i * 7 + swing, 64 + m * (30 + i), 60 + i * 7 + swing), Paint.Hex("E8521E"));
            }
            // Antennae, wide triangular head
            c.Limb(dark, 2, 56, 30, 48, 14, 36, 6);
            c.Limb(dark, 2, 72, 30, 80, 14, 92, 6);
            c.Add(Paint.Smooth(30, 34, 46, 24, 64, 28, 82, 24, 98, 34, 88, 52, 64, 68, 40, 52), green);
            c.Flush();
            c.Eye(44, 38, 10.5f, 11, 0.35f, 0.2f);
            c.Eye(84, 38, 10.5f, 11, -0.35f, 0.2f);
            c.Brow(30, 23, 54, 30);
            c.Brow(98, 23, 74, 30);
            c.Laugh(64, 52, 12, 5.5f);
            c.Save(P("enemy12_mantis_" + f));
        }
    }

    // ---------- Flytraps: one jaw pair for the sprout and the boss ----------
    static void TrapHead(Canvas c, float cx, float cy, float r, float open, Color green, Color lip, int teeth, bool queen)
    {
        float up = cy - r * 0.20f * open, low = cy + r * 0.20f * open;
        // Throat first, then the two jaws around it
        c.Add(Paint.Ellipse(cx, cy, r * 0.90f, r * 0.50f), Paint.Hex("8E0F3C"));
        c.Add(HalfEllipse(cx, low, r, r * 0.86f, false), green);
        c.Add(HalfEllipse(cx, up, r, r * 0.92f, true), green);
        c.Flush();
        c.Patch(HalfEllipse(cx, low, r * 0.88f, r * 0.34f, false), lip);
        c.Patch(HalfEllipse(cx, up, r * 0.88f, r * 0.30f, true), lip);
        using (var p = Paint.Ellipse(cx, cy, r * 0.72f, r * 0.30f * open + 2)) c.FillFlat(p, Paint.Hex("5A0730"));
        c.Patch(Paint.Ellipse(cx + r * 0.06f, low + r * 0.04f, r * 0.32f, r * 0.13f), Paint.Hex("FF8AA6"));
        var step = r * 1.62f / teeth;
        for (var i = 0; i < teeth; i++)
        {
            var x = cx - r * 0.81f + step * (i + 0.5f);
            var k = 1f - Math.Abs(i - (teeth - 1) / 2f) / teeth;
            c.Add(Paint.Spike(x - step * 0.42f, up - 1, x + step * 0.42f, up - 1, x, up + r * 0.30f * (0.45f + k), 0), Paint.Hex("FFF6DC"));
            if (i < teeth - 1)
                c.Add(Paint.Spike(x + step * 0.12f, low + 1, x + step * 0.88f, low + 1, x + step * 0.5f, low - r * 0.26f * (0.45f + k), 0), Paint.Hex("FFF6DC"));
        }
        var saved = c.ShadowStrength;
        c.ShadowStrength = 0;
        c.FlushThin(0.35f);
        c.ShadowStrength = saved;
        // Eyes on the upper jaw
        float ex = r * 0.40f, ey = up - r * 0.50f, es = r * 0.215f;
        c.Eye(cx - ex, ey, es, es * 1.05f, 0.3f, 0.3f);
        c.Eye(cx + ex, ey, es, es * 1.05f, -0.3f, 0.3f);
        var b = r / 32f;
        c.Brow(cx - ex - 9 * b, ey - 11 * b, cx - ex + 9 * b, ey - 5 * b);
        c.Brow(cx + ex + 9 * b, ey - 11 * b, cx + ex - 9 * b, ey - 5 * b);
    }

    static void FlytrapSprout(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var leaf = Paint.Hex("2FA63A");
            c.Add(Paint.Spike(62, 108, 64, 120, 12, 92, 0.24f), leaf);
            c.Add(Paint.Spike(66, 108, 64, 120, 116, 92, -0.24f), leaf);
            c.Flush();
            c.Line(Paint.Hex("9BEA5A"), 2f, 52, 110, 36, 104, 24, 98);
            c.Line(Paint.Hex("9BEA5A"), 2f, 76, 110, 92, 104, 104, 98);
            c.Limb(leaf, 10, 64, 117, 59, 100, 64, 80);
            TrapHead(c, 64, 56, 37, f == 0 ? 1f : 0.45f, Paint.Hex("62D436"), Paint.Hex("FF3F7E"), 6, false);
            c.Save(P("enemy15_flytrapsprout_" + f));
        }
    }

    static void FlytrapQueen(int f)
    {
        using (var c = new Canvas(256, 256, 4.4f))
        {
            var leaf = Paint.Hex("23963C");
            var green = Paint.Hex("4CC92E");
            var red = Paint.Hex("FF2F56");
            var sway = f == 0 ? 0f : 4f;
            foreach (var m in new[] { -1f, 1f })
            {
                // Big leaves, thorny vines with small snapping buds
                c.Add(Paint.Spike(128, 214, 128, 242, 128 + m * 116, 200 + sway * m, 0.26f * -m), leaf);
                c.Add(Paint.Spike(128, 226, 128, 246, 128 + m * 88, 240, 0.14f * -m), Paint.Hex("3DB84A"));
                c.Flush();

                c.Limb(leaf, 9, 128 + m * 14, 220, 128 + m * 66, 206, 128 + m * 92, 170, 128 + m * 88, 140 + sway * m);
                float bx = 128 + m * 88, by = 128 + sway * m;
                c.Add(Paint.Ellipse(bx, by, 17, 16), green);
                c.Flush();
                c.Patch(Paint.Ellipse(bx, by + 1, 13, 5.5f), Paint.Hex("8E0F3C"));
                for (var i = 0; i < 4; i++) c.Fill(Paint.Poly(bx - 12 + i * 6, by - 4, bx - 6 + i * 6, by - 4, bx - 9 + i * 6, by + 3), Paint.Hex("FFF6DC"));
            }
            c.Limb(leaf, 26, 128, 238, 118, 200, 128, 160);
            c.Line(Paint.Hex("8AEB5A"), 4f, 122, 230, 112, 200, 120, 172);
            // Petal crown behind the head
            for (var i = 0; i < 9; i++)
            {
                var a = (180 + i * 22.5f) * Math.PI / 180;
                float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
                c.Add(Paint.Spike(128 + dx * 58 - dy * 17, 100 + dy * 56 + dx * 17, 128 + dx * 58 + dy * 17, 100 + dy * 56 - dx * 17, 128 + dx * 97, 100 + dy * 95, 0), i % 2 == 0 ? red : Paint.Hex("FF8A2E"));
            }
            c.Flush();
            TrapHead(c, 128, 102, 74, f == 0 ? 1f : 0.55f, green, Paint.Hex("FF3F8E"), 8, true);
            Spots(c, Paint.Hex("B9F25A"), 78, 76, 6, 178, 76, 6, 74, 142, 5, 182, 142, 5, 128, 40, 6, 110, 160, 5, 148, 164, 6);
            c.Save(P("enemy13_flytrapqueen_" + f));
        }
    }

    // ---------- Mushrooms ----------
    static void Mushling(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var step = f == 0 ? 3f : -3f;
            var cream = Paint.Hex("FFEBCB");
            c.Add(Paint.Ellipse(51, 114 + Math.Min(0, step), 11, 6.5f), Paint.Hex("F2C48E"));
            c.Add(Paint.Ellipse(77, 114 + Math.Min(0, -step), 11, 6.5f), Paint.Hex("F2C48E"));
            c.Flush();
            c.Add(Paint.Smooth(40, 70, 64, 62, 88, 70, 93, 96, 82, 112, 64, 115, 46, 112, 35, 96), cream);
            c.Flush();
            c.Eye(53, 85, 8.6f, 10, 0.25f, 0.15f);
            c.Eye(76, 85, 8.6f, 10, -0.1f, 0.15f);
            c.Brow(42, 71, 59, 77);
            c.Brow(87, 71, 70, 77);
            c.Laugh(64.5f, 99, 14, 6);
            c.Blush(42, 98);
            c.Blush(87, 98);
            // Cap with a lit rim
            c.Matter = Wet;
            c.Add(Paint.Smooth(10, 62, 18, 34, 42, 14, 66, 9, 90, 15, 111, 36, 118, 62, 98, 72, 64, 68, 30, 72), Paint.Hex("A02BF0"));
            c.Flush();
            foreach (var s in new[] { new[] { 42f, 42f, 10f }, new[] { 72f, 26f, 11f }, new[] { 95f, 50f, 8f }, new[] { 63f, 55f, 5.5f }, new[] { 24f, 57f, 4.5f } })
                c.Patch(Paint.Ellipse(s[0], s[1], s[2], s[2] * 0.84f), Paint.Hex("9CFF3C"));
            c.Shine(45, 25, 13, 5, 170);
            c.Save(P("enemy16_mushling_" + f));
        }
    }

    static void MushroomKing(int f)
    {
        using (var c = new Canvas(256, 256, 4.4f))
        {
            var sq = f == 0 ? 0f : 5f;
            var cream = Paint.Hex("FFE9CC");
            var cap = Paint.Hex("8A22E8");
            var glow = Paint.Hex("9CFF3C");
            c.Fit(0.95f, 128, 250);   // room for the crown
            // Roots
            foreach (var m in new[] { -1f, 1f })
            {
                c.Limb(Paint.Hex("E9C79A"), 11, 128 + m * 26, 222, 128 + m * 58, 232, 128 + m * 84, 242);
                c.Limb(Paint.Hex("E9C79A"), 9, 128 + m * 12, 228, 128 + m * 26, 242, 128 + m * 40, 247);
            }
            // Stout body, arms on the hips
            c.Add(Paint.Smooth(80, 128, 128, 114, 176, 128, 186, 190, 168, 226, 128, 236, 88, 226, 70, 190), cream);
            c.Flush();
            foreach (var m in new[] { -1f, 1f })
            {
                c.Limb(cream, 16, 128 + m * 54, 172, 128 + m * 76, 186 + sq, 128 + m * 66, 206 + sq);
                c.Add(Paint.Ellipse(128 + m * 65, 207 + sq, 12, 11), cream);
                c.Flush();
            }
            // Gills under the cap
            c.Add(Paint.Ellipse(128, 120, 96, 20), Paint.Hex("F6B4E4"));
            c.Flush();
            for (var i = 0; i < 13; i++) c.Line(Paint.Hex("C85FC0"), 2.4f, 44 + i * 14, 112, 128 + (30 + i * 14 - 114) * 0.72f, 134);
            Canvas.Iris = Paint.Hex("C22BFF");
            c.Eye(104, 160, 15, 16, 0.3f, 0.15f);
            c.Eye(152, 160, 15, 16, -0.3f, 0.15f);
            Canvas.Iris = Paint.Hex("FF3D1A");
            using (var m = c.G.Transform)
            {
                // Heavy brows, twice the size of the normal ones
                c.G.ScaleTransform(2, 2);
                c.Brow(41, 67, 61, 74);
                c.Brow(87, 67, 67, 74);
                c.G.Transform = m;
            }
            Roar(c, 128, 196, 58, 24, 6);
            // The cap
            c.Matter = Wet;
            c.Add(Paint.Smooth(16, 116 + sq, 26, 70 + sq, 66, 30 + sq, 128, 14 + sq, 190, 30 + sq, 230, 70 + sq, 240, 116 + sq, 200, 130 + sq * 0.5f, 128, 120 + sq * 0.5f, 56, 130 + sq * 0.5f), cap);
            c.Flush();
            foreach (var s in new[] { new[] { 74f, 78f, 17f }, new[] { 124f, 48f, 21f }, new[] { 178f, 70f, 16f }, new[] { 212f, 102f, 11f }, new[] { 42f, 106f, 10f }, new[] { 144f, 96f, 12f }, new[] { 102f, 104f, 8f } })
            {
                c.Glow(s[0], s[1] + sq, s[2] * 1.9f, s[2] * 1.7f, Color.FromArgb(f == 0 ? 120 : 190, 170, 255, 90));
                c.Patch(Paint.Ellipse(s[0], s[1] + sq, s[2], s[2] * 0.84f), glow);
            }
            c.Shine(84, 42 + sq, 26, 9, 160);
            // Golden crown
            c.Matter = Matter.Shiny;
            c.Add(Paint.Poly(100, 28 + sq, 94, 0 + sq, 113, 13 + sq, 128, -4 + sq, 143, 13 + sq, 162, 0 + sq, 156, 28 + sq, 128, 33 + sq), Paint.Hex("FFC22E"));
            c.Flush();
            c.Add(Paint.Ellipse(128, 20 + sq, 6, 6.6f), Paint.Hex("FF3F7E"));
            c.Flush();
            c.Save(P("enemy14_mushroomking_" + f));
        }
    }
}
