// UI pictures: equipment, talents, popup buttons, tutorial hand; the patrol banner, the loading screen and the damage
// number font (see ArtGen.cs for the job list, ArtCanvas.cs for the canvas).
// Written for the C# 5 compiler that ships with Windows (csc.exe), so no newer syntax here.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static partial class ArtGen
{
    static readonly Color Gold = Color.FromArgb(255, 255, 192, 40);
    static readonly Color Steel = Color.FromArgb(255, 206, 222, 246);

    // Straight sword from the pommel at (x, y), pointing along `deg` (0 = right, -90 = up).
    static void SwordShape(Canvas c, float x, float y, float deg, float len, float w)
    {
        var saved = c.G.Save();
        c.G.TranslateTransform(x, y);
        c.G.RotateTransform(deg);
        float hilt = len * 0.24f;
        c.Add(Paint.Poly(hilt, -w * 0.5f, len * 0.86f, -w * 0.5f, len, 0, len * 0.86f, w * 0.5f, hilt, w * 0.5f), Steel, Matter.Shiny);
        c.Flush();
        c.Fill(Paint.Poly(hilt, 0, len * 0.97f, 0, len * 0.86f, w * 0.5f, hilt, w * 0.5f), Paint.Hex("9FB6DE"));
        c.Line(Color.White, w * 0.10f, hilt + w * 0.3f, -w * 0.24f, len * 0.82f, -w * 0.24f);
        c.Add(Paint.RoundRect(0, -w * 0.24f, hilt, w * 0.48f, w * 0.2f), Paint.Hex("A8532A"));
        c.Add(Paint.Ellipse(0, 0, w * 0.40f, w * 0.40f), Gold, Matter.Shiny);
        c.Add(Paint.RoundRect(hilt - w * 0.18f, -w * 1.05f, w * 0.42f, w * 2.1f, w * 0.2f), Gold, Matter.Shiny);
        c.Flush();
        c.Add(Paint.Ellipse(hilt + w * 0.03f, 0, w * 0.17f, w * 0.17f), Paint.Hex("FF3B52"), Matter.Shiny);
        c.FlushThin(0.5f);
        c.G.Restore(saved);
    }

    // ---------- Equipment (256) ----------
    static void UiEquipIcons()
    {
        const float line = 5.5f;
        // Cutlass
        using (var c = new Canvas(256, 256, line))
        {
            var blade = new GraphicsPath();
            blade.AddBezier(82, 150, 118, 96, 168, 66, 226, 18);
            blade.AddBezier(226, 18, 232, 84, 178, 158, 112, 184);
            blade.CloseFigure();
            c.Add(blade, Steel, Matter.Shiny);
            c.Flush();
            var edge = new GraphicsPath();
            edge.AddBezier(98, 168, 150, 128, 200, 84, 224, 30);
            edge.AddBezier(224, 30, 224, 90, 172, 154, 110, 180);
            edge.CloseFigure();
            c.Fill(edge, Paint.Hex("9FB6DE"));
            c.Line(Color.White, 5f, 98, 146, 140, 104, 196, 58);
            c.Limb(Paint.Hex("A8532A"), 24, 82, 176, 44, 214);
            for (var i = 0; i < 3; i++) c.Line(Paint.Hex("6E2F18"), 4f, 74 - i * 12, 172 + i * 12, 86 - i * 12, 186 + i * 12);
            var guard = new GraphicsPath();
            guard.AddBezier(62, 128, 104, 128, 132, 160, 130, 200);
            guard.AddBezier(130, 200, 112, 230, 66, 238, 40, 222);
            using (var pen = new Pen(Color.Black, 15f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) guard.Widen(pen);
            c.Add(guard, Gold, Matter.Shiny);
            c.Add(Paint.Ellipse(36, 222, 17, 17), Gold, Matter.Shiny);
            c.Flush();
            c.Add(Paint.Ellipse(36, 222, 7, 7), Paint.Hex("FF3B52"), Matter.Shiny);
            c.FlushThin(0.5f);
            c.Save(PU("ui_equip_weapon"));
        }
        // Captain's hat
        using (var c = new Canvas(256, 256, line))
        {
            var cloth = Paint.Hex("3D4CC8");
            c.Add(Paint.Spike(168, 72, 192, 96, 244, 26, 0.35f), Paint.Hex("FF4A55"));
            c.Add(Paint.Spike(160, 80, 184, 104, 206, 14, -0.2f), Paint.Hex("FF7A4A"));
            c.Flush();
            c.Add(Paint.Smooth(56, 158, 66, 84, 128, 50, 190, 84, 200, 158, 128, 176), cloth);
            c.Flush();
            c.Add(Paint.Smooth(12, 146, 54, 122, 128, 134, 202, 122, 244, 146, 226, 196, 128, 216, 30, 196), Paint.Hex("4C5FE6"));
            c.Flush();
            c.Line(Gold, 9f, 22, 154, 66, 138, 128, 148, 190, 138, 234, 154);
            Skull(c, 128, 176, 1.9f);
            c.Save(PU("ui_equip_helmet"));
        }
        // Captain's coat
        using (var c = new Canvas(256, 256, line))
        {
            var coat = Paint.Hex("E2343F");
            foreach (var m in new[] { -1f, 1f })
            {
                c.Add(Paint.Smooth(128 + m * 44, 48, 128 + m * 84, 66, 128 + m * 108, 146, 128 + m * 86, 162, 128 + m * 62, 110), coat);
                c.Add(Paint.RoundRect(128 + m * 96 - 21, 138, 42, 30, 11), Gold, Matter.Shiny);
            }
            c.Flush();
            c.Add(Paint.Smooth(76, 44, 128, 36, 180, 44, 190, 130, 206, 226, 160, 236, 128, 222, 96, 236, 50, 226, 66, 130), coat);
            c.Flush();
            c.Patch(Paint.Poly(100, 42, 156, 42, 150, 150, 128, 176, 106, 150), Paint.Hex("FFF1DC"));
            c.Add(Paint.Poly(84, 40, 104, 38, 126, 118, 98, 104), Gold, Matter.Shiny);
            c.Add(Paint.Poly(172, 40, 152, 38, 130, 118, 158, 104), Gold, Matter.Shiny);
            c.Flush();
            c.Add(Paint.RoundRect(62, 148, 132, 24, 8), Paint.Hex("5A3A78"));
            c.Add(Paint.RoundRect(110, 142, 36, 36, 8), Gold, Matter.Shiny);
            c.Flush();
            c.FillFlat(Paint.RoundRect(119, 151, 18, 18, 4), Paint.Hex("5A3A78"));
            c.Save(PU("ui_equip_armor"));
        }
        // Gauntlet
        using (var c = new Canvas(256, 256, line))
        {
            var leather = Paint.Hex("D9813A");
            for (var i = 0; i < 4; i++) c.Add(Paint.RoundRect(78 + i * 31, 28 + (i == 0 ? 18 : i == 3 ? 24 : i == 1 ? 0 : 4), 31, 100, 15.5f), leather);
            c.Flush();
            c.Add(Paint.Smooth(30, 118, 48, 100, 74, 116, 96, 146, 84, 176, 60, 168), leather);
            c.Add(Paint.RoundRect(70, 100, 136, 100, 36), leather);
            c.Flush();
            c.Add(Paint.Smooth(96, 122, 138, 112, 180, 122, 174, 166, 138, 182, 102, 166), Steel, Matter.Shiny);
            c.Flush();
            c.Add(Paint.Star(138, 146, 21, 9.5f, 5, -90), Gold, Matter.Shiny);
            c.FlushThin(0.6f);
            c.Add(Paint.Poly(66, 186, 210, 186, 220, 236, 56, 236), Paint.Hex("3FA9F5"));
            c.Add(Paint.RoundRect(58, 180, 160, 20, 9), Gold, Matter.Shiny);
            c.Flush();
            c.Save(PU("ui_equip_gloves"));
        }
        // Winged boot
        using (var c = new Canvas(256, 256, line))
        {
            var brown = Paint.Hex("B9602C");
            for (var i = 0; i < 3; i++) c.Add(Paint.Spike(88, 96 + i * 22, 90, 124 + i * 20, 10 + i * 14, 62 + i * 34, 0.15f), Color.White);
            c.Flush();
            c.Add(Paint.Smooth(74, 44, 160, 44, 160, 140, 212, 162, 236, 206, 150, 216, 74, 214, 70, 140), brown);
            c.Flush();
            c.Add(Paint.RoundRect(64, 204, 178, 28, 12), Paint.Hex("5A3A58"));
            c.Add(Paint.RoundRect(60, 26, 112, 44, 18), Paint.Hex("FFE1B0"), Matter.Cloth);
            c.Flush();
            c.Add(Paint.RoundRect(66, 128, 104, 24, 9), Paint.Hex("7A3A24"));
            c.Add(Paint.RoundRect(104, 120, 40, 40, 9), Gold, Matter.Shiny);
            c.Flush();
            c.FillFlat(Paint.RoundRect(114, 130, 20, 20, 4), Paint.Hex("7A3A24"));
            c.Save(PU("ui_equip_boots"));
        }
        // Amulet
        using (var c = new Canvas(256, 256, line))
        {
            for (var i = 0; i <= 14; i++)
            {
                var t = i / 14f;
                float x = 38 + t * 180, y = 28 + (float)Math.Sin(t * Math.PI) * 96;
                c.Add(Paint.Ellipse(x, y, 10.5f, 10.5f), i % 2 == 0 ? Gold : Paint.Hex("FFF1DC"), Matter.Shiny);
            }
            c.Flush();
            c.Glow(128, 176, 80, 74, Color.FromArgb(130, 80, 235, 255));
            c.Add(Paint.Star(128, 174, 72, 54, 8, -90), Gold, Matter.Shiny);
            c.Flush();
            c.Add(Paint.Ellipse(128, 174, 39, 39), Paint.Hex("18B9F0"), Matter.Shiny);
            c.FlushThin(0.7f);
            c.Glow(128, 192, 30, 20, Color.FromArgb(220, 150, 255, 255));
            c.Shine(114, 156, 14, 9, 235);
            c.Save(PU("ui_equip_necklace"));
        }
    }

    static GraphicsPath HeartPath(float cx, float cy, float s)
    {
        return Paint.Poly(cx, cy + 52 * s, cx - 38 * s, cy + 18 * s, cx - 52 * s, cy - 8 * s, cx - 50 * s, cy - 30 * s, cx - 34 * s, cy - 46 * s, cx - 17 * s, cy - 46 * s,
            cx, cy - 28 * s, cx + 17 * s, cy - 46 * s, cx + 34 * s, cy - 46 * s, cx + 50 * s, cy - 30 * s, cx + 52 * s, cy - 8 * s, cx + 38 * s, cy + 18 * s);
    }

    // ---------- Talents (128) ----------
    static void UiTalentIcons()
    {
        using (var c = new Canvas(128, 128, 3.2f))
        {
            SwordShape(c, 22, 106, -45, 122, 24);
            Twinkle(c, 96, 22, 12, Paint.Hex("7FD8FF"));
            c.Save(PU("ui_talent_atk"));
        }
        using (var c = new Canvas(128, 128, 3.2f))
        {
            c.Add(HeartPath(64, 64, 1.12f), Paint.Hex("FF2F4E"), Matter.Shiny);
            c.Flush();
            c.Bevel = 4;
            c.Add(Paint.Poly(55, 34, 73, 34, 73, 50, 89, 50, 89, 68, 73, 68, 73, 84, 55, 84, 55, 68, 39, 68, 39, 50, 55, 50), Color.White);
            c.FlushThin(0.6f);
            c.Shine(32, 34, 10, 7, 230);
            c.Save(PU("ui_talent_hp"));
        }
        using (var c = new Canvas(128, 128, 3.2f))
        {
            Func<float, GraphicsPath> shield = s =>
            {
                var p = new GraphicsPath();
                p.AddBezier(64, 64 - 56 * s, 64 + 18 * s, 64 - 44 * s, 64 + 34 * s, 64 - 42 * s, 64 + 50 * s, 64 - 42 * s);
                p.AddBezier(64 + 50 * s, 64 - 42 * s, 64 + 56 * s, 64 + 14 * s, 64 + 34 * s, 64 + 44 * s, 64, 64 + 58 * s);
                p.AddBezier(64, 64 + 58 * s, 64 - 34 * s, 64 + 44 * s, 64 - 56 * s, 64 + 14 * s, 64 - 50 * s, 64 - 42 * s);
                p.AddBezier(64 - 50 * s, 64 - 42 * s, 64 - 34 * s, 64 - 42 * s, 64 - 18 * s, 64 - 44 * s, 64, 64 - 56 * s);
                p.CloseFigure();
                return p;
            };
            c.Bevel = 8;
            c.Add(shield(1f), Gold, Matter.Shiny);
            c.Flush();
            c.Bevel = 0;
            c.Add(shield(0.74f), Paint.Hex("1E7BFF"), Matter.Shiny);
            c.FlushThin(0.7f);
            c.Add(Paint.Star(64, 62, 25, 11.5f, 5, -90), Color.White, Matter.Shiny);
            c.FlushThin(0.7f);
            c.Save(PU("ui_talent_def"));
        }
        using (var c = new Canvas(128, 128, 3.2f))
        {
            // Drumstick with rising green sparkles
            c.Limb(Paint.Hex("FFF3DC"), 13, 74, 74, 104, 104);
            c.Add(Paint.Ellipse(110, 100, 10, 10), Paint.Hex("FFF3DC"));
            c.Add(Paint.Ellipse(100, 111, 10, 10), Paint.Hex("FFF3DC"));
            c.Flush();
            c.Add(Paint.Smooth(12, 44, 30, 14, 66, 14, 88, 44, 90, 82, 82, 90, 44, 88, 16, 70), Paint.Hex("E8782A"), Matter.Shiny);
            c.Flush();
            c.Line(Paint.Hex("FFB45A"), 5f, 34, 62, 46, 72);
            c.Line(Paint.Hex("FFB45A"), 5f, 50, 54, 62, 64);
            foreach (var p in new[] { new[] { 104f, 30f, 10f }, new[] { 116f, 60f, 7f }, new[] { 24f, 106f, 8f } })
            {
                float x = p[0], y = p[1], r = p[2], t = r * 0.36f;
                c.Glow(x, y, r * 1.8f, r * 1.8f, Color.FromArgb(190, 80, 255, 110));
                c.Add(Paint.Poly(x - t, y - r, x + t, y - r, x + t, y - t, x + r, y - t, x + r, y + t, x + t, y + t, x + t, y + r, x - t, y + r, x - t, y + t, x - r, y + t, x - r, y - t, x - t, y - t), Paint.Hex("35E05A"));
                c.FlushThin(0.7f);
            }
            c.Save(PU("ui_talent_regen"));
        }
        using (var c = new Canvas(128, 128, 3.2f))
        {
            c.Glow(64, 64, 64, 64, Color.FromArgb(200, 255, 200, 30));
            c.Add(Burst(64, 64, 58, 32, 10, -90, 4), Paint.Hex("FF8A12"));
            c.Flush();
            c.Add(Burst(64, 64, 44, 24, 10, -90, 4), Paint.Hex("FFD22E"), Matter.Shiny);
            c.FlushThin(0.4f);
            c.Glow(64, 64, 26, 26, Color.FromArgb(255, 255, 255, 240));
            c.FillFlat(Paint.Star(64, 64, 30, 6, 4, -90), Color.White);
            c.Save(PU("ui_talent_crit"));
        }
        using (var c = new Canvas(128, 128, 3.2f))
        {
            c.Glow(64, 64, 64, 64, Color.FromArgb(190, 255, 60, 20));
            c.Add(Burst(64, 64, 58, 36, 11, -90, 9), Paint.Hex("F5262E"));
            c.Flush();
            c.Add(Burst(64, 64, 42, 27, 11, -90, 9), Paint.Hex("FF9A1E"));
            c.FlushThin(0.4f);
            SwordShape(c, 24, 104, -45, 112, 20);
            c.Save(PU("ui_talent_critdmg"));
        }
    }

    static void UiSkullIcon()
    {
        using (var c = new Canvas(128, 128, 3.4f))
        {
            var bone = Paint.Hex("FFF3DC");
            c.Bevel = 12;
            c.Add(Paint.RoundRect(36, 74, 56, 42, 12), bone);
            c.Flush();
            c.Bevel = 0;
            c.Add(Paint.Smooth(12, 54, 24, 22, 64, 8, 104, 22, 116, 54, 100, 86, 64, 92, 28, 86), bone);
            c.Flush();
            foreach (var m in new[] { -1f, 1f })
            {
                c.FillFlat(Paint.Poly(64 + m * 7, 54, 64 + m * 36, 41, 64 + m * 41, 59, 64 + m * 31, 74, 64 + m * 12, 70), Paint.Ink);
            }
            c.FillFlat(Paint.Poly(64, 72, 57, 85, 71, 85), Paint.Ink);
            foreach (var x in new[] { 50f, 64f, 78f }) c.Line(Paint.Ink, 3.6f, x, 98, x, 111);
            c.Save(PU("ui_skull"));
        }
    }

    // Account experience: a green medal with a star.
    static void UiExpIcon()
    {
        using (var c = new Canvas(128, 128, 3.2f))
        {
            c.Bevel = 9;
            c.Add(Paint.Ellipse(64, 64, 57, 57), Gold, Matter.Shiny);
            c.Flush();
            c.Bevel = 0;
            c.Add(Paint.Ellipse(64, 64, 44, 44), Paint.Hex("12B457"), Matter.Shiny);
            c.FlushThin(0.7f);
            c.Add(Paint.Star(64, 66, 36, 16.5f, 5, -90), Paint.Hex("D6FF4A"), Matter.Shiny);
            c.FlushThin(0.9f);
            c.Save(PU("ui_exp"));
        }
    }

    // ---------- Patrol popup pieces: exact sizes, the prefab depends on them ----------

    static void GlossyPanel(Canvas c, float x, float y, float w, float h, float r, float depth, Color light, Color main, Color under, Color ink)
    {
        c.FillFlat(Paint.RoundRect(x, y, w, h, r), ink);
        if (Canvas.Flat)
        {
            // Flat: a dark lower edge, one face color, a hard light line along the top
            float fw = w - 8, fh = h - 8 - depth;
            var face = Paint.Mix(main, light, 0.18f);
            c.FillFlat(Paint.RoundRect(x + 4, y + 4 + depth, fw, fh, r - 4), under);
            c.FillFlat(Paint.RoundRect(x + 4, y + 4, fw, fh, r - 4), Paint.Mix(face, Color.White, 0.32f));
            c.FillFlat(Paint.RoundRect(x + 4, y + 8, fw, fh - 4, r - 4), face);
            return;
        }
        c.Gradient(Paint.RoundRect(x + 4, y + 4 + depth, w - 8, h - 8 - depth, r - 4), under, Paint.Shadow(under, 0.6f), 90f);
        c.Gradient(Paint.RoundRect(x + 4, y + 4, w - 8, h - 8 - depth, r - 4), light, main, 90f);
        var saved = c.G.Save();
        using (var clip = Paint.RoundRect(x + 4, y + 4, w - 8, h - 8 - depth, r - 4)) c.G.SetClip(clip, CombineMode.Intersect);
        // Curved gloss on the upper half, light rim, reflected light at the bottom
        c.Gradient(Paint.Ellipse(x + w / 2, y + 2, w * 0.62f, (h - depth) * 0.46f), Color.FromArgb(170, 255, 255, 255), Color.FromArgb(40, 255, 255, 255), 90f);
        using (var pen = new Pen(Color.FromArgb(150, 255, 255, 255), 4f))
        using (var rim = Paint.RoundRect(x + 6, y + 6, w - 12, h - 12 - depth, r - 6)) c.G.DrawPath(pen, rim);
        c.G.Restore(saved);
    }

    static void PopupButton(string name, string light, string main, string baseHex, string ink)
    {
        using (var c = new Canvas(360, 130, 0f))
        {
            GlossyPanel(c, 2, 1, 356, 127, 28, 14, Paint.Hex(light), Paint.Hex(main), Paint.Hex(baseHex), Paint.Hex(ink));
            c.Save(PU(name));
        }
    }

    static void CloseButton()
    {
        using (var c = new Canvas(120, 120, 3.4f))
        {
            GlossyPanel(c, 3, 1, 114, 117, 28, 10, Paint.Hex("FF9A8A"), Paint.Hex("F5303E"), Paint.Hex("A8142E"), Paint.Hex("4A0A24"));
            c.Bevel = 5;
            c.Add(Paint.Poly(36, 42, 46, 32, 60, 46, 74, 32, 84, 42, 70, 56, 84, 70, 74, 80, 60, 66, 46, 80, 36, 70, 50, 56), Color.White);
            c.Flush();
            c.Save(PU("ui_close"));
        }
    }

    // Pause menu buttons (white pictures with an ink outline) and the check of the fusion recipes.
    static void UiPauseIcons()
    {
        using (var c = new Canvas(128, 128, 5f))
        {
            c.AddFlat(Paint.Poly(64, 12, 118, 62, 104, 62, 104, 114, 24, 114, 24, 62, 10, 62), Color.White);
            c.Flush();
            c.FillFlat(Paint.RoundRect(51, 74, 26, 41, 6), Paint.Ink);
            c.Save(PU("ui_home"));
        }
        using (var c = new Canvas(128, 128, 5f))
        {
            c.AddFlat(Paint.RoundRect(14, 66, 28, 48, 6), Color.White);
            c.AddFlat(Paint.RoundRect(50, 16, 28, 98, 6), Color.White);
            c.AddFlat(Paint.RoundRect(86, 44, 28, 70, 6), Color.White);
            c.Flush();
            c.Save(PU("ui_chart"));
        }
        using (var c = new Canvas(128, 128, 5f))
        {
            c.AddFlat(Paint.Poly(12, 46, 34, 46, 64, 18, 64, 110, 34, 82, 12, 82), Color.White);
            c.Flush();
            using (var ink = new Pen(Paint.Ink, 20f))
            using (var white = new Pen(Color.White, 10f))
            {
                ink.StartCap = ink.EndCap = white.StartCap = white.EndCap = LineCap.Round;
                foreach (var r in new[] { 20f, 42f })
                {
                    c.G.DrawArc(ink, 66 - r, 64 - r, r * 2, r * 2, -48, 96);
                    c.G.DrawArc(white, 66 - r, 64 - r, r * 2, r * 2, -48, 96);
                }
            }
            c.Save(PU("ui_sound"));
        }
        // Green check: a fusion ingredient that is ready (level-up cards).
        using (var c = new Canvas(96, 96, 0f))
        {
            var points = new[] { new PointF(26, 50), new PointF(42, 66), new PointF(71, 31) };
            foreach (var layer in new[] { new { W = 34f, C = Paint.Ink }, new { W = 27f, C = Color.White }, new { W = 18f, C = Paint.Hex("22C948") } })
                using (var pen = new Pen(layer.C, layer.W))
                {
                    pen.StartCap = pen.EndCap = LineCap.Square;
                    pen.LineJoin = LineJoin.Miter;
                    c.G.DrawLines(pen, points);
                }
            c.Save(PU("ui_check"));
        }
    }

    static void TitleTab()
    {
        using (var c = new Canvas(620, 124, 0f))
        {
            c.FillFlat(Paint.Poly(4, 2, 616, 2, 602, 48, 616, 94, 332, 94, 310, 120, 288, 94, 4, 94, 18, 48), Paint.Hex("0E2A6E"));
            using (var body = Paint.Poly(14, 8, 606, 8, 594, 48, 606, 88, 329, 88, 310, 111, 291, 88, 14, 88, 26, 48))
            {
                c.Gradient(body, Paint.Hex("5CC8FF"), Paint.Hex("1660E8"), 90f);
                var saved = c.G.Save();
                c.G.SetClip(body, CombineMode.Intersect);
                c.Gradient(Paint.Ellipse(310, 0, 420, 44), Color.FromArgb(170, 255, 255, 255), Color.FromArgb(30, 255, 255, 255), 90f);
                using (var pen = new Pen(Color.FromArgb(255, 255, 206, 70), 5f)) c.G.DrawPath(pen, body);
                c.G.Restore(saved);
            }
            c.Save(PU("ui_title_tab"));
        }
    }

    static void Stopwatch()
    {
        using (var c = new Canvas(64, 64, 2.6f))
        {
            c.Add(Paint.RoundRect(26, 3, 12, 10, 3), Gold, Matter.Shiny);
            c.Add(Paint.RoundRect(48, 11, 8, 8, 3), Gold, Matter.Shiny);
            c.Flush();
            c.Bevel = 5;
            c.Add(Paint.Ellipse(32, 36, 25, 25), Paint.Hex("1E86FF"), Matter.Shiny);
            c.Flush();
            c.FillFlat(Paint.Ellipse(32, 36, 18.6f, 18.6f), Paint.Ink);
            c.Gradient(Paint.Ellipse(32, 36, 17.2f, 17.2f), Color.White, Paint.Hex("CFE4FF"), 90f);
            c.FillFlat(Paint.Pie(32, 36, 14, -90, 110), Paint.Hex("FFC83A"));
            c.Line(Paint.Ink, 3.6f, 32, 36, 32, 24);
            c.Line(Paint.Ink, 3.6f, 32, 36, 40, 39);
            c.FillFlat(Paint.Ellipse(32, 36, 3, 3), Paint.Hex("F5303E"));
            c.Save(PU("ui_clock"));
        }
    }

    // White to grey, so the UI can tint it per reward kind.
    static void RewardCell()
    {
        using (var c = new Canvas(152, 152, 0f))
        {
            c.FillFlat(Paint.RoundRect(2, 5, 148, 146, 26), Color.FromArgb(110, 40, 20, 50));
            c.FillFlat(Paint.RoundRect(2, 0, 148, 146, 26), Color.FromArgb(255, 74, 66, 92));
            c.Gradient(Paint.RoundRect(6, 4, 140, 137, 22), Color.White, Color.FromArgb(255, 214, 218, 230), 90f);
            c.Gradient(Paint.RoundRect(14, 12, 124, 121, 15), Color.FromArgb(255, 196, 202, 216), Color.FromArgb(255, 238, 241, 248), 90f);
            c.Glow(76, 74, 58, 56, Color.FromArgb(170, 255, 255, 255));
            c.Save(PU("ui_reward_cell"));
        }
    }

    // ---------- Tutorial ----------
    static void UiTutorial()
    {
        using (var c = new Canvas(256, 256, 5.5f))
        {
            var glove = Paint.Hex("FFFFFF");
            c.Add(Paint.RoundRect(116, 92, 36, 76, 18), glove);
            c.Add(Paint.RoundRect(147, 100, 35, 70, 17), glove);
            c.Add(Paint.RoundRect(176, 113, 33, 62, 16), glove);
            c.Flush();
            c.Add(Paint.RoundRect(48, 12, 44, 160, 22), glove);
            c.Flush();
            c.Add(Paint.RoundRect(52, 128, 158, 94, 38), glove);
            c.Flush();
            c.Add(Paint.Smooth(24, 146, 46, 126, 82, 148, 98, 178, 78, 200, 48, 190), glove);
            c.Flush();
            c.Add(Paint.RoundRect(60, 202, 144, 40, 14), Paint.Hex("FF3F4E"));
            c.Flush();
            c.Add(Paint.Star(132, 222, 13, 6, 5, -90), Gold, Matter.Shiny);
            c.FlushThin(0.4f);
            c.Save(PU("ui_tutorial_hand"));
        }
        using (var c = new Canvas(128, 128, 0f))
        {
            c.Fill(Paint.RoundRect(2, 2, 124, 124, 34), Color.White);
            c.Save(PU("ui_tutorial_panel"));
        }
    }

    // White star (tinted by the UI) with a hint of volume; hero marker.
    static void StarIcon()
    {
        using (var c = new Canvas(64, 64, 3f))
        {
            c.AddFlat(Paint.Star(32, 34, 28, 13f, 5, -90f), Color.White);
            c.Flush();
            for (var i = 0; i < 5; i++)
            {
                // The side of each arm turned away from the light is a little darker
                PointF tip = Polar(32, 34, 28, -90 + i * 72), side = Polar(32, 34, 13, -90 + i * 72 + 36);
                c.FillFlat(Paint.Poly(32, 34, tip.X, tip.Y, side.X, side.Y), Color.FromArgb(44, 40, 20, 60));
            }
            c.Save(PU("ui_star"));
            c.Save(P("ui_star")); // also in the game atlas, for SpriteCatalog (drawn in the world / from code)
        }
    }

    // ---------- Damage number font: 0-9 side by side, white (tinted by the game) ----------
    // Drawn, not from a font: heavy strokes with cut corners like the UI, white with one hard gray band (the game tints them).
    static void DigitAtlas()
    {
        const int cellW = 96, cellH = 128;
        const float L = 28, R = 68, T = 27, M = 63, B = 101, K = 11;
        var strokes = new[]
        {
            new[] { new[] { L + K, T, R - K, T, R, T + K, R, B - K, R - K, B, L + K, B, L, B - K, L, T + K, L + K, T, R - K, T } },
            new[] { new[] { L + 3, T, 50, T, 50, B }, new[] { L - 1, B, R + 5, B } },
            new[] { new[] { L, T + 16, L, T + K, L + K, T, R - K, T, R, T + K, R, 54, L, 89, L, B, R + 9, B } },
            new[] { new[] { L, T + 16, L, T + K, L + K, T, R - K, T, R, T + K, R, M - 9, R - 8, M, R, M + 9, R, B - K, R - K, B, L + K, B, L, B - K, L, B - 16 }, new[] { 42, M, R - 6, M } },
            new[] { new[] { L, T - 10, L, 70, R + 11, 70 }, new[] { 62, T + 8, 62, B + 10 } },
            new[] { new[] { R + 7, T, L, T, L, 58, R - K, 58, R, 58 + K, R, B - K, R - K, B, L + K, B, L, B - K, L, B - 15 } },
            new[] { new[] { R, T + 15, R, T + K, R - K, T, L + K, T, L, T + K, L, B - K, L + K, B, R - K, B, R, B - K, R, 61 + K, R - K, 61, L, 61 } },
            new[] { new[] { L - 9, T, R, T, R, T + 22, 46, T + 50, 46, B + 10 } },
            new[] { new[] { L + K, T, R - K, T, R, T + K, R, M - 9, R - 8, M, L + 8, M, L, M - 9, L, T + K, L + K, T, R - K, T }, new[] { L + 8, M, R - 8, M, R, M + 9, R, B - K, R - K, B, L + K, B, L, B - K, L, M + 9, L + 8, M, R - 8, M } },
            new[] { new[] { L, B - 15, L, B - K, L + K, B, R - K, B, R, B - K, R, T + K, R - K, T, L + K, T, L, T + K, L, 67 - K, L + K, 67, R, 67 } }
        };
        using (var bmp = new Bitmap(cellW * 10, cellH, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        using (var ink = new Pen(Paint.Ink, 40f) { LineJoin = LineJoin.Miter, StartCap = LineCap.Square, EndCap = LineCap.Square })
        using (var white = new Pen(Color.White, 21f) { LineJoin = LineJoin.Miter })
        using (var band = new Pen(Color.FromArgb(255, 205, 207, 224), 21f) { LineJoin = LineJoin.Miter })
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            for (var d = 0; d < 10; d++)
            {
                g.ResetTransform();
                g.ResetClip();
                g.SetClip(new Rectangle(d * cellW, 0, cellW, cellH));
                g.TranslateTransform(d * cellW, 0);
                ink.Width = 40f;
                // The ink caps are shorter than half the pen (10 past the end, like the sides), so they are drawn as longer lines
                foreach (var s in strokes[d]) g.DrawLines(ink, Reach(Paint.Points(s), -10f));
                foreach (var s in strokes[d]) g.DrawLines(white, Paint.Points(s));
                g.SetClip(new RectangleF(0, 78, cellW, cellH), CombineMode.Intersect);
                foreach (var s in strokes[d]) g.DrawLines(band, Paint.Points(s));
            }
            var file = Path.Combine(dir, "..", "Resources", "DigitFont.png");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            bmp.Save(file, ImageFormat.Png);
        }
    }

    // The same line with both ends moved out by `by` (negative = shorter).
    static PointF[] Reach(PointF[] p, float by)
    {
        var r = (PointF[])p.Clone();
        for (var end = 0; end < 2; end++)
        {
            int i = end == 0 ? 0 : p.Length - 1, j = end == 0 ? 1 : p.Length - 2;
            float dx = p[i].X - p[j].X, dy = p[i].Y - p[j].Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f) continue;
            var k = Math.Max(by, 1f - len);
            r[i] = new PointF(p[i].X + dx / len * k, p[i].Y + dy / len * k);
        }
        return r;
    }

    // ---------- Scenery helpers for the big pictures ----------

    // Fluffy cloud without an outline: white tops, blue-violet belly.
    static void SoftCloud(Canvas c, float x, float y, float s, Color top, Color belly)
    {
        float[][] puffs = { new[] { -96f, 14f, 44f }, new[] { -52f, -14f, 56f }, new[] { 8f, -36f, 66f }, new[] { 66f, -8f, 54f }, new[] { 108f, 18f, 38f } };
        using (var p = new GraphicsPath { FillMode = FillMode.Winding })
        {
            foreach (var q in puffs) p.AddEllipse(x + (q[0] - q[2]) * s, y + (q[1] - q[2]) * s, q[2] * 2 * s, q[2] * 2 * s);
            using (var flat = Paint.RoundRect(x - 140 * s, y + 4 * s, 286 * s, 54 * s, 27 * s)) p.AddPath(flat, false);
            // One color with a hard shaded belly
            c.FillFlat(p, Paint.Mix(top, belly, 0.55f));
            var saved = c.G.Save();
            c.G.SetClip(p, CombineMode.Intersect);
            foreach (var q in puffs) c.FillFlat(Paint.Ellipse(x + (q[0] - 6) * s, y + (q[1] - 16) * s, q[2] * s, q[2] * s), top);
            c.G.Restore(saved);
        }
    }

    // Light rays fanning out from a point, flat and faint.
    static void Rays(Canvas c, float x, float y, float r, int count, Color color)
    {
        using (var brush = new SolidBrush(Paint.Alpha(color, color.A * 3 / 10)))
            for (var i = 0; i < count; i++)
                using (var p = Paint.Pie(x, y, r, i * 360f / count, 180f / count)) c.G.FillPath(brush, p);
    }

    // Beach seen at an angle, flat: one sand color, a lighter strip far away, a few ripple lines closer together towards the shore.
    static void SandPlane(Canvas c, float width, float top, float bottom)
    {
        Color far = Paint.Hex("F0D49C"), near = Paint.Hex("E6C084"), dark = Paint.Hex("CFA064");
        c.Pixels((x, y) =>
        {
            if (y < top || y > bottom) return Color.Transparent;
            var d = (y - top) / (bottom - top);
            var z = 1f / (0.18f + d);
            float u = (x / width - 0.5f) * z * 0.9f, v = z * 0.9f;
            var n = Noise(u * 4 + 40, v * 4 + 40, 97, 3);
            var phase = v * 7f + (n - 0.5f) * 2.2f;
            var wave = Math.Abs(phase - (float)Math.Floor(phase) - 0.5f);
            var half = (Noise(u * 5 + 60, v * 9 + 20, 97, 5) - 0.5f) * 0.16f;   // where a line shows, and how thick
            if (wave < half) return dark;
            return n + d * 0.35f > 0.62f ? near : far;
        });
    }

    static void Sea(Canvas c, float width, float horizon, float shore, int seed, float s)
    {
        c.Gradient(Paint.Poly(0, horizon, width, horizon, width, shore + 20 * s, 0, shore + 20 * s), Paint.Hex("0E7FD8"), Paint.Hex("3FE0E0"), 90f);
        var rnd = new Random(seed);
        for (var i = 0; i < 60; i++)
        {
            var d = (float)Math.Pow(rnd.NextDouble(), 0.8);
            float x = (float)rnd.NextDouble() * width, y = horizon + 6 * s + d * (shore - horizon - 20 * s), w = (14 + d * 60) * s;
            c.FillFlat(Paint.Ellipse(x, y, w, (1.2f + d * 3f) * s), Color.FromArgb(60 + (int)(d * 90), 225, 255, 255));
        }
        // Foam: a wet band, then two scalloped white lines
        for (var pass = 0; pass < 3; pass++)
        {
            var pts = new List<PointF> { new PointF(-20, shore - 30 * s) };
            var n = 14;
            for (var i = 0; i <= n; i++) pts.Add(new PointF(width * i / n, shore + (pass == 0 ? 30 : pass == 1 ? 12 : -4) * s + (float)Math.Sin(i * 1.7 + pass) * 11 * s));
            pts.Add(new PointF(width + 20, shore - 30 * s));
            using (var p = new GraphicsPath())
            {
                p.AddCurve(pts.ToArray(), 0.5f);
                p.CloseFigure();
                c.FillFlat(p, pass == 0 ? Color.FromArgb(90, 176, 110, 60) : pass == 1 ? Color.FromArgb(235, 255, 255, 255) : Paint.Hex("5BE8E0"));
            }
        }
    }

    static void Isle(Canvas c, float x, float horizon, float w, float h, Color col)
    {
        c.Gradient(Paint.Smooth(x - w, horizon + 6, x - w * 0.62f, horizon - h * 0.55f, x - w * 0.2f, horizon - h, x + w * 0.2f, horizon - h * 0.62f, x + w * 0.62f, horizon - h * 0.74f, x + w, horizon + 6),
            Paint.Light(col, 0.5f), Paint.Shadow(col, 0.3f), 90f);
    }

    // ---------- Patrol banner (908 x 328) ----------
    const int BannerW = 908, BannerH = 328;
    static void PatrolBanner()
    {
        using (var c = new Canvas(BannerW, BannerH, 2.4f))
        {
            var g = c.G;
            using (var clip = Paint.Chamfer(0, 0, BannerW, BannerH, 18)) g.SetClip(clip);
            const float horizon = 168f, shore = 214f;
            c.Gradient(Paint.Poly(0, 0, BannerW, 0, BannerW, horizon + 1, 0, horizon + 1), Paint.Hex("2E8BF2"), Paint.Hex("C9F4FF"), 90f);
            Rays(c, 740, 60, 620, 16, Color.FromArgb(90, 255, 250, 210));
            c.Glow(740, 60, 110, 110, Color.FromArgb(255, 255, 240, 160));
            c.FillFlat(Paint.Ellipse(740, 60, 34, 34), Paint.Hex("FFFBE0"));
            SoftCloud(c, 180, 66, 0.52f, Color.White, Paint.Hex("BFE0FF"));
            SoftCloud(c, 480, 48, 0.40f, Color.White, Paint.Hex("BFE0FF"));
            SoftCloud(c, 620, 126, 0.30f, Color.White, Paint.Hex("CFEAFF"));
            Isle(c, 330, horizon, 130, 52, Paint.Hex("3FB88A"));
            Isle(c, 610, horizon, 90, 34, Paint.Hex("5CC4A0"));
            g.ResetClip();
            using (var clip = Paint.Chamfer(0, 0, BannerW, BannerH, 18)) g.SetClip(clip);
            SandPlane(c, BannerW, shore - 14, BannerH);
            Sea(c, BannerW, horizon, shore, 7, 0.5f);
            c.Mute(CalmUi);
            Canvas.OwnColors = false;
            Place(g, Capture(1.1f, Palm), 74, 300, 0.94f, true);
            Place(g, Capture(0.96f, Palm), 846, 290, 0.94f, false);
            Place(g, Capture(0.7f, Rock), 168, 312, 0.84f, false);
            Place(g, Capture(0.62f, Barrel), 742, 306, 0.86f, true);
            Place(g, Capture(0.5f, BeachGrass), 232, 322, 0.86f, false);
            Place(g, Capture(0.5f, BeachGrass), 676, 322, 0.86f, true);
            // Cut the corners: nothing may stick out of the rounded frame
            g.ResetClip();
            c.KeepInside(Paint.Chamfer(0, 0, BannerW, BannerH, 18));
            Canvas.OwnColors = true;   // muted above
            c.Save(PU("ui_patrol_banner"));
            Canvas.OwnColors = false;
        }
    }

    // ---------- App icon (800 x 800, Player Settings use this file): the hero with six companions ----------
    static void AppIcon()
    {
        const int size = 800;
        using (var c = new Canvas(size, size, 5f))
        {
            var g = c.G;
            c.FillFlat(Paint.RoundRect(-20, -20, size + 40, size + 40, 1), Paint.Hex("D98A3C"));
            Rays(c, 400, 420, 900, 14, Color.FromArgb(255, 255, 222, 150));
            c.FillFlat(Paint.Ellipse(400, 420, 330, 330), Color.FromArgb(70, 255, 232, 170));
            c.FillFlat(Paint.Ellipse(400, 420, 235, 235), Color.FromArgb(110, 255, 238, 190));
            Action<Action, float, float, float, bool> actor = (draw, scale, x, y, flip) =>
            {

                c.FillFlat(Paint.Ellipse(x, y, scale * 46, scale * 9), Color.FromArgb(70, 60, 30, 20));
                Place(g, Figure(scale, draw), x, y + scale * 4, 0.95f, flip);
            };
            Canvas.EyeScale = 1.28f;
            Canvas.Sclera = Blank;
            actor(() => Turtle(0), 1.75f, 205, 300, false);
            actor(() => Frog(0), 1.75f, 605, 300, true);
            actor(() => Monkey(0), 2.0f, 135, 520, true);
            actor(() => Pig(0), 2.0f, 665, 520, true);
            actor(() => PlayerIdle(0), 3.7f, 400, 600, false);
            actor(() => Otter(0), 2.2f, 200, 730, false);
            Canvas.Sclera = Color.White;   // people: two dark dots
            actor(() => Gunner(0), 2.2f, 600, 730, true);
            using (var rgb = new Bitmap(size, size, PixelFormat.Format24bppRgb))
            {
                g.Flush(FlushIntention.Sync);
                using (var o = Graphics.FromImage(rgb)) o.DrawImage(c.Bitmap, new Rectangle(0, 0, size, size));
                Canvas.Lift(rgb, Lift);
                rgb.Save(Path.Combine(dir, "youtube_avatar.png"), ImageFormat.Png);
            }
        }
    }

    // ---------- Loading screen (1440 x 2560): the crew against the king crab at sunset ----------
    static void LoadingBackground()
    {
        const float horizon = 1240f, shore = 1500f;
        using (var c = new Canvas(LoadW, LoadH, 5f))
        {
            var g = c.G;
            using (var sky = new LinearGradientBrush(new RectangleF(0, -1, LoadW, horizon + 2), Color.Black, Color.Black, 90f))
            {
                sky.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Paint.Hex("2B1E8C"), Paint.Hex("7A2FC4"), Paint.Hex("FF5C8A"), Paint.Hex("FFB04A"), Paint.Hex("FFF0A0") },
                    Positions = new[] { 0f, 0.34f, 0.66f, 0.86f, 1f }
                };
                // Flat bands: sample the blend every few steps
                using (var strip = new Bitmap(1, (int)horizon + 2))
                {
                    using (var sg = Graphics.FromImage(strip)) sg.FillRectangle(sky, 0, 0, 1, horizon + 2);
                    const int bands = 11;
                    for (var i = 0; i < bands; i++)
                        using (var b = new SolidBrush(strip.GetPixel(0, (int)(horizon * (i + 0.5f) / bands)))) g.FillRectangle(b, 0, horizon * i / bands, LoadW, horizon / bands + 2);
                }
            }
            const float sunX = 720f, sunY = 1010f;
            Rays(c, sunX, sunY, 1900, 22, Color.FromArgb(230, 255, 130, 170));
            Rays(c, sunX, sunY, 900, 22, Color.FromArgb(150, 255, 240, 160));
            c.Glow(sunX, sunY, 780, 780, Color.FromArgb(255, 255, 224, 110));
            c.FillFlat(Paint.Ellipse(sunX, sunY, 470, 470), Color.FromArgb(90, 255, 232, 150));
            c.FillFlat(Paint.Ellipse(sunX, sunY, 380, 380), Color.FromArgb(130, 255, 236, 160));
            c.FillFlat(Paint.Ellipse(sunX, sunY, 300, 300), Paint.Hex("FFF3C4"));
            var rnd = new Random(7);
            for (var i = 0; i < 40; i++)
            {
                float x = (float)rnd.NextDouble() * LoadW, y = (float)rnd.NextDouble() * 620, r = 5 + (float)rnd.NextDouble() * 11;
                c.Glow(x, y, r * 1.6f, r * 1.6f, Color.FromArgb(120, 255, 200, 255));
                c.FillFlat(Paint.Star(x, y, r, r * 0.22f, 4, 0), Color.FromArgb(220, 255, 255, 255));
            }
            Color pinkTop = Paint.Hex("FFD9E6"), pinkBelly = Paint.Hex("C257C9"), warmTop = Paint.Hex("FFF3D0"), warmBelly = Paint.Hex("FF7F7A");
            SoftCloud(c, 190, 560, 1.7f, pinkTop, pinkBelly);
            SoftCloud(c, 1290, 460, 1.9f, pinkTop, pinkBelly);
            SoftCloud(c, 60, 900, 1.6f, warmTop, warmBelly);
            SoftCloud(c, 1390, 860, 1.7f, warmTop, warmBelly);
            Isle(c, 170, horizon, 360, 170, Paint.Hex("9A4FB0"));
            Isle(c, 1290, horizon, 340, 140, Paint.Hex("9A4FB0"));

            SandPlane(c, LoadW, shore - 40, LoadH);
            Sea(c, LoadW, horizon, shore, 7, 1.6f);
            for (var i = 0; i < 16; i++) c.FillFlat(Paint.Ellipse(sunX + (float)(rnd.NextDouble() - 0.5) * 120, horizon + 12 + i * 13, 330 - i * 14, 4.5f), Color.FromArgb(150, 255, 244, 180));

            c.Mute(CalmUi);   // the characters placed below are already muted

            // The king crab rising out of the sea, back-lit by the sun
            Place(g, Figure(4.6f, () => Crab("king", 0, 256, Paint.Hex("E8333A"), true)), 720, 1530, 0.94f, false);
            for (var i = 0; i < 12; i++) SoftCloud(c, 250 + i * 85, 1512 + (i % 3) * 14, 0.42f, Color.White, Paint.Hex("9FF0F0"));

            // Its horde from both sides and from the air
            Place(g, Figure(2.0f, () => SmallFlyingFish(0)), 180, 640, 0.5f, false);
            Place(g, Figure(1.9f, () => SmallSeagull(0)), 1250, 640, 0.5f, true);
            Place(g, Figure(1.5f, () => SmallJelly(0)), 1090, 420, 0.5f, false);
            Place(g, Figure(1.4f, () => SmallFlyingFish(1)), 400, 440, 0.5f, false);

            Place(g, Capture(3.6f, Palm), 60, 1760, 0.94f, true);
            Place(g, Capture(3.5f, Palm), 1390, 1740, 0.94f, false);
            Action<Action, float, float, float, bool> actor = (draw, scale, x, y, flip) =>
            {
                GroundShadow(g, x, y, scale * 44, scale * 11);
                Place(g, Figure(scale, draw), x, y + scale * 4, 0.95f, flip);
            };
            actor(() => SmallOctopus(0), 2.2f, 130, 1760, false);
            actor(() => SmallHermit(0), 2.2f, 1310, 1760, false);

            // The crew: a wedge with the hero in front
            Canvas.Iris = Paint.Hex("9C4E16");
            Canvas.Sclera = Color.White;
            Canvas.EyeScale = 1.28f;
            c.Glow(720, 1820, 640, 420, Color.FromArgb(170, 255, 236, 150));
            actor(() => FlameBear(0), 3.0f, 470, 1800, false);
            actor(() => Frog(0), 2.9f, 960, 1790, false);
            actor(() => Pig(0), 3.3f, 215, 2010, false);
            actor(() => Wukong(0), 3.6f, 1220, 2010, true);
            actor(() => Monkey(0), 3.6f, 400, 2130, true);
            actor(() => Otter(0), 3.6f, 1050, 2130, false);
            Canvas.EyeScale = 1.1f;
            actor(() => PlayerIdle(0), 5.6f, 720, 2230, false);

            Canvas.EyeScale = 1.18f;
            Canvas.Iris = Paint.Hex("FF3D1A");
            Canvas.Sclera = Paint.Hex("FFF3C0");
            actor(() => SmallCrab(0), 2.2f, 130, 2270, false);
            actor(() => SmallStarfish(0), 2.0f, 1310, 2280, false);

            // Embers in the air, darker bottom so the progress bar and the tips read well
            for (var i = 0; i < 46; i++)
            {
                float x = (float)rnd.NextDouble() * LoadW, y = 900 + (float)rnd.NextDouble() * 1300, r = 4 + (float)rnd.NextDouble() * 8;
                c.Glow(x, y, r * 2.4f, r * 2.4f, Color.FromArgb(170, 255, 170, 40));
                c.FillFlat(Paint.Ellipse(x, y, r * 0.5f, r * 0.5f), Paint.Hex("FFF6C8"));
            }
            c.Gradient(Paint.Poly(0, 2130, LoadW, 2130, LoadW, LoadH, 0, LoadH), Color.FromArgb(0, 40, 12, 66), Color.FromArgb(235, 40, 12, 66), 90f);

            var path = Path.Combine(dir, "..", "Resources", "Loading", "loading_bg.png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var rgb = new Bitmap(LoadW, LoadH, PixelFormat.Format24bppRgb))
            {
                g.Flush(FlushIntention.Sync);
                using (var o = Graphics.FromImage(rgb)) o.DrawImageUnscaled(c.Bitmap, 0, 0);
                Canvas.Lift(rgb, Lift);
                rgb.Save(path, ImageFormat.Png);
            }
        }
    }
}
