// The normal enemies as the run shows them: about 40-60 px tall, often a hundred at a time. So: one big shape, two or three
// strong colors, an even outline, small blank eyes, and nothing that turns into noise at that size (no spots, ribs, studs,
// teeth rows or iris). Bosses are large on screen and keep their details (ArtHero.cs, ArtEnemies.cs).
// Check a change at 40 px, not at full size. Written for C# 5 (see ArtGen.cs).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

static partial class ArtGen
{
    const float MinionOutline = 3.2f;

    static Canvas Minion()
    {
        var c = new Canvas(128, 128, MinionOutline) { Matter = new Matter { Gloss = 0.35f, Rim = 0.5f, Relief = 1f } };
        c.Fit(0.92f, 64, 64);   // room for the outline
        Canvas.OwnColors = true;   // muted, earthy colors picked by hand below
        return c;
    }

    // Blank round eye with a small dot: an empty stare, not a cute face.
    static void PlainEye(Canvas c, float x, float y, float r, float look)
    {
        r *= 0.70f;
        using (var p = Paint.Round(x, y, r + 2.4f, r + 2.4f)) c.FillFlat(p, Paint.Ink);
        using (var p = Paint.Round(x, y, r, r)) c.FillFlat(p, Paint.Hex("FAF6EA"));
        using (var p = Paint.Round(x + look * r * 0.4f, y + 0.6f, r * 0.27f, r * 0.27f)) c.FillFlat(p, Paint.Ink);
    }

    static void BlankEyes(Canvas c, float x1, float x2, float y, float r)
    {
        PlainEye(c, x1, y, r, 0.6f);
        PlainEye(c, x2, y, r, 0.6f);
    }

    // Small crooked mouth
    static void Frown(Canvas c, float x, float y, float w)
    {
        c.Line(Color.FromArgb(255, 58, 24, 34), 3f, x - w, y + 1.5f, x - w * 0.3f, y - 1.2f, x + w * 0.4f, y + 0.6f, x + w, y - 1.5f);
    }

    static void SmallCrab(int f)
    {
        using (var c = Minion())
        {
            Color shell = Paint.Hex("B5402F"), limb = Paint.Hex("8C2C26");
            float lift = f == 0 ? 0f : -5f, leg = f == 0 ? 3f : -3f;
            foreach (var m in new[] { -1f, 1f })
            {
                c.AddLimb(limb, 7.5f, 64 + m * 28, 92, 64 + m * 44, 97, 64 + m * 43, 116 + leg * m);
                c.AddLimb(limb, 7.5f, 64 + m * 18, 97, 64 + m * 27, 105, 64 + m * 24, 119 - leg * m);
                c.AddLimb(limb, 8.5f, 64 + m * 32, 74, 64 + m * 49, 67, 64 + m * 48, 50 + lift);
            }
            c.Flush();
            // One heavy claw, one small
            var o = f == 0 ? 0f : 4f;
            c.Add(Paint.Poly(2, 50 + lift, 0, 20 + lift, 15 - o * 0.4f, 6 + lift, 19, 29 + lift, 28 + o, 10 + lift, 38, 24 + lift, 36, 48 + lift, 20, 58 + lift), shell);
            c.Add(Paint.Poly(98, 52 + lift, 95, 31 + lift, 105 - o * 0.4f, 20 + lift, 110, 36 + lift, 118 + o * 0.5f, 22 + lift, 126, 34 + lift, 123, 50 + lift, 111, 58 + lift), shell);
            c.Flush();
            c.AddLimb(limb, 6.5f, 50, 60, 49, 42);
            c.AddLimb(limb, 6.5f, 79, 60, 80, 42);
            c.Flush();
            c.Add(Paint.Poly(30, 61, 44, 52, 85, 52, 99, 61, 104, 80, 90, 101, 39, 101, 25, 80), shell);
            c.Flush();
            c.Patch(Paint.Poly(42, 89, 87, 89, 82, 101, 47, 101), Paint.Hex("D9A066"));
            Frown(c, 64.5f, 78, 13);
            BlankEyes(c, 48, 81, 38, 13);
            c.Save(P("enemy0_crab_" + f));
        }
    }

    static void SmallFlyingFish(int f)
    {
        using (var c = Minion())
        {
            var up = f == 0;
            c.Add(Paint.Smooth(36, 64, 20, 46, 8, 44, 14, 64, 8, 86, 20, 82), Paint.Hex("C08A3C"));
            c.Add(Paint.Smooth(22, 64, 44, 46, 76, 41, 106, 49, 119, 65, 104, 82, 74, 88, 42, 80), Paint.Hex("3B6185"));
            c.Flush();
            c.Add(up ? Paint.Smooth(76, 64, 48, 52, 28, 12, 50, 14, 78, 40) : Paint.Smooth(76, 66, 48, 74, 26, 112, 50, 112, 80, 88), Paint.Hex("5F9A9C"));
            c.Flush();
            PlainEye(c, 96, 62, 11.5f, 0.6f);
            c.Save(P("enemy1_flyfish_" + f));
        }
    }

    static void SmallJelly(int f)
    {
        using (var c = Minion())
        {
            float s = new[] { 0f, 4f, -3f }[f], wave = new[] { 0f, 6f, -6f }[f];
            for (var i = 0; i < 3; i++)
            {
                float x = 38 + i * 26f, w = i == 1 ? -wave : wave;
                c.Limb(Paint.Hex("A87A98"), 13, x, 66, x + w, 88, x - w * 0.4f, 112 - s);
            }
            c.Add(Paint.Smooth(16 - s, 66, 22 - s, 34 + s, 64, 12 + s, 106 + s, 34 + s, 112 + s, 66, 88, 76, 64, 78, 40, 76), Paint.Hex("6E5496"));
            c.Flush();
            BlankEyes(c, 48, 80, 52, 13);
            Frown(c, 64, 67, 10);
            c.Save(P("enemy2_jelly_" + f));
        }
    }

    static void SmallStarfish(int f)
    {
        using (var c = Minion())
        {
            var rot = -90f + (f == 0 ? -8f : 8f);
            var pts = new PointF[10];
            for (var i = 0; i < 10; i++)
            {
                var a = (rot + i * 36) * Math.PI / 180;
                var r = i % 2 == 0 ? 57 : 37;
                pts[i] = new PointF(64 + (float)Math.Cos(a) * r, 68 + (float)Math.Sin(a) * r);
            }
            var star = new GraphicsPath();
            star.AddClosedCurve(pts, 0.45f);
            c.Add(star, Paint.Hex("C08436"));
            c.Flush();
            BlankEyes(c, 49, 79, 68, 13);
            Frown(c, 64, 85, 9);
            c.Save(P("enemy3_starfish_" + f));
        }
    }

    static void SmallOctopus(int f)
    {
        using (var c = Minion())
        {
            var pink = Paint.Hex("A4506E");
            var w = new[] { 0f, 5f, -5f }[f];
            foreach (var m in new[] { -1f, 1f })
            {
                c.Limb(Paint.Hex("7E3853"), 14, 64 + m * 28, 74, 64 + m * 40, 94 + w * m * 0.4f, 64 + m * 50, 108 + w * m * 0.5f);
                c.Limb(pink, 14, 64 + m * 13, 80, 64 + m * 16 + w, 98, 64 + m * 19 - w * 0.4f, 114);
            }
            c.Add(Paint.Smooth(20, 52, 30, 22, 64, 9, 98, 22, 108, 52, 96, 82, 64, 91, 32, 82), pink);
            c.Flush();
            BlankEyes(c, 47, 81, 55, 14);
            Frown(c, 64, 76, 12);
            c.Save(P("enemy4_octopus_" + f));
        }
    }

    static void SmallHermit(int f)
    {
        using (var c = Minion())
        {
            var leg = f == 0 ? 0f : 4f;
            var body = Paint.Hex("B85A34");
            c.Limb(body, 9, 30, 96, 20, 114 + leg * 0.5f);
            c.Limb(body, 9, 52, 100, 48, 116 - leg * 0.5f);
            // Shell: one dome, one wide band
            c.Add(Paint.Smooth(42, 90, 44, 50, 66, 20, 94, 13, 118, 38, 120, 74, 104, 102, 72, 108), Paint.Hex("3F7480"));
            c.Flush();
            c.Patch(Paint.Smooth(66, 86, 66, 58, 82, 34, 102, 40, 108, 66, 99, 88, 80, 96), Paint.Hex("D8C08E"));
            c.Patch(Paint.Smooth(74, 80, 74, 62, 84, 50, 95, 54, 97, 67, 91, 80, 82, 85), Paint.Hex("B9705A"));
            c.Add(Paint.Smooth(12, 80, 22, 60, 44, 56, 62, 66, 62, 90, 46, 102, 24, 100), body);
            c.Add(Paint.Pie(15, 92, 13, 215 + (f == 0 ? 0 : 14), 360 - (f == 0 ? 62 : 34)), body);
            c.Flush();
            BlankEyes(c, 28, 53, 68, 11);
            c.Save(P("enemy5_hermit_" + f));
        }
    }

    static void SmallSquid(int f)
    {
        using (var c = Minion())
        {
            var teal = Paint.Hex("3E7A6E");
            float w = new[] { 0f, 5f, -5f }[f], puff = f == 0 ? 0f : 2.5f;
            for (var i = 0; i < 3; i++) c.Limb(Paint.Hex("2C5558"), 13, 34 + i * 20, 82, 34 + i * 20 + (i == 1 ? -w : w), 100, 34 + i * 20, 116);
            c.Add(Paint.Smooth(54, 6, 76, 24, 100, 38, 86, 52, 88, 76, 76, 92, 32, 92, 20, 76, 22, 52, 8, 38, 32, 24), teal);
            c.Flush();
            // The cannon it shoots from
            c.Limb(Paint.Hex("2C5558"), 20, 66, 78, 98, 78);
            c.Add(Paint.Round(107, 78, 11 + puff, 17 + puff), Paint.Hex("C79A3E"));
            c.Flush();
            using (var p = Paint.Ellipse(109, 78, 5.5f + puff, 10 + puff)) c.FillFlat(p, Paint.Ink);
            BlankEyes(c, 39, 69, 50, 12);
            c.Save(P("enemy7_squid_" + f));
        }
    }

    static void SmallSeagull(int f)
    {
        using (var c = Minion())
        {
            var white = Paint.Hex("D9DAD6");
            c.Add(Paint.Poly(36, 62, 6, 54, 6, 82, 36, 78), white);
            c.Add(Paint.Poly(100, 56, 126, 66, 100, 74), Paint.Hex("C78A3A"));
            c.Flush();
            c.Add(Paint.Smooth(22, 70, 44, 56, 68, 54, 82, 42, 102, 46, 110, 62, 98, 80, 68, 90, 38, 84), white);
            c.Flush();
            c.Add(f == 0 ? Paint.Smooth(74, 70, 44, 64, 20, 14, 44, 16, 70, 40) : Paint.Smooth(74, 70, 44, 74, 22, 118, 46, 116, 74, 92), Paint.Hex("5E7690"));
            c.Flush();
            PlainEye(c, 93, 58, 9, 0.6f);
            c.Save(P("enemy10_seagull_" + f));
        }
    }

    static void SmallSpider(int f)
    {
        using (var c = Minion())
        {
            var purple = Paint.Hex("5C4674");
            var step = f == 0 ? 4f : -4f;
            foreach (var m in new[] { -1f, 1f })
                for (var i = 0; i < 3; i++)
                {
                    var lift = (i % 2 == 0 ? step : -step) * m;
                    c.Limb(purple, 8, 64 + m * 26, 66 + i * 9, 64 + m * (47 + i), 42 + i * 17 + lift, 64 + m * (57 - i * 5), 78 + i * 18 - lift * 0.5f);
                }
            c.Add(Paint.Smooth(32, 46, 42, 20, 64, 12, 86, 20, 96, 46, 82, 66, 46, 66), purple);
            c.Flush();
            c.Patch(Paint.Round(64, 28, 11, 8), Paint.Hex("A9BC5A"));
            c.Add(Paint.Smooth(26, 76, 36, 52, 64, 44, 92, 52, 102, 76, 90, 102, 64, 110, 38, 102), Paint.Hex("CFC8D4"));
            c.Flush();
            BlankEyes(c, 48, 80, 77, 14);
            Frown(c, 64, 98, 10);
            c.Save(P("enemy11_spider_" + f));
        }
    }

    static void SmallMantis(int f)
    {
        using (var c = Minion())
        {
            var green = Paint.Hex("71893C");
            var dark = Paint.Hex("4B6332");
            float swing = f == 0 ? 0f : 7f, step = f == 0 ? 3f : -3f;
            foreach (var m in new[] { -1f, 1f })
            {
                c.Limb(dark, 8, 64 + m * 10, 96, 64 + m * 28, 100 + step * m, 64 + m * 32, 118);
                c.Limb(dark, 5, 64 + m * 12, 30, 64 + m * 20, 9);
            }
            c.Add(Paint.Smooth(64, 62, 80, 78, 80, 102, 64, 120, 48, 102, 48, 78), green);
            c.Flush();
            foreach (var m in new[] { -1f, 1f })
            {
                c.Limb(green, 9, 64 + m * 12, 80, 64 + m * 30, 82 + swing * 0.5f, 64 + m * 41, 66 + swing);
                c.Add(Paint.Smooth(64 + m * 33, 70 + swing, 64 + m * 38, 40 + swing, 64 + m * 56, 22 + swing, 64 + m * 56, 50 + swing, 64 + m * 43, 92 + swing), Paint.Hex("D2B75A"));
                c.Flush();
            }
            c.Add(Paint.Smooth(26, 34, 44, 22, 64, 24, 84, 22, 102, 34, 90, 56, 64, 74, 38, 56), green);
            c.Flush();
            BlankEyes(c, 47, 81, 43, 13);
            Frown(c, 64, 60, 7);
            c.Save(P("enemy12_mantis_" + f));
        }
    }

    static void SmallSprout(int f)
    {
        using (var c = Minion())
        {
            var leaf = Paint.Hex("456639");
            var green = Paint.Hex("6B8C40");
            c.Add(Paint.Spike(62, 104, 64, 120, 12, 92, 0.28f), leaf);
            c.Add(Paint.Spike(66, 104, 64, 120, 116, 92, -0.28f), leaf);
            c.Flush();
            c.Limb(leaf, 13, 64, 114, 64, 84);
            // Two jaws with a red mouth and three big teeth
            var gap = f == 0 ? 9f : 3f;
            c.Add(Paint.Ellipse(64, 64, 36, 22), Paint.Hex("8E2C40"));
            c.Add(HalfEllipse(64, 64 + gap, 42, 30, false), green);
            c.Add(HalfEllipse(64, 64 - gap, 42, 50, true), green);
            c.Flush();
            for (var i = 0; i < 3; i++)
                using (var p = Paint.Poly(36 + i * 20, 63 - gap, 52 + i * 20, 63 - gap, 44 + i * 20, 63 + gap + 3)) c.FillFlat(p, Color.White);
            BlankEyes(c, 48, 80, 38 - gap * 0.4f, 12);
            c.Save(P("enemy15_flytrapsprout_" + f));
        }
    }

    static void SmallMushling(int f)
    {
        using (var c = Minion())
        {
            Color cap = Paint.Hex("6B4A86"), stem = Paint.Hex("CDB894"), foot = Paint.Shadow(stem, 0.8f);
            var step = f == 0 ? 4f : -4f;
            c.Add(Paint.RoundRect(45, 104 + Math.Min(0, step), 14, 16, 4), foot);
            c.Add(Paint.RoundRect(70, 104 + Math.Min(0, -step), 14, 16, 4), foot);
            c.Flush();
            c.AddLimb(stem, 9, 43, 82, 29, 92 - step);
            c.AddLimb(stem, 9, 86, 82, 100, 92 + step);
            c.Flush();
            c.Add(Paint.Poly(41, 56, 88, 56, 90, 109, 39, 109), stem);
            c.Flush();
            c.Add(Paint.Poly(6, 60, 15, 34, 40, 13, 72, 7, 104, 23, 121, 51, 118, 64, 90, 60, 66, 67, 38, 60), cap);
            c.Flush();
            c.Patch(Paint.Round(42, 34, 11, 8.5f), Paint.Hex("A9BC5A"));
            c.Patch(Paint.Round(84, 28, 13, 9.5f), Paint.Hex("A9BC5A"));
            BlankEyes(c, 53, 78, 79, 13);
            Frown(c, 65, 98, 9);
            c.Save(P("enemy16_mushling_" + f));
        }
    }

    static void SmallSwordfish(int f)
    {
        using (var c = Minion())
        {
            var dark = Paint.Hex("3B3266");
            var sway = f == 0 ? -5f : 5f;
            c.Add(Paint.Smooth(34, 66, 18, 48, 4, 34 + sway, 10, 66, 4, 98 + sway, 18, 84), dark);
            c.Add(Paint.Spike(38, 56, 78, 52, 44, 10, 0.14f), dark);
            c.Add(Paint.Poly(82, 54, 130, 64, 82, 75), Paint.Hex("C9A659"));
            c.Flush();
            c.Add(Paint.Smooth(16, 68, 34, 50, 58, 43, 82, 47, 97, 63, 82, 81, 56, 89, 32, 83), Paint.Hex("44568E"));
            c.Flush();
            PlainEye(c, 74, 63, 11, 0.6f);
            c.Save(P("enemy17_swordfish_" + f));
        }
    }
}
