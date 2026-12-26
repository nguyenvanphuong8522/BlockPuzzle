// Effects: explosions, slashes, flames, orbs, lightning (see ArtGen.cs for the job list, ArtCanvas.cs for the canvas).
// Written for the C# 5 compiler that ships with Windows (csc.exe), so no newer syntax here.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

static partial class ArtGen
{
    // ---------- helpers ----------

    static PointF Polar(float cx, float cy, float r, float deg)
    {
        var a = deg * Math.PI / 180.0;
        return new PointF(cx + (float)Math.Cos(a) * r, cy + (float)Math.Sin(a) * r);
    }

    // Lightning bolt from one point to another: tapered zigzag, glowing edge, white-hot core.
    static void Zap(Canvas c, float x0, float y0, float x1, float y1, float width, int seed)
    {
        var rnd = new Random(seed);
        float dx = x1 - x0, dy = y1 - y0, len = (float)Math.Sqrt(dx * dx + dy * dy);
        if (len < 1f) return;
        float nx = -dy / len, ny = dx / len;
        var n = Math.Max(3, (int)(len / 9f));
        var left = new List<PointF>();
        var right = new List<PointF>();
        for (var i = 0; i <= n; i++)
        {
            var t = i / (float)n;
            var off = i == 0 || i == n ? 0f : (i % 2 == 0 ? 1 : -1) * (float)(0.6 + rnd.NextDouble() * 0.6) * Math.Min(len * 0.14f, width * 1.5f);
            var w = width * 0.5f * (1f - t * 0.85f);
            float x = x0 + dx * t + nx * off, y = y0 + dy * t + ny * off;
            left.Add(new PointF(x + nx * w, y + ny * w));
            right.Insert(0, new PointF(x - nx * w, y - ny * w));
        }
        left.AddRange(right);
        using (var p = new GraphicsPath())
        {
            p.AddPolygon(left.ToArray());
            using (var pen = new Pen(Color.FromArgb(70, 80, 210, 255), width * 2.4f) { LineJoin = LineJoin.Round }) c.G.DrawPath(pen, p);
            using (var pen = new Pen(Color.FromArgb(255, 36, 60, 190), width * 0.8f) { LineJoin = LineJoin.Round }) c.G.DrawPath(pen, p);
            c.FillFlat(p, Paint.Hex("FFF27A"));
            using (var pen = new Pen(Color.White, width * 0.16f) { LineJoin = LineJoin.Round }) c.G.DrawPath(pen, p);
        }
    }

    // Four-pointed twinkle with a soft halo.
    static void Twinkle(Canvas c, float x, float y, float r, Color halo)
    {
        c.Glow(x, y, r * 1.5f, r * 1.5f, Paint.Alpha(halo, 170));
        c.FillFlat(Paint.Star(x, y, r, r * 0.2f, 4, 0), Color.White);
    }

    // Balls of smoke or fire that share one outline: x, y, radius each.
    static void Puffs(Canvas c, Color color, params float[] xyr)
    {
        for (var i = 0; i + 2 < xyr.Length; i += 3) c.Add(Paint.Ellipse(xyr[i], xyr[i + 1], xyr[i + 2], xyr[i + 2]), color, Matter.Cloth);
        c.Flush();
    }

    // Star burst with uneven rays.
    static GraphicsPath Burst(float cx, float cy, float outer, float inner, int points, float turn, int seed)
    {
        var rnd = new Random(seed);
        var pts = new PointF[points * 2];
        for (var i = 0; i < pts.Length; i++)
        {
            var r = i % 2 == 0 ? outer * (0.78f + 0.22f * (float)rnd.NextDouble()) : inner;
            pts[i] = Polar(cx, cy, r, turn + i * 180f / points);
        }
        var p = new GraphicsPath();
        p.AddPolygon(pts);
        return p;
    }

    // ---------- Rocket explosion: flash, fireball, fire turning into smoke, smoke ----------
    static void Boom(int f)
    {
        using (var c = new Canvas(128, 128, 2.6f))
        {
            var fire = Paint.Hex("FF6A12");
            var hot = Paint.Hex("FFC21E");
            var smoke = Paint.Hex("6B4F86");
            c.ShadowStrength = 0.2f;
            if (f == 0)
            {
                c.Glow(64, 64, 62, 62, Color.FromArgb(230, 255, 190, 40));
                c.FillFlat(Burst(64, 64, 58, 24, 9, 8, 3), Paint.Hex("FF8A12"));
                c.FillFlat(Burst(64, 64, 50, 22, 9, 8, 3), Paint.Hex("FFE04A"));
                c.FillFlat(Paint.Ellipse(64, 64, 22, 22), Color.White);
            }
            else if (f == 1)
            {
                c.Glow(64, 64, 64, 64, Color.FromArgb(210, 255, 130, 20));
                c.AddFlat(Burst(64, 64, 60, 42, 12, 0, 8), Paint.Hex("F0301A"));
                c.Flush();
                Puffs(c, fire, 36, 52, 15, 50, 34, 17, 74, 30, 13, 94, 46, 17, 97, 72, 12, 84, 90, 18, 58, 97, 14, 38, 82, 17, 28, 68, 9, 64, 62, 30);
                foreach (var p in new[] { new[] { 46f, 48f, 13f }, new[] { 66f, 40f, 11f }, new[] { 86f, 56f, 13f }, new[] { 80f, 80f, 14f }, new[] { 54f, 82f, 13f }, new[] { 40f, 68f, 10f }, new[] { 64f, 62f, 22f } })
                    c.Glow(p[0], p[1], p[2] * 1.5f, p[2] * 1.5f, hot);
                c.FillFlat(Burst(64, 64, 40, 15, 7, 12, 21), Color.FromArgb(200, 255, 246, 190));
                c.Glow(64, 64, 34, 34, Color.White);
            }
            else if (f == 2)
            {
                Puffs(c, smoke, 28, 40, 18, 52, 24, 20, 82, 24, 20, 104, 44, 17, 108, 74, 14, 20, 72, 14);
                Puffs(c, Paint.Hex("F0421A"), 36, 62, 16, 48, 44, 14, 72, 42, 18, 92, 58, 14, 90, 80, 16, 68, 94, 17, 46, 88, 15, 64, 68, 24);
                foreach (var p in new[] { new[] { 48f, 62f, 15f }, new[] { 74f, 56f, 14f }, new[] { 80f, 76f, 14f }, new[] { 58f, 84f, 14f }, new[] { 64f, 70f, 20f } })
                    c.Glow(p[0], p[1], p[2] * 1.5f, p[2] * 1.5f, hot);
                c.Glow(64, 72, 20, 18, Color.FromArgb(230, 255, 255, 230));
            }
            else
            {
                Puffs(c, smoke, 22, 56, 14, 44, 28, 17, 80, 22, 16, 106, 50, 15, 98, 86, 13, 34, 92, 13);
                Puffs(c, Paint.Hex("9C82B4"), 48, 50, 17, 80, 48, 18, 66, 80, 17);
                c.Glow(66, 78, 20, 16, Color.FromArgb(200, 255, 130, 30));
                foreach (var e in new[] { new[] { 14f, 28f, 4f }, new[] { 112f, 24f, 4.5f }, new[] { 116f, 98f, 3.5f }, new[] { 16f, 106f, 4f }, new[] { 64f, 112f, 4f } })
                {
                    c.Glow(e[0], e[1], e[2] * 2.4f, e[2] * 2.4f, Color.FromArgb(200, 255, 120, 20));
                    c.FillFlat(Paint.Star(e[0], e[1], e[2], e[2] * 0.45f, 4, 20), Paint.Hex("FFE46A"));
                }
            }
            c.Save(P("fx_boom_" + f));
        }
    }

    // ---------- Turtle mage blast (256): star tips reach 116 of the 128 half size ----------
    static void Blast(int f)
    {
        using (var c = new Canvas(256, 256, 4f))
        {
            const float cx = 128, cy = 128;
            var violet = Paint.Hex("8A2BFF");
            var pink = Paint.Hex("FF4FD0");
            var pale = Paint.Hex("FFC4F6");
            c.ShadowStrength = 0.2f;
            if (f == 0)
            {
                c.Glow(cx, cy, 104, 104, Color.FromArgb(230, 190, 70, 255));
                c.FillFlat(Burst(cx, cy, 90, 32, 8, -90, 2), pink);
                c.FillFlat(Burst(cx, cy, 72, 28, 8, -90, 2), pale);
                c.FillFlat(Paint.Ellipse(cx, cy, 28, 28), Color.White);
            }
            else if (f == 1)
            {
                c.Glow(cx, cy, 126, 126, Color.FromArgb(220, 150, 50, 255));
                c.AddFlat(Burst(cx, cy, 116, 76, 14, -90, 5), violet);
                c.Flush();
                c.FillFlat(Burst(cx, cy, 96, 64, 14, -90, 5), pink);
                c.FillFlat(Burst(cx, cy, 78, 44, 11, -72, 8), pale);
                c.Glow(cx, cy, 74, 74, Color.White);
                using (var pen = new Pen(Color.FromArgb(220, 255, 255, 255), 4f)) c.G.DrawEllipse(pen, cx - 66, cy - 66, 132, 132);
                c.FillFlat(Paint.Ellipse(cx, cy, 30, 30), Color.White);
                for (var i = 0; i < 6; i++)
                {
                    var p = Polar(cx, cy, 98, i * 60 + 25);
                    Twinkle(c, p.X, p.Y, 13, pink);
                }
            }
            else if (f == 2)
            {
                c.Glow(cx, cy, 110, 110, Color.FromArgb(120, 200, 80, 255));
                for (var i = 0; i < 12; i++)
                {
                    // Shards flying outwards
                    float a = i * 30, r = 78 + i % 3 * 8;
                    PointF l = Polar(cx, cy, r, a - 11), q = Polar(cx, cy, r, a + 11), t = Polar(cx, cy, r + 36, a), b = Polar(cx, cy, r - 22, a);
                    c.Add(Paint.Poly(b.X, b.Y, l.X, l.Y, t.X, t.Y, q.X, q.Y), i % 2 == 0 ? violet : pink, Matter.Shiny);
                }
                c.Flush();
                for (var i = 0; i < 7; i++)
                {
                    var p = Polar(cx, cy, 44, i * 51 + 12);
                    Twinkle(c, p.X, p.Y, 13 + i % 3 * 3, pink);
                }
            }
            else
            {
                using (var pen = new Pen(Color.FromArgb(90, 190, 80, 255), 22f)) c.G.DrawEllipse(pen, cx - 108, cy - 108, 216, 216);
                using (var pen = new Pen(Color.FromArgb(230, 255, 160, 245), 7f)) c.G.DrawEllipse(pen, cx - 110, cy - 110, 220, 220);
                for (var i = 0; i < 10; i++)
                {
                    var p = Polar(cx, cy, i % 2 == 0 ? 92 : 62, i * 36 + 10);
                    Twinkle(c, p.X, p.Y, i % 2 == 0 ? 17 : 11, violet);
                }
            }
            c.Save(P("fx_blast_" + f));
        }
    }

    // ---------- Flames ----------
    static GraphicsPath Flame(float cx, float bottom, float w, float h, float sway)
    {
        // Three tongues joined at a round base.
        var p = new GraphicsPath();
        float y = bottom, l = cx - w / 2, r = cx + w / 2;
        p.AddBezier(cx, y, l - w * 0.05f, y, l - w * 0.10f, y - h * 0.32f, l + w * 0.04f + sway * 0.7f, y - h * 0.62f);
        p.AddBezier(l + w * 0.04f + sway * 0.7f, y - h * 0.62f, l + w * 0.16f, y - h * 0.46f, l + w * 0.22f, y - h * 0.46f, l + w * 0.27f, y - h * 0.52f);
        p.AddBezier(l + w * 0.27f, y - h * 0.52f, l + w * 0.26f, y - h * 0.8f, cx - w * 0.02f + sway, y - h * 0.82f, cx + w * 0.08f + sway * 1.6f, y - h);
        p.AddBezier(cx + w * 0.08f + sway * 1.6f, y - h, cx + w * 0.10f + sway, y - h * 0.78f, r - w * 0.18f, y - h * 0.7f, r - w * 0.20f, y - h * 0.48f);
        p.AddBezier(r - w * 0.20f, y - h * 0.48f, r - w * 0.12f, y - h * 0.5f, r - w * 0.05f, y - h * 0.58f, r - w * 0.02f + sway * 0.6f, y - h * 0.72f);
        p.AddBezier(r - w * 0.02f + sway * 0.6f, y - h * 0.72f, r + w * 0.14f, y - h * 0.36f, r + w * 0.05f, y, cx, y);
        p.CloseFigure();
        return p;
    }

    static void Fire(int f)
    {
        using (var c = new Canvas(64, 96, 0f))
        {
            float[] sway = { 0f, 4f, 1f, -4f };
            float[] tall = { 80f, 86f, 76f, 83f };
            var s = sway[f];
            var h = tall[f];
            c.Glow(32, 62, 32, 34, Color.FromArgb(150, 255, 110, 10));
            using (var p = Flame(32, 93, 46, h, s))
            {
                using (var pen = new Pen(Color.FromArgb(255, 176, 22, 30), 3.4f) { LineJoin = LineJoin.Round }) c.G.DrawPath(pen, p);
                c.Gradient(p, Paint.Hex("FF3A14"), Paint.Hex("FF8A12"), 90f);
            }
            using (var p = Flame(32, 91, 33, h * 0.72f, -s * 0.7f)) c.Gradient(p, Paint.Hex("FF9A14"), Paint.Hex("FFD62E"), 90f);
            using (var p = Flame(32, 89, 20, h * 0.46f, s * 0.5f)) c.Gradient(p, Paint.Hex("FFE65A"), Paint.Hex("FFFFF0"), 90f);
            foreach (var e in new[] { new[] { 10f, 26f }, new[] { 54f, 18f }, new[] { 50f, 38f } })
                c.FillFlat(Paint.Ellipse(e[0] + s, e[1] + (f * 5 % 9), 2.2f, 2.8f), Paint.Hex("FFC23A"));
            c.Save(P("fx_fire_" + f));
        }
    }

    static void MuzzleFlash(int f)
    {
        using (var c = new Canvas(128, 64, 0f))
        {
            var len = f == 0 ? 120f : 98f;
            var spread = f == 0 ? 27f : 20f;
            c.Glow(38, 32, 38, 32, Color.FromArgb(220, 255, 150, 20));
            for (var pass = 0; pass < 3; pass++)
            {
                var s = pass == 0 ? 1f : pass == 1 ? 0.74f : 0.44f;
                var col = pass == 0 ? Paint.Hex("FF5A12") : pass == 1 ? Paint.Hex("FFC41E") : Color.White;
                var y = spread * s;
                c.FillFlat(Paint.Poly(4, 32, 22, 32 - y * 0.75f, 34, 32 - y * 0.42f, 58 * s + 14, 32 - y * 1.1f, 56 * s + 14, 32 - y * 0.36f, 6 + (len - 6) * s, 32,
                    56 * s + 14, 32 + y * 0.36f, 58 * s + 14, 32 + y * 1.1f, 34, 32 + y * 0.42f, 22, 32 + y * 0.75f), col);
            }
            c.FillFlat(Paint.Ellipse(18, 32, 12, 10), Color.White);
            c.Save(P("fx_muzzle_" + f));
        }
    }

    // ---------- Sword sweep (256): a fan from -60 to +60 degrees, rim at 120 of the 128 half size ----------
    // White and pale blue only: the game tints it per companion. 0-3 sweep, 4-5 fade.
    const int SlashFrames = 6;
    static void Slash(int f)
    {
        using (var c = new Canvas(256, 256, 0f))
        {
            var heads = new[] { -18f, 22f, 52f, 60f, 60f, 60f };      // blade angle per frame
            var tails = new[] { -60f, -60f, -60f, -52f, -20f, 14f };  // where the swoosh starts
            var power = new[] { 1f, 1f, 1f, 0.95f, 0.7f, 0.42f };
            float head = heads[f], tail = tails[f], pw = power[f];
            const float outer = 120f;
            c.Pixels((x, y) =>
            {
                float dx = x - 128f, dy = 128f - y;
                var d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d < 6f || d > outer + 1f) return Color.Transparent;
                var ang = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                if (ang < tail || ang > head) return Color.Transparent;
                var u = (ang - tail) / (head - tail);
                var edge = Math.Min(1f, (outer + 1f - d) / 1.5f);
                var tip = Smooth01((head - ang) / 3f);
                // The blade: a crescent, thick near the head, pointed at the tail.
                var width = 60f * (float)Math.Pow(u, 0.85) * (float)Math.Sqrt(Math.Max(0f, 1f - (float)Math.Pow(u, 9))) + 1f;
                var into = (outer - d) / width;                       // 0 at the rim, 1 at the inner edge of the crescent
                var blade = into < 1f ? 1f - Smooth01((into - 0.72f) / 0.28f) : 0f;
                var white = into < 1f ? 1f - Smooth01((into - 0.10f) / 0.5f) : 0f;
                // The trail inside: thin streaks that follow the sweep.
                var streak = 0.5f + 0.5f * (float)Math.Sin(d * 0.52 + Math.Sin(d * 0.17) * 3.0);
                var trail = 0.95f * (float)Math.Pow(u, 1.6) * Smooth01((d - 22f) / 90f) * (0.35f + 0.65f * streak);
                var a = Math.Max(blade * (0.55f + 0.45f * u), trail) * edge * tip * pw;
                var t = Math.Max(white, 0.15f);
                return Color.FromArgb((int)(255 * Math.Min(1f, a)), (int)(150 + 105 * t), (int)(212 + 43 * t), 255);
            });
            if (f < 4)
            {
                var p = Polar(128, 128, outer - 13, -head + 5);
                Twinkle(c, p.X, p.Y, f == 3 ? 15 : 20, Color.FromArgb(255, 190, 235, 255));
            }
            c.Save(P("fx_slash_" + f));
        }
    }

    // ---------- Magic orb, lightning orb ----------
    static void MagicOrb(int f)
    {
        using (var c = new Canvas(64, 64, 2f))
        {
            c.Glow(32, 32, 31, 31, Color.FromArgb(255, 176, 60, 255));
            c.Add(Paint.Ellipse(32, 32, 16, 16), Paint.Hex("B43CFF"), Matter.Shiny);
            c.Flush();
            c.Glow(32, 34, 13, 12, Color.FromArgb(255, 255, 170, 250));
            // Two arms of a swirl
            using (var pen = new Pen(Color.FromArgb(235, 255, 235, 255), 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                for (var i = 0; i < 2; i++)
                {
                    c.G.DrawArc(pen, 23, 23, 18, 18, f * 90 + i * 180, 100);
                    c.G.DrawArc(pen, 28, 28, 8, 8, f * 90 + i * 180 + 60, 90);
                }
            c.Shine(26, 24, 5.5f, 3.5f, 230);
            Twinkle(c, f == 0 ? 14 : 50, f == 0 ? 16 : 18, 8, Paint.Hex("FF7AF0"));
            Twinkle(c, f == 0 ? 50 : 14, f == 0 ? 46 : 48, 6, Paint.Hex("FF7AF0"));
            c.Save(P("projectile_orb_" + f));
        }
    }

    // Plasma ball friend: 0-3 idle, 4 striking.
    static void LightningOrb(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var strike = f == 4;
            const float cx = 64, cy = 64;
            c.Glow(cx, cy, 63, 63, strike ? Color.FromArgb(255, 120, 240, 255) : Color.FromArgb(220, 40, 150, 255));
            // Bolts jumping off the surface, behind the ball
            var n = strike ? 7 : 4;
            for (var i = 0; i < n; i++)
            {
                var a = f * 37 + i * 360f / n;
                var p = Polar(cx, cy, 28, a);
                var q = Polar(cx, cy, strike ? 61 : 56 - (i + f) % 2 * 5, a + 14);
                Zap(c, p.X, p.Y, q.X, q.Y, strike ? 9f : 7.5f, 11 + f * 5 + i);
            }
            c.Add(Paint.Ellipse(cx, cy, 34, 34), strike ? Paint.Hex("7FE6FF") : Paint.Hex("1E78FF"), Matter.Shiny);
            c.Flush();
            var saved = c.G.Save();
            using (var ball = Paint.Ellipse(cx, cy, 33, 33)) c.G.SetClip(ball, CombineMode.Intersect);
            c.Glow(cx, cy + 16, 34, 24, Color.FromArgb(230, 70, 235, 255));
            using (var pen = new Pen(Color.FromArgb(130, 190, 245, 255), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                for (var i = 0; i < 3; i++) c.G.DrawArc(pen, cx - 27 + i * 3, cy - 27 + i * 3, 54 - i * 6, 54 - i * 6, f * 50 + i * 120, 70);
            c.G.Restore(saved);
            c.Shine(cx - 12, cy - 20, 13, 6, 220);
            c.Eye(cx - 12, cy + 1, 7.4f, 8.6f, 0.2f, 0.1f);
            c.Eye(cx + 12, cy + 1, 7.4f, 8.6f, -0.2f, 0.1f);
            c.Brow(cx - 22, cy - 13, cx - 7, cy - 8);
            c.Brow(cx + 22, cy - 13, cx + 7, cy - 8);
            c.Laugh(cx, cy + 14, strike ? 17 : 13, strike ? 9 : 6);
            c.Blush(cx - 22, cy + 13);
            c.Blush(cx + 22, cy + 13);
            c.Save(P("companion_lightningorb_" + f));
        }
    }

    // ---------- Buddha palm: golden light hand ----------
    static void BuddhaPalm()
    {
        using (var c = new Canvas(170, 210, 0f))
        {
            var g = c.G;
            var parts = PalmParts(0f);
            for (var w = 30f; w >= 6f; w -= 4f)
                using (var pen = new Pen(Color.FromArgb(26, 255, 176, 20), w) { LineJoin = LineJoin.Round })
                    foreach (var p in parts) g.DrawPath(pen, p);
            foreach (var p in parts)
                using (var pen = new Pen(Paint.Hex("D9730A"), 5f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
            c.Matter = Matter.Shiny;
            foreach (var p in parts) c.Patch(p, Paint.Hex("FFC428"));
            // Finger creases, and the wheel of light in the palm
            var crease = Paint.Hex("E8890E");
            float[][] fingers = { new[] { 49f, 62f, 84f }, new[] { 78f, 52f, 80f }, new[] { 107f, 57f, 82f }, new[] { 134.5f, 72f, 92f } };
            foreach (var q in fingers)
            {
                c.Line(crease, 2.4f, q[0] - 8, q[1], q[0], q[1] + 2, q[0] + 8, q[1]);
                c.Line(crease, 2.4f, q[0] - 8, q[2], q[0], q[2] + 2, q[0] + 8, q[2]);
            }
            c.Glow(92, 138, 46, 42, Color.FromArgb(230, 255, 255, 220));
            using (var pen = new Pen(Paint.Hex("E8890E"), 4f))
            {
                g.DrawEllipse(pen, 68, 114, 48, 48);
                for (var i = 0; i < 8; i++)
                {
                    var a = Polar(92, 138, 8, i * 45);
                    var b = Polar(92, 138, 23, i * 45);
                    g.DrawLine(pen, a, b);
                }
            }
            c.FillFlat(Paint.Ellipse(92, 138, 8, 8), Paint.Hex("FF5A1E"));
            c.FillFlat(Paint.Ellipse(90, 136, 3, 3), Color.White);
            Twinkle(c, 30, 34, 13, Paint.Hex("FFD23A"));
            Twinkle(c, 152, 178, 11, Paint.Hex("FFD23A"));
            c.Save(P("fx_buddha_palm"));
        }
    }

    // ---------- King crab claw thrown by the boss ----------
    static void BossClaw(int f)
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var shell = Paint.Hex("F0303C");
            c.Limb(Paint.Shadow(shell, 0.4f), 16, 4, 72, 30, 62, 50, 64);
            c.Add(Paint.Ellipse(31, 63, 12, 12), shell);
            c.Flush();
            var gap = f == 0 ? 1f : 0.12f;
            // Lower jaw first, then the big upper one
            var lower = new GraphicsPath();
            lower.AddBezier(56, 70, 66, 112, 104, 108 + gap * 10, 122, 72 + gap * 24);
            lower.AddBezier(122, 72 + gap * 24, 104, 78 + gap * 12, 92, 72 + gap * 8, 74, 62);
            lower.CloseFigure();
            c.Add(lower, Paint.Shadow(shell, 0.25f));
            c.Flush();
            var upper = new GraphicsPath();
            upper.AddBezier(46, 64, 40, 22, 96, 2, 124, 62 - gap * 26);
            upper.AddBezier(124, 62 - gap * 26, 108, 60 - gap * 16, 94, 62 - gap * 8, 84, 68);
            upper.AddBezier(84, 68, 78, 88, 48, 88, 46, 64);
            upper.CloseFigure();
            for (var i = 0; i < 4; i++)
            {
                float x = 87 + i * 8.5f;
                c.AddFlat(Paint.Poly(x, 62 - gap * (4 + i * 5), x + 9, 60 - gap * (5 + i * 5), x + 5, 72 - gap * (3 + i * 4)), Paint.Hex("FFF6DC"));
                c.AddFlat(Paint.Poly(x, 72 + gap * (4 + i * 3), x + 9, 74 + gap * (5 + i * 3), x + 5, 63 + gap * (3 + i * 3)), Paint.Hex("FFF6DC"));
            }
            c.FlushThin(0.5f);
            c.Add(upper, shell);
            c.Flush();
            foreach (var s in new[] { new[] { 62f, 34f, 4.5f }, new[] { 78f, 26f, 3.4f }, new[] { 56f, 48f, 3.2f } })
                c.Patch(Paint.Ellipse(s[0], s[1], s[2], s[2] * 0.9f), Paint.Hex("FFB23A"));
            c.Save(P("fx_bossclaw_" + f));
        }
    }

    // ---------- Boss roots bursting out of the ground ----------
    static void Dirt(Canvas c)
    {
        var soil = Paint.Hex("8A5230");
        foreach (var d in new[] { new[] { 28f, 119f, 13f, 7f }, new[] { 100f, 119f, 13f, 7f }, new[] { 48f, 121f, 14f, 7f }, new[] { 80f, 121f, 14f, 7f }, new[] { 64f, 122f, 13f, 6f } })
            c.Add(Paint.Ellipse(d[0], d[1], d[2], d[3] * 0.85f), soil, Matter.Matte);
        c.Flush();
        c.Add(Paint.Ellipse(14, 104, 4, 3.4f), soil, Matter.Matte);
        c.Add(Paint.Ellipse(115, 100, 4.6f, 3.8f), soil, Matter.Matte);
        c.Flush();
    }

    static void RootThorn()
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var vine = Paint.Hex("2F9E3C");
            var thorn = Paint.Hex("FF3F7E");
            c.Add(Paint.Spike(26, 120, 48, 120, 12, 36, 0.16f), Paint.Shadow(vine, 0.3f));
            c.Add(Paint.Spike(80, 120, 102, 120, 118, 44, -0.16f), Paint.Shadow(vine, 0.3f));
            c.Flush();
            c.Add(Paint.Spike(48, 122, 82, 122, 70, 4, 0.07f), vine);
            c.Flush();
            float[][] thorns =
            {
                new[] { 47f, 92f, 32f, 78f }, new[] { 78f, 84f, 94f, 70f }, new[] { 52f, 62f, 38f, 48f }, new[] { 74f, 52f, 88f, 38f },
                new[] { 24f, 80f, 10f, 72f }, new[] { 107f, 82f, 122f, 76f }
            };
            foreach (var t in thorns) c.Add(Paint.Spike(t[0], t[1] - 6, t[0], t[1] + 7, t[2], t[3], 0f), thorn, Matter.Shiny);
            c.FlushThin(0.8f);
            Dirt(c);
            c.Save(P("fx_root_thorn"));
        }
    }

    static void RootMycelium()
    {
        using (var c = new Canvas(128, 128, 2.8f))
        {
            var pale = Paint.Hex("E6C9FF");
            var cap = Paint.Hex("9B2BF0");
            var glow = Paint.Hex("9CFF3C");
            c.Limb(pale, 7, 36, 122, 24, 92, 34, 66, 20, 44);
            c.Limb(pale, 7, 92, 122, 104, 92, 94, 68, 108, 46);
            foreach (var x in new[] { 20f, 108f })
            {
                c.Glow(x, 42, 17, 17, Color.FromArgb(210, 150, 255, 70));
                c.Add(Paint.Ellipse(x, 42, 8, 8), glow, Matter.Shiny);
                c.Flush();
            }
            c.Add(Paint.Smooth(54, 60, 74, 60, 76, 96, 82, 122, 46, 122, 52, 96), Paint.Hex("FFE9CC"));
            c.Flush();
            c.Add(Paint.Smooth(24, 60, 32, 26, 64, 8, 96, 26, 104, 60, 84, 66, 64, 62, 44, 66), cap);
            c.Flush();
            foreach (var s in new[] { new[] { 48f, 36f, 8f }, new[] { 74f, 28f, 6.5f }, new[] { 86f, 48f, 6f }, new[] { 60f, 52f, 4.5f } })
                c.Patch(Paint.Ellipse(s[0], s[1], s[2], s[2] * 0.85f), glow);
            Dirt(c);
            c.Save(P("fx_root_mycelium"));
        }
    }

    // ---------- Boss bullets ----------
    static void Seed()
    {
        using (var c = new Canvas(64, 64, 2.2f))
        {
            c.Glow(32, 32, 31, 31, Color.FromArgb(150, 255, 60, 120));
            for (var i = 0; i < 8; i++)
            {
                float a = i * 45 + 22;
                PointF l = Polar(32, 32, 14, a - 20), r = Polar(32, 32, 14, a + 20), t = Polar(32, 32, 27, a);
                c.Add(Paint.Spike(l.X, l.Y, r.X, r.Y, t.X, t.Y, 0f), Paint.Hex("FF3F7E"));
            }
            c.Flush();
            c.Add(Paint.Ellipse(32, 32, 16, 16), Paint.Hex("5FD42E"), Matter.Shiny);
            c.Flush();
            c.Patch(Paint.Ellipse(38, 38, 4, 3.4f), Paint.Hex("C8FF5A"));
            c.Patch(Paint.Ellipse(24, 38, 2.6f, 2.4f), Paint.Hex("C8FF5A"));
            c.Save(P("fx_seed"));
        }
    }

    static void Spore()
    {
        using (var c = new Canvas(64, 64, 2.2f))
        {
            c.Glow(32, 32, 31, 31, Color.FromArgb(230, 160, 60, 255));
            for (var i = 0; i < 7; i++)
            {
                var p = Polar(32, 32, 14, i * 360f / 7);
                c.Add(Paint.Ellipse(p.X, p.Y, 8, 8), Paint.Hex("9B2BF0"), Matter.Shiny);
            }
            c.Add(Paint.Ellipse(32, 32, 15, 15), Paint.Hex("9B2BF0"), Matter.Shiny);
            c.Flush();
            foreach (var s in new[] { new[] { 26f, 27f, 5f }, new[] { 40f, 31f, 4f }, new[] { 31f, 41f, 4.4f } })
            {
                c.Glow(s[0], s[1], s[2] * 1.9f, s[2] * 1.9f, Color.FromArgb(190, 160, 255, 70));
                c.Patch(Paint.Ellipse(s[0], s[1], s[2], s[2]), Paint.Hex("B4FF4A"));
            }
            c.Save(P("fx_spore"));
        }
    }

    static void InkBlob()
    {
        using (var c = new Canvas(48, 48, 2.2f))
        {
            c.Glow(24, 24, 23.5f, 23.5f, Color.FromArgb(190, 60, 235, 220));
            c.Add(Paint.Smooth(24, 5, 35, 11, 42, 24, 36, 37, 24, 42, 12, 37, 6, 24, 13, 11), Paint.Hex("12A79A"), Matter.Shiny);
            c.Flush();
            c.Patch(Paint.Ellipse(29, 31, 5, 4), Paint.Hex("7CFFE4"));
            c.Patch(Paint.Ellipse(17, 32, 3, 2.6f), Paint.Hex("7CFFE4"));
            c.Save(P("projectile_ink"));
        }
    }

    static void HealPlus()
    {
        using (var c = new Canvas(64, 64, 2.8f))
        {
            c.Glow(32, 32, 32, 32, Color.FromArgb(230, 90, 255, 120));
            var plus = Paint.Poly(24, 9, 40, 9, 40, 24, 55, 24, 55, 40, 40, 40, 40, 55, 24, 55, 24, 40, 9, 40, 9, 24, 24, 24);
            using (var pen = new Pen(Color.White, 5f) { LineJoin = LineJoin.Round }) plus.Widen(pen);
            plus.FillMode = FillMode.Winding;
            var solid = Paint.Poly(24, 9, 40, 9, 40, 24, 55, 24, 55, 40, 40, 40, 40, 55, 24, 55, 24, 40, 9, 40, 9, 24, 24, 24);
            solid.FillMode = FillMode.Winding;
            plus.AddPath(solid, false);
            c.Bevel = 6;
            c.Add(plus, Paint.Hex("2FE060"), Matter.Shiny);
            c.Flush();
            c.Save(P("fx_heal_plus"));
        }
    }
}
