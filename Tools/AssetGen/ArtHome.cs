// Home screen art: currency, tabs, shop packs, buttons, tintable 9-slice panels, page backgrounds. C# 5 (csc.exe).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static partial class ArtGen
{
    static readonly Color GemPink = Color.FromArgb(255, 255, 64, 176);
    static readonly Color Wood = Color.FromArgb(255, 186, 106, 50);

    // Big page backgrounds: in their own folder, outside both atlases.
    static string PB(string name)
    {
        return Path.Combine(dir, "UIBackground", name + ".png");
    }

    static void At(Canvas c, float x, float y, float s, float deg, Action draw)
    {
        var saved = c.G.Save();
        c.G.TranslateTransform(x, y);
        c.G.RotateTransform(deg);
        c.G.ScaleTransform(s, s);
        draw();
        c.G.Restore(saved);
    }

    // ---------- pieces, drawn around (0, 0) ----------

    // Cut gem, about 100 wide.
    static void GemShape(Canvas c)
    {
        Color light = Paint.Hex("FFC2EE"), main = GemPink, dark = Paint.Hex("C41C9C"), deep = Paint.Hex("8A1490");
        c.AddFlat(Paint.Poly(-50, -14, -28, -42, 28, -42, 50, -14, 0, 48), main);
        c.Flush();
        c.FillFlat(Paint.Poly(-50, -14, -28, -42, -20, -14), Paint.Hex("FF8ADB"));
        c.FillFlat(Paint.Poly(-28, -42, 0, -42, -20, -14), light);
        c.FillFlat(Paint.Poly(0, -42, 20, -14, -20, -14), Paint.Hex("FFE6F8"));
        c.FillFlat(Paint.Poly(0, -42, 28, -42, 20, -14), Paint.Hex("FF9FE2"));
        c.FillFlat(Paint.Poly(28, -42, 50, -14, 20, -14), Paint.Hex("F04CC0"));
        c.Gradient(Paint.Poly(-50, -14, -20, -14, 0, 48), Paint.Hex("FF5CC6"), dark, 90f);
        c.Gradient(Paint.Poly(-20, -14, 20, -14, 0, 48), Paint.Hex("FF8FDC"), Paint.Hex("E82AA8"), 90f);
        c.Gradient(Paint.Poly(20, -14, 50, -14, 0, 48), dark, deep, 90f);
        c.FillFlat(Paint.Poly(-31, -32, -25, -38, -13, -38, -27, -20), Color.FromArgb(210, 255, 255, 255));
    }

    // Coin seen from the front, 100 across.
    static void CoinFace(Canvas c)
    {
        c.Bevel = 9;
        c.Add(Paint.Ellipse(0, 0, 50, 50), Paint.Hex("FFB81C"), Matter.Shiny);
        c.Flush();
        c.Bevel = 0;
        c.Gradient(Paint.Ellipse(0, 0, 37, 37), Paint.Hex("E88A0A"), Paint.Hex("FFC83A"), 70f);
        c.Gradient(Paint.Ellipse(1.5f, 2, 34.5f, 34.5f), Paint.Hex("FFD84E"), Paint.Hex("FFAE1C"), 70f);
        c.FillFlat(Paint.Star(1.5f, 4, 25, 11.5f, 5, -90), Paint.Hex("D87808"));
        c.Gradient(Paint.Star(0, 1, 25, 11.5f, 5, -90), Color.White, Paint.Hex("FFE98A"), 90f);
        c.FillFlat(Paint.Ellipse(-24, -31, 10, 4.5f), Color.FromArgb(220, 255, 255, 255));
    }

    // Coin lying flat, 100 across.
    static void CoinFlat(Canvas c)
    {
        using (var edge = new GraphicsPath { FillMode = FillMode.Winding })
        {
            edge.AddEllipse(-50, -8, 100, 44);
            edge.AddRectangle(new RectangleF(-50, 2, 100, 12));
            edge.AddEllipse(-50, -22, 100, 44);
            c.AddFlat(edge, Paint.Hex("D87A0C"));
            c.Flush();
        }
        c.Gradient(Paint.Ellipse(0, 0, 50, 22), Paint.Hex("FFE36A"), Paint.Hex("FFB01E"), 90f);
        c.Gradient(Paint.Ellipse(0, 0.5f, 35, 14), Paint.Hex("F09A14"), Paint.Hex("FFCB3C"), 90f);
        c.FillFlat(Paint.Ellipse(-24, -9, 11, 3.6f), Color.FromArgb(230, 255, 255, 255));
    }

    static void Stack(Canvas c, float x, float y, int count, float w)
    {
        for (var i = 0; i < count; i++) At(c, x + (i * 5 % 3 - 1) * 2, y - i * w * 0.15f, w / 100f, 0, () => CoinFlat(c));
    }

    // Heap, the widest row at the bottom; back rows first.
    static void Heap(Canvas c, float x, float bottom, int rows, float size, bool gems)
    {
        for (var r = rows - 1; r >= 0; r--)
            for (var i = 0; i <= rows - r; i++)
            {
                var px = x + (i - (rows - r) * 0.5f) * size * (gems ? 0.68f : 0.74f);
                var jitter = (i * 37 + r * 11) % 7 - 3;
                if (gems) At(c, px, bottom - size * 0.45f - r * size * 0.44f + jitter, size / 104f, (i * 53 + r * 29) % 41 - 20, () => GemShape(c));
                else At(c, px, bottom - size * 0.3f - r * size * 0.26f + jitter * 0.5f, size / 100f, 0, () => CoinFlat(c));
            }
    }

    static void SackBack(Canvas c, float x, float y)
    {
        c.FillFlat(Paint.Ellipse(x, y, 54, 17), Paint.Hex("4A2412"));
    }

    // Sack body, the mouth at (x, y); `cloth` color. Drawn over what sticks out of it.
    static void SackFront(Canvas c, float x, float y, Color cloth)
    {
        c.Matter = Matter.Cloth;
        c.Add(Paint.Smooth(x - 50, y + 22, x - 82, y + 76, x - 72, y + 124, x, y + 134, x + 72, y + 124, x + 82, y + 76, x + 50, y + 22, x, y + 30), cloth);
        c.Flush();
        c.Add(Paint.Smooth(x - 58, y - 2, x - 46, y + 26, x, y + 34, x + 46, y + 26, x + 58, y - 2, x + 30, y + 10, x, y + 13, x - 30, y + 10), Paint.Light(cloth, 0.4f));
        c.Flush();
        c.Limb(Paint.Hex("E8333A"), 9, x - 46, y + 30, x, y + 39, x + 46, y + 30);
        c.Matter = Matter.Soft;
    }

    static void ChestBack(Canvas c)
    {
        c.Bevel = 12;
        c.Add(Paint.Poly(40, 132, 216, 132, 232, 62, 206, 40, 50, 40, 24, 62), Paint.Shadow(Wood, 0.35f));
        c.Flush();
        c.Bevel = 5;
        c.Add(Paint.Poly(64, 132, 80, 132, 74, 40, 56, 40), Gold);
        c.Add(Paint.Poly(176, 132, 192, 132, 200, 40, 182, 40), Gold);
        c.Flush();
        c.Bevel = 0;
        c.FillFlat(Paint.Poly(40, 118, 216, 118, 216, 142, 40, 142), Paint.Hex("3A1A10"));
    }

    static void ChestFront(Canvas c)
    {
        c.Bevel = 12;
        c.Add(Paint.RoundRect(26, 138, 204, 102, 14), Wood);
        c.Flush();
        c.Bevel = 0;
        foreach (var y in new[] { 176f, 208f }) c.Line(Paint.Shadow(Wood, 0.9f), 3f, 34, y, 222, y);
        c.Bevel = 5;
        c.Add(Paint.RoundRect(62, 140, 20, 98, 5), Gold);
        c.Add(Paint.RoundRect(174, 140, 20, 98, 5), Gold);
        c.Add(Paint.RoundRect(20, 132, 216, 18, 7), Gold);
        c.Flush();
        c.Add(Paint.RoundRect(106, 140, 44, 50, 10), Gold, Matter.Shiny);
        c.Flush();
        c.Bevel = 0;
        c.FillFlat(Paint.Ellipse(128, 160, 7, 7), Paint.Ink);
        c.FillFlat(Paint.Poly(124, 162, 132, 162, 134, 178, 122, 178), Paint.Ink);
    }

    // ---------- currency and small icons ----------

    static void HomeIcons()
    {
        using (var c = new Canvas(128, 128, 4.2f))
        {
            c.Bevel = 9;
            c.Add(Paint.Poly(76, 8, 24, 70, 56, 72, 42, 120, 106, 52, 72, 50, 92, 8), Paint.Hex("FFC81E"), Matter.Shiny);
            c.Flush();
            c.FillFlat(Paint.Poly(74, 16, 42, 56, 50, 57, 80, 16), Color.FromArgb(190, 255, 255, 255));
            c.Save(PU("ui_energy"));
        }
        using (var c = new Canvas(128, 128, 4.2f))
        {
            At(c, 64, 62, 1.12f, 0, () => GemShape(c));
            Twinkle(c, 100, 28, 13, GemPink);
            c.Save(PU("ui_gem"));
        }
        using (var c = new Canvas(128, 128, 4.2f))
        {
            At(c, 64, 64, 1.12f, 0, () => CoinFace(c));
            Twinkle(c, 100, 28, 13, Paint.Hex("FFE98A"));
            c.Save(PU("ui_gold"));
        }
        using (var c = new Canvas(128, 128, 4.2f))
        {
            c.Matter = Matter.Shiny;
            c.AddLimb(Steel, 14, 40, 62, 40, 36, 64, 17, 88, 36, 88, 62);
            c.Flush();
            c.Bevel = 10;
            c.Add(Paint.RoundRect(20, 54, 88, 66, 18), Gold);
            c.Flush();
            c.Bevel = 0;
            c.FillFlat(Paint.Ellipse(64, 80, 11, 11), Paint.Ink);
            c.FillFlat(Paint.Poly(59, 82, 69, 82, 73, 106, 55, 106), Paint.Ink);
            c.Save(PU("ui_lock"));
        }
        // Patrol income: a ship's wheel with a coin in front.
        using (var c = new Canvas(128, 128, 3.8f))
        {
            for (var i = 0; i < 8; i++)
            {
                var a = i * 45f + 22.5f;
                PointF p = Polar(58, 58, 10, a), q = Polar(58, 58, 47, a), r = Polar(58, 58, 51, a);
                c.AddLimb(Paint.Light(Wood, 0.2f), 6, p.X, p.Y, q.X, q.Y);
                c.AddLimb(Paint.Light(Wood, 0.2f), 9, q.X, q.Y, r.X, r.Y);
            }
            c.Flush();
            var ring = new GraphicsPath { FillMode = FillMode.Alternate };
            ring.AddEllipse(22, 22, 72, 72);
            ring.AddEllipse(37, 37, 42, 42);
            c.Add(ring, Wood);
            c.Flush();
            for (var i = 0; i < 8; i++) { var p = Polar(58, 58, 28.5f, i * 45f + 22.5f); c.Fill(Paint.Ellipse(p.X, p.Y, 3, 3), Gold); }
            c.Add(Paint.Ellipse(58, 58, 12, 12), Gold, Matter.Shiny);
            c.Flush();
            At(c, 95, 95, 0.56f, 0, () => CoinFace(c));
            c.Save(PU("ui_patrol"));
        }
        using (var c = new Canvas(200, 200, 5f))
        {
            c.Fit(1.68f, 0, 0);
            c.G.TranslateTransform(-4.5f, -8);
            Coffer(c);
            c.Save(PU("MainUI_ChatperBox_Unreach"));
        }
        using (var c = new Canvas(128, 128, 3.4f))
        {
            Coffer(c);
            c.Save(PU("ui_chest"));
        }
        // Rename pencil and settings gear: white, tinted in the UI.
        using (var c = new Canvas(128, 128, 0f))
        {
            c.FillFlat(Paint.Poly(86, 12, 116, 42, 46, 112, 16, 82), Color.White);
            c.FillFlat(Paint.Poly(16, 82, 46, 112, 10, 118), Color.White);
            c.G.CompositingMode = CompositingMode.SourceCopy;
            using (var cut = new Pen(Color.Transparent, 6f)) c.G.DrawLine(cut, 72, 26, 102, 56);
            c.G.CompositingMode = CompositingMode.SourceOver;
            c.Save(PU("ui_edit"));
        }
        foreach (var name in new[] { "ui_gear", "UICommon_ButtonIcon_All" })
            using (var c = new Canvas(128, 128, name == "ui_gear" ? 0f : 5f))
            {
                var gear = new GraphicsPath { FillMode = FillMode.Winding };
                gear.AddEllipse(24, 24, 80, 80);
                for (var i = 0; i < 8; i++)
                    using (var tooth = Paint.RoundRect(-11, -56, 22, 30, 5))
                    using (var m = new Matrix())
                    {
                        m.Translate(64, 64);
                        m.Rotate(i * 45f);
                        tooth.Transform(m);
                        gear.AddPath(tooth, false);
                    }
                c.AddFlat(gear, Color.White);
                c.Flush();
                if (name == "ui_gear")
                {
                    c.G.CompositingMode = CompositingMode.SourceCopy;
                    using (var hole = new SolidBrush(Color.Transparent)) c.G.FillEllipse(hole, 44, 44, 40, 40);
                    c.G.CompositingMode = CompositingMode.SourceOver;
                }
                else c.FillFlat(Paint.Ellipse(64, 64, 19, 19), Paint.Ink);
                c.Save(PU(name));
            }
        using (var c = new Canvas(72, 72, 4.4f))
        {
            c.Bevel = 5;
            c.Add(Paint.Poly(27, 8, 45, 8, 45, 27, 64, 27, 64, 45, 45, 45, 45, 64, 27, 64, 27, 45, 8, 45, 8, 27, 27, 27), Paint.Hex("5BE02E"), Matter.Shiny);
            c.Flush();
            c.Save(PU("MainUI_Currency_Add"));
        }
    }

    // Closed treasure chest (128 x 128).
    static void Coffer(Canvas c)
    {
        c.Bevel = 9;
        c.Add(Paint.RoundRect(14, 58, 100, 58, 10), Wood);
        c.Add(Paint.Smooth(12, 62, 16, 34, 34, 18, 64, 14, 94, 18, 112, 34, 116, 62, 64, 64), Paint.Light(Wood, 0.25f));
        c.Flush();
        c.Bevel = 4;
        c.Add(Paint.Poly(28, 62, 42, 62, 43, 17, 31, 21), Gold);
        c.Add(Paint.Poly(86, 62, 100, 62, 97, 21, 85, 17), Gold);
        c.Add(Paint.RoundRect(28, 62, 14, 54, 3), Gold);
        c.Add(Paint.RoundRect(86, 62, 14, 54, 3), Gold);
        c.Add(Paint.RoundRect(9, 55, 110, 13, 5), Gold);
        c.Flush();
        c.Add(Paint.RoundRect(49, 48, 30, 34, 8), Gold, Matter.Shiny);
        c.Flush();
        c.Bevel = 0;
        c.FillFlat(Paint.Ellipse(64, 61, 4.6f, 4.6f), Paint.Ink);
        c.FillFlat(Paint.Poly(61.4f, 62, 66.6f, 62, 68, 74, 60, 74), Paint.Ink);
        c.Shine(50, 27, 14, 5, 130);
        Twinkle(c, 105, 24, 12, Paint.Hex("FFE98A"));
    }

    // ---------- bottom tabs (256 x 256) ----------

    static void HomeTabs()
    {
        // Shop: a market stall with a striped awning.
        using (var c = new Canvas(256, 256, 7f))
        {
            c.Bevel = 12;
            c.Add(Paint.RoundRect(38, 100, 180, 132, 14), Wood);
            c.Flush();
            c.Bevel = 0;
            c.FillFlat(Paint.RoundRect(58, 118, 140, 62, 8), Paint.Hex("4A2036"));
            At(c, 96, 158, 0.52f, -8, () => GemShape(c));
            At(c, 156, 160, 0.50f, 0, () => CoinFace(c));
            c.Bevel = 8;
            c.Add(Paint.RoundRect(28, 172, 200, 24, 8), Paint.Light(Wood, 0.5f));
            c.Flush();
            for (var i = 0; i < 5; i++)
            {
                float x0 = 14 + i * 45.6f, t0 = 40 + i * 35.2f;
                c.Bevel = 12;
                c.Add(Paint.Smooth(t0, 26, t0 + 35.2f, 26, x0 + 45.6f, 92, x0 + 42, 114, x0 + 22.8f, 122, x0 + 3.6f, 114, x0, 92), i % 2 == 0 ? Paint.Hex("FF3D4A") : Paint.Hex("FFF6E4"));
            }
            c.Flush();
            c.Save(PU("ui_tab_shop"));
        }
        // Gear: a round shield over a cutlass.
        using (var c = new Canvas(256, 256, 7f))
        {
            At(c, 0, 0, 1f, 0, () => SwordShape(c, 22, 236, -45, 304, 46));
            c.Fit(0.84f, 128, 158);
            var shield = new GraphicsPath();
            shield.AddBezier(116, 62, 150, 86, 178, 88, 206, 86);
            shield.AddBezier(206, 86, 212, 160, 186, 212, 116, 240);
            shield.AddBezier(116, 240, 46, 212, 20, 160, 26, 86);
            shield.AddBezier(26, 86, 54, 88, 82, 86, 116, 62);
            shield.CloseFigure();
            c.Bevel = 14;
            c.Add(shield, Gold, Matter.Shiny);
            c.Flush();
            var inner = new GraphicsPath();
            inner.AddBezier(116, 86, 142, 104, 164, 106, 186, 105);
            inner.AddBezier(186, 105, 188, 158, 168, 196, 116, 218);
            inner.AddBezier(116, 218, 64, 196, 44, 158, 46, 105);
            inner.AddBezier(46, 105, 68, 106, 90, 104, 116, 86);
            inner.CloseFigure();
            c.Add(inner, Paint.Hex("1E86F0"), Matter.Shiny);
            c.FlushThin(0.6f);
            c.Bevel = 6;
            c.Add(Paint.Star(116, 154, 40, 18, 5, -90), Color.White);
            c.FlushThin(0.6f);
            c.Save(PU("ui_tab_gear"));
        }
        // Chapter: a treasure island with a flag.
        using (var c = new Canvas(256, 256, 7f))
        {
            c.Add(Paint.Smooth(10, 204, 40, 182, 128, 172, 216, 182, 246, 204, 212, 232, 128, 242, 44, 232), Paint.Hex("27C4F4"));
            c.Flush();
            c.Add(Paint.Smooth(34, 200, 62, 156, 128, 136, 194, 156, 222, 200, 176, 220, 128, 224, 80, 220), Paint.Hex("FFD98A"));
            c.Flush();
            c.Patch(Paint.Smooth(70, 160, 128, 140, 186, 160, 170, 178, 128, 184, 86, 178), Paint.Hex("5CD04A"));
            c.Limb(Paint.Hex("FFF1D6"), 12, 116, 168, 116, 28);
            c.Bevel = 12;
            c.Add(Paint.Smooth(122, 28, 160, 20, 190, 38, 232, 28, 222, 66, 232, 100, 190, 108, 160, 92, 122, 102), Paint.Hex("FF3348"));
            c.Flush();
            At(c, 172, 62, 2.0f, 0, () => Skull(c, 0, 0, 1f));
            c.Bevel = 0;
            c.Add(Paint.Ellipse(116, 24, 12, 12), Gold, Matter.Shiny);
            c.Flush();
            // X marks the spot
            c.Line(Paint.Hex("E8233A"), 11, 60, 190, 84, 208);
            c.Line(Paint.Hex("E8233A"), 11, 84, 190, 60, 208);
            c.Save(PU("ui_tab_chapter"));
        }
        // Enhance: a potion with an arrow pointing up.
        using (var c = new Canvas(256, 256, 7f))
        {
            c.Bevel = 8;
            c.Add(Paint.RoundRect(98, 14, 60, 34, 10), Paint.Hex("C98A4E"));
            c.Flush();
            c.Bevel = 0;
            c.Add(Paint.Smooth(100, 52, 98, 88, 46, 130, 34, 180, 62, 228, 128, 242, 194, 228, 222, 180, 210, 130, 158, 88, 156, 52), Paint.Hex("CFF3FF"), Matter.Shiny);
            c.Flush();
            c.Add(Paint.Smooth(56, 146, 92, 138, 128, 148, 164, 156, 202, 146, 210, 182, 186, 218, 128, 230, 70, 218, 46, 182), Paint.Hex("35DE4C"), Matter.Shiny);
            c.FlushThin(0.35f);
            c.Bevel = 7;
            c.Add(Paint.RoundRect(88, 40, 80, 20, 9), Gold, Matter.Shiny);
            c.Flush();
            c.Add(Paint.Poly(128, 100, 176, 152, 148, 152, 148, 206, 108, 206, 108, 152, 80, 152), Color.White);
            c.FlushThin(0.8f);
            c.Bevel = 0;
            c.Shine(70, 146, 9, 22, 230);
            Twinkle(c, 208, 76, 24, Paint.Hex("8CFF9A"));
            Twinkle(c, 42, 74, 16, Paint.Hex("8CFF9A"));
            c.Save(PU("ui_tab_enhance"));
        }
        // Challenge: a crowned skull over crossed cutlasses.
        using (var c = new Canvas(256, 256, 7f))
        {
            SwordShape(c, 20, 238, -45, 310, 44);
            At(c, 256, 0, 1f, 0, () => { c.G.ScaleTransform(-1, 1); SwordShape(c, 20, 238, -45, 310, 44); });
            c.Fit(0.8f, 128, 150);
            var bone = Paint.Hex("FFF3DC");
            c.Bevel = 16;
            c.Add(Paint.RoundRect(88, 166, 80, 58, 18), bone);
            c.Flush();
            c.Bevel = 0;
            c.Add(Paint.Smooth(46, 130, 56, 86, 128, 62, 200, 86, 210, 130, 188, 176, 128, 190, 68, 176), bone);
            c.Flush();
            foreach (var m in new[] { -1f, 1f })
            {
                c.FillFlat(Paint.Ellipse(128 + m * 36, 134, 25, 27), Paint.Ink);
                c.Glow(128 + m * 36, 140, 20, 20, Color.FromArgb(255, 255, 60, 40));
                c.FillFlat(Paint.Ellipse(128 + m * 36 - 6, 127, 6, 7), Color.White);
            }
            c.FillFlat(Paint.Poly(128, 156, 117, 176, 139, 176), Paint.Ink);
            foreach (var x in new[] { 108f, 128f, 148f }) c.Line(Paint.Ink, 6f, x, 200, x, 216);
            c.Bevel = 9;
            c.Add(Paint.Poly(70, 92, 58, 28, 96, 58, 128, 14, 160, 58, 198, 28, 186, 92, 128, 80), Gold, Matter.Shiny);
            c.Flush();
            c.Add(Paint.Ellipse(128, 62, 11, 12), Paint.Hex("FF2F7A"), Matter.Shiny);
            c.FlushThin(0.6f);
            c.Save(PU("ui_tab_challenge"));
        }
    }

    // ---------- shop packs (256 x 256) ----------

    static void ShopPack(string name, Action<Canvas> draw)
    {
        using (var c = new Canvas(256, 256, 4.6f))
        {
            c.Glow(128, 222, 124, 26, Color.FromArgb(120, 20, 10, 50));
            draw(c);
            c.Save(PU(name));
        }
    }

    static void HomeShop()
    {
        Action<Canvas, float, float, float, float> gem = (c, x, y, w, deg) => At(c, x, y, w / 104f, deg, () => GemShape(c));
        Action<Canvas, float, float, float> coin = (c, x, y, w) => At(c, x, y, w / 104f, 0, () => CoinFace(c));
        ShopPack("ui_shop_gems_1", c => { gem(c, 82, 164, 92, -14); gem(c, 178, 168, 86, 16); gem(c, 130, 176, 100, 0); Twinkle(c, 172, 112, 18, GemPink); });
        ShopPack("ui_shop_gems_2", c => { Heap(c, 128, 226, 2, 84, true); gem(c, 40, 206, 58, -20); Twinkle(c, 186, 92, 18, GemPink); });
        ShopPack("ui_shop_gems_3", c => { Heap(c, 128, 230, 3, 76, true); gem(c, 30, 212, 52, -16); gem(c, 228, 212, 52, 18); Twinkle(c, 182, 66, 20, GemPink); });
        ShopPack("ui_shop_gems_4", c =>
        {
            SackBack(c, 128, 96);
            Heap(c, 128, 114, 2, 52, true);
            SackFront(c, 128, 96, Paint.Hex("D89A4E"));
            gem(c, 44, 212, 58, -14); gem(c, 212, 212, 58, 14); gem(c, 172, 226, 44, 0);
            Twinkle(c, 190, 48, 18, GemPink);
        });
        ShopPack("ui_shop_gems_5", c =>
        {
            Heap(c, 128, 124, 2, 72, true);
            c.Bevel = 14;
            c.Add(Paint.Poly(40, 108, 216, 108, 200, 236, 56, 236), Wood);
            c.Flush();
            c.Bevel = 0;
            foreach (var x in new[] { -52f, -18f, 18f, 52f }) c.Line(Paint.Shadow(Wood, 0.9f), 3.5f, 128 + x * 1.1f, 116, 128 + x * 0.92f, 230);
            c.Limb(Paint.Hex("9FB0D8"), 13, 46, 134, 128, 146, 210, 134);
            c.Limb(Paint.Hex("9FB0D8"), 13, 56, 200, 128, 212, 200, 200);
            gem(c, 34, 212, 60, -14); gem(c, 222, 212, 60, 14);
            Twinkle(c, 196, 38, 20, GemPink);
        });
        ShopPack("ui_shop_gems_6", c =>
        {
            ChestBack(c);
            Heap(c, 128, 156, 3, 62, true);
            ChestFront(c);
            gem(c, 30, 218, 58, -16); gem(c, 226, 218, 58, 16); gem(c, 192, 232, 42, 0);
            Twinkle(c, 194, 40, 22, GemPink); Twinkle(c, 52, 60, 16, GemPink);
        });
        ShopPack("ui_shop_gold_1", c => { Stack(c, 70, 204, 4, 88); Stack(c, 188, 206, 3, 88); Stack(c, 130, 212, 6, 92); coin(c, 74, 206, 70); coin(c, 186, 212, 62); Twinkle(c, 168, 96, 18, Gold); });
        ShopPack("ui_shop_gold_2", c =>
        {
            SackBack(c, 128, 92);
            Heap(c, 128, 104, 2, 54, false);
            coin(c, 128, 58, 54);
            SackFront(c, 128, 92, Paint.Hex("B8733A"));
            coin(c, 46, 206, 66); coin(c, 210, 208, 62); Stack(c, 168, 230, 2, 54);
            Twinkle(c, 186, 40, 18, Gold);
        });
        ShopPack("ui_shop_gold_3", c =>
        {
            ChestBack(c);
            Heap(c, 128, 154, 3, 68, false);
            coin(c, 108, 84, 56); coin(c, 156, 92, 48);
            ChestFront(c);
            Stack(c, 34, 232, 4, 54); coin(c, 216, 214, 62);
            Twinkle(c, 194, 44, 22, Gold); Twinkle(c, 52, 62, 16, Gold);
        });
    }

    // ---------- 9-slice boxes ----------

    // Buttons with their own colors: tabs, side button, play button. The bottom lip is part of the border.
    static void HomeButtons()
    {
        using (var c = new Canvas(180, 180, 0f))
        {
            GlossyPanel(c, 2, 2, 176, 176, 40, 18, Paint.Hex("FFF08A"), Paint.Hex("FFA70F"), Paint.Hex("D8590A"), Paint.Hex("4A1430"));
            c.Save(PU("UICommon_Button_Yellow"));
        }
        using (var c = new Canvas(144, 150, 0f))
        {
            GlossyPanel(c, 2, 2, 140, 146, 30, 8, Paint.Hex("4A63D8"), Paint.Hex("2C3FA8"), Paint.Hex("1C2876"), Paint.Hex("141440"));
            c.Save(PU("UICommon_Button_Gray2"));
        }
        using (var c = new Canvas(144, 150, 0f))
        {
            GlossyPanel(c, 2, 2, 140, 146, 30, 8, Paint.Hex("FFE97A"), Paint.Hex("FFA41A"), Paint.Hex("D8620A"), Paint.Hex("4A1430"));
            c.Save(PU("UICommon_Button_Yellow3"));
        }
        using (var c = new Canvas(134, 132, 0f))
        {
            GlossyPanel(c, 2, 2, 130, 128, 34, 10, Paint.Hex("5FB4FF"), Paint.Hex("2468E8"), Paint.Hex("1840A0"), Paint.Hex("141440"));
            c.Save(PU("UICommon_SideButton_BG2"));
        }
        // ui_card: gray-white glossy box, tinted by the UI (the tint can only darken, so the face is not pure white).
        using (var c = new Canvas(140, 140, 0f))
        {
            c.FillFlat(Paint.RoundRect(0, 0, 140, 140, 32), Paint.Hex("2A1C48"));
            c.FillFlat(Paint.RoundRect(5, 5, 130, 130, 28), Paint.Hex("8E86AC"));
            c.Gradient(Paint.RoundRect(5, 5, 130, 121, 28), Color.White, Color.White, 90f);
            c.Gradient(Paint.RoundRect(9, 9, 122, 114, 24), Paint.Hex("F8F6FC"), Paint.Hex("DAD6E8"), 90f);
            c.Save(PU("ui_card"));
        }
    }

    // ---------- page backgrounds (720 x 1560) ----------

    const int PageW = 720, PageH = 1560;

    static void SavePage(Canvas c, string name)
    {
        var path = PB(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        c.G.Flush(FlushIntention.Sync);
        using (var rgb = new Bitmap(PageW, PageH, PixelFormat.Format24bppRgb))
        {
            using (var o = Graphics.FromImage(rgb)) o.DrawImageUnscaled(c.Bitmap, 0, 0);
            rgb.Save(path, ImageFormat.Png);
        }
    }

    static void PageBackgrounds()
    {
        // Chapter page: a bright bay. The top bar, the chapter card and the tabs cover parts of it.
        using (var c = new Canvas(PageW, PageH, 3f))
        {
            const float horizon = 960f, shore = 1090f;
            c.Gradient(Paint.Poly(0, 0, PageW, 0, PageW, horizon + 1, 0, horizon + 1), Paint.Hex("1466E0"), Paint.Hex("A8F0FF"), 90f);
            Rays(c, 360, 640, 1150, 20, Color.FromArgb(110, 255, 255, 255));
            c.Glow(360, 640, 560, 560, Color.FromArgb(170, 255, 255, 235));
            SoftCloud(c, 110, 330, 0.9f, Color.White, Paint.Hex("A8D8FF"));
            SoftCloud(c, 640, 250, 0.8f, Color.White, Paint.Hex("A8D8FF"));
            SoftCloud(c, 20, 700, 0.8f, Color.White, Paint.Hex("BFE8FF"));
            SoftCloud(c, 700, 620, 0.9f, Color.White, Paint.Hex("BFE8FF"));
            SoftCloud(c, 640, 890, 0.6f, Color.White, Paint.Hex("CFF2FF"));
            Isle(c, 90, horizon, 190, 110, Paint.Hex("2FB48A"));
            Isle(c, 660, horizon, 150, 80, Paint.Hex("4CC49A"));
            SandPlane(c, PageW, shore - 20, PageH);
            Sea(c, PageW, horizon, shore, 11, 0.8f);
            var g = c.G;
            Place(g, Capture(2.2f, Palm), 34, 1270, 0.94f, true);
            Place(g, Capture(2.1f, Palm), 700, 1250, 0.94f, false);
            Place(g, Capture(0.9f, BeachGrass), 96, 1300, 0.86f, false);
            Place(g, Capture(1.0f, Rock), 640, 1310, 0.84f, false);
            Place(g, Capture(1.0f, Barrel), 606, 1420, 0.86f, false);
            Place(g, Capture(1.1f, SandCastle), 100, 1430, 0.86f, false);
            SavePage(c, "ui_bg_chapter");
        }
        // The other pages: the deep sea, calm, so lists and texts stay readable.
        using (var c = new Canvas(PageW, PageH, 3f))
        {
            c.Gradient(Paint.Poly(0, 0, PageW, 0, PageW, PageH, 0, PageH), Paint.Hex("2C86E8"), Paint.Hex("16206E"), 90f);
            Rays(c, 360, -160, 1500, 26, Color.FromArgb(80, 170, 240, 255));
            c.Glow(360, 470, 460, 460, Color.FromArgb(110, 130, 225, 255));
            var rnd = new Random(5);
            for (var i = 0; i < 46; i++)
            {
                float x = (float)rnd.NextDouble() * PageW, y = (float)rnd.NextDouble() * PageH, r = 4 + (float)Math.Pow(rnd.NextDouble(), 3) * 26;
                using (var pen = new Pen(Color.FromArgb(70, 200, 245, 255), 2.5f)) c.G.DrawEllipse(pen, x - r, y - r, r * 2, r * 2);
                c.FillFlat(Paint.Ellipse(x, y, r, r), Color.FromArgb(24, 200, 245, 255));
                c.FillFlat(Paint.Ellipse(x - r * 0.35f, y - r * 0.4f, r * 0.22f, r * 0.22f), Color.FromArgb(150, 255, 255, 255));
            }
            // Reef silhouettes at the bottom
            for (var layer = 0; layer < 2; layer++)
            {
                var col = layer == 0 ? Paint.Hex("1D3590") : Paint.Hex("141C60");
                for (var i = 0; i < 9; i++)
                {
                    float x = i * 90 + layer * 40, h = 120 + (float)rnd.NextDouble() * 130 - layer * 50;
                    c.FillFlat(Paint.Smooth(x - 80, PageH + 30, x - 44, PageH - h * 0.55f, x, PageH - h, x + 46, PageH - h * 0.5f, x + 84, PageH + 30), col);
                }
            }
            SavePage(c, "ui_bg_page");
        }
    }
}
