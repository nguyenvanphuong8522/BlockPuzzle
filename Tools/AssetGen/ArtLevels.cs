// Companion looks per level: levels 2-5 of every companion that can level up are the same drawing with other colors (T)
// and new gear on top (the hooks below, called by the drawings in ArtGen.cs / ArtFx.cs). Level 5 is always gold.
// Files: level<2-5>_<name>_<frame>.png, level<2-5>_weapon_<name>.png; level 1 keeps companion_<name>_<frame>.png.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

static partial class ArtGen
{
    // Level of the companion being drawn (set per job; 0 or 1 = the first look).
    [ThreadStatic] static int lv;
    static int jobLevel;

    static readonly Color Dark = Paint.Hex("34304A");   // Gold and Steel are in ArtUi.cs

    // Color of the current level: one hex per level.
    static Color T(string l1, string l2, string l3, string l4, string l5)
    {
        return Paint.Hex(lv <= 1 ? l1 : lv == 2 ? l2 : lv == 3 ? l3 : lv == 4 ? l4 : l5);
    }

    // Jobs for the looks of levels 2-5. `mirrored` = idle frame 3 is the same picture as frame 1 (breathing in and out):
    // it is not written again, ArtSetup links frame 1 twice.
    static void Levels(string name, int frames, bool mirrored, Action<int> draw)
    {
        for (jobLevel = 2; jobLevel <= 5; jobLevel++)
            for (var i = 0; i < frames; i++)
            {
                if (mirrored && i == 3) continue;
                var f = i;
                One("level" + jobLevel + "_" + name, () => draw(f));
            }
        jobLevel = 0;
    }

    static void AddLevelJobs()
    {
        Levels("lightningorb", 5, false, LightningOrb);
        Levels("lasersoldier", 5, true, LaserSoldier);
        Levels("kangaroo", 6, true, KangarooBoxer);
        Levels("stormowl", 6, true, StormOwl);
        Levels("monkey", 6, true, Monkey);
        Levels("otter", 7, true, Otter);
        Levels("turtle", 6, true, Turtle);
        Levels("gunner", 5, true, Gunner);
        Levels("frog", 6, true, Frog);
        Levels("pig", 9, true, Pig);
        Levels("bear", 6, true, Bear);
        Levels("monk", 3, false, Monk);
        Levels("drunk", 6, false, Drunkard);
        Levels("archer", 6, true, Archer);
        Levels("weapon", 1, false, f => LaserRifle());
        Levels("weapon", 1, false, f => Smg());
        Levels("weapon", 1, false, f => Rifle());
        Levels("projectile", 1, false, f => BoxingGlove());
    }

    // ---------- gear shared by several companions ----------

    // Gold crown standing on y, half width w, height h.
    static void Crown(Canvas c, float cx, float y, float w, float h)
    {
        foreach (var x in new[] { -1.1f, 0f, 1.1f })
            c.Add(Paint.Ellipse(cx + x * w, y - h * (x == 0f ? 1.02f : 0.80f), w * 0.17f, w * 0.17f), Paint.Hex("FF4A5E"), Matter.Shiny);
        c.Add(Paint.Poly(cx - w, y, cx - w * 1.12f, y - h * 0.74f, cx - w * 0.5f, y - h * 0.38f, cx, y - h * 0.95f,
            cx + w * 0.5f, y - h * 0.38f, cx + w * 1.12f, y - h * 0.74f, cx + w, y), Gold, Matter.Shiny);
        c.Flush();
        c.Line(Paint.Hex("E08A12"), 2f, cx - w * 0.9f, y - h * 0.2f, cx + w * 0.9f, y - h * 0.2f);
        c.Fill(Paint.Ellipse(cx, y - h * 0.32f, w * 0.17f, h * 0.14f), Paint.Hex("3FA9FF"));
    }

    // Cape behind the body, spreading to the back (left).
    static void Cape(Canvas c, float cx, float top, float bottom, float half, Color color)
    {
        var mid = (top + bottom) / 2;
        c.Add(Paint.Smooth(cx - 8, top, cx - half * 0.85f, mid, cx - half - 5, bottom - 3, cx - half * 0.5f, bottom + 1, cx, bottom - 4,
            cx + half * 0.65f, bottom + 1, cx + half * 0.72f, mid, cx + 8, top), color, Matter.Cloth);
        c.Flush();
        c.Line(Paint.Shadow(color, 1f), 2f, cx - half * 0.55f, mid, cx - half * 0.7f, bottom - 4);
    }

    // Scarf around the neck with its end flying behind.
    static void Scarf(Canvas c, float cx, float y, float half, Color color)
    {
        c.Add(Paint.Spike(cx - half + 8, y + 2, cx - half + 3, y + 7, cx - half - 14, y + 18, 0.15f), Paint.Shadow(color, 0.5f), Matter.Cloth);
        c.Add(Paint.RoundRect(cx - half, y - 5, half * 2, 10, 5), color, Matter.Cloth);
        c.Flush();
    }

    // Chest armor with a trim and a gem.
    static void Plate(Canvas c, float cx, float cy, float rx, float ry, Color color, Color trim, Color gem)
    {
        c.Add(Paint.Smooth(cx - rx, cy - ry * 0.75f, cx, cy - ry * 0.9f, cx + rx, cy - ry * 0.75f, cx + rx * 0.95f, cy + ry * 0.45f,
            cx, cy + ry, cx - rx * 0.95f, cy + ry * 0.45f), color, Matter.Shiny);
        c.FlushThin(0.7f);
        c.Line(trim, 2.6f, cx - rx * 0.86f, cy + ry * 0.38f, cx, cy + ry * 0.76f, cx + rx * 0.86f, cy + ry * 0.38f);
        c.Line(trim, 2.6f, cx - rx * 0.86f, cy - ry * 0.52f, cx, cy - ry * 0.38f, cx + rx * 0.86f, cy - ry * 0.52f);
        c.Add(Paint.Ellipse(cx, cy + 1, 4.2f, 4.2f), gem, Matter.Shiny);
        c.FlushThin(0.5f);
    }

    // Shoulder armor; spike = 0 for round ones.
    static void Pad(Canvas c, float x, float y, float r, Color color, Color trim, float spike)
    {
        if (spike > 0f)
        {
            var side = x < 64 ? -1f : 1f;
            c.Add(Paint.Poly(x - 4, y - r * 0.5f, x + 4, y - r * 0.5f, x + side * 4, y - r - spike), Steel, Matter.Shiny);
        }
        c.Add(Paint.Ellipse(x, y, r, r * 0.82f), color, Matter.Shiny);
        c.FlushThin(0.8f);
        c.Line(trim, 2f, x - r * 0.7f, y + r * 0.25f, x, y + r * 0.5f, x + r * 0.7f, y + r * 0.25f);
    }

    // Open vest or coat: two front panels.
    static void Coat(Canvas c, float cx, float top, float bottom, float half, float open, Color color)
    {
        c.Add(Paint.Smooth(cx - half * 0.72f, top, cx - open * 0.5f, top + 1, cx - open, bottom, cx - half * 0.7f, bottom - 1, cx - half, (top + bottom) / 2), color, Matter.Cloth);
        c.Add(Paint.Smooth(cx + half * 0.72f, top, cx + open * 0.5f, top + 1, cx + open, bottom, cx + half * 0.7f, bottom - 1, cx + half, (top + bottom) / 2), color, Matter.Cloth);
        c.FlushThin(0.7f);
    }

    static void Belt(Canvas c, float cx, float y, float half, Color color, Color buckle)
    {
        c.Add(Paint.RoundRect(cx - half, y, half * 2, 6.5f, 3), color, Matter.Cloth);
        c.FlushThin(0.6f);
        c.Add(Paint.RoundRect(cx - 5, y - 1.5f, 10, 9.5f, 2.5f), buckle, Matter.Shiny);
        c.FlushThin(0.6f);
    }

    // Round helmet: the upper half of an ellipse with a brim.
    static void Dome(Canvas c, float cx, float cy, float rx, float ry, Color color, Color brim)
    {
        var p = new GraphicsPath();
        p.AddArc(cx - rx, cy - ry, rx * 2, ry * 2, 180, 180);
        p.CloseFigure();
        c.Add(p, color, Matter.Shiny);
        c.Add(Paint.RoundRect(cx - rx - 2, cy - 4, rx * 2 + 4, 7.5f, 3.7f), brim, Matter.Shiny);
        c.Flush();
    }

    static void Horns(Canvas c, float cx, float y, float half, float len, Color color)
    {
        foreach (var s in new[] { -1f, 1f })
            c.Add(Paint.Smooth(cx + s * (half - 3), y + 5, cx + s * (half + len * 0.45f), y + 1, cx + s * (half + len * 0.80f), y - len * 0.40f, cx + s * (half + len * 0.70f), y - len,
                cx + s * (half + len * 0.42f), y - len * 0.42f, cx + s * (half - 3), y - 7), color, Matter.Shiny);
        c.Flush();
    }

    // Goggles pushed up on the forehead.
    static void Goggles(Canvas c, float cx, float y, float half, Color strap, Color lens)
    {
        c.Line(Paint.Ink, 7.5f, cx - half, y + 1, cx, y - 2, cx + half, y + 1);
        c.Line(strap, 4.5f, cx - half, y + 1, cx, y - 2, cx + half, y + 1);
        c.Add(Paint.Ellipse(cx - 9, y - 1, 8.5f, 7), Steel, Matter.Shiny);
        c.Add(Paint.Ellipse(cx + 9, y - 1, 8.5f, 7), Steel, Matter.Shiny);
        c.FlushThin(0.8f);
        c.Patch(Paint.Ellipse(cx - 9, y - 1, 5.6f, 4.4f), lens, Matter.Shiny);
        c.Patch(Paint.Ellipse(cx + 9, y - 1, 5.6f, 4.4f), lens, Matter.Shiny);
        c.Shine(cx - 11, y - 3, 2.4f, 1.4f, 230);
        c.Shine(cx + 7, y - 3, 2.4f, 1.4f, 230);
    }

    // Ring of light behind the head.
    static void Halo(Canvas c, float cx, float cy, float r)
    {
        c.Glow(cx, cy, r * 1.15f, r * 1.15f, Color.FromArgb(200, 255, 220, 90));
        c.Line(Paint.Ink, 0.1f, cx, cy, cx, cy);
        using (var pen = new Pen(Paint.Hex("E08A12"), 6.5f)) c.G.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
        using (var pen = new Pen(Paint.Hex("FFE36B"), 3.6f)) c.G.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
    }

    static void Beard(Canvas c, float cx, float y, float half, float len, Color color)
    {
        c.Add(Paint.Smooth(cx - half, y, cx, y + 3, cx + half, y, cx + half * 0.7f, y + len * 0.6f, cx, y + len, cx - half * 0.7f, y + len * 0.6f), color, Matter.Cloth);
        c.FlushThin(0.7f);
    }

    // ---------- monkey: bandana, explorer, pirate, king ----------
    static void MonkeyBack(Canvas c, float bob)
    {
        if (lv == 5) Cape(c, 60, 70 + bob, 114, 36, Paint.Hex("E0303A"));
    }

    static void MonkeyBody(Canvas c, float bob)
    {
        var b = bob * 0.5f;
        if (lv == 2) Scarf(c, 64, 78 + b, 22, Paint.Hex("2F9BE8"));
        if (lv == 3)
        {
            Coat(c, 64, 76 + b, 108 + b, 25, 9, Paint.Hex("5E9A3E"));
            Belt(c, 64, 102 + b, 20, Paint.Hex("6B3E22"), Gold);
        }
        if (lv == 4)
        {
            Coat(c, 64, 75 + b, 111 + b, 27, 8, Paint.Hex("B8242E"));
            foreach (var y in new[] { 84f, 92f }) c.Fill(Paint.Ellipse(53, y + b, 2.3f, 2.3f), Gold);
            Belt(c, 64, 101 + b, 21, Dark, Gold);
        }
        if (lv == 5) Plate(c, 64, 92 + b, 19, 16, Paint.Hex("FFF4E0"), Gold, Paint.Hex("3FA9FF"));
    }

    static void MonkeyHat(Canvas c, float hx, float hy)
    {
        if (lv == 2) HeadBand(c, hx, hy + 1, 27, Paint.Hex("E8352E"));
        if (lv == 3)
        {
            var khaki = Paint.Hex("E0BE6A");
            c.Add(Paint.Smooth(hx - 21, hy - 15, hx - 18, hy - 34, hx, hy - 40, hx + 18, hy - 34, hx + 21, hy - 15), khaki, Matter.Cloth);
            c.Add(Paint.Ellipse(hx, hy - 16, 37, 6.5f), khaki, Matter.Cloth);
            c.Flush();
            c.Patch(Paint.Smooth(hx - 21, hy - 18, hx, hy - 22, hx + 21, hy - 18, hx + 20, hy - 24, hx, hy - 28, hx - 20, hy - 24), Paint.Hex("7A4426"), Matter.Cloth);
        }
        if (lv == 4)
        {
            c.Add(Paint.Smooth(hx - 40, hy - 14, hx - 33, hy - 27, hx - 14, hy - 38, hx, hy - 44, hx + 14, hy - 38, hx + 33, hy - 27, hx + 40, hy - 14,
                hx + 18, hy - 17, hx, hy - 15, hx - 18, hy - 17), Paint.Hex("3A3456"), Matter.Cloth);
            c.Flush();
            c.Line(Gold, 2.6f, hx - 36, hy - 17, hx - 18, hy - 20, hx, hy - 18.5f, hx + 18, hy - 20, hx + 36, hy - 17);
            c.Patch(BananaPath(hx, hy - 29, 0.32f), Paint.Hex("FFD93A"), Matter.Shiny);
        }
        if (lv == 5) Crown(c, hx, hy - 20, 17, 21);
    }

    // The otter's headband, reused.
    static void HeadBand(Canvas c, float hx, float hy, float rx, Color band)
    {
        c.Add(Paint.Poly(hx - rx + 3, hy - 12, hx - rx - 13, hy - 20, hx - rx - 9, hy - 6), band, Matter.Cloth);
        c.Add(Paint.Poly(hx - rx + 3, hy - 10, hx - rx - 11, hy - 2, hx - rx - 3, hy + 2), band, Matter.Cloth);
        c.Add(Paint.Smooth(hx - rx, hy - 14, hx, hy - 20, hx + rx, hy - 14, hx + rx, hy - 6, hx, hy - 11, hx - rx, hy - 6), band, Matter.Cloth);
        c.Flush();
    }

    // ---------- otter: ninja, samurai, knight, sword king ----------
    static void OtterBack(Canvas c, float bob, float lean)
    {
        if (lv == 4) Cape(c, 60 + lean, 72 + bob, 114, 34, Paint.Hex("3A62D8"));
        if (lv == 5) Cape(c, 60 + lean, 72 + bob, 115, 37, Paint.Hex("7A3FE0"));
    }

    static void OtterBody(Canvas c, float bob, float lean)
    {
        float x = 65 + lean * 0.5f, y = 93 + bob * 0.5f;
        if (lv == 2)
        {
            Coat(c, x - 1, 76 + bob * 0.5f, 110 + bob * 0.4f, 23, 5, Paint.Hex("3E4A78"));
            Belt(c, x - 1, 98 + bob * 0.5f, 20, Paint.Hex("2F7BE8"), Paint.Hex("BFE4FF"));
            Scarf(c, 62 + lean, 77 + bob, 23, Paint.Hex("2F7BE8"));
        }
        if (lv == 3) Plate(c, x, y, 20, 17, Paint.Hex("D8322E"), Gold, Paint.Hex("FFE27A"));
        if (lv == 4) Plate(c, x, y, 20, 17, Paint.Hex("CBD6E6"), Paint.Hex("3A62D8"), Paint.Hex("5AC8FF"));
        if (lv == 5) Plate(c, x, y, 20, 17, Gold, Color.White, Paint.Hex("B85AFF"));
    }

    static void OtterHat(Canvas c, float hx, float hy)
    {
        if (lv == 3)
        {
            // Kabuto: red bowl, flared neck guards, golden crescent
            var red = Paint.Hex("C8282E");
            c.Add(Paint.Smooth(hx - 26, hy - 14, hx - 38, hy + 2, hx - 29, hy + 7, hx - 22, hy - 4), red, Matter.Shiny);
            c.Add(Paint.Smooth(hx + 26, hy - 14, hx + 37, hy - 1, hx + 31, hy + 4, hx + 24, hy - 6), red, Matter.Shiny);
            Dome(c, hx, hy - 10, 27, 21, red, Paint.Hex("6E1A2A"));
            c.Add(Paint.Smooth(hx, hy - 15, hx - 15, hy - 24, hx - 21, hy - 40, hx - 9, hy - 28, hx, hy - 25, hx + 9, hy - 28, hx + 21, hy - 40, hx + 15, hy - 24), Gold, Matter.Shiny);
            c.Flush();
        }
        if (lv == 4)
        {
            c.Add(Paint.Spike(hx - 2, hy - 29, hx + 8, hy - 28, hx - 32, hy - 32, 0.45f), Paint.Hex("3A62D8"), Matter.Cloth);
            c.Flush();
            Dome(c, hx, hy - 9, 28, 22, Paint.Hex("CBD6E6"), Paint.Hex("8E9BB2"));
            c.Line(Gold, 3f, hx, hy - 30, hx, hy - 14);
            c.Fill(Paint.Ellipse(hx - 17, hy - 9.2f, 1.7f, 1.7f), Color.White);
            c.Fill(Paint.Ellipse(hx + 17, hy - 9.2f, 1.7f, 1.7f), Color.White);
        }
        if (lv == 5) Crown(c, hx, hy - 20, 17, 21);
    }

    // ---------- pig: viking, warrior, dark knight, golden warlord ----------
    static void PigBack(Canvas c, float bob, float lean)
    {
        if (lv == 4) Cape(c, 60 + lean, 72 + bob, 114, 37, Paint.Hex("8A2030"));
        if (lv == 5) Cape(c, 60 + lean, 72 + bob, 115, 39, Paint.Hex("D8283A"));
    }

    static void PigBody(Canvas c, float bob, float lean)
    {
        float x = 65 + lean * 0.5f, y = 94 + bob * 0.5f;
        if (lv == 2)
        {
            c.Add(Paint.Smooth(x - 25, y - 18, x, y - 22, x + 23, y - 18, x + 20, y - 8, x + 11, y - 11, x + 3, y - 6, x - 6, y - 11, x - 14, y - 6, x - 24, y - 8), Paint.Hex("8A5A34"), Matter.Cloth);
            c.FlushThin(0.8f);
            Belt(c, x - 1, y + 7, 23, Paint.Hex("6B3E22"), Steel);
        }
        if (lv == 3)
        {
            c.Limb(Paint.Hex("7A3A22"), 5.5f, x - 20, y - 14, x, y, x + 18, y + 12);
            Belt(c, x - 1, y + 8, 23, Paint.Hex("7A3A22"), Gold);
        }
        if (lv == 4) Plate(c, x, y, 22, 18, Paint.Hex("4A4666"), Paint.Hex("FF4A4A"), Paint.Hex("FF5A3A"));
        if (lv == 5) Plate(c, x, y, 22, 18, Gold, Color.White, Paint.Hex("FF4A5E"));
        if (lv == 3) Pad(c, x - 22, y - 14, 9.5f, Paint.Hex("9AA6BA"), Paint.Hex("5E6A80"), 8);
        if (lv == 4) Pad(c, x - 23, y - 13, 10, Paint.Hex("4A4666"), Paint.Hex("FF4A4A"), 9);
        if (lv == 5) Pad(c, x - 23, y - 13, 10, Gold, Color.White, 0);
    }

    static void PigHat(Canvas c, float hx, float hy)
    {
        if (lv == 2)
        {
            Horns(c, hx, hy - 16, 21, 17, Paint.Hex("FFF0D0"));
            Dome(c, hx, hy - 13, 23, 17, Steel, Paint.Hex("B87A2E"));
        }
        if (lv == 3)
        {
            // Red mohawk, war paint
            var red = Paint.Hex("FF5A1E");
            c.Add(Paint.Spike(hx - 13, hy - 18, hx - 3, hy - 23, hx - 20, hy - 36, 0.1f), red, Matter.Cloth);
            c.Add(Paint.Spike(hx - 8, hy - 21, hx + 5, hy - 23, hx - 5, hy - 45, 0.1f), red, Matter.Cloth);
            c.Add(Paint.Spike(hx - 1, hy - 22, hx + 12, hy - 20, hx + 11, hy - 42, 0.1f), red, Matter.Cloth);
            c.Flush();
            c.Line(Paint.Hex("FF3B34"), 3.4f, hx - 24, hy + 3, hx - 15, hy + 6);
            c.Line(Paint.Hex("FF3B34"), 3.4f, hx - 23, hy + 9, hx - 15, hy + 12);
        }
        if (lv == 4)
        {
            Horns(c, hx, hy - 16, 22, 21, Paint.Hex("FF5A3A"));
            Dome(c, hx, hy - 12, 26, 20, Paint.Hex("4A4666"), Paint.Hex("2E2A44"));
            c.Add(Paint.Poly(hx, hy - 30, hx + 5, hy - 21, hx, hy - 13, hx - 5, hy - 21), Paint.Hex("FF4A4A"), Matter.Shiny);
            c.FlushThin(0.6f);
        }
        if (lv == 5) Crown(c, hx, hy - 20, 16, 23);
    }

    // ---------- turtle mage: water, fire, shadow, archmage ----------
    static void TurtleBack(Canvas c, float bob)
    {
        if (lv < 3) return;
        // Crystals or flames growing out of the shell
        var color = T("FFFFFF", "FFFFFF", "FFB02E", "B45AFF", "FFFFFF");
        var n = 4;
        for (var i = 0; i < n; i++)
        {
            var a = 192 + i * 25f;
            var b0 = Polar(56, 90 + bob * 0.5f, 24, a - 7);
            var b1 = Polar(56, 90 + bob * 0.5f, 24, a + 9);
            var tip = Polar(56, 90 + bob * 0.5f, lv == 3 ? 42 : 40, a + (lv == 3 ? -7 : 0));
            if (lv == 3) c.Add(Paint.Spike(b0.X, b0.Y, b1.X, b1.Y, tip.X, tip.Y, 0.2f), color, Matter.Shiny);
            else c.Add(Paint.Poly(b0.X, b0.Y, tip.X, tip.Y, b1.X, b1.Y), color, Matter.Shiny);
        }
        c.Flush();
    }

    static void TurtleFace(Canvas c, float hx, float hy)
    {
        if (lv == 4) Beard(c, hx + 6, hy + 11, 9, 14, Paint.Hex("5A4A8A"));
        if (lv == 5) Beard(c, hx + 6, hy + 11, 11, 24, Color.White);
    }

    static void TurtleHat(Canvas c, float hx, float hy)
    {
        if (lv <= 2)
        {
            c.Fill(Paint.Star(hx + 1, hy - 24, 6, 2.6f, 5, -90), lv == 2 ? Paint.Hex("BFF4FF") : Paint.Hex("FFD93A"));
            if (lv == 2) c.Line(Paint.Hex("5AD8FF"), 3.4f, hx - 15, hy - 13, hx, hy - 11, hx + 15, hy - 13);
            return;
        }
        c.Line(Gold, 4f, hx - 15, hy - 13, hx, hy - 11, hx + 15, hy - 13);
        if (lv == 3) c.Patch(Paint.Smooth(hx - 5, hy - 17, hx - 5, hy - 25, hx + 1, hy - 33, hx + 3, hy - 26, hx + 7, hy - 22, hx + 5, hy - 17), Paint.Hex("FFD03A"), Matter.Shiny);
        if (lv == 4)
        {
            c.Fill(Paint.Ellipse(hx + 1, hy - 24, 6.5f, 6.5f), Paint.Hex("FFE27A"));
            c.Fill(Paint.Ellipse(hx + 4, hy - 26, 5.2f, 5.2f), Paint.Hex("4A3890"));
        }
        if (lv == 5)
        {
            c.Fill(Paint.Star(hx + 1, hy - 24, 8, 3.4f, 5, -90), Gold);
            c.Line(Gold, 2.4f, hx - 5, hy - 40, hx - 1, hy - 38);
        }
    }

    // ---------- gunner: desert, commando (beret), black ops, general ----------
    static void GunnerBack(Canvas c, float bob)
    {
        if (lv == 5) Cape(c, 62, 72 + bob, 114, 36, Paint.Hex("D8283A"));
    }

    static void GunnerBody(Canvas c, float bob)
    {
        if (lv == 2) Scarf(c, 64, 75 + bob, 21, Paint.Hex("E85A2E"));
        if (lv == 3)
        {
            c.Limb(Paint.Hex("6B3E22"), 5f, 48, 76 + bob, 64, 86 + bob, 80, 95 + bob);
            for (var k = 0; k < 4; k++) c.Add(Paint.RoundRect(50 + k * 7.5f, 76 + k * 4.6f + bob, 4.5f, 9, 2), Gold, Matter.Shiny);
            c.FlushThin(0.5f);
        }
        if (lv == 4)
        {
            Plate(c, 64, 86 + bob, 18, 14, Paint.Hex("5A6078"), Paint.Hex("FF4A4A"), Paint.Hex("FF4A4A"));
            Pad(c, 45, 77 + bob, 8, Paint.Hex("5A6078"), Paint.Hex("FF4A4A"), 0);
        }
        if (lv == 5)
        {
            c.Line(Paint.Hex("D8283A"), 5f, 50, 74 + bob, 78, 96 + bob);
            c.Fill(Paint.Star(55, 90 + bob, 4.5f, 2f, 5, -90), Gold);
            c.Add(Paint.RoundRect(38, 71 + bob, 15, 7, 3.5f), Gold, Matter.Shiny);
            c.Add(Paint.RoundRect(75, 71 + bob, 14, 7, 3.5f), Gold, Matter.Shiny);
            c.FlushThin(0.7f);
            Belt(c, 64, 95 + bob * 0.5f, 20, Paint.Hex("3A3456"), Gold);
        }
    }

    static void GunnerHat(Canvas c, float hy)
    {
        if (lv == 2) Goggles(c, 66, hy - 18, 29, Paint.Hex("5A3A22"), Paint.Hex("FFB84A"));
        if (lv == 3)
        {
            // Red beret leaning to the back, badge in front
            var red = Paint.Hex("D8283A");
            c.Add(Paint.Smooth(36, hy - 11, 28, hy - 21, 40, hy - 36, 66, hy - 37, 90, hy - 25, 93, hy - 12, 66, hy - 17), red, Matter.Cloth);
            c.Add(Paint.Smooth(35, hy - 8, 64, hy - 17, 94, hy - 9, 94, hy - 14, 64, hy - 22, 35, hy - 13), Dark, Matter.Cloth);
            c.Flush();
            c.Add(Paint.Star(80, hy - 23, 7, 3.2f, 5, -90), Gold, Matter.Shiny);
            c.FlushThin(0.6f);
        }
        if (lv == 4)
        {
            // Raised visor with a red light, ear piece
            c.Add(Paint.RoundRect(44, hy - 25, 48, 12, 6), Paint.Hex("22202E"), Matter.Shiny);
            c.Flush();
            c.Patch(Paint.RoundRect(49, hy - 22, 38, 6, 3), Paint.Hex("FF4A4A"), Matter.Shiny);
            c.Shine(60, hy - 21, 8, 1.5f, 200);
            c.Add(Paint.Ellipse(38, hy + 2, 6, 8), Paint.Hex("22202E"), Matter.Shiny);
            c.Flush();
        }
        if (lv == 5)
        {
            // Peaked cap
            c.Add(Paint.Smooth(38, hy - 14, 26, hy - 27, 44, hy - 37, 66, hy - 41, 88, hy - 37, 102, hy - 27, 90, hy - 14), Color.White, Matter.Cloth);
            c.Add(Paint.Smooth(56, hy - 13, 78, hy - 14, 100, hy - 11, 98, hy - 5, 78, hy - 8, 58, hy - 7), Paint.Hex("2E2A44"), Matter.Shiny);
            c.Add(Paint.RoundRect(37, hy - 19, 55, 8, 3), Paint.Hex("D8283A"), Matter.Cloth);
            c.Flush();
            c.Line(Gold, 2.4f, 38, hy - 12, 91, hy - 12);
            c.Add(Paint.Star(68, hy - 25, 9, 4f, 5, -90), Gold, Matter.Shiny);
            c.FlushThin(0.7f);
        }
    }

    // ---------- laser soldier: scout, heavy, stealth, space commander ----------
    static void LaserBack(Canvas c, float bob)
    {
        if (lv >= 4)
        {
            // Jet wings on the pack
            var wing = T("FFFFFF", "FFFFFF", "FFFFFF", "8A5AF0", "FFC42E");
            c.Add(Paint.Poly(38, 78 + bob, 12, 62 + bob, 18, 78 + bob, 10, 84 + bob, 20, 92 + bob, 38, 94 + bob), wing, Matter.Shiny);
            c.Flush();
        }
    }

    static void LaserBody(Canvas c, float bob, Color glow)
    {
        if (lv == 2) Pad(c, 46, 77 + bob, 8.5f, Paint.Hex("E8F4F8"), glow, 0);
        if (lv >= 3)
        {
            Plate(c, 65, 86 + bob, 18, 14, T("FFFFFF", "FFFFFF", "FFF4E0", "3A2E66", "FFC42E"), T("FFFFFF", "FFFFFF", "D8501E", "FF4FD0", "FFFFFF"), glow);
            Pad(c, 45, 77 + bob, 9.5f, T("FFFFFF", "FFFFFF", "FFF4E0", "3A2E66", "FFC42E"), T("FFFFFF", "FFFFFF", "D8501E", "FF4FD0", "FFFFFF"), 0);
        }
    }

    static void LaserHat(Canvas c, float hy, Color glow)
    {
        if (lv == 2 || lv == 3)
        {
            // Antenna on the ear piece
            c.Line(Paint.Ink, 4.6f, 37, hy - 4, 30, hy - 30);
            c.Line(Steel, 2.2f, 37, hy - 4, 30, hy - 30);
            c.Add(Paint.Ellipse(30, hy - 31, 4, 4), glow, Matter.Shiny);
            c.FlushThin(0.6f);
        }
        if (lv == 3)
        {
            c.Add(Paint.Smooth(42, hy - 27, 46, hy - 37, 62, hy - 43, 76, hy - 40, 80, hy - 30, 64, hy - 34), Paint.Hex("FFE45A"), Matter.Shiny);
            c.FlushThin(0.8f);
        }
        if (lv == 4)
        {
            c.Add(Paint.Poly(40, hy - 24, 30, hy - 46, 54, hy - 32), glow, Matter.Shiny);
            c.Add(Paint.Poly(88, hy - 24, 98, hy - 46, 74, hy - 32), glow, Matter.Shiny);
            c.FlushThin(0.8f);
        }
        if (lv == 5)
        {
            c.Add(Paint.Spike(52, hy - 29, 74, hy - 32, 26, hy - 46, -0.25f), Gold, Matter.Shiny);
            c.Flush();
            c.Line(Gold, 3.4f, 34, hy - 9, 98, hy - 9);
        }
    }

    // ---------- frog: leaf hat, dart frog, ninja, prince ----------
    static void FrogBack(Canvas c, float bob)
    {
        if (lv == 4)
        {
            // Sword on the back
            c.Limb(Dark, 6, 24, 60 + bob, 44, 88 + bob);
            c.Limb(Gold, 5, 27, 71 + bob, 35, 65 + bob);
        }
        if (lv == 5) Cape(c, 58, 72 + bob, 118, 38, Paint.Hex("7A3FE0"));
    }

    static void FrogBody(Canvas c, float bob)
    {
        var b = bob * 0.5f;
        if (lv == 3)
        {
            var spot = Paint.Hex("22307A");
            c.Fill(Paint.Ellipse(43, 90 + b, 5, 6), spot);
            c.Fill(Paint.Ellipse(41, 104 + b, 6, 4), spot);
            c.Fill(Paint.Ellipse(50, 80 + b, 4, 3), spot);
        }
        if (lv == 4)
        {
            Coat(c, 63, 76 + b, 111 + b, 27, 6, Paint.Hex("3A3456"));
            Belt(c, 63, 98 + b, 23, Paint.Hex("FFB020"), Steel);
        }
        if (lv == 5) Belt(c, 63, 100 + b, 23, Color.White, Gold);
    }

    static void FrogHat(Canvas c, float hy)
    {
        if (lv == 2)
        {
            c.Add(Paint.Smooth(34, hy - 25, 48, hy - 34, 66, hy - 37, 84, hy - 33, 97, hy - 24, 66, hy - 21), Paint.Hex("2F9A4A"), Matter.Cloth);
            c.Flush();
            c.Line(Paint.Hex("9CE88A"), 1.8f, 40, hy - 26, 66, hy - 31, 91, hy - 26);
            for (var i = 0; i < 5; i++)
            {
                var p = Polar(56, hy - 36, 5.5f, i * 72 - 90);
                c.Add(Paint.Ellipse(p.X, p.Y, 4.4f, 4.4f), Paint.Hex("FF8FC0"), Matter.Cloth);
            }
            c.FlushThin(0.7f);
            c.Fill(Paint.Ellipse(56, hy - 36, 3.2f, 3.2f), Paint.Hex("FFE36B"));
        }
        if (lv == 3)
        {
            var spot = Paint.Hex("22307A");
            c.Fill(Paint.Ellipse(65, hy - 13, 4.5f, 3), spot);
            c.Fill(Paint.Ellipse(39, hy - 4, 4, 5), spot);
            c.Fill(Paint.Ellipse(92, hy - 5, 3, 4), spot);
            c.Fill(Paint.Ellipse(49, hy + 13, 5, 3), spot);
        }
        if (lv == 4)
        {
            var cloth = Paint.Hex("3A3456");
            c.Add(Paint.Poly(38, hy - 6, 20, hy - 14, 24, hy + 1), cloth, Matter.Cloth);
            c.Add(Paint.Smooth(35, hy - 6, 64, hy - 9, 94, hy - 6, 94, hy + 2, 64, hy, 35, hy + 2), cloth, Matter.Cloth);
            c.FlushThin(0.8f);
            c.Add(Paint.RoundRect(52, hy - 9, 27, 9, 3), Steel, Matter.Shiny);
            c.FlushThin(0.7f);
            c.Fill(Paint.Star(65.5f, hy - 4.5f, 3.8f, 1.4f, 4, 0), Paint.Hex("E8483A"));
        }
        if (lv == 5) Crown(c, 65, hy - 21, 13, 21);
    }

    // ---------- bear: ranger, winter soldier, polar bear, king ----------
    static void BearBack(Canvas c, float bob)
    {
        if (lv == 5) Cape(c, 62, 72 + bob, 116, 39, Paint.Hex("D8283A"));
    }

    static void BearBody(Canvas c, float bob)
    {
        var b = bob * 0.5f;
        if (lv == 2) Scarf(c, 64, 76 + b, 23, Paint.Hex("FFC42E"));
        if (lv == 3) Coat(c, 64, 74 + b, 112 + b, 30, 8, Paint.Hex("5A7048"));
        if (lv == 4) Coat(c, 64, 74 + b, 112 + b, 30, 8, Paint.Hex("2F6FC8"));
        if (lv == 5) Plate(c, 65, 93 + b, 22, 18, Color.White, Gold, Paint.Hex("FF4A5E"));
    }

    // False = the first look's orange cap.
    static bool BearHat(Canvas c, float hy)
    {
        if (lv <= 1) return false;
        if (lv == 2)
        {
            var green = Paint.Hex("3E8F4A");
            c.Add(Paint.Smooth(44, hy - 17, 45, hy - 33, 55, hy - 38, 65, hy - 34, 75, hy - 38, 84, hy - 32, 85, hy - 17), green, Matter.Cloth);
            c.Add(Paint.Ellipse(65, hy - 17, 38, 6.5f), green, Matter.Cloth);
            c.Flush();
            c.Patch(Paint.Smooth(44, hy - 20, 65, hy - 17, 85, hy - 20, 85, hy - 26, 65, hy - 23, 44, hy - 26), Paint.Hex("7A4426"), Matter.Cloth);
            c.Fill(Paint.Star(65, hy - 24, 6, 2.6f, 5, -90), Gold);
        }
        if (lv == 3)
        {
            // Fur hat with a badge
            var wool = Paint.Hex("8E97A6");
            c.Add(Paint.RoundRect(30, hy - 22, 13, 30, 6), wool, Matter.Cloth);
            c.Add(Paint.RoundRect(86, hy - 22, 12, 27, 6), wool, Matter.Cloth);
            c.Add(Paint.Smooth(40, hy - 18, 43, hy - 36, 64, hy - 40, 86, hy - 36, 89, hy - 18), Paint.Hex("5A7048"), Matter.Cloth);
            c.Add(Paint.RoundRect(36, hy - 31, 57, 16, 8), wool, Matter.Cloth);
            c.Flush();
            c.Add(Paint.Star(65, hy - 23, 7.5f, 3.4f, 5, -90), Gold, Matter.Shiny);
            c.FlushThin(0.6f);
        }
        if (lv == 4)
        {
            var red = Paint.Hex("E8352E");
            c.Add(Paint.Ellipse(63, hy - 40, 7, 7), Color.White, Matter.Cloth);
            c.Add(Paint.Smooth(40, hy - 17, 44, hy - 32, 64, hy - 38, 84, hy - 32, 88, hy - 17), red, Matter.Cloth);
            c.Add(Paint.RoundRect(37, hy - 22, 55, 9, 4.5f), Color.White, Matter.Cloth);
            c.Flush();
            Goggles(c, 65, hy - 17, 28, Dark, Paint.Hex("5AD8FF"));
        }
        if (lv == 5) Crown(c, 64, hy - 21, 17, 22);
        return true;
    }

    // ---------- monk: bead master, abbot, lotus crown, enlightened ----------
    static void MonkBack(Canvas c, float hy)
    {
        if (lv == 4) Cape(c, 57, hy + 20, 114, 40, Paint.Hex("FFB82E"));
        if (lv == 5) Halo(c, 58, hy, 37);
    }

    static void MonkBase(Canvas c)
    {
        if (lv < 5) return;
        // Lotus seat
        for (var i = 0; i < 6; i++)
        {
            var x = 22 + i * 13.5f;
            c.Add(Paint.Smooth(x - 9, 116, x + (i - 2.5f) * 1.5f, 102, x + 9, 116, x, 124), Paint.Hex(i % 2 == 0 ? "FF8FC0" : "FFB6D8"), Matter.Cloth);
        }
        c.Flush();
    }

    static void MonkBody(Canvas c, float sway)
    {
        if (lv < 2) return;
        // Big prayer beads around the neck
        var bead = T("FFFFFF", "7A3A22", "FFE0A0", "3FD0A0", "FFC42E");
        for (var i = 0; i < 9; i++)
        {
            var p = Polar(58, 70 + sway, 20, 14 + i * 19f);
            c.Add(Paint.Ellipse(p.X, p.Y + (float)Math.Sin((14 + i * 19f) * Math.PI / 180) * 2, 3.8f, 3.8f), bead, Matter.Shiny);
        }
        c.FlushThin(0.6f);
    }

    static void MonkHat(Canvas c, float hy)
    {
        if (lv == 2) c.Fill(Paint.Ellipse(64, hy - 9, 2.4f, 2.4f), Paint.Hex("E8352E"));
        if (lv == 3)
        {
            // Abbot: long white eyebrows and beard, cloth cap
            c.Add(Paint.Smooth(33, hy - 9, 38, hy - 27, 58, hy - 32, 78, hy - 27, 83, hy - 9, 58, hy - 15), Paint.Hex("3F7FD0"), Matter.Cloth);
            c.Flush();
            c.Patch(Paint.Smooth(33, hy - 9, 58, hy - 15, 83, hy - 9, 82, hy - 15, 58, hy - 21, 34, hy - 15), Gold, Matter.Shiny);
            c.Line(Paint.Ink, 6f, 52, hy - 5, 45, hy + 4);
            c.Line(Color.White, 3.4f, 60, hy - 6, 51, hy - 5, 45, hy + 4);
            c.Line(Color.White, 3.4f, 68, hy - 6, 77, hy - 5, 82, hy + 4);
            Beard(c, 66, hy + 16, 10, 19, Color.White);
        }
        if (lv >= 4)
        {
            // Five-leaf crown
            var leaf = lv == 4 ? Paint.Hex("E8352E") : Gold;
            float[] xs = { -22, 22, -12, 12, 0 };
            float[] hs = { 13, 13, 19, 19, 23 };
            for (var i = 0; i < 5; i++)
            {
                var x = 58 + xs[i];
                var y = hy - 13 - (22 - Math.Abs(xs[i])) * 0.16f;
                c.Add(Paint.Smooth(x - 6.5f, y, x - 7, y - hs[i] * 0.5f, x + xs[i] * 0.12f, y - hs[i], x + 7, y - hs[i] * 0.5f, x + 6.5f, y), leaf, Matter.Shiny);
                c.FlushThin(0.8f);
                c.Fill(Paint.Ellipse(x, y - hs[i] * 0.45f, 2.4f, 3.2f), lv == 4 ? Gold : Paint.Hex("FF4A5E"));
            }
            c.Patch(Paint.Smooth(33, hy - 9, 58, hy - 14, 83, hy - 9, 82, hy - 14, 58, hy - 19, 34, hy - 14), Paint.Hex("FFC42E"), Matter.Shiny);
        }
    }

    // ---------- drunkard: farmer, river pirate, street boss, wine immortal ----------
    static void DrunkBack(Canvas c, float lx, float ly)
    {
        if (lv == 3)
        {
            // Gourd of wine on the back
            c.Add(Paint.Ellipse(34 + lx * 0.5f, 90 + ly, 12, 12), Paint.Hex("E8923A"), Matter.Shiny);
            c.Add(Paint.Ellipse(36 + lx * 0.5f, 74 + ly, 7.5f, 7.5f), Paint.Hex("E8923A"), Matter.Shiny);
            c.Flush();
            c.Line(Paint.Hex("D8283A"), 3f, 30 + lx * 0.5f, 80 + ly, 41 + lx * 0.5f, 81 + ly);
        }
        if (lv == 5) Cape(c, 62 + lx * 0.5f, 68 + ly, 114, 37, Paint.Hex("C8242E"));
    }

    static void DrunkBody(Canvas c, float lx, float ly)
    {
        var x = 64 + lx * 0.5f;
        if (lv == 3) Pad(c, x - 21, 73 + ly, 8.5f, Paint.Hex("9AA6BA"), Paint.Hex("5E6A80"), 6);
        if (lv == 4)
        {
            Pad(c, x - 21, 73 + ly, 9, Paint.Hex("4A4666"), Paint.Hex("B45AFF"), 9);
            for (var i = 0; i < 6; i++) c.Fill(Paint.Ellipse(x - 9 + i * 3.8f, 74 + ly + (float)Math.Sin(i * Math.PI / 5) * 8, 2.3f, 2.3f), Gold);
        }
        if (lv == 5)
        {
            c.Line(Paint.Hex("C8242E"), 3f, x - 16, 74 + ly, x - 9, 80 + ly, x - 16, 86 + ly);
            c.Line(Color.White, 3f, x - 8, 70 + ly, x - 3, 86 + ly);
            c.Line(Color.White, 3f, x + 9, 70 + ly, x + 4, 86 + ly);
        }
    }

    static void DrunkHat(Canvas c, float hx, float hy)
    {
        if (lv == 2) HeadBand(c, hx, hy + 2, 24, Paint.Hex("FFF4E0"));
        if (lv == 3)
        {
            HeadBand(c, hx, hy + 2, 24, Paint.Hex("2B2836"));
            c.Add(Paint.Ellipse(hx - 24, hy + 11, 3.4f, 3.4f), Gold, Matter.Shiny);
            c.FlushThin(0.6f);
        }
        if (lv == 4) HeadBand(c, hx, hy + 2, 24, Paint.Hex("B45AFF"));
        if (lv == 5) Crown(c, hx - 1, hy - 20, 15, 20);
    }

    // ---------- archer: river, fire, shadow, phoenix ----------
    static void ArcherBack(Canvas c, float by)
    {
        if (lv == 4) Cape(c, 60, 68 + by, 114, 34, Paint.Hex("5A2A8A"));
        if (lv == 5) Cape(c, 60, 68 + by, 115, 37, Paint.Hex("E0402E"));
    }

    static void ArcherBody(Canvas c, float by)
    {
        if (lv == 2) Scarf(c, 63, 73 + by, 19, Paint.Hex("FFF4E0"));
        if (lv == 3) Pad(c, 45, 76 + by, 9, Gold, Paint.Hex("8A2A1E"), 0);
        if (lv == 4)
        {
            Scarf(c, 63, 73 + by, 20, Paint.Hex("B45AFF"));
            Pad(c, 45, 79 + by, 8.5f, Paint.Hex("5A5478"), Paint.Hex("B45AFF"), 6);
        }
        if (lv == 5) Plate(c, 63, 83 + by, 18, 13, Gold, Color.White, Paint.Hex("FF4A5E"));
    }

    static void ArcherHat(Canvas c, float hx, float top, float brimY)
    {
        if (lv == 2) c.Line(Paint.Hex("2F7BE8"), 5f, hx - 22, brimY - 14, hx + 3, brimY - 12, hx + 24, brimY - 14);
        if (lv == 3)
        {
            c.Line(Gold, 4f, hx - 30, brimY - 7, hx + 3, brimY - 5, hx + 32, brimY - 7);
            c.Add(Paint.Ellipse(hx + 3, top, 5, 5), Gold, Matter.Shiny);
            c.FlushThin(0.8f);
        }
        if (lv == 4)
        {
            c.Line(Paint.Hex("B45AFF"), 4f, hx - 30, brimY - 7, hx + 3, brimY - 5, hx + 32, brimY - 7);
            c.Fill(Paint.Ellipse(hx + 6, brimY - 16, 6, 4), Paint.Hex("FF5AD0"));
            c.Fill(Paint.Ellipse(hx + 6, brimY - 16, 2.2f, 4), Dark);
        }
        if (lv == 5)
        {
            c.Line(Color.White, 4f, hx - 30, brimY - 7, hx + 3, brimY - 5, hx + 32, brimY - 7);
            // Phoenix feathers sweeping back from a ruby
            c.Add(Paint.Spike(hx - 4, brimY - 18, hx + 4, brimY - 12, hx - 42, brimY - 34, 0.18f), Paint.Hex("FF4A2E"), Matter.Cloth);
            c.Add(Paint.Spike(hx - 3, brimY - 16, hx + 4, brimY - 10, hx - 48, brimY - 20, 0.15f), Paint.Hex("FF9A2E"), Matter.Cloth);
            c.FlushThin(0.8f);
            c.Add(Paint.Ellipse(hx + 3, brimY - 14, 6, 6), Paint.Hex("FF3B4E"), Matter.Shiny);
            c.FlushThin(0.8f);
        }
    }

    // ---------- kangaroo boxer: contender, pro (shorts, headgear), hooded champion, world champion ----------
    static void KangarooBack(Canvas c, float bx, float bob)
    {
        if (lv == 5) Cape(c, bx - 2, 66 + bob, 108, 32, Paint.Hex("2F5FD8"));
    }

    static void KangarooBody(Canvas c, float bx, float bob)
    {
        if (lv < 2) return;
        // Boxing shorts with a waistband
        var shorts = T("FFFFFF", "2F7BE8", "2FA858", "3A3456", "FFFFFF");
        c.Add(Paint.Smooth(bx - 19, 93 + bob, bx, 97 + bob, bx + 17, 92 + bob, bx + 17, 105 + bob, bx + 6, 111 + bob, bx - 14, 113 + bob, bx - 22, 104 + bob), shorts, Matter.Cloth);
        c.FlushThin(0.8f);
        if (lv < 5) c.Line(T("FFFFFF", "FFFFFF", "FFE27A", "B45AFF", "FFFFFF"), 4f, bx - 17, 95 + bob, bx, 98.5f + bob, bx + 15, 94 + bob);
        else
        {
            // Championship belt
            c.Add(Paint.Smooth(bx - 20, 89 + bob, bx, 93 + bob, bx + 19, 88 + bob, bx + 19, 96 + bob, bx, 101 + bob, bx - 20, 97 + bob), Paint.Hex("B8242E"), Matter.Cloth);
            c.FlushThin(0.8f);
            c.Add(Paint.Ellipse(bx + 5, 95 + bob, 9.5f, 8), Gold, Matter.Shiny);
            c.FlushThin(0.8f);
            c.Fill(Paint.Star(bx + 5, 95 + bob, 5.5f, 2.4f, 5, -90), Color.White);
        }
    }

    static void KangarooHat(Canvas c, float hx, float hy)
    {
        if (lv == 2) HeadBand(c, hx - 1, hy + 2, 21, Paint.Hex("2F7BE8"));
        if (lv == 3)
        {
            // Padded headgear
            var pad = Paint.Hex("2FA858");
            c.Add(Paint.Smooth(hx - 21, hy - 5, hx - 14, hy - 17, hx + 2, hy - 21, hx + 17, hy - 15, hx + 19, hy - 9, hx + 2, hy - 13, hx - 9, hy - 6,
                hx - 8, hy + 10, hx - 13, hy + 15, hx - 21, hy + 7), pad, Matter.Soft);
            c.Flush();
            c.Fill(Paint.Star(hx + 5, hy - 16, 4f, 1.8f, 5, -90), Color.White);
        }
        if (lv == 4)
        {
            // Purple mohawk between the ears, scar
            var hair = Paint.Hex("B45AFF");
            c.Add(Paint.Spike(hx - 10, hy - 14, hx, hy - 18, hx - 12, hy - 33, 0.1f), hair, Matter.Cloth);
            c.Add(Paint.Spike(hx - 5, hy - 16, hx + 6, hy - 18, hx - 1, hy - 38, 0.1f), hair, Matter.Cloth);
            c.Add(Paint.Spike(hx + 1, hy - 17, hx + 12, hy - 15, hx + 11, hy - 33, 0.1f), hair, Matter.Cloth);
            c.Flush();
            c.Line(Paint.Hex("FF8AA0"), 2.2f, hx - 14, hy - 1, hx - 6, hy + 8);
        }
        if (lv == 5) Crown(c, hx - 1, hy - 14, 12, 19);
    }

    // ---------- storm owl: pilot, storm guard, thunder demon, sky king ----------
    static void OwlBody(Canvas c, float bob)
    {
        if (lv == 2) Scarf(c, 64, 80 + bob, 23, Paint.Hex("FF8A2A"));
        if (lv == 3) Plate(c, 64, 90 + bob, 19, 13, Paint.Hex("C4D0E8"), Paint.Hex("3A62D8"), Paint.Hex("FFE36B"));
        if (lv == 4) Plate(c, 64, 90 + bob, 19, 13, Paint.Hex("3A2E44"), Paint.Hex("FF5A2E"), Paint.Hex("FFB02E"));
        if (lv == 5) Plate(c, 64, 90 + bob, 19, 13, Gold, Color.White, Paint.Hex("3FA9FF"));
    }

    static void OwlHat(Canvas c, float bob)
    {
        if (lv == 2) Goggles(c, 64, 45 + bob, 23, Paint.Hex("6B3E22"), Paint.Hex("FFC84A"));
        if (lv == 3)
        {
            c.Add(Paint.Poly(44, 48 + bob, 26, 34 + bob, 32, 47 + bob, 24, 50 + bob, 42, 57 + bob), Color.White, Matter.Cloth);
            c.Add(Paint.Poly(84, 48 + bob, 102, 34 + bob, 96, 47 + bob, 104, 50 + bob, 86, 57 + bob), Color.White, Matter.Cloth);
            c.Flush();
            Dome(c, 64, 50 + bob, 20, 14, Paint.Hex("C4D0E8"), Gold);
        }
        if (lv == 4)
        {
            Horns(c, 64, 44 + bob, 15, 20, Paint.Hex("FF8A2E"));
            c.Add(Paint.Poly(64, 36 + bob, 69, 44 + bob, 64, 52 + bob, 59, 44 + bob), Paint.Hex("FF4A2E"), Matter.Shiny);
            c.FlushThin(0.7f);
        }
        if (lv == 5) Crown(c, 64, 47 + bob, 14, 21);
    }

    // ---------- lightning orb: storm ring, spiked core, sun demon, thunder king ----------
    static void OrbBack(Canvas c, float cx, float cy, bool strike)
    {
        if (lv == 3)
        {
            for (var i = 0; i < 6; i++)
            {
                var a = 30 + i * 60f;
                var p = Polar(cx, cy, 30, a - 13);
                var q = Polar(cx, cy, 30, a + 13);
                var t = Polar(cx, cy, 49, a);
                c.Add(Paint.Poly(p.X, p.Y, t.X, t.Y, q.X, q.Y), Paint.Hex("D8DEEC"), Matter.Shiny);
            }
            c.Flush();
        }
        if (lv == 4) Horns(c, cx, cy - 25, 19, 25, Paint.Hex("FFD03A"));
        if (lv == 2 || lv == 5) OrbRing(c, cx, cy, 180);
    }

    static void OrbFront(Canvas c, float cx, float cy)
    {
        if (lv == 2 || lv == 5) OrbRing(c, cx, cy, 0);
        if (lv == 4)
        {
            c.Add(Paint.Poly(cx, cy - 31, cx + 6, cy - 23, cx, cy - 15, cx - 6, cy - 23), Paint.Hex("FFE36B"), Matter.Shiny);
            c.FlushThin(0.7f);
        }
        if (lv == 5) Crown(c, cx, cy - 27, 17, 23);
    }

    // Half of a tilted ring around the ball: from 180 = the far side, from 0 = the near side.
    static void OrbRing(Canvas c, float cx, float cy, float from)
    {
        var saved = c.G.Save();
        c.G.TranslateTransform(cx, cy + 8);
        c.G.RotateTransform(-10);
        var color = lv == 2 ? Paint.Hex("E8FFF0") : Paint.Hex("FFFFFF");
        using (var pen = new Pen(Paint.Ink, 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) c.G.DrawArc(pen, -48, -13, 96, 30, from, 180);
        using (var pen = new Pen(lv == 2 ? Paint.Hex("2FD08A") : Paint.Hex("FF7A1E"), 5.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) c.G.DrawArc(pen, -48, -13, 96, 30, from, 180);
        using (var pen = new Pen(color, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) c.G.DrawArc(pen, -48, -14, 96, 30, from, 180);
        c.G.Restore(saved);
    }
}
