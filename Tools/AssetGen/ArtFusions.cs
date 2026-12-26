// Gear that makes the fusion companions look stronger than a gold level 5: full armor, wings, extra arms, fire... The
// hooks are called by the fusion drawings in ArtGen.cs. The burning aura around them (fx_aura_0-3, white, tinted) is
// drawn and animated by the game behind every fusion.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

static partial class ArtGen
{
    static readonly Color Ruby = Paint.Hex("FF3B4E");

    // Ring of flames rising around a companion, white so the game tints it. 4 frames, flickering.
    static void FusionAura(int f)
    {
        using (var c = new Canvas(128, 128, 0f))
        {
            c.Glow(64, 72, 60, 54, Color.FromArgb(150, 255, 255, 255));
            for (var pass = 0; pass < 2; pass++)
            {
                var rnd = new Random(77 + f * 13);
                using (var all = new GraphicsPath { FillMode = FillMode.Winding })
                {
                    for (var i = 0; i < 11; i++)
                    {
                        var a = 170 + i * 20f;                                     // left side, over the top, right side
                        var up = (float)Math.Sin((a - 170) / 200.0 * Math.PI);     // taller in the middle
                        var inner = pass == 0 ? 40f : 36f;
                        var p = Polar(64, 76, inner, a - 13);
                        var q = Polar(64, 76, inner, a + 13);
                        var len = (pass == 0 ? 15f : 8f) + up * 10f + (float)rnd.NextDouble() * 9f;
                        var t = Polar(64, 76, inner + len, a + (float)(rnd.NextDouble() - 0.5) * 14);
                        all.AddPath(Paint.Spike(p.X, p.Y, q.X, q.Y, t.X, Math.Max(1.5f, t.Y - 3), (i + f) % 2 == 0 ? 0.16f : -0.16f), false);
                    }
                    all.AddEllipse(64 - 40, 76 - 40, 80, 80);
                    c.FillFlat(all, pass == 0 ? Color.FromArgb(235, 208, 188, 188) : Color.FromArgb(225, 255, 255, 255));
                }
            }
            c.Save(P("fx_aura_" + f));
        }
    }

    // Two feathered or bladed wings behind the body. (cx, y) = between the shoulders.
    static void Wings(Canvas c, float cx, float y, float span, float rise, Color a, Color b, Matter m)
    {
        foreach (var s in new[] { -1f, 1f })
        {
            c.Add(Paint.Spike(cx + s * 8, y + 2, cx + s * 6, y + 18, cx + s * span * 0.72f, y + 30, s * -0.12f), b, m);
            c.Add(Paint.Spike(cx + s * 8, y - 3, cx + s * 8, y + 14, cx + s * span * 0.94f, y + 12, s * -0.14f), a, m);
            c.Add(Paint.Spike(cx + s * 8, y - 8, cx + s * 8, y + 9, cx + s * span, y - rise, s * -0.18f), b, m);
        }
        c.Flush();
    }

    // ---------- monkey king: war god armor, winged crown, golden cloud ----------
    static void WukongBack(Canvas c, float bob)
    {
        // Somersault cloud
        c.Add(Paint.Ellipse(38, 116, 17, 8), Paint.Hex("FFD978"), Matter.Cloth);
        c.Add(Paint.Ellipse(90, 116, 17, 8), Paint.Hex("FFD978"), Matter.Cloth);
        c.Add(Paint.Ellipse(64, 117, 24, 9), Paint.Hex("FFE9A6"), Matter.Cloth);
        c.Flush();
    }

    static void WukongArmor(Canvas c, float bob)
    {
        var b = bob * 0.5f;
        // Tiger skirt
        c.Add(Paint.Smooth(43, 97 + b, 64, 101 + b, 85, 97 + b, 88, 109 + b, 76, 108 + b, 64, 113 + b, 52, 108 + b, 40, 109 + b), Paint.Hex("FFA52E"), Matter.Cloth);
        c.FlushThin(0.8f);
        foreach (var x in new[] { 48f, 57f, 72f, 81f }) c.Line(Paint.Hex("5A2A1A"), 2.6f, x, 101 + b, x + 1.5f, 107 + b);
        Plate(c, 64, 88 + b, 22, 15, Gold, Paint.Hex("D9342B"), Ruby);
        Belt(c, 64, 97 + b, 21, Paint.Hex("D9342B"), Gold);
        Pad(c, 43, 80 + b, 11, Gold, Paint.Hex("D9342B"), 9);
        // Scarf of the war god
        c.Add(Paint.RoundRect(46, 73 + bob, 36, 8, 4), Paint.Hex("D9342B"), Matter.Cloth);
        c.FlushThin(0.8f);
    }

    static void WukongCrown(Canvas c, float hy)
    {
        // Phoenix wings on both sides and a tall flame in the middle, over the circlet
        foreach (var s in new[] { -1f, 1f })
        {
            c.Add(Paint.Spike(64 + s * 25, hy - 16, 64 + s * 22, hy - 9, 64 + s * 46, hy - 34, s * -0.2f), Gold, Matter.Shiny);
            c.Add(Paint.Spike(64 + s * 20, hy - 17, 64 + s * 27, hy - 13, 64 + s * 31, hy - 41, s * -0.12f), Paint.Hex("FFE27A"), Matter.Shiny);
        }
        c.Add(Paint.Smooth(64, hy - 40, 71, hy - 26, 75, hy - 15, 64, hy - 11, 53, hy - 15, 57, hy - 26), Gold, Matter.Shiny);
        c.Flush();
        c.Add(Paint.Smooth(64, hy - 28, 68.5f, hy - 20, 64, hy - 13, 59.5f, hy - 20), Ruby, Matter.Shiny);
        c.FlushThin(0.6f);
    }

    // ---------- cowboy: outlaw legend, black coat, gold trim, crossed bullet belts ----------
    static void CowboyBack(Canvas c, float bob)
    {
        Cape(c, 63, 70 + bob, 117, 43, Paint.Hex("3A2E56"));
        c.Line(Gold, 2.6f, 17, 113, 36, 116, 62, 112, 90, 116);
        c.Add(Paint.Spike(44, 74 + bob, 46, 84 + bob, 8, 74 + bob, 0.2f), Paint.Hex("E0303A"), Matter.Cloth);
        c.Add(Paint.Spike(44, 77 + bob, 46, 87 + bob, 12, 90 + bob, 0.2f), Paint.Hex("B81E30"), Matter.Cloth);
        c.Flush();
    }

    static void CowboyGear(Canvas c, float bob)
    {
        // Two bullet belts crossed over the chest
        foreach (var s in new[] { -1f, 1f })
        {
            c.Limb(Paint.Hex("5A3420"), 5f, 64 + s * 18, 76 + bob, 64, 87 + bob, 64 - s * 17, 97 + bob);
            for (var k = 0; k < 5; k++) c.Add(Paint.RoundRect(64 + s * (16 - k * 8) - 2, 73.5f + k * 5 + bob, 4.2f, 8, 2), Gold, Matter.Shiny);
            c.FlushThin(0.5f);
        }
        c.Add(Paint.Star(64, 88 + bob, 9, 4, 5, -90), Gold, Matter.Shiny);
        c.FlushThin(0.7f);
        Pad(c, 43, 75 + bob, 10.5f, Paint.Hex("4A4066"), Gold, 8);
        Pad(c, 85, 75 + bob, 9.5f, Paint.Hex("4A4066"), Gold, 8);
        c.Add(Paint.RoundRect(46, 69 + bob, 38, 9, 4.5f), Paint.Hex("E0303A"), Matter.Cloth);
        c.FlushThin(0.8f);
    }

    static void CowboyHat(Canvas c, float hy)
    {
        // Gold edge on the brim, bull horns, a skull-white star badge
        c.Line(Gold, 2.6f, 25, hy - 11, 42, hy - 13.5f, 64, hy - 15, 86, hy - 13.5f, 103, hy - 11);
        Horns(c, 64, hy - 22, 19, 20, Paint.Hex("FFF0D0"));
        c.Patch(Paint.RoundRect(44, hy - 21, 40, 6, 2), Paint.Hex("E0303A"), Matter.Cloth);
        c.Add(Paint.Star(64, hy - 22, 9.5f, 4.2f, 5, -90), Gold, Matter.Shiny);
        c.FlushThin(0.8f);
    }

    // ---------- flame bear: burning mane, lava marks, demon horns ----------
    static void FlameMane(Canvas c, float hx, float hy, int f)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 0; i < 9; i++)
            {
                var a = 178 + i * 23f;
                var len = (pass == 0 ? 17 : 8) + ((i + f) % 2 == 0 ? 5 : 0);
                var p = Polar(hx, hy, 24, a - 14);
                var q = Polar(hx, hy, 24, a + 14);
                var t = Polar(hx, hy, 28 + len, a + 6);
                c.Add(Paint.Spike(p.X, p.Y, q.X, q.Y, t.X, Math.Max(4, t.Y), 0.15f), Paint.Hex(pass == 0 ? "FF4A1E" : "FFC02E"), Matter.Shiny);
            }
            if (pass == 0) c.Flush();
            else c.FlushThin(0.3f);
        }
    }

    static void FlameBearBody(Canvas c, float sx, float bob)
    {
        var b = bob * 0.5f;
        float x = 64 + sx * 0.4f;
        // Lava cracks, spiked armor
        c.Line(Paint.Hex("FFB02E"), 2.8f, x - 21, 96 + b, x - 16, 101 + b, x - 19, 106 + b);
        c.Line(Paint.Hex("FFB02E"), 2.8f, x + 19, 98 + b, x + 15, 103 + b, x + 18, 107 + b);
        Belt(c, x, 102 + b, 24, Paint.Hex("3A2A3A"), Gold);
        c.Add(Paint.Smooth(x, 88 + b, x + 6, 95 + b, x + 5, 101 + b, x, 103 + b, x - 5, 101 + b, x - 5, 95 + b), Paint.Hex("FF5A1E"), Matter.Shiny);
        c.FlushThin(0.6f);
        Pad(c, x - 23, 80 + b, 11.5f, Paint.Hex("4A3440"), Paint.Hex("FF7A1E"), 11);
        Pad(c, x + 22, 80 + b, 10, Paint.Hex("4A3440"), Paint.Hex("FF7A1E"), 10);
    }

    static void FlameBearHorns(Canvas c, float hx, float hy)
    {
        Horns(c, hx, hy - 20, 17, 23, Paint.Hex("FFC02E"));
        c.Add(Paint.Smooth(hx, hy - 27, hx + 6, hy - 18, hx + 5, hy - 11, hx, hy - 8, hx - 5, hy - 11, hx - 5, hy - 18), Paint.Hex("FFC02E"), Matter.Shiny);
        c.FlushThin(0.7f);
    }

    // ---------- Robin Hood: king of the forest, golden antlers, leaf cape, enchanted bow ----------
    static void RobinBack(Canvas c, float by)
    {
        Cape(c, 60, 66 + by, 117, 42, Paint.Hex("1F7A4A"));
        for (var i = 0; i < 4; i++) c.Add(Paint.Spike(18 + i * 9, 106, 27 + i * 9, 107, 19 + i * 10, 121, 0.1f), Paint.Hex("56C04A"), Matter.Cloth);
        c.FlushThin(0.8f);
        // Golden antlers rising behind the hat: they move with the head
        c.Head(64, 78 + by);
        foreach (var s in new[] { -1f, 1f })
        {
            c.AddLimb(Gold, 5f, 66 + s * 14, 34 + by, 66 + s * 28, 24 + by, 66 + s * 31, 6 + by);
            c.AddLimb(Gold, 4f, 66 + s * 26, 25 + by, 66 + s * 43, 17 + by);
            c.AddLimb(Gold, 3.6f, 66 + s * 30, 16 + by, 66 + s * 20, 8 + by);
        }
        c.Flush();
        c.Body();
    }

    static void RobinArmor(Canvas c, float by)
    {
        Plate(c, 63, 82 + by, 20, 14, Paint.Hex("2FA858"), Gold, Paint.Hex("B8FF7A"));
        Belt(c, 63, 91 + by, 21, Paint.Hex("5A3A20"), Gold);
        Pad(c, 43, 75 + by, 10.5f, Gold, Paint.Hex("1F7A4A"), 8);
        c.Add(Paint.RoundRect(46, 68 + by, 34, 8, 4), Paint.Hex("56C04A"), Matter.Cloth);
        c.FlushThin(0.8f);
    }

    static void RobinBowTips(Canvas c, float x, float top, float bottom)
    {
        foreach (var y in new[] { top, bottom })
        {
            var s = y == top ? -1f : 1f;
            c.Add(Paint.Spike(x - 3, y, x + 5, y, x + 6, y + s * 12, 0.2f), Gold, Matter.Shiny);
        }
        c.FlushThin(0.8f);
    }

    // ---------- rocketeer: jet wings, twin rockets, armored suit ----------
    static void RocketeerBack(Canvas c, float by)
    {
        Wings(c, 60, 74 + by, 56, 22, Paint.Hex("FFC42E"), Paint.Hex("3E4660"), Matter.Shiny);
        // Two spare rockets on the back
        foreach (var x in new[] { 40f, 82f })
        {
            c.Add(Paint.Smooth(x - 6, 50 + by, x, 30 + by, x + 6, 50 + by, x, 54 + by), Ruby, Matter.Shiny);
            c.Add(Paint.RoundRect(x - 6, 48 + by, 12, 30, 3), Color.White, Matter.Shiny);
        }
        c.Flush();
    }

    static void RocketeerArmor(Canvas c, float by)
    {
        Plate(c, 63, 82 + by, 20, 13, Paint.Hex("3E4660"), Gold, Paint.Hex("5BE8FF"));
        Pad(c, 43, 74 + by, 10.5f, Paint.Hex("D9342B"), Gold, 0);
    }

    static void RocketeerHelmet(Canvas c, float hx, float hy)
    {
        c.Add(Paint.Spike(hx - 4, hy - 21, hx + 12, hy - 20, hx - 24, hy - 42, -0.25f), Gold, Matter.Shiny);
        c.Add(Paint.Poly(hx - 22, hy - 12, hx - 39, hy - 27, hx - 27, hy - 2), Gold, Matter.Shiny);
        c.Add(Paint.Poly(hx + 21, hy - 13, hx + 36, hy - 28, hx + 25, hy - 7), Gold, Matter.Shiny);
        c.Flush();
        c.Add(Paint.Star(hx + 5, hy - 14, 7, 3.2f, 5, -90), Color.White, Matter.Shiny);
        c.FlushThin(0.7f);
    }

    // ---------- Buddha: many golden arms, lotus crown ----------
    static void BuddhaArms(Canvas c, bool bright)
    {
        var gold = Paint.Hex(bright ? "FFE070" : "FFCB45");
        float[] ends = { 11, 56, 8, 78, 19, 36 };
        foreach (var s in new[] { -1f, 1f })
            for (var i = 0; i < 3; i++)
            {
                float ex = 64 + s * (64 - ends[i * 2]), ey = ends[i * 2 + 1];
                c.AddLimb(gold, 6.5f, 64 + s * 15, 78, 64 + s * (40 - i * 3), ey + 14, ex, ey);
            }
        c.Flush();
        foreach (var s in new[] { -1f, 1f })
            for (var i = 0; i < 3; i++)
            {
                float ex = 64 + s * (64 - ends[i * 2]), ey = ends[i * 2 + 1];
                c.Add(Paint.RoundRect(ex - 4.5f, ey - 8, 9, 12, 4), gold, Matter.Shiny);
            }
        c.Flush();
    }

    static void BuddhaCrown(Canvas c, float hx, float hy)
    {
        float[] xs = { -14, 14, -7.5f, 7.5f, 0 };
        float[] hs = { 11, 11, 16, 16, 21 };
        for (var i = 0; i < 5; i++)
        {
            var x = hx + xs[i];
            var y = hy - 8 - (14 - Math.Abs(xs[i])) * 0.12f;
            c.Add(Paint.Smooth(x - 5, y, x - 5.5f, y - hs[i] * 0.5f, x + xs[i] * 0.15f, y - hs[i], x + 5.5f, y - hs[i] * 0.5f, x + 5, y), Gold, Matter.Shiny);
            c.FlushThin(0.8f);
            c.Fill(Paint.Ellipse(x, y - hs[i] * 0.42f, 1.9f, 2.7f), Ruby);
        }
        c.Patch(Paint.Smooth(hx - 18, hy - 4, hx, hy - 8, hx + 18, hy - 4, hx + 18, hy - 9, hx, hy - 13, hx - 18, hy - 9), Gold, Matter.Shiny);
    }

    // ---------- crimson mech: energy wings, shoulder cannons, golden V crest ----------
    static void MechBack(Canvas c, bool firing)
    {
        Wings(c, 64, 60, 60, 34, Paint.Hex("E8EEFA"), Paint.Hex("D9342B"), Matter.Shiny);
        // Shoulder cannons pointing up
        foreach (var x in new[] { 26f, 102f })
        {
            c.Add(Paint.RoundRect(x - 6, 30, 12, 30, 4), Paint.Hex("4A5878"), Matter.Shiny);
            c.Add(Paint.RoundRect(x - 7.5f, 28, 15, 7, 3), Gold, Matter.Shiny);
        }
        c.Flush();
        foreach (var x in new[] { 26f, 102f })
        {
            c.Glow(x, 27, 10, 10, Color.FromArgb(firing ? 255 : 170, 80, 230, 255));
            c.FillFlat(Paint.Ellipse(x, 28.5f, 4.6f, 2.4f), firing ? Color.White : Paint.Hex("9FF6FF"));
        }
    }

    static void MechCrest(Canvas c)
    {
        c.Add(Paint.Poly(64, 32, 54, 24, 30, 8, 46, 27, 60, 36), Gold, Matter.Shiny);
        c.Add(Paint.Poly(64, 32, 74, 24, 98, 8, 82, 27, 68, 36), Gold, Matter.Shiny);
        c.Add(Paint.Poly(64, 18, 70, 28, 64, 38, 58, 28), Ruby, Matter.Shiny);
        c.FlushThin(0.9f);
        foreach (var x in new[] { 36f, 92f }) c.Line(Gold, 3f, x - 9, 65, x, 69, x + 9, 65);
    }

    // ---------- bolt kangaroo: thunder champion, lightning crest, golden armor ----------
    static void BoltBack(Canvas c, float bx, float bob, float lean)
    {
        // Golden lightning wings
        c.Add(Paint.Poly(bx - 6, 62 + bob, bx - 30 - lean, 44 + bob, bx - 24 - lean, 57 + bob, bx - 44 - lean, 56 + bob, bx - 32 - lean, 67 + bob,
            bx - 48 - lean, 74 + bob, bx - 8, 82 + bob), Paint.Hex("FFD23A"), Matter.Shiny);
        c.Flush();
    }

    static void BoltArmor(Canvas c, float bx, float bob)
    {
        Plate(c, bx + 2, 78 + bob, 19, 14, Gold, Color.White, Paint.Hex("3FA9FF"));
        c.Fill(Paint.Poly(bx + 5, 68 + bob, bx - 3, 80 + bob, bx + 1, 80 + bob, bx - 1, 89 + bob, bx + 8, 76 + bob, bx + 4, 76 + bob, bx + 9, 68 + bob), Paint.Hex("2F6BFF"));
        Pad(c, bx - 14, 70 + bob, 9.5f, Paint.Hex("2F6BFF"), Gold, 7);
    }

    static void BoltCrest(Canvas c, float hx, float hy)
    {
        // Lightning mane between the ears
        var y = hy - 13;
        c.Add(Paint.Poly(hx - 11, y + 2, hx - 21, y - 15, hx - 11, y - 11, hx - 11, y - 28, hx - 1, y - 14, hx + 5, y - 29, hx + 8, y - 11, hx + 17, y - 18, hx + 11, y + 1), Paint.Hex("FFE03A"), Matter.Shiny);
        c.Flush();
        c.Patch(Paint.Smooth(hx - 17, hy - 7, hx + 2, hy - 14, hx + 18, hy - 7, hx + 17, hy - 12, hx + 2, hy - 19, hx - 16, hy - 12), Gold, Matter.Shiny);
        c.Add(Paint.Ellipse(hx + 5, hy - 15, 4.2f, 4.2f), Paint.Hex("3FA9FF"), Matter.Shiny);
        c.FlushThin(0.6f);
    }
}
