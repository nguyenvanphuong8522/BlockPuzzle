// Placeholder art generator: draws bright cartoon sprites (thick ink outline, gradient shading) to PNG.
// Written for the C# 5 compiler that ships with Windows (csc.exe), so no newer syntax here.
// Run Tools/AssetGen/generate.ps1. Replace any PNG later with real art using the same file name.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static class Paint
{
    public static readonly Color Ink = Color.FromArgb(255, 45, 30, 40);

    public static Color Lighter(Color c, float k)
    {
        return Color.FromArgb(c.A, (int)(c.R + (255 - c.R) * k), (int)(c.G + (255 - c.G) * k), (int)(c.B + (255 - c.B) * k));
    }

    public static Color Darker(Color c, float k)
    {
        return Color.FromArgb(c.A, (int)(c.R * (1 - k)), (int)(c.G * (1 - k)), (int)(c.B * (1 - k)));
    }

    public static Color Hex(string hex)
    {
        return ColorTranslator.FromHtml("#" + hex);
    }

    public static GraphicsPath Ellipse(float cx, float cy, float rx, float ry)
    {
        var p = new GraphicsPath();
        p.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
        return p;
    }

    public static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        var d = r * 2;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static GraphicsPath Poly(params float[] xy)
    {
        var pts = new PointF[xy.Length / 2];
        for (var i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
        var p = new GraphicsPath();
        p.AddPolygon(pts);
        return p;
    }

    public static GraphicsPath Smooth(params float[] xy)
    {
        var pts = new PointF[xy.Length / 2];
        for (var i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
        var p = new GraphicsPath();
        p.AddClosedCurve(pts, 0.5f);
        return p;
    }

    public static GraphicsPath Star(float cx, float cy, float outer, float inner, int points, float rotationDeg)
    {
        var pts = new PointF[points * 2];
        for (var i = 0; i < pts.Length; i++)
        {
            var a = (rotationDeg + i * 180.0 / points) * Math.PI / 180.0;
            var r = i % 2 == 0 ? outer : inner;
            pts[i] = new PointF(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
        }
        var p = new GraphicsPath();
        p.AddClosedCurve(pts, 0.15f);
        return p;
    }

    public static GraphicsPath Pie(float cx, float cy, float r, float start, float sweep)
    {
        var p = new GraphicsPath();
        p.AddPie(cx - r, cy - r, r * 2, r * 2, start, sweep);
        return p;
    }
}

// One sprite canvas. Parts are collected into groups; Flush() draws the ink outline of the
// whole group first and the fills on top, so overlapping parts share one clean outer outline.
sealed class Canvas : IDisposable
{
    sealed class Part
    {
        public GraphicsPath Path;
        public Color Color;
        public bool Shade;
    }

    public readonly Bitmap Bitmap;
    public readonly Graphics G;
    readonly float outline;
    readonly List<Part> parts = new List<Part>();

    // Set by ArtGen.Capture: canvases are drawn this many times bigger (vector, so still sharp) and Save() hands the
    // bitmap to `Captured` instead of writing a file. Used to reuse the sprite drawings in big pictures (loading screen).
    public static float Scale = 1f;
    public static List<Bitmap> Captured;

    public Canvas(int w, int h, float outlineWidth)
    {
        Bitmap = new Bitmap((int)Math.Ceiling(w * Scale), (int)Math.Ceiling(h * Scale), PixelFormat.Format32bppArgb);
        G = Graphics.FromImage(Bitmap);
        if (Scale != 1f) G.ScaleTransform(Scale, Scale);
        G.SmoothingMode = SmoothingMode.AntiAlias;
        G.PixelOffsetMode = PixelOffsetMode.HighQuality;
        G.CompositingQuality = CompositingQuality.HighQuality;
        G.Clear(Color.Transparent);
        outline = outlineWidth;
    }

    public void Add(GraphicsPath path, Color color)
    {
        parts.Add(new Part { Path = path, Color = color, Shade = true });
    }

    public void AddFlat(GraphicsPath path, Color color)
    {
        parts.Add(new Part { Path = path, Color = color, Shade = false });
    }

    public void Flush()
    {
        using (var pen = new Pen(Paint.Ink, outline * 2) { LineJoin = LineJoin.Round })
            foreach (var part in parts) G.DrawPath(pen, part.Path);
        foreach (var part in parts)
        {
            var b = part.Path.GetBounds();
            if (part.Shade && b.Height > 1)
            {
                // Soft cartoon shading: light on top, darker at the bottom.
                var rect = new RectangleF(b.X, b.Y - 1, b.Width + 1, b.Height + 2);
                using (var brush = new LinearGradientBrush(rect, Paint.Lighter(part.Color, 0.3f), Paint.Darker(part.Color, 0.18f), 90f))
                    G.FillPath(brush, part.Path);
            }
            else
            {
                using (var brush = new SolidBrush(part.Color)) G.FillPath(brush, part.Path);
            }
        }
        parts.Clear();
    }

    // Glossy highlight blob.
    public void Shine(float cx, float cy, float rx, float ry, int alpha)
    {
        using (var b = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
            G.FillEllipse(b, cx - rx, cy - ry, rx * 2, ry * 2);
    }

    public void Fill(GraphicsPath p, Color c)
    {
        using (var b = new SolidBrush(c)) G.FillPath(b, p);
    }

    public void Line(Color c, float width, params float[] xy)
    {
        using (var pen = new Pen(c, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            var pts = new PointF[xy.Length / 2];
            for (var i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            if (pts.Length == 2) G.DrawLine(pen, pts[0], pts[1]);
            else G.DrawCurve(pen, pts, 0.5f);
        }
    }

    // Outlined thick stroke (tentacles, stalks, arms).
    public void Limb(Color c, float width, params float[] xy)
    {
        Line(Paint.Ink, width + outline * 2, xy);
        Line(c, width, xy);
    }

    // Big cartoon eye looking slightly in (lookX, lookY).
    public void Eye(float cx, float cy, float rx, float ry, float lookX, float lookY)
    {
        using (var ink = new SolidBrush(Paint.Ink)) G.FillEllipse(ink, cx - rx - 2, cy - ry - 2, rx * 2 + 4, ry * 2 + 4);
        using (var white = new SolidBrush(Color.White)) G.FillEllipse(white, cx - rx, cy - ry, rx * 2, ry * 2);
        var pr = rx * 0.58f;
        var px = cx + lookX * rx * 0.35f;
        var py = cy + lookY * ry * 0.3f;
        using (var ink = new SolidBrush(Paint.Ink)) G.FillEllipse(ink, px - pr, py - pr * 1.1f, pr * 2, pr * 2.2f);
        Shine(px - pr * 0.35f, py - pr * 0.45f, pr * 0.4f, pr * 0.4f, 255);
    }

    // Angry eyebrow above an eye.
    public void Brow(float x1, float y1, float x2, float y2)
    {
        Line(Paint.Ink, 4f, x1, y1, x2, y2);
    }

    public void Smile(float cx, float cy, float w, float h)
    {
        using (var pen = new Pen(Paint.Ink, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            G.DrawArc(pen, cx - w / 2, cy - h, w, h * 2, 20, 140);
    }

    public void Blush(float cx, float cy)
    {
        using (var b = new SolidBrush(Color.FromArgb(110, 255, 110, 130))) G.FillEllipse(b, cx - 6, cy - 3.5f, 12, 7);
    }

    public void Save(string path)
    {
        if (Captured != null)
        {
            Captured.Add(new Bitmap(Bitmap));
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        Bitmap.Save(path, ImageFormat.Png);
    }

    public void Dispose()
    {
        G.Dispose();
        Bitmap.Dispose();
    }
}

static class ArtGen
{
    static string dir;

    public static void Run(string outputDir)
    {
        dir = outputDir;
        for (var f = 0; f < 4; f++) Player(f);
        for (var f = 0; f < 5; f++) PlayerIdle(f);
        for (var f = 0; f < 2; f++) Crab("enemy0_crab_" + f, f, 128, Paint.Hex("FF6B4A"), false);
        for (var f = 0; f < 2; f++) FlyingFish(f);
        for (var f = 0; f < 2; f++) Seagull(f);
        for (var f = 0; f < 2; f++) Spider(f);
        for (var f = 0; f < 2; f++) Mantis(f);
        Chapter2BossArt();
        for (var f = 0; f < 5; f++) LightningOrb(f);
        for (var f = 0; f < 5; f++) LaserSoldier(f);
        LaserRifle();
        for (var f = 0; f < 5; f++) RedMech(f);
        for (var f = 0; f < 6; f++) KangarooBoxer(f);
        BoxingGlove();
        for (var f = 0; f < 6; f++) StormOwl(f);
        for (var f = 0; f < 7; f++) BoltKangaroo(f);
        for (var f = 0; f < 3; f++) Jelly(f);
        for (var f = 0; f < 2; f++) Starfish(f);
        for (var f = 0; f < 3; f++) Octopus(f);
        for (var f = 0; f < 2; f++) Hermit(f);
        for (var f = 0; f < 2; f++) Crab("enemy6_kingcrab_" + f, f, 256, Paint.Hex("E8333A"), true);

        Pearl();
        Chest();
        Meat();
        Magnet();
        Cannonball();
        Gun();
        for (var f = 0; f < 6; f++) Monkey(f);
        for (var f = 0; f < 7; f++) Otter(f);
        for (var f = 0; f < SlashFrames; f++) Slash(f);
        for (var f = 0; f < 6; f++) Turtle(f);
        for (var f = 0; f < 2; f++) MagicOrb(f);
        for (var f = 0; f < 4; f++) Blast(f);
        HeroMarker();
        DigitAtlas();
        for (var f = 0; f < 5; f++) Gunner(f);
        Smg();
        for (var f = 0; f < 6; f++) Frog(f);
        Pellet();
        BarbedFence();
        HealPlus();
        Banana();
        for (var f = 0; f < 2; f++) MuzzleFlash(f);
        Anchor();
        Palm();
        Rock();
        Sand();
        JungleArt();
        for (var f = 0; f < 9; f++) Pig(f);
        ItemIcons();
        for (var f = 0; f < 9; f++) Wukong(f);
        Staff();
        StarIcon();
        for (var f = 0; f < 6; f++) Bear(f);
        Rifle();
        for (var f = 0; f < 5; f++) Cowboy(f);
        for (var f = 0; f < 3; f++) Gatling(f);
        for (var f = 0; f < 6; f++) FlameBear(f);
        Flamethrower();
        for (var f = 0; f < 3; f++) Monk(f);
        Plume();
        for (var f = 0; f < 6; f++) Drunkard(f);
        FireBottle();
        for (var f = 0; f < 6; f++) Archer(f);
        ArrowSprite();
        for (var f = 0; f < 7; f++) RobinHood(f);
        for (var f = 0; f < 6; f++) Rocketeer(f);
        RocketSprite();
        for (var f = 0; f < 4; f++) Boom(f);
        for (var f = 0; f < 4; f++) Buddha(f);
        BuddhaPalm();
        for (var f = 0; f < 4; f++) Fire(f);
        UiArrow();
        UiIcons();
        UiTalentIcons();
        UiShopIcons();
        UiEquipIcons();
        UiChallengeIcon();
        UiSkullIcon();
        UiPatrolArt();
        UiTutorial();
        for (var f = 0; f < 3; f++) Squid(f);
        InkBlob();
        for (var f = 0; f < 2; f++) BossClaw(f);
        for (var f = 0; f < 2; f++) Hammerhead(f);
        for (var f = 0; f < 2; f++) MantisShrimp(f);
        for (var f = 0; f < 2; f++) Swordfish(f);
        SwordBill();
        LoadingBackground();
    }

    static string P(string name)
    {
        return Path.Combine(dir, "Sprites", name + ".png");
    }

    // UI pictures used directly by the UI prefabs: Assets/Art/UI, outside the game sprite atlas, so a prefab using one
    // does not pull the whole atlas into its Addressables bundle.
    static string PU(string name)
    {
        return Path.Combine(dir, "UI", name + ".png");
    }

    // Only the challenge tab icon (used to add it without redrawing everything).
    public static void RunChallengeIcon(string outputDir)
    {
        dir = outputDir;
        UiChallengeIcon();
    }

    // Only the melee slash fan effect fx_slash_0..2 (used to redraw it without redrawing everything).
    public static void RunSlash(string outputDir)
    {
        dir = outputDir;
        for (var f = 0; f < SlashFrames; f++) Slash(f);
    }

    // Only the gunner's gun weapon_smg (used to redraw it without redrawing everything).
    public static void RunSmg(string outputDir)
    {
        dir = outputDir;
        Smg();
    }

    // Only the HUD kill counter skull (used to add it without redrawing everything).
    public static void RunSkullIcon(string outputDir)
    {
        dir = outputDir;
        UiSkullIcon();
    }

    // Only the patrol popup pictures (used to add them without redrawing everything).
    public static void RunPatrolArt(string outputDir)
    {
        dir = outputDir;
        UiPatrolArt();
        for (var f = 0; f < 4; f++) Player(f); // also writes ui_hero_walk_0..3
    }

    // Patrol income popup (bright look): a beach banner (the hero walks over it, drawn by the UI), the blue title tab,
    // a divider with a diamond, a stopwatch, a light reward cell (tinted per reward kind by the UI), green and orange
    // buttons, the close button and a white 9-slice rounded box (tinted by the UI for panels and pills).
    static void UiPatrolArt()
    {
        PatrolBanner();
        TitleTab();
        Divider();
        Stopwatch();
        RewardCell();
        PopupButton("ui_button_green", "B4F58A", "62D145", "2E7D1C", "1E5A12");
        PopupButton("ui_button_orange", "FFD9A0", "F7A04E", "C4632A", "8A3D16");
        CloseButton();
        using (var c = new Canvas(64, 64, 0f))
        {
            c.Fill(Paint.RoundRect(0, 0, 64, 64, 22), Color.White);
            c.Save(PU("ui_round"));
        }
    }

    const int BannerW = 908, BannerH = 328;

    static void PatrolBanner()
    {
        using (var c = new Canvas(BannerW, BannerH, 0f))
        {
            var g = c.G;
            var rnd = new Random(7);
            using (var clip = Paint.RoundRect(0, 0, BannerW, BannerH, 18)) g.SetClip(clip);

            const float horizon = 188f, shore = 236f;
            using (var sky = new LinearGradientBrush(new RectangleF(0, -1, BannerW, horizon + 2), Paint.Hex("6EC0F2"), Paint.Hex("D2F0FF"), 90f))
                g.FillRectangle(sky, 0, 0, BannerW, horizon + 1);

            // Sun with a soft glow, top right.
            using (var glow = Paint.Ellipse(770, 66, 86, 86))
            using (var brush = new PathGradientBrush(glow))
            {
                brush.CenterColor = Color.FromArgb(170, 255, 246, 190);
                brush.SurroundColors = new[] { Color.FromArgb(0, 255, 246, 190) };
                g.FillPath(brush, glow);
            }
            c.Add(Paint.Ellipse(770, 66, 40, 40), Paint.Hex("FFD84A"));
            c.Flush();
            c.Shine(758, 52, 15, 9, 150);

            Cloud(c, 170, 66, 0.42f);
            Cloud(c, 490, 44, 0.33f);
            Cloud(c, 640, 116, 0.26f);

            // Far islands on the horizon.
            using (var far = new SolidBrush(Paint.Hex("7FB8C9")))
            {
                g.FillEllipse(far, 235, horizon - 32, 215, 66);
                g.FillEllipse(far, 355, horizon - 21, 150, 47);
            }
            using (var far = new SolidBrush(Paint.Hex("6AA6B8")))
                g.FillEllipse(far, 600, horizon - 25, 190, 54);

            // Sea.
            using (var sea = new LinearGradientBrush(new RectangleF(0, horizon - 1, BannerW, shore - horizon + 2), Paint.Hex("3FA6DE"), Paint.Hex("74CDEF"), 90f))
                g.FillRectangle(sea, 0, horizon, BannerW, shore - horizon);
            for (var i = 0; i < 14; i++)
            {
                var x = (float)rnd.NextDouble() * BannerW;
                var y = horizon + 8 + (float)rnd.NextDouble() * (shore - horizon - 18);
                var w = 18 + (float)rnd.NextDouble() * 26;
                c.Line(Color.FromArgb(120, 255, 255, 255), 3f, x - w, y, x - w / 2, y - 4, x, y);
            }

            // Beach, with a lighter path along the middle where the hero walks.
            using (var sand = new LinearGradientBrush(new RectangleF(0, shore - 1, BannerW, BannerH - shore + 2), Paint.Hex("F6DDA4"), Paint.Hex("E2B26C"), 90f))
                g.FillRectangle(sand, 0, shore, BannerW, BannerH - shore);
            var foam = new List<float>();
            for (var x = -40; x <= BannerW + 40; x += 60)
            {
                foam.Add(x);
                foam.Add(shore + (x / 60 % 2 == 0 ? -4 : 5));
            }
            c.Line(Color.FromArgb(230, 255, 255, 255), 10f, foam.ToArray());
            using (var path = new SolidBrush(Color.FromArgb(70, 255, 248, 225)))
                g.FillEllipse(path, -60, 270, BannerW + 120, 44);
            for (var i = 0; i < 150; i++)
            {
                var x = (float)rnd.NextDouble() * BannerW;
                var y = shore + 14 + (float)rnd.NextDouble() * (BannerH - shore - 14);
                var r = 1.5f + (float)rnd.NextDouble() * 2.5f;
                using (var b = new SolidBrush(rnd.Next(3) == 0 ? Color.FromArgb(130, 255, 250, 235) : Color.FromArgb(80, 190, 140, 80)))
                    g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
            }

            // Palms at both sides, rocks at their feet, bushes along the bottom edge.
            Place(g, Capture(1f, Palm), 66, 290, 0.94f, true);
            Place(g, Capture(0.86f, Palm), 848, 282, 0.94f, false);
            Place(g, Capture(0.66f, Rock), 160, 306, 0.84f, false);
            Place(g, Capture(0.52f, Rock), 750, 300, 0.84f, true);
            foreach (var bx in new[] { 20f, 300f, 610f, 890f })
            {
                c.Add(Paint.Ellipse(bx, BannerH + 6, 46, 30), Paint.Hex("5CC25A"));
                c.Add(Paint.Ellipse(bx + 34, BannerH + 10, 32, 22), Paint.Hex("4CAF4C"));
            }
            c.Flush();

            c.Save(PU("ui_patrol_banner"));
        }
    }

    // Blue title tab: wide at the top, a point at the bottom middle (620 x 124).
    static void TitleTab()
    {
        using (var c = new Canvas(620, 124, 0f))
        {
            var g = c.G;
            c.Fill(Paint.Poly(8, 4, 612, 4, 612, 92, 330, 92, 310, 118, 290, 92, 8, 92), Paint.Hex("234A86"));
            using (var body = Paint.Poly(14, 10, 606, 10, 606, 86, 328, 86, 310, 110, 292, 86, 14, 86))
            using (var brush = new LinearGradientBrush(new RectangleF(14, 9, 592, 103), Paint.Hex("8FD0FF"), Paint.Hex("3D8BE6"), 90f))
                g.FillPath(brush, body);
            c.Fill(Paint.RoundRect(24, 16, 572, 24, 10), Color.FromArgb(80, 255, 255, 255));
            c.Fill(Paint.Poly(14, 76, 606, 76, 606, 86, 14, 86), Color.FromArgb(60, 20, 50, 120));
            c.Save(PU("ui_title_tab"));
        }
    }

    // Thin line fading at both ends with a small diamond in the middle (840 x 24). Tinted by the UI.
    static void Divider()
    {
        using (var c = new Canvas(840, 24, 0f))
        {
            var g = c.G;
            using (var left = new LinearGradientBrush(new RectangleF(0, 10, 421, 4), Color.FromArgb(0, 255, 255, 255), Color.White, 0f))
                g.FillRectangle(left, 0, 10, 420, 4);
            using (var right = new LinearGradientBrush(new RectangleF(419, 10, 421, 4), Color.White, Color.FromArgb(0, 255, 255, 255), 0f))
                g.FillRectangle(right, 420, 10, 420, 4);
            c.Fill(Paint.Poly(420, 2, 430, 12, 420, 22, 410, 12), Color.White);
            c.Save(PU("ui_divider"));
        }
    }

    // Blue stopwatch (64 x 64).
    static void Stopwatch()
    {
        using (var c = new Canvas(64, 64, 3f))
        {
            c.Add(Paint.RoundRect(27, 3, 10, 9, 3), Paint.Hex("4C8EE8"));
            c.Add(Paint.Ellipse(32, 36, 25, 25), Paint.Hex("4C8EE8"));
            c.Flush();
            c.Fill(Paint.Ellipse(32, 36, 18, 18), Color.White);
            c.Line(Paint.Ink, 4f, 32, 36, 32, 24);
            c.Line(Paint.Ink, 4f, 32, 36, 40, 40);
            c.Fill(Paint.Ellipse(32, 36, 3, 3), Paint.Ink);
            c.Save(PU("ui_clock"));
        }
    }

    // Light reward cell: white rim, soft white-to-grey inside, so the UI can tint it per reward kind (152 x 152).
    static void RewardCell()
    {
        using (var c = new Canvas(152, 152, 0f))
        {
            var g = c.G;
            c.Fill(Paint.RoundRect(2, 6, 148, 144, 22), Color.FromArgb(90, 60, 40, 20)); // shadow
            c.Fill(Paint.RoundRect(2, 0, 148, 144, 22), Paint.Hex("8A8F98"));
            c.Fill(Paint.RoundRect(6, 4, 140, 136, 18), Color.White);
            using (var inner = Paint.RoundRect(12, 10, 128, 124, 14))
            using (var brush = new LinearGradientBrush(new RectangleF(12, 9, 128, 126), Paint.Hex("F4F5F7"), Paint.Hex("C5C9D0"), 90f))
                g.FillPath(brush, inner);
            c.Save(PU("ui_reward_cell"));
        }
    }

    // Glossy button with a darker base (360 x 130): light top colour, main colour, base, outline.
    static void PopupButton(string name, string light, string main, string baseHex, string ink)
    {
        using (var c = new Canvas(360, 130, 0f))
        {
            var g = c.G;
            c.Fill(Paint.RoundRect(2, 8, 356, 120, 26), Paint.Hex(ink));
            c.Fill(Paint.RoundRect(6, 12, 348, 110, 22), Paint.Hex(baseHex));
            using (var top = Paint.RoundRect(6, 4, 348, 102, 22))
            using (var brush = new LinearGradientBrush(new RectangleF(6, 3, 348, 104), Paint.Hex(light), Paint.Hex(main), 90f))
                g.FillPath(brush, top);
            c.Fill(Paint.RoundRect(20, 12, 320, 34, 16), Color.FromArgb(90, 255, 255, 255));
            using (var pen = new Pen(Paint.Hex(ink), 4f))
            using (var rim = Paint.RoundRect(4, 2, 352, 122, 24))
                g.DrawPath(pen, rim);
            c.Save(PU(name));
        }
    }

    // Round-cornered blue square with a white X (120 x 120).
    static void CloseButton()
    {
        using (var c = new Canvas(120, 120, 0f))
        {
            var g = c.G;
            c.Fill(Paint.RoundRect(4, 8, 112, 110, 24), Paint.Hex("234A86"));
            using (var top = Paint.RoundRect(8, 4, 104, 100, 20))
            using (var brush = new LinearGradientBrush(new RectangleF(8, 3, 104, 102), Paint.Hex("8FD0FF"), Paint.Hex("3D8BE6"), 90f))
                g.FillPath(brush, top);
            c.Fill(Paint.RoundRect(16, 10, 88, 26, 12), Color.FromArgb(70, 255, 255, 255));
            using (var pen = new Pen(Paint.Hex("234A86"), 4f))
            using (var rim = Paint.RoundRect(6, 2, 108, 114, 22))
                g.DrawPath(pen, rim);
            c.Line(Paint.Hex("234A86"), 20f, 40, 36, 80, 76);
            c.Line(Paint.Hex("234A86"), 20f, 80, 36, 40, 76);
            c.Line(Color.White, 12f, 40, 36, 80, 76);
            c.Line(Color.White, 12f, 80, 36, 40, 76);
            c.Save(PU("ui_close"));
        }
    }

    // ui_skull: the HUD kill counter, a bone-white skull with a dark outline (own colors, not tinted).
    static void UiSkullIcon()
    {
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("2A2320");
            var bone = Paint.Hex("F4EFE3");
            // Outline: round cranium and the jaw under it.
            c.G.FillEllipse(new SolidBrush(ink), 12, 6, 104, 92);
            c.Fill(Paint.RoundRect(32, 66, 64, 52, 14), ink);
            // Bone.
            c.G.FillEllipse(new SolidBrush(bone), 18, 12, 92, 80);
            c.Fill(Paint.RoundRect(38, 70, 52, 42, 10), bone);
            // Shade along the bottom of the cranium.
            c.G.FillEllipse(new SolidBrush(Paint.Hex("DCD3C2")), 22, 60, 84, 30);
            c.G.FillEllipse(new SolidBrush(bone), 24, 50, 80, 32);
            // Eye sockets and nose.
            c.G.FillEllipse(new SolidBrush(ink), 30, 42, 28, 30);
            c.G.FillEllipse(new SolidBrush(ink), 70, 42, 28, 30);
            c.Fill(Paint.Poly(64, 70, 56, 86, 72, 86), ink);
            // Teeth.
            using (var pen = new Pen(ink, 5f))
            {
                c.G.DrawLine(pen, 40, 94, 88, 94);
                c.G.DrawLine(pen, 52, 94, 52, 110);
                c.G.DrawLine(pen, 64, 94, 64, 110);
                c.G.DrawLine(pen, 76, 94, 76, 110);
            }
            // Shine.
            c.G.FillEllipse(new SolidBrush(Color.FromArgb(200, 255, 255, 255)), 32, 20, 24, 12);
            c.Save(PU("ui_skull"));
        }
    }

    // ui_tab_challenge (Home > Thử thách, Boss Rush): gold trophy over two crossed swords, red star. Own colors.
    static void UiChallengeIcon()
    {
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("2A1A12");
            // Crossed swords behind the cup.
            c.Fill(Paint.Poly(10, 18, 22, 10, 104, 92, 94, 102), ink);
            c.Fill(Paint.Poly(14, 18, 20, 14, 100, 92, 96, 96), Paint.Hex("E6EEF5"));
            c.Fill(Paint.Poly(118, 18, 106, 10, 24, 92, 34, 102), ink);
            c.Fill(Paint.Poly(114, 18, 108, 14, 28, 92, 32, 96), Paint.Hex("E6EEF5"));
            c.Fill(Paint.Poly(14, 98, 30, 82, 38, 90, 22, 106), Paint.Hex("8C4F22"));
            c.Fill(Paint.Poly(114, 98, 98, 82, 90, 90, 106, 106), Paint.Hex("8C4F22"));
            // Handles.
            c.G.FillEllipse(new SolidBrush(ink), 22, 30, 32, 36);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("F6C445")), 27, 35, 22, 26);
            c.G.FillEllipse(new SolidBrush(ink), 74, 30, 32, 36);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("F6C445")), 79, 35, 22, 26);
            c.G.FillEllipse(new SolidBrush(ink), 32, 40, 12, 16);
            c.G.FillEllipse(new SolidBrush(ink), 84, 40, 12, 16);
            // Cup, stem, base.
            c.Fill(Paint.Poly(34, 22, 94, 22, 90, 62, 76, 78, 52, 78, 38, 62), ink);
            c.Fill(Paint.Poly(39, 26, 89, 26, 86, 60, 74, 73, 54, 73, 42, 60), Paint.Hex("F6C445"));
            c.Fill(Paint.Poly(64, 26, 89, 26, 86, 60, 74, 73, 64, 73), Paint.Hex("E0A62E"));
            c.Fill(Paint.RoundRect(56, 74, 16, 18, 3), ink);
            c.Fill(Paint.RoundRect(42, 88, 44, 18, 5), ink);
            c.Fill(Paint.RoundRect(46, 92, 36, 10, 3), Paint.Hex("C47B3C"));
            // Red star on the cup.
            c.Fill(Paint.Poly(64, 32, 68, 42, 79, 42, 70, 49, 73, 60, 64, 53, 55, 60, 58, 49, 49, 42, 60, 42), Paint.Hex("E8453C"));
            c.Save(PU("ui_tab_challenge"));
        }
    }

    // ---------- Player: young pirate (teal bandana, white shirt, blue shorts) ----------
    // Walk cycle: player_0..3.
    static void Player(int f)
    {
        var bob = f % 2 == 1 ? -3f : 0f;
        var step = f == 0 ? 5f : f == 2 ? -5f : 0f;
        DrawPlayer("player_" + f, bob, step, 0f, false);
    }

    // Standing still: hero_idle_0..3 = breathing loop (head and body sink a little, bandana tails flutter), 4 = blink.
    static void PlayerIdle(int f)
    {
        float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
        float[] flutter = { 0f, 2f, 3f, 1f };
        var i = f == 4 ? 0 : f;
        DrawPlayer("hero_idle_" + f, breathe[i], 0f, flutter[i], f == 4);
    }

    static void DrawPlayer(string name, float bob, float step, float flutter, bool blink)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            // Back: bandana tails and legs
            c.Add(Paint.Poly(30, 40 + bob, 16, 34 + bob - flutter, 20, 48 + bob - flutter * 0.5f), Paint.Hex("1FB5A8"));
            c.Add(Paint.Poly(30, 44 + bob, 14 - flutter * 0.5f, 52 + bob + flutter * 0.4f, 24, 56 + bob), Paint.Hex("1FB5A8"));
            c.Add(Paint.Ellipse(54 + step, 112, 10, 7), Paint.Hex("7A4A2A"));
            c.Add(Paint.Ellipse(74 - step, 112, 10, 7), Paint.Hex("7A4A2A"));
            c.Add(Paint.RoundRect(50 + step * 0.6f, 96, 9, 14, 3), Paint.Hex("F6C9A0"));
            c.Add(Paint.RoundRect(69 - step * 0.6f, 96, 9, 14, 3), Paint.Hex("F6C9A0"));
            c.Flush();

            // Body: arms, shorts, shirt with a red sash
            c.Add(Paint.Ellipse(40, 84 + bob + step * 0.3f, 7, 9), Paint.Hex("F6C9A0"));
            c.Add(Paint.Ellipse(88, 84 + bob - step * 0.3f, 7, 9), Paint.Hex("F6C9A0"));
            c.Add(Paint.RoundRect(46, 88 + bob, 36, 14, 5), Paint.Hex("3A6FD8"));
            c.Add(Paint.RoundRect(44, 70 + bob, 40, 24, 9), Paint.Hex("FFFFFF"));
            c.Flush();
            c.Fill(Paint.RoundRect(45, 85 + bob, 38, 6, 3), Paint.Hex("E8443A"));

            // Head
            c.Add(Paint.Ellipse(64, 50 + bob, 30, 27), Paint.Hex("F6C9A0"));
            c.Flush();
            // Spiky dark hair under the bandana
            c.Add(Paint.Poly(36, 46 + bob, 40, 58 + bob, 46, 48 + bob, 52, 56 + bob, 58, 46 + bob, 50, 38 + bob), Paint.Hex("3B2A2A"));
            c.Add(Paint.Poly(92, 46 + bob, 88, 58 + bob, 84, 48 + bob, 80, 40 + bob), Paint.Hex("3B2A2A"));
            c.Flush();
            // Bandana
            var band = new GraphicsPath();
            band.AddArc(33, 20 + bob, 62, 48, 180, 180);
            band.CloseFigure();
            c.Add(band, Paint.Hex("1FB5A8"));
            c.Flush();
            c.Fill(Paint.Ellipse(50, 30 + bob, 3, 3), Color.White);
            c.Fill(Paint.Ellipse(64, 26 + bob, 3, 3), Color.White);
            c.Fill(Paint.Ellipse(78, 30 + bob, 3, 3), Color.White);

            // Face, looking right
            if (blink)
            {
                c.Smile(58, 53 + bob, 13, 4);   // closed eyes
                c.Smile(76, 53 + bob, 13, 4);
            }
            else
            {
                c.Eye(58, 55 + bob, 6.5f, 8.5f, 0.7f, 0.1f);
                c.Eye(76, 55 + bob, 6.5f, 8.5f, 0.7f, 0.1f);
            }
            c.Blush(50, 66 + bob);
            c.Blush(84, 66 + bob);
            c.Smile(68, 66 + bob, 14, 6);
            c.Save(P(name));
            // The idle frames also go to Art/UI for the Home hero page (prefabs never use the game atlas).
            if (name.StartsWith("hero_idle_")) c.Save(PU("ui_" + name));
            // The walk frames too: the hero walking in the patrol popup banner.
            if (name.StartsWith("player_")) c.Save(PU("ui_hero_walk_" + name.Substring(7)));
        }
    }

    // ---------- Crab (also the boss with crown and spikes) ----------
    static void Crab(string name, int f, int size, Color shell, bool king)
    {
        var s = size / 128f;
        using (var c = new Canvas(size, size, 3f * s))
        {
            // The king is drawn at 86% and centered, so its claws and legs keep a margin from the edges.
            var fit = king ? 0.86f : 1f;
            c.G.TranslateTransform(size * (1f - fit) / 2f, size * (1f - fit) / 2f);
            c.G.ScaleTransform(s * fit, s * fit);
            var claw = f == 0 ? 0f : -6f;
            var leg = f == 0 ? 0f : 3f;

            // Legs
            for (var i = 0; i < 3; i++)
            {
                var y = 78 + i * 8;
                var l = (i % 2 == 0 ? leg : -leg);
                c.Limb(Paint.Darker(shell, 0.1f), 5, 34, y, 18, y + 8 + l, 14, y + 18 + l);
                c.Limb(Paint.Darker(shell, 0.1f), 5, 94, y, 110, y + 8 - l, 114, y + 18 - l);
            }
            // Eye stalks
            c.Limb(shell, 5, 54, 56, 50, 36);
            c.Limb(shell, 5, 74, 56, 78, 36);
            // Arms + claws
            c.Limb(shell, 8, 34, 70, 24, 58 + claw);
            c.Limb(shell, 8, 94, 70, 104, 58 + claw);
            var open = f == 0 ? 40f : 15f;
            // Pincers: a circle with a wedge cut out at the top (GDI angles: 270 = up).
            c.Add(Paint.Pie(20, 48 + claw, 17, 270 + open / 2, 360 - open), shell);
            c.Add(Paint.Pie(108, 48 + claw, 17, 270 + open / 2, 360 - open), shell);
            c.Flush();

            // Body
            c.Add(Paint.Ellipse(64, 76, 42, 27), shell);
            if (king)
            {
                c.Add(Paint.Poly(30, 62, 26, 50, 40, 58), shell);
                c.Add(Paint.Poly(98, 62, 102, 50, 88, 58), shell);
            }
            c.Flush();
            c.Shine(50, 64, 12, 6, 90);
            c.Fill(Paint.Ellipse(44, 84, 3, 3), Paint.Lighter(shell, 0.4f));
            c.Fill(Paint.Ellipse(84, 86, 3, 3), Paint.Lighter(shell, 0.4f));

            // Eyes on stalks
            c.Eye(50, 34, 8, 9, 0.5f, 0.2f);
            c.Eye(78, 34, 8, 9, 0.5f, 0.2f);
            c.Brow(42, 22, 56, 27);
            c.Brow(86, 22, 72, 27);
            c.Smile(64, 84, 18, 6);

            if (king)
            {
                // Golden crown with jewels
                c.Add(Paint.Poly(44, 58, 44, 40, 52, 48, 58, 34, 64, 46, 70, 34, 76, 48, 84, 40, 84, 58), Paint.Hex("FFC93C"));
                c.Flush();
                c.Fill(Paint.Ellipse(64, 53, 4, 4), Paint.Hex("3A9BFF"));
                c.Fill(Paint.Ellipse(52, 54, 3, 3), Paint.Hex("FF4FA0"));
                c.Fill(Paint.Ellipse(76, 54, 3, 3), Paint.Hex("FF4FA0"));
            }
            c.Save(P(name));
        }
    }

    // ---------- Flying fish ----------
    static void FlyingFish(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var wing = f == 0 ? -18f : 8f;
            var body = Paint.Hex("3AA7F2");
            c.Add(Paint.Poly(26, 66, 6, 48, 12, 66, 6, 84), Paint.Hex("2B86D6"));
            c.Add(Paint.Poly(60, 58, 40, 34 + wing, 84, 52), Paint.Hex("8FE3FF"));
            c.Flush();
            c.Add(Paint.Ellipse(64, 66, 42, 19), body);
            c.Flush();
            c.Fill(Paint.Ellipse(66, 74, 30, 8), Paint.Hex("CFF4FF"));
            c.Add(Paint.Poly(56, 70, 48, 90 - wing * 0.4f, 70, 76), Paint.Hex("8FE3FF"));
            c.Flush();
            c.Shine(56, 58, 14, 5, 110);
            c.Eye(88, 62, 7, 8, 0.8f, 0f);
            c.Smile(100, 70, 8, 3);
            c.Save(P("enemy1_flyfish_" + f));
        }
    }

    // ---------- Poison spider (enemy type 11): white, purple markings, leaves a poison pool ----------
    // Front view like the crab. Frame 0 / 1 = legs stepping.
    static void Spider(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var white = Paint.Hex("F4F2FA");
            var leg = Paint.Hex("E2DDEE");
            var purple = Paint.Hex("9B3FD6");
            var step = f == 0 ? 4f : -4f;

            // Four legs a side: up to a knee above the body, then down to the ground.
            for (var i = 0; i < 4; i++)
            {
                var y = 62 + i * 8;
                var lift = (i % 2 == 0 ? step : -step);
                var kneeY = 36 + i * 10 + lift;
                var footY = 78 + i * 12 - lift * 0.5f;
                c.Limb(leg, 5, 40, y, 16 - i * 2, kneeY, 8 + i * 2, footY);
                c.Limb(leg, 5, 88, y, 112 + i * 2, kneeY - lift * 2f, 120 - i * 2, footY + lift);
            }
            // Purple bands on the knees.
            for (var i = 0; i < 4; i++)
            {
                var lift = (i % 2 == 0 ? step : -step);
                c.Fill(Paint.Ellipse(16 - i * 2, 36 + i * 10 + lift, 3.5f, 3.5f), purple);
                c.Fill(Paint.Ellipse(112 + i * 2, 36 + i * 10 - lift, 3.5f, 3.5f), purple);
            }

            // Round body.
            c.Add(Paint.Ellipse(64, 72, 34, 30), white);
            c.Flush();
            c.Shine(52, 56, 12, 7, 120);
            // Poison mark on the back: a purple hourglass.
            c.Fill(Paint.Poly(56, 48, 72, 48, 66, 56, 72, 64, 56, 64, 62, 56), purple);

            // Face: two big eyes, four small ones above, purple fangs, angry brows.
            c.Fill(Paint.Ellipse(52, 66, 3, 3), purple);
            c.Fill(Paint.Ellipse(76, 66, 3, 3), purple);
            c.Fill(Paint.Ellipse(58, 64, 2.5f, 2.5f), purple);
            c.Fill(Paint.Ellipse(70, 64, 2.5f, 2.5f), purple);
            c.Eye(54, 78, 8, 9, 0.3f, 0.3f);
            c.Eye(74, 78, 8, 9, -0.3f, 0.3f);
            c.Brow(45, 68, 59, 72);
            c.Brow(83, 68, 69, 72);
            c.Add(Paint.Poly(58, 90, 62, 90, 60, 99), purple);
            c.Add(Paint.Poly(66, 90, 70, 90, 68, 99), purple);
            c.Flush();
            c.Blush(44, 88);
            c.Blush(84, 88);
            c.Save(P("enemy11_spider_" + f));
        }
    }

    // ---------- Praying mantis (enemy type 12): green, folded scythe arms ----------
    // Front view like the crab. Frame 0 / 1 = scythes raised / swinging down a little, legs stepping.
    static void Mantis(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var green = Paint.Hex("74C94A");
            var dark = Paint.Hex("4E9A32");
            var light = Paint.Hex("B8EE7A");
            var swing = f == 0 ? 0f : 6f;
            var step = f == 0 ? 3f : -3f;

            // Walking legs (thin, behind the body).
            c.Limb(dark, 4, 54, 92, 34, 98 + step, 26, 116 + step);
            c.Limb(dark, 4, 74, 92, 94, 98 - step, 102, 116 - step);
            c.Limb(dark, 4, 56, 100, 42, 110 - step, 38, 124 - step);
            c.Limb(dark, 4, 72, 100, 86, 110 + step, 90, 124 + step);

            // Long abdomen, then the thorax.
            c.Add(Paint.Ellipse(64, 98, 14, 22), green);
            c.Add(Paint.Ellipse(64, 72, 9, 16), green);
            c.Flush();
            for (var i = 0; i < 3; i++) c.Line(dark, 2f, 54, 92 + i * 7, 74, 92 + i * 7);
            c.Shine(59, 92, 4, 8, 90);

            // Scythe arms: upper arm out, forearm folded up, blade with spikes.
            c.Limb(green, 7, 58, 66, 36, 62 + swing, 30, 40 + swing);
            c.Limb(green, 7, 70, 66, 92, 62 + swing, 98, 40 + swing);
            c.Add(Paint.Poly(30, 40 + swing, 22, 46 + swing, 30, 76 + swing, 36, 52 + swing), light);
            c.Add(Paint.Poly(98, 40 + swing, 106, 46 + swing, 98, 76 + swing, 92, 52 + swing), light);
            c.Flush();
            for (var i = 0; i < 3; i++)
            {
                var y = 50 + i * 8 + swing;
                c.Fill(Paint.Poly(27, y, 22, y + 2, 27, y + 4), Paint.Hex("2F5E1F"));
                c.Fill(Paint.Poly(101, y, 106, y + 2, 101, y + 4), Paint.Hex("2F5E1F"));
            }

            // Antennae.
            c.Line(Paint.Ink, 2.5f, 58, 34, 50, 18, 42, 10);
            c.Line(Paint.Ink, 2.5f, 70, 34, 78, 18, 86, 10);

            // Triangular head with big bulging eyes on its corners.
            c.Add(Paint.Poly(40, 38, 88, 38, 64, 64), green);
            c.Flush();
            c.Eye(44, 38, 9, 9, 0.4f, 0.3f);
            c.Eye(84, 38, 9, 9, -0.4f, 0.3f);
            c.Brow(38, 27, 52, 32);
            c.Brow(90, 27, 76, 32);
            c.Fill(Paint.Poly(60, 54, 68, 54, 64, 60), Paint.Hex("2F5E1F")); // little mouth
            c.Save(P("enemy12_mantis_" + f));
        }
    }

    // ---------- Lightning orb companion: frames 0-3 crackling idle, 4 = bright flash when it strikes ----------
    static void LightningOrb(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var strike = f == 4;
            const float cx = 64, cy = 64;
            // Soft aura.
            c.Fill(Paint.Ellipse(cx, cy, strike ? 58 : 50, strike ? 58 : 50), Color.FromArgb(strike ? 110 : 60, 120, 200, 255));
            c.Fill(Paint.Ellipse(cx, cy, strike ? 48 : 42, strike ? 48 : 42), Color.FromArgb(strike ? 120 : 70, 160, 225, 255));
            // The sphere.
            c.Add(Paint.Ellipse(cx, cy, 34, 34), strike ? Paint.Hex("BFEAFF") : Paint.Hex("4FB4FF"));
            c.Flush();
            c.Fill(Paint.Ellipse(cx, cy + 6, 26, 22), Color.FromArgb(70, 20, 80, 200));
            // Lightning inside, turning a little each frame.
            var rnd = new Random(5 + f * 17);
            var turn = f * 0.8;
            for (var k = 0; k < 3; k++)
            {
                var a = turn + k * Math.PI * 2 / 3;
                var pts = new List<float> { cx, cy };
                for (var s = 1; s <= 3; s++)
                {
                    var r = s * 9.5f;
                    var aa = a + (rnd.NextDouble() - 0.5) * 0.7;
                    pts.Add(cx + (float)Math.Cos(aa) * r);
                    pts.Add(cy + (float)Math.Sin(aa) * r);
                }
                using (var pen = new Pen(Color.FromArgb(255, 255, 238, 120), 3.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    for (var s = 0; s + 3 < pts.Count; s += 2) c.G.DrawLine(pen, pts[s], pts[s + 1], pts[s + 2], pts[s + 3]);
            }
            c.Fill(Paint.Ellipse(cx, cy, 6, 6), Color.FromArgb(240, 255, 255, 230));
            c.Shine(cx - 12, cy - 16, 11, 6, 150);
            // Cute face.
            c.Eye(cx - 11, cy + 2, 6, 7, 0.2f, 0.2f);
            c.Eye(cx + 11, cy + 2, 6, 7, -0.2f, 0.2f);
            c.Smile(cx, cy + 14, 9, 3);
            // Sparks jumping off the surface.
            for (var k = 0; k < (strike ? 6 : 3); k++)
            {
                var a = turn * 1.7 + k * Math.PI * 2 / (strike ? 6 : 3) + 0.4;
                var x0 = cx + (float)Math.Cos(a) * 36;
                var y0 = cy + (float)Math.Sin(a) * 36;
                var x1 = cx + (float)Math.Cos(a + 0.15) * 46;
                var y1 = cy + (float)Math.Sin(a + 0.15) * 46;
                var x2 = cx + (float)Math.Cos(a - 0.1) * 54;
                var y2 = cy + (float)Math.Sin(a - 0.1) * 54;
                using (var pen = new Pen(Color.FromArgb(255, 255, 238, 120), 3f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    c.G.DrawLines(pen, new[] { new PointF(x0, y0), new PointF(x1, y1), new PointF(x2, y2) });
            }
            c.Save(P("companion_lightningorb_" + f));
        }
    }

    // ---------- Laser soldier companion: frames 0-3 idle (breathing), 4 = blink. Rifle drawn separately. ----------
    static void LaserSoldier(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("F6C9A0");
            var camo = Paint.Hex("5E8C4A");
            var camoDark = Paint.Hex("3F6533");
            var camoLight = Paint.Hex("9CC27A");
            var boots = Paint.Hex("3A3430");
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var blink = f == 4;

            // Power pack on the back (blue glow), legs, boots.
            c.Add(Paint.RoundRect(30, 72 + bob, 18, 26, 5), Paint.Hex("6E7684"));
            c.Flush();
            c.Fill(Paint.RoundRect(35, 78 + bob, 8, 14, 3), Paint.Hex("5AC8FF"));
            c.Fill(Paint.RoundRect(37, 80 + bob, 4, 10, 2), Paint.Hex("D6F3FF"));
            c.Add(Paint.Ellipse(54, 114, 10, 6), boots);
            c.Add(Paint.Ellipse(76, 114, 10, 6), boots);
            c.Add(Paint.RoundRect(49, 98, 10, 14, 3), camoDark);
            c.Add(Paint.RoundRect(69, 98, 10, 14, 3), camoDark);
            c.Flush();
            // Body: camo vest with belt and a blue badge.
            c.Add(Paint.RoundRect(44, 72 + bob, 40, 30 - bob * 0.5f, 10), camo);
            c.Flush();
            c.Fill(Paint.Ellipse(54, 82 + bob, 5, 4), camoDark);
            c.Fill(Paint.Ellipse(72, 90 + bob, 6, 4), camoDark);
            c.Fill(Paint.Ellipse(62, 94 + bob, 4, 3), camoLight);
            c.Fill(Paint.RoundRect(44, 96 + bob * 0.5f, 40, 5, 2), Paint.Hex("3A3430"));
            c.Fill(Paint.Ellipse(74, 80 + bob, 3.5f, 3.5f), Paint.Hex("5AC8FF"));

            // Head.
            var hy = 50 + bob;
            c.Add(Paint.Ellipse(64, hy, 28, 25), skin);
            c.Flush();
            // Camo helmet with goggles pushed up on it, a headset on the side.
            var helmet = new GraphicsPath();
            helmet.AddArc(34, hy - 34, 60, 50, 180, 180);
            helmet.CloseFigure();
            c.Add(helmet, camo);
            c.Add(Paint.RoundRect(32, hy - 12, 66, 8, 4), camoDark);
            c.Flush();
            c.Fill(Paint.Ellipse(48, hy - 24, 6, 4), camoDark);
            c.Fill(Paint.Ellipse(84, hy - 18, 5, 4), camoLight);
            c.Add(Paint.RoundRect(50, hy - 22, 40, 11, 5), Paint.Hex("3C4250"));
            c.Flush();
            c.Fill(Paint.Ellipse(61, hy - 16.5f, 7, 4), Paint.Hex("5AC8FF"));
            c.Fill(Paint.Ellipse(79, hy - 16.5f, 7, 4), Paint.Hex("5AC8FF"));
            c.Fill(Paint.Ellipse(59, hy - 18, 2.5f, 1.5f), Color.White);
            c.Fill(Paint.Ellipse(77, hy - 18, 2.5f, 1.5f), Color.White);
            c.Add(Paint.Ellipse(38, hy + 2, 6, 8), Paint.Hex("3C4250"));
            c.Flush();
            c.Line(Paint.Hex("3C4250"), 2.5f, 40, hy + 8, 50, hy + 16);

            // Face, looking right, determined.
            if (blink)
            {
                c.Smile(60, hy + 4, 11, 4);
                c.Smile(77, hy + 4, 11, 4);
            }
            else
            {
                c.Eye(60, hy + 5, 5.5f, 7.5f, 0.7f, 0.1f);
                c.Eye(77, hy + 5, 5.5f, 7.5f, 0.7f, 0.1f);
            }
            c.Brow(54, hy - 3, 64, hy - 1);
            c.Brow(72, hy - 1, 82, hy - 3);
            c.Blush(52, hy + 15);
            c.Blush(86, hy + 15);
            c.Line(Paint.Ink, 2.5f, 66, hy + 16, 75, hy + 15);

            // Hands in front, where the rifle is held.
            c.Add(Paint.Ellipse(80, 86 + bob, 6, 6), skin);
            c.Add(Paint.Ellipse(90, 84 + bob, 6, 6), skin);
            c.Flush();
            c.Save(P("companion_lasersoldier_" + f));
        }
    }

    // Laser rifle pointing right: white body, blue energy coils, glowing emitter at the tip.
    static void LaserRifle()
    {
        using (var c = new Canvas(160, 64, 3f))
        {
            var white = Paint.Hex("E8ECF3");
            var grey = Paint.Hex("8C95A6");
            var dark = Paint.Hex("3C4250");
            c.Add(Paint.RoundRect(8, 24, 26, 14, 5), grey);            // stock
            c.Add(Paint.RoundRect(38, 36, 11, 20, 3), dark);           // grip
            c.Add(Paint.RoundRect(30, 18, 76, 22, 8), white);          // body
            c.Add(Paint.RoundRect(102, 22, 38, 12, 4), grey);          // barrel
            c.Add(Paint.RoundRect(52, 10, 30, 9, 3), dark);            // scope
            c.Flush();
            for (var i = 0; i < 3; i++)                                // energy coils
            {
                var x = 64 + i * 13;
                c.Fill(Paint.RoundRect(x, 20, 7, 18, 3), Paint.Hex("3FA9FF"));
                c.Fill(Paint.RoundRect(x + 2, 22, 3, 14, 1.5f), Paint.Hex("CFF0FF"));
            }
            c.Fill(Paint.Ellipse(67, 14, 5, 2.5f), Paint.Hex("5AC8FF"));    // scope lens
            c.Fill(Paint.Ellipse(146, 28, 12, 12), Color.FromArgb(90, 90, 190, 255)); // emitter glow
            c.Add(Paint.RoundRect(136, 20, 10, 16, 3), dark);
            c.Flush();
            c.Fill(Paint.Ellipse(146, 28, 5, 6), Paint.Hex("BFEAFF"));
            c.Shine(56, 24, 18, 3, 120);
            c.Save(P("weapon_laserrifle"));
        }
    }

    // ---------- Kangaroo boxer: frames 0-3 bouncing on its toes (gloves up), 4 = punching, 5 = blink ----------
    static void KangarooBoxer(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            float[] bounce = { 0f, -2f, -3.5f, -2f };
            var bob = f <= 3 ? bounce[f] : 0f;
            KangarooFigure(c, Paint.Hex("C98A55"), Paint.Hex("F2D7B0"), Paint.Hex("E0302A"), Color.White,
                f == 4 ? 2 : 0, bob, f == 5, false, f);
            c.Save(P("companion_kangaroo_" + f));
        }
    }

    // ---------- Bolt kangaroo (fusion): frames 0-3 idle (sparks on the gloves), 4 = running, 5 = punching, 6 = blink ----------
    // A kangaroo superhero of our own: tan fur, red bodysuit, short cape, orange mask, belt, boots and gloves, white star
    // on an orange shield. Orange sparks.
    static void BoltKangaroo(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            float[] bounce = { 0f, -2f, -3.5f, -2f };
            var bob = f <= 3 ? bounce[f] : 0f;
            var pose = f == 4 ? 1 : f == 5 ? 2 : 0;
            if (pose == 1)
            {
                // Speed lines behind it.
                using (var pen = new Pen(Color.FromArgb(160, 255, 140, 50), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    c.G.DrawLine(pen, 4, 60, 30, 60);
                    c.G.DrawLine(pen, 8, 78, 30, 78);
                    c.G.DrawLine(pen, 2, 96, 24, 96);
                }
            }
            KangarooFigure(c, Paint.Hex("C98A55"), Paint.Hex("F2D7B0"), Paint.Hex("FF8A2A"), Paint.Hex("FFF4E6"),
                pose, bob, f == 6, true, f);
            c.Save(P("companion_boltkangaroo_" + f));
        }
    }

    // Kangaroo facing right. pose: 0 = guard (gloves up), 1 = running (leaning forward), 2 = right punch out.
    static void KangarooFigure(Canvas c, Color fur, Color belly, Color glove, Color cuff, int pose, float bob, bool blink,
        bool electric, int frame)
    {
        var dark = Paint.Darker(fur, 0.18f);
        var lean = pose == 1 ? 9f : pose == 2 ? 4f : 0f;
        // Hero version (electric): red bodysuit over the body, haunch and arms; orange boots.
        var suit = electric ? Paint.Hex("D2302A") : fur;
        var accent = Paint.Hex("FF8A2A");
        var feet = electric ? accent : dark;
        var bx = 62 + lean * 0.6f;

        if (electric)
        {
            // Short cape behind, flying back more when it runs.
            var flutter = pose == 1 ? 14f : (frame % 2) * 3f;
            c.Add(Paint.Smooth(bx - 6, 66 + bob, bx - 22 - flutter, 80 + bob, bx - 30 - flutter, 102 + bob - flutter * 0.4f,
                bx - 12, 98 + bob, bx + 2, 72 + bob), Paint.Darker(suit, 0.25f));
            c.Flush();
        }

        // Tail, feet, haunch.
        c.Add(Paint.Smooth(44, 98 + bob, 24, 106, 10, 116, 16, 120, 32, 114, 50, 106 + bob), dark);
        if (pose == 1)
        {
            c.Add(Paint.Ellipse(40, 112, 15, 5), feet);
            c.Add(Paint.Ellipse(90, 116, 15, 5), feet);
        }
        else
        {
            c.Add(Paint.Ellipse(52, 117, 16, 5), feet);
            c.Add(Paint.Ellipse(78, 117, 16, 5), feet);
        }
        c.Add(Paint.Ellipse(58 + lean * 0.3f, 101 + bob, 17, 14), suit);
        c.Flush();

        // Body.
        c.Add(Paint.Ellipse(bx, 82 + bob, 19, 22), suit);
        c.Flush();
        if (electric)
        {
            // Belt, and the emblem: a white star on an orange shield.
            c.Fill(Paint.RoundRect(bx - 18, 92 + bob, 36, 5, 2), accent);
            c.Fill(Paint.RoundRect(bx + 1, 91 + bob, 7, 7, 2), Paint.Hex("FFD27A"));
            c.Add(Paint.Poly(bx - 5, 70 + bob, bx + 15, 70 + bob, bx + 15, 80 + bob, bx + 5, 88 + bob, bx - 5, 80 + bob), accent);
            c.Flush();
            c.Fill(Paint.Star(bx + 5, 78 + bob, 6.5f, 2.8f, 5, -90f), Color.White);
        }
        else
        {
            c.Fill(Paint.Ellipse(bx + 4, 88 + bob, 11, 15), belly);
        }

        // Head with long ears.
        var hx = 66 + lean;
        var hy = 46 + bob;
        c.Add(Paint.Smooth(hx - 15, hy - 10, hx - 22, hy - 36, hx - 14, hy - 42, hx - 6, hy - 14), fur);
        c.Add(Paint.Smooth(hx + 1, hy - 14, hx + 1, hy - 40, hx + 10, hy - 43, hx + 11, hy - 14), fur);
        c.Flush();
        var inner = Paint.Hex("F3A9A0");
        c.Fill(Paint.Smooth(hx - 14, hy - 16, hx - 18, hy - 33, hx - 14, hy - 37, hx - 9, hy - 18), inner);
        c.Fill(Paint.Smooth(hx + 4, hy - 18, hx + 4, hy - 36, hx + 8, hy - 38, hx + 8, hy - 18), inner);
        c.Add(Paint.Ellipse(hx, hy, 22, 19), fur);
        c.Add(Paint.Ellipse(hx + 16, hy + 7, 11, 8), belly);
        c.Flush();
        c.Fill(Paint.Ellipse(hx + 25, hy + 4, 3.5f, 2.6f), Paint.Ink);
        if (electric)
        {
            // Orange domino mask across the eyes, tails flying back.
            c.Add(Paint.Poly(hx - 14, hy - 4, hx - 26, hy - 9, hx - 24, hy + 1), accent);
            c.Add(Paint.RoundRect(hx - 8, hy - 9, 31, 13, 6), accent);
            c.Flush();
        }
        if (blink)
        {
            c.Smile(hx + 2, hy, 10, 4);
            c.Smile(hx + 15, hy - 1, 9, 4);
        }
        else
        {
            c.Eye(hx + 2, hy - 1, 5f, 7f, 0.8f, 0f);
            c.Eye(hx + 15, hy - 2, 4.5f, 6.5f, 0.8f, 0f);
        }
        c.Brow(hx - 4, hy - 10, hx + 6, hy - 8);
        c.Brow(hx + 11, hy - 9, hx + 19, hy - 11);
        c.Blush(hx - 7, hy + 8);
        c.Line(Paint.Ink, 2.5f, hx + 13, hy + 13, hx + 21, hy + 12);

        // Arms and gloves.
        if (pose == 2)
        {
            Glove(c, bx + 8, 72 + bob, glove, cuff, 0.9f);
            c.Limb(suit, 8, bx + 10, 80 + bob, bx + 30, 76 + bob, bx + 40, 75 + bob);
            Glove(c, bx + 48, 75 + bob, glove, cuff, 1.15f);
        }
        else if (pose == 1)
        {
            Glove(c, bx - 6, 84 + bob, glove, cuff, 0.95f);
            Glove(c, bx + 24, 76 + bob, glove, cuff, 1f);
        }
        else
        {
            Glove(c, bx + 12, 70 + bob, glove, cuff, 0.95f);
            Glove(c, bx + 24, 78 + bob, glove, cuff, 1f);
        }

        if (electric)
        {
            // Little sparks crackling around the gloves (shape changes each frame).
            var rnd = new Random(1234 + frame * 17);
            var gx = pose == 2 ? bx + 48 : bx + 24;
            var gy = pose == 2 ? 75 + bob : 76 + bob;
            for (var k = 0; k < 3; k++)
            {
                var a = rnd.NextDouble() * Math.PI * 2;
                var x1 = gx + (float)Math.Cos(a) * 11;
                var y1 = gy + (float)Math.Sin(a) * 10;
                var x2 = x1 + (float)Math.Cos(a) * 7 + (float)(rnd.NextDouble() - 0.5) * 6;
                var y2 = y1 + (float)Math.Sin(a) * 7 + (float)(rnd.NextDouble() - 0.5) * 6;
                var x3 = x2 + (float)Math.Cos(a) * 6;
                var y3 = y2 + (float)Math.Sin(a) * 6;
                using (var glow = new Pen(Color.FromArgb(140, 255, 130, 40), 5f) { LineJoin = LineJoin.Round })
                    c.G.DrawLines(glow, new[] { new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3) });
                using (var core = new Pen(Color.White, 2f) { LineJoin = LineJoin.Round })
                    c.G.DrawLines(core, new[] { new PointF(x1, y1), new PointF(x2, y2), new PointF(x3, y3) });
            }
        }
    }

    // Boxing glove facing right, cuff on the left.
    static void Glove(Canvas c, float x, float y, Color glove, Color cuff, float s)
    {
        c.Add(Paint.RoundRect(x - 13 * s, y - 6 * s, 7 * s, 12 * s, 2.5f * s), cuff);
        c.Add(Paint.Ellipse(x, y, 9.5f * s, 8.5f * s), glove);
        c.Add(Paint.Ellipse(x - 2 * s, y + 6 * s, 5 * s, 3.5f * s), glove);
        c.Flush();
        c.Shine(x + 1 * s, y - 4 * s, 4 * s, 2.2f * s, 170);
    }

    // The punched-out fist: big red boxing glove pointing right, white cuff and laces.
    static void BoxingGlove()
    {
        using (var c = new Canvas(96, 64, 3f))
        {
            var red = Paint.Hex("E0302A");
            c.Add(Paint.RoundRect(14, 18, 18, 28, 5), Color.White);
            c.Add(Paint.Smooth(30, 14, 56, 8, 80, 16, 86, 32, 80, 48, 56, 54, 30, 50), red);
            c.Add(Paint.Ellipse(52, 48, 13, 7), red);
            c.Flush();
            c.Line(Paint.Darker(red, 0.35f), 2.5f, 58, 42, 76, 40);
            c.Line(Paint.Hex("B8BCC8"), 2f, 18, 26, 28, 30);
            c.Line(Paint.Hex("B8BCC8"), 2f, 18, 34, 28, 38);
            c.Shine(62, 22, 12, 5, 170);
            c.Save(P("projectile_boxingglove"));
        }
    }

    // ---------- Storm owl (thunder god): frames 0-3 hovering on a storm cloud (wings flap), 4 = calling the storm, 5 = blink ----------
    static void StormOwl(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var body = Paint.Hex("6A5FB0");
            var light = Paint.Hex("B9B2EA");
            var cloud = Paint.Hex("C9CDE0");
            float[] flaps = { 0f, -6f, -11f, -6f };
            var cast = f == 4;
            var flap = f <= 3 ? flaps[f] : 0f;
            var bob = f <= 3 ? flaps[f] * 0.15f : -2f;

            // Storm cloud it rides on.
            c.Add(Paint.Ellipse(44, 108, 18, 11), cloud);
            c.Add(Paint.Ellipse(84, 108, 18, 11), cloud);
            c.Add(Paint.Ellipse(64, 104, 22, 14), cloud);
            c.Flush();
            c.Fill(Paint.Ellipse(64, 112, 34, 4), Paint.Hex("A2A8C4"));

            // Wings.
            if (cast)
            {
                c.Add(Paint.Smooth(42, 70, 18, 40, 24, 32, 46, 60), Paint.Darker(body, 0.1f));
                c.Add(Paint.Smooth(86, 70, 110, 40, 104, 32, 82, 60), Paint.Darker(body, 0.1f));
            }
            else
            {
                c.Add(Paint.Smooth(42, 66 + bob, 22, 78 + flap, 26, 96 + flap * 0.5f, 44, 90 + bob), Paint.Darker(body, 0.1f));
                c.Add(Paint.Smooth(86, 66 + bob, 106, 78 + flap, 102, 96 + flap * 0.5f, 84, 90 + bob), Paint.Darker(body, 0.1f));
            }
            c.Flush();

            // Body with ear tufts.
            c.Add(Paint.Poly(42, 52 + bob, 44, 30 + bob, 56, 44 + bob), body);
            c.Add(Paint.Poly(86, 52 + bob, 84, 30 + bob, 72, 44 + bob), body);
            c.Add(Paint.Ellipse(64, 72 + bob, 26, 29), body);
            c.Flush();
            c.Fill(Paint.Ellipse(64, 88 + bob, 15, 12), light);
            for (var k = 0; k < 3; k++)
                c.Line(Paint.Darker(light, 0.25f), 2f, 56 + k * 8, 84 + bob, 59 + k * 8, 88 + bob, 62 + k * 8, 84 + bob);

            // Face disc, eyes, beak.
            c.Fill(Paint.Ellipse(55, 62 + bob, 12, 11), light);
            c.Fill(Paint.Ellipse(73, 62 + bob, 12, 11), light);
            if (f == 5)
            {
                c.Smile(55, 62 + bob, 11, 4);
                c.Smile(73, 62 + bob, 11, 4);
            }
            else if (cast)
            {
                // Eyes blazing with storm light.
                c.Fill(Paint.Ellipse(55, 62 + bob, 8, 8), Paint.Hex("2B2550"));
                c.Fill(Paint.Ellipse(73, 62 + bob, 8, 8), Paint.Hex("2B2550"));
                c.Fill(Paint.Ellipse(55, 62 + bob, 5, 5), Paint.Hex("E9FBFF"));
                c.Fill(Paint.Ellipse(73, 62 + bob, 5, 5), Paint.Hex("E9FBFF"));
            }
            else
            {
                c.Eye(55, 62 + bob, 7f, 8f, 0.2f, 0.1f);
                c.Eye(73, 62 + bob, 7f, 8f, 0.2f, 0.1f);
            }
            c.Brow(46, 52 + bob, 58, 55 + bob);
            c.Brow(70, 55 + bob, 82, 52 + bob);
            c.Add(Paint.Poly(60, 68 + bob, 68, 68 + bob, 64, 77 + bob), Paint.Hex("F2B13C"));
            c.Flush();

            // Gold bolt badge on the chest.
            c.Fill(Paint.Poly(66, 92 + bob, 60, 101 + bob, 64, 101 + bob, 61, 109 + bob, 70, 98 + bob, 66, 98 + bob, 69, 92 + bob),
                Paint.Hex("FFE36B"));

            if (cast)
            {
                // Bolts crackling over its raised wings.
                using (var glow = new Pen(Color.FromArgb(140, 170, 160, 255), 6f) { LineJoin = LineJoin.Round })
                using (var core = new Pen(Color.White, 2.5f) { LineJoin = LineJoin.Round })
                {
                    var a = new[] { new PointF(24, 30), new PointF(30, 18), new PointF(24, 12), new PointF(30, 2) };
                    var b = new[] { new PointF(104, 30), new PointF(98, 18), new PointF(104, 12), new PointF(98, 2) };
                    var m = new[] { new PointF(64, 26), new PointF(60, 16), new PointF(67, 10), new PointF(63, 0) };
                    c.G.DrawLines(glow, a); c.G.DrawLines(core, a);
                    c.G.DrawLines(glow, b); c.G.DrawLines(core, b);
                    c.G.DrawLines(glow, m); c.G.DrawLines(core, m);
                }
            }
            c.Save(P("companion_stormowl_" + f));
        }
    }

    // ---------- Crimson Mech (fusion): frames 0-3 hovering (thruster flames flicker), 4 = firing (chest core blazing) ----------
    static void RedMech(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var red = Paint.Hex("D9342B");
            var redDark = Paint.Hex("9E1F1A");
            var steel = Paint.Hex("A7B0BD");
            var steelDark = Paint.Hex("5D6573");
            var cyan = Paint.Hex("7FE0FF");
            var firing = f == 4;
            float[] flames = { 10f, 14f, 8f, 12f, 16f };
            var flame = flames[f];

            // Thruster flames under the boots.
            c.Fill(Paint.Poly(46, 110, 58, 110, 52, 110 + flame), Color.FromArgb(200, 120, 200, 255));
            c.Fill(Paint.Poly(70, 110, 82, 110, 76, 110 + flame), Color.FromArgb(200, 120, 200, 255));
            c.Fill(Paint.Poly(49, 110, 55, 110, 52, 106 + flame * 0.6f), Color.FromArgb(230, 230, 250, 255));
            c.Fill(Paint.Poly(73, 110, 79, 110, 76, 106 + flame * 0.6f), Color.FromArgb(230, 230, 250, 255));
            // Legs and boots.
            c.Add(Paint.RoundRect(47, 92, 11, 12, 3), steelDark);
            c.Add(Paint.RoundRect(70, 92, 11, 12, 3), steelDark);
            c.Add(Paint.RoundRect(43, 100, 18, 11, 4), red);
            c.Add(Paint.RoundRect(67, 100, 18, 11, 4), red);
            c.Flush();
            // Arms at the sides, steel hands.
            c.Add(Paint.RoundRect(28, 66, 12, 24, 5), red);
            c.Add(Paint.RoundRect(88, 66, 12, 24, 5), red);
            c.Add(Paint.Ellipse(34, 92, 6, 5), steel);
            c.Add(Paint.Ellipse(94, 92, 6, 5), steel);
            c.Flush();
            // Torso with steel side panels and a belt.
            c.Add(Paint.RoundRect(38, 60, 52, 36, 12), red);
            c.Flush();
            c.Fill(Paint.RoundRect(38, 66, 8, 24, 3), steel);
            c.Fill(Paint.RoundRect(82, 66, 8, 24, 3), steel);
            c.Fill(Paint.RoundRect(42, 88, 44, 6, 2), steelDark);
            c.Fill(Paint.Ellipse(64, 91, 3, 2), Paint.Hex("FFD24A"));
            // Chest core: a glowing hexagon.
            var glow = firing ? 150 : 80;
            var hexR = firing ? 13f : 11f;
            var hex = new List<float>();
            for (var k = 0; k < 6; k++)
            {
                var a = k * Math.PI / 3 + Math.PI / 6;
                hex.Add(64 + (float)Math.Cos(a) * hexR);
                hex.Add(76 + (float)Math.Sin(a) * hexR);
            }
            c.Fill(Paint.Ellipse(64, 76, hexR + (firing ? 12 : 7), hexR + (firing ? 12 : 7)), Color.FromArgb(glow, 110, 200, 255));
            c.Add(Paint.Poly(hex.ToArray()), firing ? Paint.Hex("E8FAFF") : cyan);
            c.Flush();
            c.Fill(Paint.Ellipse(64, 76, hexR * 0.45f, hexR * 0.45f), Color.White);
            // Shoulder pads with yellow lights.
            c.Add(Paint.Ellipse(36, 62, 13, 10), redDark);
            c.Add(Paint.Ellipse(92, 62, 13, 10), redDark);
            c.Flush();
            c.Fill(Paint.Ellipse(32, 60, 3, 2.5f), Paint.Hex("FFD24A"));
            c.Fill(Paint.Ellipse(96, 60, 3, 2.5f), Paint.Hex("FFD24A"));
            // Helmet: rounded block with ear fins, one glowing visor band, an antenna.
            c.Line(steelDark, 3f, 72, 22, 76, 10);
            c.Fill(Paint.Ellipse(76, 9, 4, 4), firing ? Color.White : cyan);
            c.Add(Paint.Poly(36, 40, 30, 30, 40, 34), steel);
            c.Add(Paint.Poly(92, 40, 98, 30, 88, 34), steel);
            c.Add(Paint.RoundRect(40, 22, 48, 38, 15), red);
            c.Flush();
            c.Fill(Paint.RoundRect(44, 46, 40, 10, 4), redDark);
            c.Fill(Paint.RoundRect(45, 34, 38, 10, 5), Paint.Hex("1E2A3A"));
            c.Fill(Paint.RoundRect(48, 36, 32, 6, 3), firing ? Color.White : cyan);
            c.Fill(Paint.Ellipse(74, 39, 4, 2), Color.White);
            c.Shine(54, 28, 10, 4, 110);
            c.Shine(48, 66, 6, 3, 80);
            c.Save(P("companion_redmech_" + f));
        }
    }

    // ---------- Chapter 2 bosses, their minions and skill pictures ----------
    static void Chapter2BossArt()
    {
        for (var f = 0; f < 2; f++) FlytrapQueen(f);
        for (var f = 0; f < 2; f++) MushroomKing(f);
        for (var f = 0; f < 2; f++) FlytrapSprout(f);
        for (var f = 0; f < 2; f++) Mushling(f);
        RootThorn();
        RootMycelium();
        Seed();
        Spore();
    }

    // Half of an ellipse with its flat side on y = cy: the top half (upper = true) or the bottom half.
    static GraphicsPath HalfEllipse(float cx, float cy, float rx, float ry, bool upper)
    {
        var pts = new List<float>();
        for (var k = 0; k <= 16; k++)
        {
            var a = Math.PI * k / 16;
            pts.Add(cx + (float)Math.Cos(a) * rx);
            pts.Add(cy + (upper ? -1f : 1f) * (float)Math.Sin(a) * ry);
        }
        return Paint.Poly(pts.ToArray());
    }

    // Boss: a giant carnivorous plant. Frame 0 = jaws wide open, 1 = half closed.
    static void FlytrapQueen(int f)
    {
        using (var c = new Canvas(256, 256, 4f))
        {
            var leaf = Paint.Hex("3F9A3A");
            var green = Paint.Hex("5CBF48");
            var stem = Paint.Hex("3E8A35");
            // Big leaves at the foot.
            c.Add(Paint.Smooth(128, 236, 50, 222, 14, 196, 70, 200), leaf);
            c.Add(Paint.Smooth(128, 236, 206, 222, 242, 196, 186, 200), leaf);
            c.Add(Paint.Smooth(128, 240, 84, 236, 40, 236, 92, 222), Paint.Darker(leaf, 0.1f));
            c.Add(Paint.Smooth(128, 240, 172, 236, 216, 236, 164, 222), Paint.Darker(leaf, 0.1f));
            c.Flush();
            c.Line(Paint.Darker(leaf, 0.3f), 3f, 124, 232, 70, 206, 24, 198);
            c.Line(Paint.Darker(leaf, 0.3f), 3f, 132, 232, 186, 206, 232, 198);
            // Thick stem with two small leaves.
            c.Limb(stem, 22, 128, 236, 120, 196, 132, 158);
            c.Add(Paint.Smooth(124, 200, 96, 186, 82, 192, 104, 202), green);
            c.Add(Paint.Smooth(130, 186, 158, 172, 172, 178, 150, 190), green);
            c.Flush();

            // The head: two jaws around a pink mouth.
            var open = f == 0 ? 1f : 0.55f;
            const float hx = 128, hy = 98;
            var jaw = 64f;
            var upperY = hy - 14 * open;
            var lowerY = hy + 14 * open;
            c.Add(Paint.Pie(hx, lowerY, jaw, 5, 170), green);
            c.Add(Paint.Pie(hx, upperY, jaw, 185, 170), green);
            c.Flush();
            c.Fill(HalfEllipse(hx, lowerY, jaw - 8, 22, false), Paint.Hex("D9406E"));
            c.Fill(HalfEllipse(hx, upperY, jaw - 8, 22, true), Paint.Hex("D9406E"));
            c.Fill(Paint.Ellipse(hx, hy, 40, 10 * open + 4), Paint.Hex("7A1033")); // throat
            // Teeth along both lips.
            for (var i = 0; i < 9; i++)
            {
                var x = hx - 52 + i * 13;
                c.Fill(Paint.Poly(x - 4, upperY + 2, x + 4, upperY + 2, x, upperY + 14), Color.White);
                c.Fill(Paint.Poly(x + 2, lowerY - 2, x + 10, lowerY - 2, x + 6, lowerY - 14), Color.White);
            }
            // Red spots on the jaws, spikes on the rims.
            c.Fill(Paint.Ellipse(hx - 34, upperY - 30, 7, 5), Paint.Hex("E5483B"));
            c.Fill(Paint.Ellipse(hx + 30, upperY - 36, 6, 4), Paint.Hex("E5483B"));
            c.Fill(Paint.Ellipse(hx + 38, lowerY + 30, 7, 5), Paint.Hex("E5483B"));
            c.Fill(Paint.Ellipse(hx - 28, lowerY + 36, 6, 4), Paint.Hex("E5483B"));
            for (var i = 0; i < 7; i++)
            {
                var a = (200 + i * 23) * Math.PI / 180;
                var x0 = hx + (float)Math.Cos(a) * jaw;
                var y0 = upperY + (float)Math.Sin(a) * jaw;
                c.Line(Paint.Hex("2E6B2A"), 3f, x0, y0, x0 + (float)Math.Cos(a) * 12, y0 + (float)Math.Sin(a) * 12);
            }
            // Crown of red petals on top, angry yellow eyes.
            c.Add(Paint.Poly(hx - 26, upperY - 58, hx - 34, upperY - 84, hx - 12, upperY - 66), Paint.Hex("E5483B"));
            c.Add(Paint.Poly(hx - 8, upperY - 62, hx, upperY - 92, hx + 8, upperY - 62), Paint.Hex("E5483B"));
            c.Add(Paint.Poly(hx + 26, upperY - 58, hx + 34, upperY - 84, hx + 12, upperY - 66), Paint.Hex("E5483B"));
            c.Flush();
            c.Fill(Paint.Ellipse(hx - 24, upperY - 40, 11, 9), Paint.Hex("FFE15A"));
            c.Fill(Paint.Ellipse(hx + 24, upperY - 40, 11, 9), Paint.Hex("FFE15A"));
            c.Fill(Paint.Ellipse(hx - 22, upperY - 39, 4, 6), Paint.Ink);
            c.Fill(Paint.Ellipse(hx + 22, upperY - 39, 4, 6), Paint.Ink);
            c.Line(Paint.Ink, 5f, hx - 40, upperY - 56, hx - 12, upperY - 46);
            c.Line(Paint.Ink, 5f, hx + 40, upperY - 56, hx + 12, upperY - 46);
            c.Shine(hx - 30, upperY - 50, 14, 6, 70);
            // Drool.
            c.Fill(Paint.Ellipse(hx + 18, lowerY + 4, 4, 7), Color.FromArgb(200, 180, 255, 140));
            c.Save(P("enemy13_flytrapqueen_" + f));
        }
    }

    // Boss: a huge purple mushroom with glowing spots and an angry face on its stem. Frame 1 = cap squashed (breathing).
    static void MushroomKing(int f)
    {
        using (var c = new Canvas(256, 256, 4f))
        {
            var squash = f == 0 ? 0f : 5f;
            var stemColor = Paint.Hex("F2E9DA");
            // Root tendrils at the foot.
            c.Limb(Paint.Hex("E6DCCB"), 7, 104, 226, 76, 238, 50, 236);
            c.Limb(Paint.Hex("E6DCCB"), 7, 152, 226, 180, 238, 206, 236);
            c.Limb(Paint.Hex("E6DCCB"), 6, 118, 230, 108, 246);
            c.Limb(Paint.Hex("E6DCCB"), 6, 138, 230, 148, 246);
            // Stem.
            c.Add(Paint.RoundRect(84, 112, 88, 120, 30), stemColor);
            c.Flush();
            c.Fill(Paint.Ellipse(108, 200, 10, 18), Color.FromArgb(40, 120, 90, 140));
            // Angry face on the stem.
            c.Fill(Paint.Ellipse(110, 160, 13, 11), Paint.Hex("B266FF"));
            c.Fill(Paint.Ellipse(146, 160, 13, 11), Paint.Hex("B266FF"));
            c.Fill(Paint.Ellipse(110, 161, 5, 6), Paint.Ink);
            c.Fill(Paint.Ellipse(146, 161, 5, 6), Paint.Ink);
            c.Fill(Paint.Ellipse(108, 158, 2, 2), Color.White);
            c.Fill(Paint.Ellipse(144, 158, 2, 2), Color.White);
            c.Line(Paint.Ink, 5f, 94, 142, 122, 152);
            c.Line(Paint.Ink, 5f, 162, 142, 134, 152);
            c.Fill(Paint.Poly(108, 188, 148, 188, 140, 202, 116, 202), Paint.Hex("4A1F5C"));
            for (var i = 0; i < 4; i++)
            {
                var x = 112 + i * 9;
                c.Fill(Paint.Poly(x, 188, x + 6, 188, x + 3, 194), Color.White);
            }
            // Gills under the cap.
            c.Add(Paint.Ellipse(128, 118, 92, 16), Paint.Hex("D8C4E6"));
            c.Flush();
            for (var i = 0; i < 11; i++)
            {
                var x = 52 + i * 15;
                c.Line(Paint.Hex("A98BC0"), 2f, x, 110, 128 + (x - 128) * 0.7f, 124);
            }
            // The cap.
            c.Add(Paint.Pie(128, 116 + squash, 104, 180, 180), Paint.Hex("8E44C9"));
            c.Flush();
            // Glowing spots.
            float[][] spots =
            {
                new[] { 78f, 84f, 14f }, new[] { 120f, 50f, 17f }, new[] { 170f, 72f, 13f }, new[] { 200f, 104f, 9f },
                new[] { 52f, 108f, 8f }, new[] { 142f, 94f, 10f }, new[] { 98f, 108f, 7f }
            };
            var glow = f == 0 ? 70 : 110;
            foreach (var s in spots)
            {
                var y = s[1] + squash * 0.8f;
                c.Fill(Paint.Ellipse(s[0], y, s[2] * 1.7f, s[2] * 1.4f), Color.FromArgb(glow, 160, 255, 110));
                c.Fill(Paint.Ellipse(s[0], y, s[2], s[2] * 0.8f), Paint.Hex("A6FF6E"));
                c.Fill(Paint.Ellipse(s[0] - s[2] * 0.3f, y - s[2] * 0.3f, s[2] * 0.35f, s[2] * 0.3f), Color.White);
            }
            c.Shine(96, 40 + squash, 26, 9, 60);
            // Tiny mushrooms sprouting on the cap rim.
            c.Add(Paint.RoundRect(34, 100 + squash, 6, 12, 2), stemColor);
            c.Add(Paint.Pie(37, 102 + squash, 9, 180, 180), Paint.Hex("B266FF"));
            c.Add(Paint.RoundRect(214, 100 + squash, 6, 12, 2), stemColor);
            c.Add(Paint.Pie(217, 102 + squash, 9, 180, 180), Paint.Hex("B266FF"));
            c.Flush();
            c.Save(P("enemy14_mushroomking_" + f));
        }
    }

    // Minion: a small carnivorous plant that spits seeds. Frame 0 = open, 1 = shut a bit.
    static void FlytrapSprout(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var green = Paint.Hex("5CBF48");
            c.Add(Paint.Smooth(64, 118, 28, 108, 18, 96, 44, 102), Paint.Hex("3F9A3A"));
            c.Add(Paint.Smooth(64, 118, 100, 108, 110, 96, 84, 102), Paint.Hex("3F9A3A"));
            c.Flush();
            c.Limb(Paint.Hex("3E8A35"), 8, 64, 116, 60, 96, 64, 78);
            var open = f == 0 ? 1f : 0.5f;
            var upper = 60 - 7 * open;
            var lower = 60 + 7 * open;
            c.Add(Paint.Pie(64, lower, 30, 5, 170), green);
            c.Add(Paint.Pie(64, upper, 30, 185, 170), green);
            c.Flush();
            c.Fill(HalfEllipse(64, lower, 26, 10, false), Paint.Hex("D9406E"));
            c.Fill(HalfEllipse(64, upper, 26, 10, true), Paint.Hex("D9406E"));
            for (var i = 0; i < 5; i++)
            {
                var x = 44 + i * 10;
                c.Fill(Paint.Poly(x - 3, upper + 1, x + 3, upper + 1, x, upper + 8), Color.White);
                c.Fill(Paint.Poly(x + 2, lower - 1, x + 8, lower - 1, x + 5, lower - 8), Color.White);
            }
            c.Fill(Paint.Ellipse(52, upper - 18, 6, 5), Paint.Hex("FFE15A"));
            c.Fill(Paint.Ellipse(76, upper - 18, 6, 5), Paint.Hex("FFE15A"));
            c.Fill(Paint.Ellipse(53, upper - 18, 2.2f, 3.2f), Paint.Ink);
            c.Fill(Paint.Ellipse(75, upper - 18, 2.2f, 3.2f), Paint.Ink);
            c.Brow(44, upper - 28, 58, upper - 23);
            c.Brow(84, upper - 28, 70, upper - 23);
            c.Save(P("enemy15_flytrapsprout_" + f));
        }
    }

    // Minion: a small purple mushroom with little feet that shoots spores. Frames = stepping.
    static void Mushling(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var step = f == 0 ? 3f : -3f;
            c.Add(Paint.Ellipse(52, 112 + step, 9, 6), Paint.Hex("E6DCCB"));
            c.Add(Paint.Ellipse(76, 112 - step, 9, 6), Paint.Hex("E6DCCB"));
            c.Flush();
            c.Add(Paint.RoundRect(42, 62, 44, 50, 16), Paint.Hex("F2E9DA"));
            c.Flush();
            c.Eye(54, 84, 7, 8, 0.3f, 0.2f);
            c.Eye(74, 84, 7, 8, -0.3f, 0.2f);
            c.Brow(46, 72, 59, 77);
            c.Brow(82, 72, 69, 77);
            c.Smile(64, 101, 10, 3);
            c.Add(Paint.Pie(64, 66, 46, 180, 180), Paint.Hex("8E44C9"));
            c.Flush();
            c.Fill(Paint.Ellipse(44, 46, 7, 6), Paint.Hex("A6FF6E"));
            c.Fill(Paint.Ellipse(70, 34, 8, 6), Paint.Hex("A6FF6E"));
            c.Fill(Paint.Ellipse(90, 54, 5, 4), Paint.Hex("A6FF6E"));
            c.Shine(52, 32, 12, 5, 70);
            c.Save(P("enemy16_mushling_" + f));
        }
    }

    // Flytrap Queen's roots: thorny brown roots bursting up, leaves at the tips, dirt clods at the base.
    static void RootThorn()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var bark = Paint.Hex("7B5634");
            c.Add(Paint.Poly(40, 120, 30, 70, 22, 34, 40, 66, 54, 120), bark);
            c.Add(Paint.Poly(56, 122, 58, 56, 64, 8, 72, 56, 76, 122), Paint.Lighter(bark, 0.08f));
            c.Add(Paint.Poly(76, 120, 92, 74, 106, 40, 98, 76, 92, 120), bark);
            c.Flush();
            float[][] thorns = { new[] { 30f, 76f, -1f }, new[] { 60f, 70f, -1f }, new[] { 70f, 44f, 1f }, new[] { 96f, 80f, 1f }, new[] { 62f, 96f, -1f } };
            foreach (var t in thorns)
                c.Fill(Paint.Poly(t[0], t[1] - 4, t[0], t[1] + 4, t[0] + t[2] * 10, t[1] - 4), Paint.Hex("4A321C"));
            c.Fill(Paint.Smooth(64, 12, 54, 4, 60, 0, 70, 6), Paint.Hex("5CBF48"));
            c.Fill(Paint.Smooth(24, 38, 14, 30, 18, 24, 28, 30), Paint.Hex("5CBF48"));
            c.Fill(Paint.Ellipse(30, 122, 10, 5), Paint.Hex("6B4A2C"));
            c.Fill(Paint.Ellipse(98, 122, 11, 5), Paint.Hex("6B4A2C"));
            c.Fill(Paint.Ellipse(64, 124, 14, 4), Paint.Hex("5A3C22"));
            c.Save(P("fx_root_thorn"));
        }
    }

    // Mushroom King's roots: white mycelium threads curling up with glowing tips and a mushroom popping out.
    static void RootMycelium()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var white = Paint.Hex("EEE6F5");
            c.Limb(white, 6, 40, 124, 30, 92, 40, 62, 28, 40);
            c.Limb(white, 6, 88, 124, 100, 92, 90, 64, 102, 42);
            c.Limb(white, 5, 54, 124, 50, 100, 58, 80);
            c.Limb(white, 5, 74, 124, 80, 102, 72, 84);
            c.Fill(Paint.Ellipse(28, 40, 6, 6), Paint.Hex("A6FF6E"));
            c.Fill(Paint.Ellipse(102, 42, 6, 6), Paint.Hex("A6FF6E"));
            c.Fill(Paint.Ellipse(28, 40, 10, 10), Color.FromArgb(70, 160, 255, 110));
            c.Fill(Paint.Ellipse(102, 42, 10, 10), Color.FromArgb(70, 160, 255, 110));
            // The mushroom in the middle.
            c.Add(Paint.RoundRect(56, 54, 16, 46, 6), Paint.Hex("F2E9DA"));
            c.Flush();
            c.Add(Paint.Pie(64, 58, 26, 180, 180), Paint.Hex("8E44C9"));
            c.Flush();
            c.Fill(Paint.Ellipse(54, 46, 5, 4), Paint.Hex("A6FF6E"));
            c.Fill(Paint.Ellipse(72, 40, 4, 3), Paint.Hex("A6FF6E"));
            c.Fill(Paint.Ellipse(64, 124, 22, 5), Paint.Hex("5A3C22"));
            c.Save(P("fx_root_mycelium"));
        }
    }

    // Flytrap Queen's bullet: a spiky green seed pointing right (+x = flight direction).
    static void Seed()
    {
        using (var c = new Canvas(64, 64, 2.5f))
        {
            for (var i = 0; i < 6; i++)
            {
                var a = i * Math.PI / 3 + Math.PI / 6;
                var x = 32 + (float)Math.Cos(a) * 14;
                var y = 32 + (float)Math.Sin(a) * 9;
                c.Add(Paint.Poly(x - 3, y, x + 3, y, 32 + (float)Math.Cos(a) * 22, 32 + (float)Math.Sin(a) * 15), Paint.Hex("2E6B2A"));
            }
            c.Add(Paint.Ellipse(32, 32, 20, 13), Paint.Hex("7ACB4C"));
            c.Flush();
            c.Line(Paint.Hex("3E8A35"), 2.5f, 16, 32, 48, 32);
            c.Shine(28, 26, 8, 3, 120);
            c.Save(P("fx_seed"));
        }
    }

    // Mushroom King's bullet: a glowing purple spore.
    static void Spore()
    {
        using (var c = new Canvas(64, 64, 2.5f))
        {
            c.Fill(Paint.Ellipse(32, 32, 28, 28), Color.FromArgb(70, 190, 110, 255));
            c.Add(Paint.Ellipse(32, 32, 17, 17), Paint.Hex("A35BE0"));
            c.Flush();
            c.Fill(Paint.Ellipse(32, 32, 9, 9), Paint.Hex("E3C4FF"));
            c.Fill(Paint.Ellipse(24, 26, 3, 3), Paint.Hex("A6FF6E"));
            c.Fill(Paint.Ellipse(40, 38, 2.5f, 2.5f), Paint.Hex("A6FF6E"));
            c.Fill(Paint.Ellipse(38, 24, 2, 2), Paint.Hex("A6FF6E"));
            c.Save(P("fx_spore"));
        }
    }

    // ---------- Seagull (enemy type 10, only for the flying swarms) ----------
    // Side view facing right. Frame 0 = wings up, frame 1 = wings down.
    static void Seagull(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var up = f == 0;
            var white = Paint.Hex("F7F9FC");
            var grey = Paint.Hex("B9C6D3");
            var farGrey = Paint.Hex("8E9CAB");
            var tip = Paint.Hex("2E3440");
            var beak = Paint.Hex("FFC23D");

            // Far wing (behind the body) and the tail fan.
            if (up) c.Add(Paint.Poly(64, 62, 76, 24, 88, 28, 74, 64), farGrey);
            else c.Add(Paint.Poly(66, 72, 80, 100, 90, 96, 76, 70), farGrey);
            c.Add(Paint.Poly(36, 62, 10, 54, 16, 68, 10, 82, 36, 76), white);
            c.Flush();
            if (up) c.Fill(Paint.Poly(76, 24, 88, 28, 84, 36, 76, 32), tip);
            else c.Fill(Paint.Poly(80, 100, 90, 96, 86, 90, 80, 92), tip);
            c.Fill(Paint.Poly(10, 54, 16, 68, 10, 82, 14, 68), grey);

            // Feet tucked under the belly.
            c.Add(Paint.Poly(52, 82, 46, 92, 58, 90, 58, 82), beak);
            c.Flush();

            // Body + round head.
            c.Add(Paint.Ellipse(60, 70, 32, 16), white);
            c.Add(Paint.Ellipse(92, 58, 16, 15), white);
            c.Flush();
            c.Fill(Paint.Ellipse(58, 64, 24, 6), Paint.Hex("DCE4EC")); // grey back
            c.Shine(88, 50, 7, 4, 140);

            // Beak with the red spot of a gull.
            c.Add(Paint.Poly(104, 54, 124, 60, 104, 66), beak);
            c.Flush();
            c.Fill(Paint.Ellipse(114, 63, 2.5f, 2.5f), Paint.Hex("E53935"));

            // Near wing (in front), black tips.
            if (up)
            {
                c.Add(Paint.Poly(46, 66, 34, 32, 26, 12, 46, 20, 62, 40, 70, 64), grey);
                c.Flush();
                c.Fill(Paint.Poly(26, 12, 46, 20, 42, 30, 34, 30), tip);
                c.Line(Paint.Hex("DCE4EC"), 3f, 40, 58, 38, 40);
            }
            else
            {
                c.Add(Paint.Poly(46, 68, 40, 96, 32, 116, 52, 106, 64, 86, 70, 72), grey);
                c.Flush();
                c.Fill(Paint.Poly(32, 116, 52, 106, 48, 98, 40, 100), tip);
                c.Line(Paint.Hex("DCE4EC"), 3f, 48, 76, 44, 94);
            }

            // Cross little face.
            c.Eye(96, 55, 6, 7, 0.8f, 0f);
            c.Brow(89, 45, 102, 49);
            c.Save(P("enemy10_seagull_" + f));
        }
    }

    // ---------- Jellyfish ----------
    static void Jelly(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var squash = new[] { 0f, 4f, -3f }[f];
            var wave = new[] { 0f, 5f, -5f }[f];
            var color = Paint.Hex("B567F0");
            for (var i = 0; i < 4; i++)
            {
                var x = 44 + i * 13;
                c.Limb(Paint.Hex("F29BE8"), 5, x, 70, x + wave, 86, x - wave, 100 - squash, x + wave * 0.5f, 114 - squash);
            }
            var dome = new GraphicsPath();
            dome.AddArc(26 - squash, 26 + squash, 76 + squash * 2, 72 - squash * 2, 180, 180);
            dome.AddCurve(new[]
            {
                new PointF(102 + squash, 62 + squash * 0.5f), new PointF(90, 70), new PointF(77, 64), new PointF(64, 71),
                new PointF(51, 64), new PointF(38, 70), new PointF(26 - squash, 62 + squash * 0.5f)
            }, 0.5f);
            dome.CloseFigure();
            c.Add(dome, Color.FromArgb(240, color.R, color.G, color.B));
            c.Flush();
            c.Shine(48, 42 + squash, 10, 7, 140);
            c.Fill(Paint.Ellipse(80, 38 + squash, 4, 4), Color.FromArgb(150, 255, 255, 255));
            c.Eye(54, 54, 6, 7, 0f, 0.3f);
            c.Eye(74, 54, 6, 7, 0f, 0.3f);
            c.Blush(46, 62);
            c.Blush(82, 62);
            c.Save(P("enemy2_jelly_" + f));
        }
    }

    // ---------- Spiky starfish ----------
    static void Starfish(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var rot = -90f + (f == 0 ? -8f : 8f);
            c.Add(Paint.Star(64, 68, 54, 24, 5, rot), Paint.Hex("FFA43A"));
            c.Flush();
            var rnd = new Random(7);
            for (var i = 0; i < 14; i++)
            {
                var a = rnd.NextDouble() * Math.PI * 2;
                var r = 14 + rnd.NextDouble() * 30;
                c.Fill(Paint.Ellipse(64 + (float)(Math.Cos(a) * r), 68 + (float)(Math.Sin(a) * r), 2.5f, 2.5f), Paint.Hex("FFE08A"));
            }
            c.Eye(55, 64, 6, 7.5f, 0f, 0.2f);
            c.Eye(73, 64, 6, 7.5f, 0f, 0.2f);
            c.Brow(48, 54, 59, 58);
            c.Brow(80, 54, 69, 58);
            c.Smile(64, 76, 12, 4);
            c.Save(P("enemy3_starfish_" + f));
        }
    }

    // ---------- Octopus ----------
    // ---------- Enemy: ink-spitting squid (ranged), enemy7_squid_0..2 ----------
    // Pointed purple mantle with fins, big eyes, a little spout mouth; tentacles sway between frames.
    // ---------- Boss 2: hammerhead shark (enemy8, 256 px) ----------
    // Chibi front view: wide hammer head with an eye at each end, toothy grin, white belly, tail swaying (f 0 / 1).
    static void Hammerhead(int f)
    {
        var size = 256;
        var s = size / 128f;
        using (var c = new Canvas(size, size, 3f * s))
        {
            // Drawn at 86% and centered, so the fins and outline keep a margin from the edges.
            const float fit = 0.86f;
            c.G.TranslateTransform(size * (1f - fit) / 2f, size * (1f - fit) / 2f);
            c.G.ScaleTransform(s * fit, s * fit);
            var body = Paint.Hex("5C7C9A");
            var dark = Paint.Darker(body, 0.25f);
            var belly = Paint.Hex("E9F1F5");
            var sway = f == 0 ? -6f : 6f;
            var fin = f == 0 ? 0f : 4f;

            // Tail and side fins (behind the body)
            c.Add(Paint.Poly(64, 98, 42 + sway, 124, 64, 112, 86 + sway, 124), dark);
            c.Add(Paint.Poly(34, 72, 10, 92 + fin, 40, 88), dark);
            c.Add(Paint.Poly(94, 72, 118, 92 + fin, 88, 88), dark);
            // Dorsal fin sticking up behind the head
            c.Add(Paint.Poly(54, 34, 66, 4, 76, 34), dark);
            c.Flush();

            // Body + belly
            c.Add(Paint.Smooth(64, 36, 92, 48, 98, 78, 86, 104, 42, 104, 30, 78, 36, 48), body);
            c.Flush();
            c.Fill(Paint.Ellipse(64, 84, 21, 16), belly);
            // Gills
            for (var i = 0; i < 3; i++)
            {
                c.Line(dark, 2f, 38 + i * 4, 62, 36 + i * 4, 74);
                c.Line(dark, 2f, 90 - i * 4, 62, 92 - i * 4, 74);
            }

            // Hammer head
            c.Add(Paint.RoundRect(10, 24, 108, 28, 14), body);
            c.Flush();
            c.Shine(40, 31, 16, 4, 110);
            c.Eye(22, 38, 7, 8, 0.35f, 0.1f);
            c.Eye(106, 38, 7, 8, -0.35f, 0.1f);
            c.Brow(14, 27, 30, 31);
            c.Brow(114, 27, 98, 31);

            // Toothy grin
            using (var b = new SolidBrush(Paint.Hex("3A1820"))) c.G.FillEllipse(b, 46, 56, 36, 16);
            for (var i = 0; i < 5; i++)
            {
                var x = 49 + i * 6.2f;
                c.Fill(Paint.Poly(x, 57, x + 3.1f, 63, x + 6.2f, 57), Color.White);
                c.Fill(Paint.Poly(x + 2, 71, x + 5.1f, 65.5f, x + 8, 71), Color.White);
            }
            c.Save(P("enemy8_hammerhead_" + f));
        }
    }

    // ---------- Boss 3: giant mantis shrimp (enemy9, 256 px) ----------
    // Side view facing right: blue tail fan, striped green abdomen, big head with two stalk eyes and antennae,
    // pink punching clubs in front (f 0 = cocked, f 1 = thrown forward), little orange legs pedalling.
    static void MantisShrimp(int f)
    {
        var size = 256;
        var s = size / 128f;
        using (var c = new Canvas(size, size, 3f * s))
        {
            // Drawn at 86% and centered, so the outline, antennae and clubs keep a margin from the edges.
            const float fit = 0.86f;
            c.G.TranslateTransform(size * (1f - fit) / 2f, size * (1f - fit) / 2f);
            c.G.ScaleTransform(s * fit, s * fit);
            var body = Paint.Hex("2FA86E");
            var dark = Paint.Darker(body, 0.3f);
            var stripe = Paint.Hex("F2D14B");
            var leg = Paint.Hex("FF8A3D");
            var tail = Paint.Hex("3E7BE6");
            var club = Paint.Hex("F0506E");
            var step = f == 0 ? 0f : 3f;
            var punch = f == 0 ? 0f : 6f;

            // Antennae (behind everything)
            c.Limb(leg, 2f, 98, 50, 114, 34, 125, 30);
            c.Limb(leg, 2f, 94, 48, 106, 22, 114, 8);

            // Little legs under the body
            for (var i = 0; i < 4; i++)
            {
                var x = 46 + i * 11;
                var k = (i % 2 == 0 ? step : -step);
                c.Limb(leg, 4f, x, 84, x - 3 + k, 96, x + 1 + k, 104);
            }

            // Tail fan
            c.Add(Paint.Poly(22, 76, 4, 58, 2, 74), tail);
            c.Add(Paint.Poly(22, 78, 2, 80, 6, 96), tail);
            c.Add(Paint.Poly(24, 80, 12, 100, 26, 98), tail);
            c.Flush();
            c.Fill(Paint.Ellipse(8, 68, 2.5f, 2.5f), stripe);
            c.Fill(Paint.Ellipse(8, 88, 2.5f, 2.5f), stripe);

            // Abdomen: overlapping striped segments, tail to head
            var segX = new float[] { 28, 40, 52, 64 };
            var segR = new float[] { 11, 13, 15, 17 };
            for (var i = 0; i < segX.Length; i++)
            {
                c.Add(Paint.Ellipse(segX[i], 78 - i * 1.5f, segR[i], segR[i] * 0.85f), body);
                c.Flush();
                c.Line(stripe, 3f, segX[i] - segR[i] * 0.6f, 72 - i * 2, segX[i], 66 - i * 3, segX[i] + segR[i] * 0.6f, 72 - i * 2);
            }

            // Back club (behind the head): elbow down, forearm up, club at the end
            var backClub = Paint.Darker(club, 0.2f);
            c.Limb(backClub, 5f, 84, 84, 98, 98, 104 + punch, 86 + punch * 0.3f);
            c.Add(Paint.Ellipse(106 + punch, 80 + punch * 0.5f, 6, 8), backClub);
            c.Flush();

            // Head / carapace
            c.Add(Paint.Smooth(64, 54, 84, 44, 100, 50, 106, 66, 98, 84, 74, 90, 60, 74), body);
            c.Flush();
            c.Shine(80, 54, 11, 4, 110);
            for (var i = 0; i < 3; i++) c.Line(dark, 2f, 68 + i * 3, 60, 64 + i * 3, 82);

            // Eye stalks + big eyes (gold rims)
            c.Limb(dark, 5f, 80, 52, 77, 40, 76, 32);
            c.Limb(dark, 5f, 92, 52, 97, 42, 100, 34);
            c.Add(Paint.Ellipse(75, 26, 11, 11), stripe);
            c.Add(Paint.Ellipse(101, 28, 11, 11), stripe);
            c.Flush();
            c.Eye(75, 26, 8, 8, 0.6f, 0.2f);
            c.Eye(101, 28, 8, 8, 0.6f, 0.2f);
            c.Brow(66, 14, 82, 19);
            c.Brow(94, 17, 110, 14);

            // Toothy grin on the front of the head
            using (var b = new SolidBrush(Paint.Hex("3A1820"))) c.G.FillEllipse(b, 90, 62, 14, 8);
            c.Fill(Paint.Poly(92, 63, 94.5f, 67, 97, 63), Color.White);
            c.Fill(Paint.Poly(97, 63, 99.5f, 67, 102, 63), Color.White);

            // Front club: elbow down, forearm up, big pink club (thrown forward on f 1) with a folded hook
            c.Limb(club, 6f, 90, 84, 104, 100, 112 + punch, 88 + punch * 0.3f);
            c.Add(Paint.Ellipse(115 + punch, 80 + punch * 0.5f, 8, 10), club);
            c.Flush();
            c.Shine(112 + punch, 75 + punch * 0.5f, 3.5f, 2.5f, 170);
            c.Line(Paint.Ink, 2f, 110 + punch, 84 + punch * 0.5f, 118 + punch, 86 + punch * 0.5f);
            c.Save(P("enemy9_mantisshrimp_" + f));
        }
    }

    // Ranged enemy (enemy7): teal squid with a long siphon snout pointing forward (sprites face right = toward
    // the hero). Its shots come out of the snout tip: <Id>_Settings Muzzle Offset (~ 1.0, 0.11 body radii).
    static void Squid(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var color = Paint.Hex("22B8A8");
            var dark = Paint.Hex("12806F");
            var w = new[] { 0f, 5f, -5f }[f];
            for (var i = 0; i < 5; i++)
            {
                var x = 32 + i * 10f;
                var sway = (i % 2 == 0 ? w : -w);
                c.Limb(dark, 6, x, 82, x + sway * 0.6f, 98, x - sway * 0.4f, 112, x + sway, 122);
            }
            // Mantle: tall pointed body with side fins
            c.Add(Paint.Poly(24, 40, 12, 28, 30, 30), color);
            c.Add(Paint.Poly(84, 40, 96, 28, 78, 30), color);
            c.Add(Paint.Smooth(54, 6, 82, 40, 84, 70, 72, 88, 36, 88, 24, 70, 26, 40), color);
            c.Flush();
            // Big snout growing out of the middle of the face, pointing forward to a wide round mouth
            var puff = f == 0 ? 0f : 2f;
            c.Limb(dark, 20, 54, 70, 80, 71, 100, 72);
            c.Add(Paint.Ellipse(54, 70, 12, 11), dark);             // base of the snout on the face
            c.Add(Paint.Ellipse(106, 72, 12 + puff, 16 + puff), dark); // mouth rim
            c.Flush();
            c.Fill(Paint.Ellipse(107, 72, 6.5f + puff * 0.5f, 10 + puff * 0.5f), Paint.Hex("08332D")); // mouth hole
            c.Line(Paint.Lighter(dark, 0.3f), 3f, 58, 64, 96, 66);                                       // shine on the tube
            c.Shine(42, 30, 8, 12, 110);
            c.Fill(Paint.Ellipse(62, 22, 3.5f, 3.5f), Paint.Lighter(color, 0.45f));
            c.Fill(Paint.Ellipse(68, 34, 2.5f, 2.5f), Paint.Lighter(color, 0.45f));
            // Grumpy eyes looking at the target (to the right)
            c.Eye(42, 50, 7, 9, 0.5f, 0.2f);
            c.Eye(64, 50, 7, 9, 0.5f, 0.2f);
            c.Brow(34, 38, 48, 42);
            c.Brow(72, 38, 58, 42);
            c.Save(P("enemy7_squid_" + f));
        }
    }

    // Ranged enemy (enemy17): deep-blue swordfish facing right, tall crescent sail, silver belly, long pointed bill.
    // It launches the bill as a lance: <Id>_Settings Muzzle Offset (~ 0.45, 0.02 body radii) = base of the bill.
    static void Swordfish(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var back = Paint.Hex("2B5FB8");
            var dark = Paint.Hex("1B3F80");
            var belly = Paint.Hex("D8E4EE");
            var bill = Paint.Hex("B8C6D4");
            var sway = f == 0 ? -5f : 5f;
            var fin = f == 0 ? 0f : 3f;

            // Crescent tail and fins (behind the body)
            c.Add(Paint.Smooth(26, 66, 10, 40 + sway, 4, 38 + sway, 14, 66, 4, 94 + sway, 10, 92 + sway), dark);
            c.Add(Paint.Poly(44, 48, 52, 14, 62, 10, 70, 46), dark);           // tall sail
            c.Add(Paint.Poly(56, 80, 46, 100 + fin, 66, 84), dark);             // pectoral fin
            c.Flush();

            // Bill: long, pointed, slightly tilted up
            c.Add(Paint.Poly(84, 58, 126, 57, 84, 66), bill);
            c.Flush();
            c.Line(Color.FromArgb(200, 255, 255, 255), 1.5f, 90, 59.5f, 118, 58);

            // Body: long torpedo, silver belly
            c.Add(Paint.Smooth(20, 66, 34, 52, 60, 46, 84, 52, 94, 62, 84, 76, 60, 82, 34, 78), back);
            c.Flush();
            c.Fill(Paint.Smooth(30, 72, 52, 74, 78, 72, 88, 68, 80, 78, 56, 82, 36, 78), belly);
            c.Line(Paint.Lighter(back, 0.35f), 2f, 34, 60, 56, 54, 78, 56);
            c.Shine(64, 52, 9, 3, 110);
            // Grumpy eye looking forward, gill line
            c.Line(dark, 2.5f, 70, 58, 68, 70, 70, 78);
            c.Eye(80, 60, 6, 7, 0.6f, 0f);
            c.Brow(72, 51, 86, 54);
            c.Save(P("enemy17_swordfish_" + f));
        }
    }

    // Swordfish lance (128x24, pointing right): the launched bill, a silver spike with a bright edge.
    static void SwordBill()
    {
        using (var c = new Canvas(128, 24, 2f))
        {
            c.Add(Paint.Poly(4, 6, 40, 8, 125, 12, 40, 16, 4, 18), Paint.Hex("B8C6D4"));
            c.Flush();
            c.Fill(Paint.Poly(4, 15, 40, 14.5f, 125, 12, 40, 17, 4, 18), Paint.Hex("7E90A6"));
            c.Line(Color.FromArgb(230, 255, 255, 255), 1.5f, 8, 9, 40, 10, 112, 11.5f);
            c.Save(P("projectile_swordbill"));
        }
    }

    // Ink blob shot by the squid (48x48): dark purple ball with a glossy highlight.
    static void InkBlob()
    {
        using (var c = new Canvas(48, 48, 2.5f))
        {
            c.Add(Paint.Smooth(24, 6, 38, 14, 42, 28, 32, 40, 16, 40, 6, 28, 10, 14), Paint.Hex("4A2380"));
            c.Flush();
            c.Fill(Paint.Ellipse(27, 27, 9, 8), Paint.Hex("6A38B0"));
            c.Shine(18, 16, 6, 4, 170);
            c.Save(P("projectile_ink"));
        }
    }

    static void Octopus(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var color = Paint.Hex("FF7EB6");
            var w = new[] { 0f, 6f, -6f }[f];
            for (var i = 0; i < 5; i++)
            {
                var x = 36 + i * 14;
                var dir = (i - 2) * 6;
                var sway = (i % 2 == 0 ? w : -w);
                c.Limb(color, 9, x, 70, x + dir * 0.5f + sway, 92, x + dir + sway * 0.4f, 106, x + dir * 1.4f - sway, 116);
            }
            c.Add(Paint.Ellipse(64, 50, 34, 32), color);
            c.Flush();
            c.Shine(52, 34, 11, 7, 120);
            c.Fill(Paint.Ellipse(80, 34, 4, 4), Paint.Lighter(color, 0.45f));
            c.Fill(Paint.Ellipse(86, 46, 3, 3), Paint.Lighter(color, 0.45f));
            c.Eye(54, 56, 7, 9, 0.2f, 0.2f);
            c.Eye(74, 56, 7, 9, 0.2f, 0.2f);
            using (var b = new SolidBrush(Paint.Ink)) c.G.FillEllipse(b, 60, 68, 8, 7);
            c.Save(P("enemy4_octopus_" + f));
        }
    }

    // ---------- Hermit crab in a spiral shell (tank) ----------
    static void Hermit(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var leg = f == 0 ? 0f : 3f;
            var body = Paint.Hex("FF8A4A");
            c.Limb(body, 5, 30, 94, 20, 108 + leg);
            c.Limb(body, 5, 44, 98, 40, 114 - leg);
            c.Limb(body, 4, 28, 74, 26, 58);
            c.Flush();
            c.Add(Paint.Ellipse(36, 88, 18, 14), body);
            c.Add(Paint.Pie(14, 78, 11, 210, 300), body);
            c.Flush();
            // Shell
            c.Add(Paint.Smooth(44, 92, 46, 50, 70, 28, 104, 38, 116, 70, 104, 100, 74, 106), Paint.Hex("F2D2A2"));
            c.Flush();
            using (var pen = new Pen(Paint.Hex("B07A4A"), 5) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                c.G.DrawArc(pen, 58, 42, 48, 48, 180, 270);
                c.G.DrawArc(pen, 70, 54, 26, 26, 90, 270);
            }
            c.Shine(70, 42, 12, 6, 110);
            c.Eye(26, 56, 6, 7, -0.6f, 0.2f);
            c.Brow(18, 46, 32, 50);
            c.Save(P("enemy5_hermit_" + f));
        }
    }

    // ---------- Pickups ----------
    static void Pearl()
    {
        using (var c = new Canvas(64, 64, 2.5f))
        {
            c.Add(Paint.Ellipse(32, 32, 22, 22), Color.FromArgb(255, 236, 240, 250));
            c.Flush();
            c.Shine(25, 24, 8, 6, 230);
            c.Fill(Paint.Ellipse(40, 41, 3, 3), Color.FromArgb(160, 255, 255, 255));
            c.Save(P("pickup_pearl"));
        }
    }

    static void Chest()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var wood = Paint.Hex("A8642E");
            var gold = Paint.Hex("FFC93C");
            c.Add(Paint.RoundRect(18, 58, 92, 52, 8), wood);
            var lid = new GraphicsPath();
            lid.AddArc(18, 26, 92, 60, 180, 180);
            lid.CloseFigure();
            c.Add(lid, Paint.Lighter(wood, 0.1f));
            c.Flush();
            c.Add(Paint.RoundRect(16, 54, 96, 10, 4), gold);
            c.Add(Paint.RoundRect(28, 30, 10, 80, 4), gold);
            c.Add(Paint.RoundRect(90, 30, 10, 80, 4), gold);
            c.Add(Paint.RoundRect(52, 52, 24, 26, 6), gold);
            c.Flush();
            using (var b = new SolidBrush(Paint.Ink)) c.G.FillEllipse(b, 61, 59, 6, 6);
            c.Fill(Paint.Poly(62, 63, 66, 63, 65, 71, 63, 71), Paint.Ink);
            c.Shine(44, 40, 14, 5, 90);
            c.Save(P("pickup_chest"));
        }
    }

    // Roast ham leg: a crusty golden-brown leg (criss-cross scored skin) that widens up-right into a big round cut
    // face (red-orange meat, light fat rim, small bone in the middle); a short bone knob sticks out bottom-left.
    static void Meat()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var bone = Paint.Hex("F7D9B8");
            var crust = Paint.Hex("DE8A34");
            // Drawn along a local axis (+x = toward the cut face), then turned up-right.
            var m = new Matrix();
            m.Translate(58f, 68f);
            m.Rotate(-42f);
            m.Scale(0.8f, 0.8f);

            // Bone stub with a double knob (behind the leg)
            var shaft = Paint.RoundRect(-70, -7, 34, 14, 6);
            var knobA = Paint.Ellipse(-70, -8, 9, 9);
            var knobB = Paint.Ellipse(-70, 8, 9, 9);
            shaft.Transform(m); knobA.Transform(m); knobB.Transform(m);
            c.Add(knobA, bone);
            c.Add(knobB, bone);
            c.Add(shaft, bone);
            c.Flush();

            // Leg: narrow at the bone, swelling toward the cut face
            var leg = Paint.Smooth(-50, 0, -44, -13, -30, -21, -10, -33, 10, -40, 28, -39, 36, 0, 28, 39, 10, 40,
                -10, 33, -30, 21, -44, 13);
            leg.Transform(m);
            c.Add(leg, crust);
            c.Flush();

            var state = c.G.Save();
            c.G.SetClip(leg);
            c.G.MultiplyTransform(m);
            // Shadow on the underside, warm light on top
            using (var b = new SolidBrush(Color.FromArgb(140, 150, 62, 18))) c.G.FillEllipse(b, -60, 6, 100, 50);
            using (var b = new SolidBrush(Color.FromArgb(120, 255, 200, 110))) c.G.FillEllipse(b, -40, -38, 70, 30);
            // Criss-cross scored skin
            using (var pen = new Pen(Color.FromArgb(120, 140, 58, 16), 2f))
            {
                for (var k = -120; k <= 120; k += 11)
                {
                    c.G.DrawLine(pen, k - 40, -45, k + 40, 45);
                    c.G.DrawLine(pen, k + 40, -45, k - 40, 45);
                }
            }
            c.G.Restore(state);

            // Cut face: ink edge, light fat rim, red-orange meat with a lighter middle, the bone, wet shine
            state = c.G.Save();
            c.G.MultiplyTransform(m);
            using (var b = new SolidBrush(Paint.Ink)) c.G.FillEllipse(b, 0, -42, 62, 84);
            using (var b = new SolidBrush(Paint.Hex("F7C08A"))) c.G.FillEllipse(b, 3.5f, -38.5f, 55, 77);
            using (var b = new SolidBrush(Paint.Hex("D9532E"))) c.G.FillEllipse(b, 8, -33, 46, 66);
            using (var b = new SolidBrush(Paint.Hex("EC7A48"))) c.G.FillEllipse(b, 13, -25, 36, 50);
            using (var b = new SolidBrush(Paint.Hex("F59766"))) c.G.FillEllipse(b, 19, -15, 24, 30);
            using (var pen = new Pen(Color.FromArgb(110, 190, 60, 30), 1.6f))
            {
                c.G.DrawArc(pen, 11, -28, 40, 56, 100, 150);
                c.G.DrawArc(pen, 18, -19, 30, 40, 280, 140);
            }
            // Bone in the middle (slightly toward the top)
            using (var b = new SolidBrush(Paint.Ink)) c.G.FillEllipse(b, 28, -13, 13, 15);
            using (var b = new SolidBrush(Paint.Hex("FFF4E4"))) c.G.FillEllipse(b, 30, -11, 9, 11);
            // Wet shine on the meat
            using (var b = new SolidBrush(Color.FromArgb(190, 255, 255, 255))) c.G.FillEllipse(b, 12, -22, 8, 18);
            using (var b = new SolidBrush(Color.FromArgb(170, 255, 255, 255))) c.G.FillEllipse(b, 42, 12, 5, 8);
            c.G.Restore(state);

            // Little shine on the bone knob
            var k1 = Pt(m, -72, -11);
            c.Shine(k1.X, k1.Y, 3f, 2.2f, 200);
            c.Save(P("pickup_meat"));
        }
    }

    static PointF Pt(Matrix m, float x, float y)
    {
        var p = new[] { new PointF(x, y) };
        m.TransformPoints(p);
        return p[0];
    }

    static void Magnet()
    {
        using (var c = new Canvas(96, 96, 3f))
        {
            var u = new GraphicsPath();
            u.AddArc(18, 18, 60, 60, 0, 180);
            u.AddLine(18, 48, 18, 30);
            u.AddLine(18, 30, 34, 30);
            u.AddLine(34, 30, 34, 48);
            u.AddArc(34, 34, 28, 28, 180, -180);
            u.AddLine(62, 48, 62, 30);
            u.AddLine(62, 30, 78, 30);
            u.AddLine(78, 30, 78, 48);
            u.CloseFigure();
            c.Add(u, Paint.Hex("E8333A"));
            c.Flush();
            c.Add(Paint.RoundRect(17, 14, 18, 18, 3), Paint.Hex("D8DEE8"));
            c.Add(Paint.RoundRect(61, 14, 18, 18, 3), Paint.Hex("D8DEE8"));
            c.Flush();
            c.Shine(26, 58, 4, 9, 110);
            c.Save(P("pickup_magnet"));
        }
    }

    // ---------- Flintlock pistol (points right; barrel tip at x=156, y=29 of a 160x80 canvas) ----------
    static void Gun()
    {
        using (var c = new Canvas(160, 80, 3f))
        {
            var wood = Paint.Hex("8A4B22");
            var steel = Paint.Hex("7D8796");
            var brass = Paint.Hex("E3B341");
            // Grip: curved wooden handle down-left
            c.Add(Paint.Smooth(44, 26, 70, 30, 66, 46, 44, 70, 26, 74, 20, 64, 30, 44), wood);
            // Trigger guard
            c.Flush();
            using (var pen = new Pen(brass, 5f)) c.G.DrawArc(pen, 52, 34, 22, 22, 0, 180);
            c.Line(Paint.Ink, 3f, 63, 36, 61, 46);
            // Barrel and stock
            c.Add(Paint.RoundRect(40, 18, 70, 20, 6), wood);
            c.Add(Paint.RoundRect(64, 22, 92, 14, 5), steel);
            c.Add(Paint.RoundRect(146, 19, 11, 20, 4), steel);
            c.Add(Paint.RoundRect(96, 20, 8, 18, 2), brass);
            c.Flush();
            // Hammer / flint
            c.Add(Paint.Poly(48, 20, 44, 8, 52, 6, 56, 18), steel);
            c.Add(Paint.Ellipse(24, 70, 7, 6), brass);
            c.Flush();
            c.Shine(110, 25, 30, 2.5f, 120);
            c.Shine(56, 23, 10, 2, 70);
            c.Save(P("weapon_gun"));
        }
    }

    // ---------- Companion: monkey ----------
    // Frames 0-3 = idle loop (breathing, tail sway), 4 = throwing pose with the arm up, 5 = blink.
    static void Monkey(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var fur = Paint.Hex("A0612E");
            var face = Paint.Hex("F2C99A");
            var throwing = f == 4;
            var blink = f == 5;
            var idle = throwing ? 0 : (blink ? 0 : f);
            float[] breathe = { 0f, 1.5f, 3f, 1.5f };   // head/body sink a little on the out-breath
            float[] tailSway = { 0f, -3f, -5f, -3f };
            var bob = throwing ? -3f : breathe[idle];
            var sway = throwing ? 2f : tailSway[idle];
            var widen = throwing ? 0f : breathe[idle] * 0.5f;  // belly gets a bit wider as it sinks
            // Curly tail behind
            c.Limb(fur, 7, 40, 96, 22 + sway * 0.4f, 92, 16 + sway, 76, 26 + sway, 66 + sway * 0.3f, 34 + sway * 0.6f, 72);
            // Body and feet
            c.Add(Paint.Ellipse(50, 112, 9, 6), fur);
            c.Add(Paint.Ellipse(78, 112, 9, 6), fur);
            c.Add(Paint.Ellipse(64, 92 + bob * 0.5f, 24 + widen, 22 - widen * 0.5f), fur);
            c.Flush();
            c.Fill(Paint.Ellipse(64, 96 + bob * 0.5f, 14 + widen * 0.5f, 13), face);
            // Arm: down holding the banana (swinging a little), or raised to throw
            if (!throwing) c.Limb(fur, 9, 84, 86 + bob * 0.5f, 96, 98 + bob * 0.4f);
            else c.Limb(fur, 9, 82, 80 + bob, 98, 56);
            c.Flush();
            // Head with big ears
            c.Add(Paint.Ellipse(36, 50 + bob, 11, 11), fur);
            c.Add(Paint.Ellipse(92, 50 + bob, 11, 11), fur);
            c.Add(Paint.Ellipse(64, 52 + bob, 28, 25), fur);
            c.Flush();
            c.Fill(Paint.Ellipse(36, 50 + bob, 6, 6), face);
            c.Fill(Paint.Ellipse(92, 50 + bob, 6, 6), face);
            c.Fill(Paint.Smooth(44, 50 + bob, 64, 40 + bob, 84, 50 + bob, 80, 70 + bob, 64, 76 + bob, 48, 70 + bob), face);
            if (blink)
            {
                c.Smile(56, 52 + bob, 12, 4);   // closed eyes: happy little arcs
                c.Smile(72, 52 + bob, 12, 4);
            }
            else
            {
                c.Eye(56, 54 + bob, 6, 7.5f, 0.5f, 0f);
                c.Eye(72, 54 + bob, 6, 7.5f, 0.5f, 0f);
            }
            c.Smile(66, 66 + bob, 12, 5);
            c.Blush(48, 64 + bob);
            c.Blush(82, 64 + bob);
            // Banana in the hand
            var bx = throwing ? 100f : 98f;
            var by = throwing ? 50f : 100f + bob * 0.4f;
            c.Add(BananaPath(bx, by, 0.55f), Paint.Hex("FFD93A"));
            c.Flush();
            c.Save(P("companion_monkey_" + f));
        }
    }

    // ---------- Companion: otter swordsman (faces right) ----------
    // 0-3 = idle loop (breathing, sword on the shoulder), 4 = dash (leaning in, sword held back),
    // 5 = slash (sword swung forward), 6 = blink.
    static void Otter(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var fur = Paint.Hex("8A6248");
            var belly = Paint.Hex("F3E2C4");
            var band = Paint.Hex("E8443A");
            var dash = f == 4;
            var slash = f == 5;
            var blink = f == 6;
            var buff = f >= 7;                      // 7-8 = buff: club raised high, happy hop (alternating)
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : f == 7 ? -4f : f == 8 ? 1f : 0f;
            var lean = dash ? 7f : slash ? 4f : 0f;   // upper body leans toward the enemy

            if (dash) Sword(c, 46, 86, 195f, 36);    // held back, behind the body
            // Tail and feet
            c.Limb(fur, 10, 48, 104, 32, 109 - bob * 0.5f, 18, 100 - bob);
            c.Add(Paint.Ellipse(52, 114, 10, 6), fur);
            c.Add(Paint.Ellipse(76, 114, 10, 6), fur);
            // Body
            c.Add(Paint.Ellipse(64 + lean * 0.5f, 92 + bob * 0.5f, 22 + bob * 0.4f, 22 - bob * 0.2f), fur);
            c.Flush();
            c.Fill(Paint.Ellipse(67 + lean * 0.5f, 95 + bob * 0.5f, 14, 15), belly);

            // Head with small round ears
            var hx = 62 + lean;
            var hy = 52 + bob;
            c.Add(Paint.Ellipse(hx - 21, hy - 19, 8, 8), fur);
            c.Add(Paint.Ellipse(hx + 21, hy - 19, 8, 8), fur);
            c.Add(Paint.Ellipse(hx, hy, 29, 25), fur);
            c.Flush();
            c.Fill(Paint.Ellipse(hx - 21, hy - 19, 4, 4), belly);
            c.Fill(Paint.Ellipse(hx + 21, hy - 19, 4, 4), belly);
            // Red headband with tails flying behind
            c.Fill(Paint.Poly(hx - 26, hy - 12, hx - 42, hy - 20 - (dash ? 5 : 0), hx - 38, hy - 6), band);
            c.Fill(Paint.Poly(hx - 26, hy - 10, hx - 40, hy - 2 - (dash ? 3 : 0), hx - 32, hy + 2), band);
            c.Fill(Paint.RoundRect(hx - 28, hy - 17, 56, 9, 4), band);
            // Muzzle, eyes, whiskers
            c.Fill(Paint.Ellipse(hx + 5, hy + 10, 15, 11), belly);
            if (blink)
            {
                c.Smile(hx - 4, hy - 1, 12, 4);
                c.Smile(hx + 13, hy - 1, 12, 4);
            }
            else
            {
                var look = dash || slash ? 0.9f : 0.5f;
                c.Eye(hx - 4, hy + 1, 5.5f, 7f, look, 0f);
                c.Eye(hx + 13, hy + 1, 5.5f, 7f, look, 0f);
            }
            c.Fill(Paint.Ellipse(hx + 6, hy + 7, 4, 3), Paint.Ink);
            c.Smile(hx + 6, hy + 14, 9, 3);
            c.Line(Paint.Ink, 1.5f, hx + 16, hy + 9, hx + 27, hy + 6);
            c.Line(Paint.Ink, 1.5f, hx + 16, hy + 12, hx + 27, hy + 13);
            c.Blush(hx - 12, hy + 10);

            // Arm and sword in front
            if (slash)
            {
                Sword(c, hx + 18, 82, 8f, 36);
                c.Limb(fur, 9, 70 + lean * 0.5f, 84, hx + 16, 82);
            }
            else if (dash)
            {
                c.Limb(fur, 9, 58, 86, 48, 86);
            }
            else
            {
                Sword(c, 86, 94 + bob * 0.5f, 62f, 44);  // resting on the shoulder
                c.Limb(fur, 9, 76, 88 + bob * 0.5f, 86, 94 + bob * 0.5f);
            }
            c.Save(P("companion_otter_" + f));
        }
    }

    // ---------- Companion: pig with a spiked club (faces right) ----------
    // 0-3 = idle loop (breathing, club on the shoulder), 4 = dash (club raised behind the head),
    // 5 = smash (club swung down in front), 6 = blink.
    static void Pig(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("F4A3B4");
            var dark = Paint.Hex("E07F95");
            var belly = Paint.Hex("FCD3DC");
            var dash = f == 4;
            var smash = f == 5;
            var blink = f == 6;
            var buff = f >= 7;                      // 7-8 = buff: club raised high, happy hop (alternating)
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : f == 7 ? -4f : f == 8 ? 1f : 0f;
            var lean = dash ? 6f : smash ? 5f : 0f;

            if (dash) Club(c, 50, 70, 130f, 40);     // raised behind the head
            // Curly tail and feet
            c.Line(dark, 3.5f, 38, 96 - bob * 0.5f, 30, 92 - bob);
            c.Fill(Paint.Ellipse(28, 90 - bob, 4, 4), dark);
            c.Add(Paint.Ellipse(52, 114, 10, 6), dark);
            c.Add(Paint.Ellipse(76, 114, 10, 6), dark);
            // Round body
            c.Add(Paint.Ellipse(64 + lean * 0.5f, 92 + bob * 0.5f, 25 + bob * 0.4f, 23 - bob * 0.2f), skin);
            c.Flush();
            c.Fill(Paint.Ellipse(68 + lean * 0.5f, 96 + bob * 0.5f, 15, 14), belly);

            // Head with floppy triangle ears
            var hx = 62 + lean;
            var hy = 52 + bob;
            c.Add(Paint.Poly(hx - 26, hy - 10, hx - 22, hy - 34, hx - 6, hy - 22), skin);
            c.Add(Paint.Poly(hx + 26, hy - 10, hx + 22, hy - 34, hx + 6, hy - 22), skin);
            c.Add(Paint.Ellipse(hx, hy, 29, 25), skin);
            c.Flush();
            c.Fill(Paint.Poly(hx - 23, hy - 13, hx - 21, hy - 28, hx - 11, hy - 20), dark);
            c.Fill(Paint.Poly(hx + 23, hy - 13, hx + 21, hy - 28, hx + 11, hy - 20), dark);
            // Determined eyebrows, eyes
            if (buff)
            {
                // Happy "^ ^" eyes
                foreach (var ex in new[] { hx - 6, hx + 12 })
                {
                    c.Line(Paint.Ink, 3f, ex - 6, hy + 2, ex, hy - 4);
                    c.Line(Paint.Ink, 3f, ex, hy - 4, ex + 6, hy + 2);
                }
            }
            else if (blink)
            {
                c.Smile(hx - 6, hy - 2, 11, 4);
                c.Smile(hx + 12, hy - 2, 11, 4);
            }
            else
            {
                var look = dash || smash ? 0.9f : 0.5f;
                c.Eye(hx - 6, hy, 5f, 6.5f, look, 0f);
                c.Eye(hx + 12, hy, 5f, 6.5f, look, 0f);
            }
            if (buff)
            {
                // Relaxed, raised eyebrows (proud) instead of the angry ones
                c.Line(Paint.Ink, 2.5f, hx - 12, hy - 11, hx - 1, hy - 13);
                c.Line(Paint.Ink, 2.5f, hx + 6, hy - 13, hx + 18, hy - 11);
            }
            else
            {
                c.Line(Paint.Ink, 2.5f, hx - 12, hy - 11, hx - 1, hy - 8);
                c.Line(Paint.Ink, 2.5f, hx + 6, hy - 8, hx + 18, hy - 11);
            }
            // Big snout with nostrils, little grin
            c.Fill(Paint.Ellipse(hx + 6, hy + 11, 12, 8.5f), dark);
            c.Fill(Paint.Ellipse(hx + 2, hy + 11, 2.4f, 3.4f), Paint.Hex("8E3A50"));
            c.Fill(Paint.Ellipse(hx + 10, hy + 11, 2.4f, 3.4f), Paint.Hex("8E3A50"));
            if (buff) c.Fill(Paint.Ellipse(hx + 4, hy + 22, 5, 3.5f), Paint.Hex("8E3A50"));   // open happy mouth
            else c.Smile(hx + 4, hy + 21, 9, 3);
            c.Blush(hx - 16, hy + 9);

            // Arm and club in front
            if (buff)
            {
                // Club thrust up high beside the head, sparkles around its head
                var gy = 62 + bob;
                Club(c, 94, gy, 78f, 38);
                c.Limb(skin, 9, 76, 86 + bob * 0.5f, 94, gy);
                var sp = f == 7 ? 0f : 1f;
                Sparkle(c, 84 - sp * 6, 14 + sp * 4, 10f - sp * 3f);
                Sparkle(c, 116 + sp * 3, 22 - sp * 2, 7f + sp * 3f);
                Sparkle(c, 119 - sp * 3, 50 + sp * 5, 5.5f + sp * 2f);
            }
            else if (smash)
            {
                Club(c, hx + 14, 84, -25f, 40);
                c.Limb(skin, 9, 70 + lean * 0.5f, 84, hx + 14, 84);
            }
            else if (dash)
            {
                c.Limb(skin, 9, 58, 84, 50, 72);
            }
            else
            {
                Club(c, 88, 96 + bob * 0.5f, 58f, 40);   // resting on the shoulder
                c.Limb(skin, 9, 76, 90 + bob * 0.5f, 88, 96 + bob * 0.5f);
            }
            c.Save(P("companion_pig_" + f));
        }
    }

    // ---------- Companion: monkey king (fusion of the monkey and the otter; faces right) ----------
    // 0-3 = idle loop (staff held upright beside him), 4 = throw (arm up, hand empty), 5 = blink,
    // 6 = waiting for the staff to come back (hand held out, empty).
    static void Wukong(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var fur = Paint.Hex("C98A3E");
            var face = Paint.Hex("F6D2A2");
            var red = Paint.Hex("D9342B");
            var gold = Paint.Hex("FFC83A");
            var throwing = f == 4;
            var blink = f == 5;
            var waiting = f == 6;
            var pluck = f == 7;                     // 7 = hair tuft at the mouth, 8 = blowing it away (summon)
            var blow = f == 8;
            var holding = !throwing && !waiting;
            float[] breathe = { 0f, 1.5f, 3f, 1.5f };
            var bob = f <= 3 ? breathe[f] : throwing ? -3f : 0f;
            var cape = f <= 3 ? new[] { 0f, -2f, -4f, -2f }[f] : throwing ? 4f : 1f;

            // Red cape flowing behind, curly tail
            c.Add(Paint.Smooth(52, 74 + bob, 30, 84 + cape, 14, 108 + cape * 0.5f, 30, 112, 50, 104), red);
            c.Limb(fur, 7, 42, 100, 24, 98, 18 + cape * 0.3f, 80, 28, 74);
            // Feet, body
            c.Add(Paint.Ellipse(52, 113, 9, 6), fur);
            c.Add(Paint.Ellipse(78, 113, 9, 6), fur);
            c.Add(Paint.Ellipse(64, 92 + bob * 0.5f, 23, 21), fur);
            c.Flush();
            c.Fill(Paint.Ellipse(66, 96 + bob * 0.5f, 13, 12), face);
            // Golden armor vest with a red belt
            c.Fill(Paint.Poly(46, 80 + bob * 0.5f, 82, 80 + bob * 0.5f, 78, 100 + bob * 0.5f, 50, 100 + bob * 0.5f),
                Color.FromArgb(235, 255, 200, 58));
            c.Fill(Paint.RoundRect(46, 98 + bob * 0.5f, 36, 7, 3), red);
            c.Fill(Paint.Ellipse(64, 101.5f + bob * 0.5f, 4, 4), gold);

            // Staff held upright in the front hand (idle / blink)
            if (holding)
            {
                c.Add(Paint.RoundRect(93, 20 + bob * 0.6f, 8, 98, 4), red);
                c.Add(Paint.RoundRect(91, 16 + bob * 0.6f, 12, 12, 3), gold);
                c.Add(Paint.RoundRect(91, 108 + bob * 0.6f, 12, 12, 3), gold);
                c.Flush();
                c.Line(Color.FromArgb(120, 255, 255, 255), 2f, 95, 30 + bob * 0.6f, 95, 104 + bob * 0.6f);
            }

            // Head with ears
            var hy = 50 + bob;
            c.Add(Paint.Ellipse(36, hy, 10, 10), fur);
            c.Add(Paint.Ellipse(92, hy, 10, 10), fur);
            c.Add(Paint.Ellipse(64, hy + 2, 28, 25), fur);
            c.Flush();
            c.Fill(Paint.Ellipse(36, hy, 5.5f, 5.5f), face);
            c.Fill(Paint.Ellipse(92, hy, 5.5f, 5.5f), face);
            c.Fill(Paint.Smooth(44, hy, 64, hy - 10, 84, hy, 80, hy + 20, 64, hy + 26, 48, hy + 20), face);
            // Golden circlet across the forehead with a jewel and two upswept tips
            c.Add(Paint.RoundRect(38, hy - 16, 52, 7, 3.5f), gold);
            c.Add(Paint.Poly(38, hy - 13, 30, hy - 26, 42, hy - 15), gold);
            c.Add(Paint.Poly(90, hy - 13, 98, hy - 26, 86, hy - 15), gold);
            c.Flush();
            c.Fill(Paint.Ellipse(64, hy - 12.5f, 3.5f, 3.5f), red);
            // Brave eyebrows, eyes
            if (blink)
            {
                c.Smile(56, hy + 2, 12, 4);
                c.Smile(73, hy + 2, 12, 4);
            }
            else
            {
                c.Eye(56, hy + 4, 6, 7.5f, 0.6f, 0f);
                c.Eye(73, hy + 4, 6, 7.5f, 0.6f, 0f);
            }
            c.Line(Paint.Ink, 2.5f, 49, hy - 6, 61, hy - 3);
            c.Line(Paint.Ink, 2.5f, 67, hy - 3, 80, hy - 6);
            if (throwing) c.Fill(Paint.Ellipse(66, hy + 17, 5, 4), Paint.Hex("8E3A30"));   // shouting
            else if (blow) c.Fill(Paint.Ellipse(70, hy + 17, 3.5f, 3.5f), Paint.Hex("8E3A30")); // "o" blowing
            else c.Smile(66, hy + 16, 13, 5);
            if (blow)
            {
                // Puffed cheeks
                using (var b = new SolidBrush(Color.FromArgb(140, 255, 120, 130))) c.G.FillEllipse(b, 39, hy + 8, 16, 12);
                using (var b = new SolidBrush(Color.FromArgb(140, 255, 120, 130))) c.G.FillEllipse(b, 76, hy + 8, 16, 12);
            }
            else
            {
                c.Blush(47, hy + 13);
                c.Blush(83, hy + 13);
            }

            // Front arm
            if (throwing) c.Limb(fur, 9, 80, 82 + bob, 100, 58);
            else if (pluck) c.Limb(fur, 9, 80, 88, 78, 70);
            else if (blow) c.Limb(fur, 9, 80, 88, 90, 76);
            else if (waiting) c.Limb(fur, 9, 80, 88, 104, 82);
            else c.Limb(fur, 9, 80, 88 + bob * 0.5f, 96, 84 + bob * 0.6f);
            if (throwing)
            {
                Sparkle(c, 108, 44, 9f);
                Sparkle(c, 118, 64, 5.5f);
            }
            if (pluck)
            {
                // A little golden tuft of hair pinched at the lips
                for (var k = 0; k < 4; k++) c.Line(Paint.Hex("E0A030"), 2f, 76, 68, 80 + k * 3, 58 + k);
                Sparkle(c, 96, 50, 6f);
            }
            if (blow)
            {
                // Hairs flying away on a gust, turning into sparkles
                c.Line(Color.FromArgb(170, 255, 255, 255), 2.5f, 76, 66, 96, 60, 122, 62);
                c.Line(Color.FromArgb(170, 255, 255, 255), 2.5f, 76, 70, 98, 74, 124, 70);
                for (var k = 0; k < 5; k++)
                {
                    float sx = 86 + k * 8, sy = 56 + (k % 2) * 16 + k;
                    c.Line(Paint.Hex("E0A030"), 2.2f, sx, sy, sx + 5, sy - 2);
                }
                Sparkle(c, 118, 48, 7f);
                Sparkle(c, 112, 86, 5.5f);
            }
            c.Save(P("companion_wukong_" + f));
        }
    }

    // ---------- Companion: bear hunter with a big rifle (faces right; the rifle is drawn by the game) ----------
    // 0-3 = idle loop, 4 = blink, 5 = reloading (looking down at the gun, sweat drop).
    static void Bear(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var fur = Paint.Hex("9A6A42");
            var light = Paint.Hex("E8C9A0");
            var cap = Paint.Hex("F07A2A");
            float[] breathe = { 0f, 1.3f, 2.6f, 1.3f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var blink = f == 4;
            var reload = f == 5;

            // Feet, round body with a strap
            c.Add(Paint.Ellipse(50, 114, 11, 6.5f), fur);
            c.Add(Paint.Ellipse(78, 114, 11, 6.5f), fur);
            c.Add(Paint.Ellipse(64, 92 + bob * 0.5f, 27 + bob * 0.3f, 23 - bob * 0.2f), fur);
            c.Flush();
            c.Fill(Paint.Ellipse(66, 96 + bob * 0.5f, 16, 14), light);
            c.Line(Paint.Hex("5A3A22"), 5f, 46, 74 + bob * 0.5f, 84, 108 + bob * 0.5f);
            for (var k = 0; k < 4; k++)
                c.Fill(Paint.RoundRect(52 + k * 8, 80 + k * 7 + bob * 0.5f, 5, 8, 2), Paint.Hex("E8B030"));   // bullets on the strap

            // Head with round ears and an orange hunter cap
            var hy = 50 + bob;
            c.Add(Paint.Ellipse(40, hy - 18, 9, 9), fur);
            c.Add(Paint.Ellipse(88, hy - 18, 9, 9), fur);
            c.Add(Paint.Ellipse(64, hy, 30, 26), fur);
            c.Flush();
            c.Fill(Paint.Ellipse(40, hy - 18, 4.5f, 4.5f), light);
            c.Fill(Paint.Ellipse(88, hy - 18, 4.5f, 4.5f), light);
            var dome = new GraphicsPath();
            dome.AddArc(40, hy - 32, 48, 34, 180, 180);
            dome.CloseFigure();
            c.Add(dome, cap);
            c.Add(Paint.RoundRect(62, hy - 18, 36, 7, 3.5f), Paint.Darker(cap, 0.15f));   // brim to the right
            c.Flush();
            c.Fill(Paint.Ellipse(64, hy - 31, 3.5f, 3.5f), Paint.Darker(cap, 0.25f));
            // Muzzle, nose, eyes
            c.Fill(Paint.Ellipse(70, hy + 10, 15, 11), light);
            c.Fill(Paint.Ellipse(72, hy + 5, 5, 3.5f), Paint.Ink);
            if (blink)
            {
                c.Smile(57, hy - 2, 11, 4);
                c.Smile(80, hy - 2, 11, 4);
            }
            else
            {
                var lookY = reload ? 0.8f : 0f;
                c.Eye(57, hy - 1, 5f, 6.5f, 0.6f, lookY);
                c.Eye(80, hy - 1, 5f, 6.5f, 0.6f, lookY);
            }
            if (reload)
            {
                c.Line(Paint.Ink, 2.5f, 64, hy + 15, 76, hy + 14);   // concentrating, flat mouth
                c.Fill(Paint.Smooth(96, hy - 20, 100, hy - 10, 96, hy - 6, 92, hy - 10), Paint.Hex("8FD0FF")); // sweat drop
            }
            else c.Smile(71, hy + 15, 10, 4);
            c.Blush(48, hy + 10);
            c.Blush(92, hy + 10);

            // Paws in front, where the rifle is held
            c.Add(Paint.Ellipse(82, 88 + bob * 0.5f, 7, 7), fur);
            c.Add(Paint.Ellipse(94, 86 + bob * 0.5f, 7, 7), fur);
            c.Flush();
            c.Save(P("companion_bear_" + f));
        }
    }

    // Big hunting rifle lying horizontally, barrel to the right (192x48).
    static void Rifle()
    {
        using (var c = new Canvas(192, 48, 3f))
        {
            var wood = Paint.Hex("A0602E");
            var metal = Paint.Hex("4A505C");
            var dark = Paint.Hex("2C3038");
            c.Add(Paint.Poly(6, 18, 52, 16, 58, 30, 14, 38, 6, 34), wood);               // stock
            c.Add(Paint.RoundRect(64, 28, 12, 16, 3), dark);                            // magazine
            c.Add(Paint.RoundRect(46, 16, 66, 15, 5), metal);                            // receiver
            c.Add(Paint.RoundRect(104, 19, 82, 8, 3), dark);                             // long barrel
            c.Add(Paint.RoundRect(96, 26, 46, 8, 3), wood);                              // fore-grip
            c.Add(Paint.RoundRect(60, 6, 40, 9, 4), dark);                               // scope
            c.Flush();
            c.Fill(Paint.RoundRect(178, 17, 10, 12, 2), Paint.Hex("1A1D22"));            // muzzle brake
            c.Fill(Paint.Ellipse(62, 10.5f, 3, 4), Paint.Hex("7FD3FF"));                 // scope glass
            c.Shine(80, 21, 22, 3, 90);
            c.Line(Color.FromArgb(110, 255, 230, 190), 2f, 14, 22, 48, 20);
            c.Save(P("weapon_rifle"));
        }
    }

    // ---------- Companion: cowboy (fusion of the bear and the little gunner; faces right) ----------
    // 0-3 = idle loop, 4 = blink. The gatling gun is drawn by the game.
    static void Cowboy(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("F6C9A0");
            var hat = Paint.Hex("A8683A");
            var vest = Paint.Hex("7A4A2A");
            var shirt = Paint.Hex("F2E6D0");
            var jeans = Paint.Hex("3E5F9A");
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var blink = f == 4;

            // Legs, boots
            c.Add(Paint.Ellipse(52, 115, 11, 6), Paint.Hex("5A3A22"));
            c.Add(Paint.Ellipse(78, 115, 11, 6), Paint.Hex("5A3A22"));
            c.Add(Paint.RoundRect(47, 98, 11, 15, 3), jeans);
            c.Add(Paint.RoundRect(70, 98, 11, 15, 3), jeans);
            c.Flush();
            // Shirt, open vest, belt with a big buckle
            c.Add(Paint.RoundRect(42, 70 + bob, 44, 32 - bob * 0.5f, 10), shirt);
            c.Flush();
            c.Fill(Paint.Poly(42, 76 + bob, 56, 72 + bob, 58, 100, 42, 100), vest);
            c.Fill(Paint.Poly(86, 76 + bob, 72, 72 + bob, 70, 100, 86, 100), vest);
            c.Fill(Paint.Star(50, 86 + bob, 4.5f, 2f, 5, -90f), Paint.Hex("FFD24A"));       // sheriff star
            c.Fill(Paint.RoundRect(42, 97 + bob * 0.5f, 44, 6, 2), Paint.Hex("4A3020"));
            c.Fill(Paint.RoundRect(58, 96 + bob * 0.5f, 12, 8, 2), Paint.Hex("E8C040"));
            // Red bandana knotted at the neck
            c.Fill(Paint.Poly(52, 70 + bob, 78, 70 + bob, 65, 82 + bob), Paint.Hex("D83A32"));

            // Head
            var hy = 50 + bob;
            c.Add(Paint.Ellipse(64, hy, 27, 24), skin);
            c.Flush();
            // Wide cowboy hat: brim + crown with a band
            c.Add(Paint.Smooth(22, hy - 14, 64, hy - 20, 106, hy - 14, 100, hy - 8, 64, hy - 12, 28, hy - 8), hat);
            c.Add(Paint.Smooth(42, hy - 14, 46, hy - 36, 64, hy - 32, 82, hy - 36, 86, hy - 14), hat);
            c.Flush();
            c.Fill(Paint.RoundRect(43, hy - 19, 42, 6, 2), Paint.Hex("4A3020"));
            c.Line(Color.FromArgb(90, 255, 255, 255), 2.5f, 50, hy - 30, 56, hy - 22);
            // Determined face
            if (blink)
            {
                c.Smile(58, hy + 4, 11, 4);
                c.Smile(76, hy + 4, 11, 4);
            }
            else
            {
                c.Eye(58, hy + 4, 5.5f, 7f, 0.7f, 0f);
                c.Eye(76, hy + 4, 5.5f, 7f, 0.7f, 0f);
            }
            c.Line(Paint.Ink, 2.5f, 51, hy - 5, 63, hy - 3);
            c.Line(Paint.Ink, 2.5f, 70, hy - 3, 83, hy - 5);
            c.Smile(70, hy + 15, 12, 4);
            c.Blush(50, hy + 13);
            c.Blush(86, hy + 13);
            // Hands in front
            c.Add(Paint.Ellipse(80, 88 + bob * 0.5f, 6.5f, 6.5f), skin);
            c.Add(Paint.Ellipse(92, 86 + bob * 0.5f, 6.5f, 6.5f), skin);
            c.Flush();
            c.Save(P("companion_cowboy_" + f));
        }
    }

    // Huge six-barrel gatling gun, barrels to the right (224x96). Frames 0-2 shift the barrel shading so
    // cycling them looks like the barrels spinning.
    static void Gatling(int f)
    {
        using (var c = new Canvas(224, 96, 3f))
        {
            var metal = Paint.Hex("5A626E");
            var dark = Paint.Hex("2E333B");
            var light = Paint.Hex("8C96A4");
            var brass = Paint.Hex("E0B040");
            // Ammo belt hanging below
            for (var k = 0; k < 6; k++)
                c.Add(Paint.RoundRect(60 + k * 9 - k * k * 0.6f, 62 + k * 4, 7, 14, 2), brass);
            // Rear housing with handles
            c.Add(Paint.RoundRect(8, 30, 20, 36, 6), dark);
            c.Add(Paint.RoundRect(24, 22, 64, 50, 12), metal);
            c.Add(Paint.RoundRect(54, 12, 22, 12, 4), dark);                         // top carry handle
            // Barrel cluster: 3 visible barrels stacked + front clamps
            float[] ys = { 30, 44, 58 };
            for (var b = 0; b < 3; b++)
            {
                var shade = (b + f) % 3 == 0 ? light : (b + f) % 3 == 1 ? metal : dark;
                c.Add(Paint.RoundRect(84, ys[b] - 5, 132, 10, 4), shade);
            }
            c.Add(Paint.RoundRect(110, 24, 12, 46, 4), dark);
            c.Add(Paint.RoundRect(196, 24, 12, 46, 4), dark);
            c.Flush();
            for (var b = 0; b < 3; b++) c.Fill(Paint.Ellipse(214, ys[b], 3, 3.5f), Paint.Hex("15181C"));   // muzzles
            c.Shine(56, 32, 26, 4, 80);
            c.Fill(Paint.Ellipse(40, 47, 7, 7), Paint.Hex("D83A32"));                // red rivet
            c.Save(P("weapon_gatling_" + f));
        }
    }

    // Only the flame bear and its flamethrower (used to add them without redrawing everything).
    public static void RunFlameBear(string outputDir)
    {
        dir = outputDir;
        for (var f = 0; f < 6; f++) FlameBear(f);
        Flamethrower();
    }

    // ---------- Companion: drunken flame bear (fusion of the bear hunter + Chi Pheo; faces right) ----------
    // 0-3 = idle loop (tipsy sway), 4 = blink, 5 = firing (shouting). The flamethrower is drawn by the game.
    static void FlameBear(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var fur = Paint.Hex("8E5E3A");
            var light = Paint.Hex("E8C9A0");
            var tank = Paint.Hex("D8342C");
            float[] breathe = { 0f, 1.3f, 2.6f, 1.3f };
            float[] sway = { 0f, 1.5f, 0f, -1.5f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var sx = f <= 3 ? sway[f] : 0f;
            var blink = f == 4;
            var firing = f == 5;

            // Fuel tank on its back (behind the body), with a yellow hazard band and a hose to the hands
            c.Add(Paint.RoundRect(18, 62 + bob * 0.5f, 22, 42, 9), tank);
            c.Flush();
            c.Fill(Paint.RoundRect(18, 76 + bob * 0.5f, 22, 7, 2), Paint.Hex("F6C445"));
            c.Fill(Paint.RoundRect(24, 56 + bob * 0.5f, 10, 8, 3), Paint.Hex("3A3F48"));
            c.Shine(24, 66 + bob * 0.5f, 4, 20, 90);

            // Feet, round belly
            c.Add(Paint.Ellipse(50, 114, 11, 6.5f), fur);
            c.Add(Paint.Ellipse(78, 114, 11, 6.5f), fur);
            c.Add(Paint.Ellipse(64 + sx * 0.4f, 92 + bob * 0.5f, 27 + bob * 0.3f, 23 - bob * 0.2f), fur);
            c.Flush();
            c.Fill(Paint.Ellipse(66 + sx * 0.4f, 96 + bob * 0.5f, 16, 14), light);
            c.Line(Paint.Hex("2E333B"), 4.5f, 34, 70 + bob * 0.5f, 80, 92 + bob * 0.5f);   // tank strap / hose

            // Head, tilted a little with the sway; red headband tied at the back (Chi Pheo style)
            var hx = 64 + sx;
            var hy = 50 + bob;
            c.Add(Paint.Ellipse(hx - 24, hy - 18, 9, 9), fur);
            c.Add(Paint.Ellipse(hx + 24, hy - 18, 9, 9), fur);
            c.Add(Paint.Ellipse(hx, hy, 30, 26), fur);
            c.Flush();
            c.Fill(Paint.Ellipse(hx - 24, hy - 18, 4.5f, 4.5f), light);
            c.Fill(Paint.Ellipse(hx + 24, hy - 18, 4.5f, 4.5f), light);
            var band = Paint.Hex("C8282A");
            c.Fill(Paint.RoundRect(hx - 30, hy - 14, 60, 8, 3), band);
            c.Fill(Paint.Poly(hx - 28, hy - 12, hx - 42, hy - 20, hx - 40, hy - 8), band);   // knot tails
            c.Fill(Paint.Poly(hx - 28, hy - 10, hx - 44, hy - 4, hx - 36, hy + 2), band);
            // Muzzle, big red drunk nose, droopy eyes
            c.Fill(Paint.Ellipse(hx + 6, hy + 10, 15, 11), light);
            c.Fill(Paint.Ellipse(hx + 8, hy + 5, 6, 4.5f), Paint.Hex("E0443C"));
            c.Fill(Paint.Ellipse(hx + 6, hy + 3.5f, 2, 1.5f), Color.FromArgb(200, 255, 255, 255));
            if (blink)
            {
                c.Smile(hx - 7, hy - 2, 11, 4);
                c.Smile(hx + 16, hy - 2, 11, 4);
            }
            else
            {
                c.Eye(hx - 7, hy - 1, 5f, firing ? 6.5f : 4.5f, 0.6f, firing ? 0f : 0.4f);
                c.Eye(hx + 16, hy - 1, 5f, firing ? 6.5f : 4.5f, 0.6f, firing ? 0f : 0.4f);
                if (!firing)
                {
                    // Heavy, half-shut lids
                    c.Line(fur, 4f, hx - 13, hy - 4, hx - 1, hy - 4);
                    c.Line(fur, 4f, hx + 10, hy - 4, hx + 22, hy - 4);
                }
            }
            if (firing)
            {
                c.Fill(Paint.Ellipse(hx + 8, hy + 16, 6, 5), Paint.Ink);   // shouting
                c.Fill(Paint.Ellipse(hx + 8, hy + 18, 3.5f, 2.5f), Paint.Hex("E0605A"));
            }
            else c.Smile(hx + 7, hy + 15, 10, 4);
            // Strong drunk blush
            c.Fill(Paint.Ellipse(hx - 16, hy + 10, 7, 4.5f), Color.FromArgb(170, 240, 90, 90));
            c.Fill(Paint.Ellipse(hx + 28, hy + 10, 7, 4.5f), Color.FromArgb(170, 240, 90, 90));

            // Paws in front, where the flamethrower is held
            c.Add(Paint.Ellipse(82, 88 + bob * 0.5f, 7, 7), fur);
            c.Add(Paint.Ellipse(94, 86 + bob * 0.5f, 7, 7), fur);
            c.Flush();
            c.Save(P("companion_flamebear_" + f));
        }
    }

    // Flamethrower lying horizontally, nozzle to the right (192x64), small blue pilot flame at the tip.
    static void Flamethrower()
    {
        using (var c = new Canvas(192, 64, 3f))
        {
            var metal = Paint.Hex("5A626E");
            var dark = Paint.Hex("2E333B");
            var red = Paint.Hex("D8342C");
            c.Add(Paint.Poly(8, 26, 34, 22, 40, 36, 30, 52, 16, 50, 10, 38), dark);        // rear grip
            c.Add(Paint.RoundRect(30, 18, 70, 22, 8), metal);                               // body
            c.Add(Paint.RoundRect(44, 36, 40, 18, 7), red);                                 // fuel canister under it
            c.Add(Paint.RoundRect(92, 23, 72, 11, 4), dark);                                // barrel
            c.Add(Paint.RoundRect(104, 20, 10, 17, 3), metal);                              // barrel clamps
            c.Add(Paint.RoundRect(136, 20, 10, 17, 3), metal);
            c.Add(Paint.Poly(160, 20, 180, 16, 180, 41, 160, 37), metal);                   // flared nozzle
            c.Add(Paint.RoundRect(68, 40, 9, 16, 3), dark);                                 // front handle
            c.Flush();
            c.Fill(Paint.RoundRect(44, 42, 40, 5, 2), Paint.Hex("F6C445"));                 // hazard band
            c.Fill(Paint.Ellipse(178, 28.5f, 3, 9), Paint.Hex("15181C"));                   // nozzle mouth
            c.Fill(Paint.Ellipse(186, 28.5f, 5, 4), Paint.Hex("5AB8FF"));                   // pilot flame
            c.Fill(Paint.Ellipse(186, 28.5f, 2.5f, 2), Paint.Hex("DFF3FF"));
            c.Shine(40, 21, 40, 4, 90);
            c.Save(P("weapon_flamethrower"));
        }
    }

    // ---------- Companion: monk sitting cross-legged, tapping a wooden fish drum and chanting (faces right) ----------
    // 0 = mallet up, chanting (mouth open), 1 = mallet up, mouth closed, 2 = mallet striking the drum.
    static void Monk(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("F4CDA4");
            var robe = Paint.Hex("F2A230");
            var sash = Paint.Hex("C9561E");
            var wood = Paint.Hex("A8482A");
            var hit = f == 2;
            var sway = f == 1 ? 1f : 0f;

            // Crossed legs: a wide robe base, feet tucked in
            c.Add(Paint.Ellipse(58, 106, 40, 14), robe);
            c.Add(Paint.Ellipse(38, 108, 9, 5), skin);
            c.Add(Paint.Ellipse(76, 110, 9, 5), skin);
            // Body in the robe, sash over one shoulder
            c.Add(Paint.Smooth(36, 104, 38, 76 + sway, 58, 66 + sway, 78, 76 + sway, 82, 104), robe);
            c.Flush();
            c.Fill(Paint.Poly(44, 70 + sway, 54, 66 + sway, 80, 100, 70, 104), sash);
            c.Line(Paint.Darker(robe, 0.2f), 2f, 40, 104, 58, 112, 78, 106);

            // Wooden fish drum in front (round, with a carved mouth slit)
            c.Add(Paint.Ellipse(100, 106, 17, 13), wood);
            c.Flush();
            c.Line(Paint.Hex("5A2414"), 3f, 88, 104, 104, 101, 114, 106);
            c.Shine(96, 99, 7, 3, 110);
            if (hit)
            {
                // Little impact lines
                c.Line(Paint.Hex("FFE680"), 2.5f, 110, 84, 114, 78);
                c.Line(Paint.Hex("FFE680"), 2.5f, 118, 90, 125, 87);
                c.Line(Paint.Hex("FFE680"), 2.5f, 100, 82, 100, 75);
            }

            // Bald head with the ordination dots, peaceful closed eyes
            var hy = 46 + sway;
            c.Add(Paint.Ellipse(58, hy, 25, 24), skin);
            c.Add(Paint.Ellipse(34, hy + 2, 5, 7), skin);
            c.Flush();
            for (var r = 0; r < 3; r++)
                for (var k = 0; k < 3; k++)
                    c.Fill(Paint.Ellipse(50 + k * 8, hy - 18 + r * 5, 1.8f, 1.8f), Paint.Hex("B98A64"));
            c.Shine(48, hy - 12, 6, 3, 120);
            c.Smile(56, hy + 1, 10, 3);   // closed eyes
            c.Smile(72, hy + 1, 10, 3);
            c.Line(Paint.Ink, 2f, 51, hy - 6, 60, hy - 7);
            c.Line(Paint.Ink, 2f, 68, hy - 7, 77, hy - 6);
            if (f == 0) c.Fill(Paint.Ellipse(66, hy + 13, 3.5f, 3f), Paint.Hex("8E3A30")); // chanting "o"
            else c.Line(Paint.Ink, 2f, 62, hy + 13, 70, hy + 13);
            c.Blush(50, hy + 9);
            c.Blush(80, hy + 9);

            // Left hand: prayer hand at the chest with prayer beads
            c.Add(Paint.Ellipse(56, 82 + sway, 6, 8), skin);
            c.Flush();
            for (var k = 0; k < 6; k++)
                c.Fill(Paint.Ellipse(50 + k * 2.5f, 90 + sway + (float)Math.Sin(k) * 2, 2.2f, 2.2f), Paint.Hex("6B3A22"));
            // Right hand with the mallet: raised, or down on the drum
            if (hit)
            {
                c.Limb(robe, 9, 74, 80, 92, 88);
                c.Limb(Paint.Hex("D8B07A"), 3.5f, 92, 88, 106, 92);
                c.Add(Paint.Ellipse(107, 92, 5, 4), Paint.Hex("D8B07A"));
                c.Add(Paint.Ellipse(91, 88, 5, 5), skin);
            }
            else
            {
                c.Limb(robe, 9, 74, 80, 88, 74);
                c.Limb(Paint.Hex("D8B07A"), 3.5f, 88, 74, 100, 62);
                c.Add(Paint.Ellipse(101, 61, 5, 4), Paint.Hex("D8B07A"));
                c.Add(Paint.Ellipse(87, 74, 5, 5), skin);
            }
            c.Flush();
            c.Save(P("companion_monk_" + f));
        }
    }

    // ---------- Companion: drunk village tough with a green fire bottle (faces right) ----------
    // 0-3 = idle drunken wobble (bottle in hand), 4 = throw (arm up, hand empty), 5 = hiccup ("hic!").
    static void Drunkard(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("E9B48A");
            var flush = Paint.Hex("E06A5A");
            var shirt = Paint.Hex("8A5A34");
            var pants = Paint.Hex("3A3A44");
            var throwing = f == 4;
            var hic = f == 5;
            float[] leanX = { 0f, 3f, 1f, -3f };
            float[] leanY = { 0f, 1.5f, 3f, 1.5f };
            var lx = f <= 3 ? leanX[f] : throwing ? 4f : -2f;
            var ly = f <= 3 ? leanY[f] : 0f;

            // Legs apart (unsteady), bare feet
            c.Add(Paint.Ellipse(46, 116, 9, 5), skin);
            c.Add(Paint.Ellipse(80, 116, 9, 5), skin);
            c.Add(Paint.Poly(42, 96, 56, 96, 52, 114, 40, 114), pants);
            c.Add(Paint.Poly(70, 96, 84, 96, 86, 114, 74, 114), pants);
            c.Flush();
            // Torso in an open brown peasant shirt
            c.Add(Paint.RoundRect(42 + lx * 0.5f, 68 + ly, 44, 32, 11), shirt);
            c.Flush();
            c.Fill(Paint.Poly(58 + lx * 0.5f, 69 + ly, 70 + lx * 0.5f, 69 + ly, 64 + lx * 0.5f, 90 + ly), skin);   // open collar
            c.Line(Paint.Darker(shirt, 0.3f), 2f, 64 + lx * 0.5f, 90 + ly, 64 + lx * 0.5f, 99);
            c.Fill(Paint.Ellipse(52 + lx * 0.5f, 84 + ly, 4, 3), Paint.Darker(shirt, 0.2f));                     // patch

            // Head: shaved, stubble, red nose and cheeks, scar, sleepy eyes, crooked grin
            var hx = 64 + lx;
            var hy = 46 + ly;
            c.Add(Paint.Ellipse(hx, hy, 25, 24), skin);
            c.Add(Paint.Ellipse(hx - 24, hy + 2, 5, 7), skin);
            c.Flush();
            using (var stubble = new SolidBrush(Color.FromArgb(70, 60, 50, 50)))
            {
                c.G.FillPie(stubble, hx - 25, hy - 25, 50, 34, 180, 180);                  // shaved head shadow
                c.G.FillEllipse(stubble, hx - 6, hy + 8, 28, 16);                          // stubbly jaw
            }
            c.Fill(Paint.Ellipse(hx - 9, hy + 8, 7, 5), Color.FromArgb(170, flush.R, flush.G, flush.B));
            c.Fill(Paint.Ellipse(hx + 15, hy + 8, 7, 5), Color.FromArgb(170, flush.R, flush.G, flush.B));
            c.Fill(Paint.Ellipse(hx + 9, hy + 4, 5, 4.5f), flush);                         // red nose
            c.Line(Paint.Hex("A0483C"), 2f, hx - 16, hy - 8, hx - 6, hy + 4);             // scar
            c.Line(Paint.Hex("A0483C"), 1.5f, hx - 14, hy - 3, hx - 9, hy - 5);
            // Half-closed drunk eyes (heavy lids)
            foreach (var ex in new[] { hx - 2, hx + 16 })
            {
                using (var white = new SolidBrush(Color.White)) c.G.FillEllipse(white, ex - 5, hy - 5, 10, 8);
                using (var ink = new SolidBrush(Paint.Ink)) c.G.FillEllipse(ink, ex - 1, hy - 2, 5, 5);
                using (var lid = new SolidBrush(skin)) c.G.FillRectangle(lid, ex - 6, hy - 7, 12, 5);
                c.Line(Paint.Ink, 2.2f, ex - 6, hy - 2, ex + 6, hy - 2);
            }
            if (hic)
            {
                c.Fill(Paint.Ellipse(hx + 8, hy + 16, 4, 4), Paint.Hex("7A2E26"));          // "hic!" mouth
                using (var bubble = new SolidBrush(Color.FromArgb(200, 255, 255, 255))) c.G.FillEllipse(bubble, hx + 20, hy - 30, 14, 14);
                using (var pen = new Pen(Paint.Ink, 1.5f)) c.G.DrawEllipse(pen, hx + 20, hy - 30, 14, 14);
            }
            else c.Line(Paint.Ink, 2.5f, hx, hy + 15, hx + 8, hy + 17, hx + 16, hy + 13);  // crooked grin

            // Arm and the bottle
            if (throwing)
            {
                c.Limb(shirt, 9, 80 + lx * 0.5f, 76 + ly, 100, 54);
                c.Add(Paint.Ellipse(101, 52, 6, 6), skin);
                c.Flush();
            }
            else
            {
                var by = 86 + ly + (f == 1 ? 2 : f == 3 ? -2 : 0);
                c.Limb(shirt, 9, 80 + lx * 0.5f, 76 + ly, 92, by);
                Bottle(c, 96, by - 4, 0.75f);
                c.Add(Paint.Ellipse(92, by, 6, 6), skin);
                c.Flush();
            }
            c.Save(P("companion_drunk_" + f));
        }
    }

    // Green glass fire bottle standing upright, its bottom at (x, y), with a rag and a little flame on top.
    static void Bottle(Canvas c, float x, float y, float s)
    {
        var glass = Paint.Hex("3FBF4A");
        c.Add(Paint.RoundRect(x - 10 * s, y - 2 - 30 * s, 20 * s, 30 * s, 7 * s), glass);       // body
        c.Add(Paint.RoundRect(x - 4.5f * s, y - 2 - 44 * s, 9 * s, 16 * s, 3 * s), glass);      // neck
        c.Add(Paint.Poly(x - 4 * s, y - 2 - 44 * s, x + 6 * s, y - 2 - 52 * s, x + 9 * s, y - 2 - 46 * s,
            x + 3 * s, y - 2 - 42 * s), Paint.Hex("E8D8B0"));                                     // rag
        c.Flush();
        c.Fill(Paint.RoundRect(x - 7 * s, y - 2 - 22 * s, 14 * s, 12 * s, 3 * s), Paint.Hex("F2E6C8"));  // label
        c.Shine(x - 4 * s, y - 2 - 20 * s, 2.5f * s, 9 * s, 140);
        c.Fill(Paint.Smooth(x + 7 * s, y - 2 - 64 * s, x + 12 * s, y - 2 - 52 * s, x + 6 * s, y - 2 - 48 * s,
            x + 2 * s, y - 2 - 54 * s), Paint.Hex("FFA020"));                                     // flame
        c.Fill(Paint.Ellipse(x + 6.5f * s, y - 2 - 52 * s, 2.5f * s, 4 * s), Paint.Hex("FFF0A0"));
    }

    // The thrown bottle (48x72), spun by the game.
    // ---------- Companion: archer in a conical straw hat (nón lá) holding a bow (faces right) ----------
    // 0-3 idle (breathing bob), 4 shooting (string pulled back, arrow nocked), 5 blink.
    static void Archer(int f) { ArcherFigure(f, false, "companion_archer_"); }

    // ---------- Companion (fusion of the slingshot frog + the archer): Robin Hood ----------
    // Same pose set as the archer with a green feathered cap, plus 6 = ultimate (bow raised, glowing).
    static void RobinHood(int f) { ArcherFigure(f, true, "companion_robinhood_"); }

    static void ArcherFigure(int f, bool robin, string file)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("F2C49A");
            var tunic = robin ? Paint.Hex("3F8F36") : Paint.Hex("9A6234"); // Robin in green, the plain archer in brown
            var pants = robin ? Paint.Hex("5A3E26") : Paint.Hex("4E3A2A");
            var wood = Paint.Hex("9A5A2A");
            var straw = Paint.Hex("EED9A0");
            var ult = robin && f == 6;
            var shooting = f == 4 || ult;
            var blink = f == 5;
            if (ult)
                using (var glow = new SolidBrush(Color.FromArgb(90, 140, 255, 110))) c.G.FillEllipse(glow, 6, 8, 116, 116);
            float[] bobs = { 0f, 1f, 2f, 1f };
            var by = f <= 3 ? bobs[f] : 0f;

            // Legs and feet
            c.Add(Paint.Ellipse(50, 116, 9, 5), Paint.Hex("4A3020"));
            c.Add(Paint.Ellipse(76, 116, 9, 5), Paint.Hex("4A3020"));
            c.Add(Paint.Poly(45, 96, 58, 96, 56, 114, 45, 114), pants);
            c.Add(Paint.Poly(68, 96, 81, 96, 81, 114, 70, 114), pants);
            c.Flush();
            // Quiver on the back (behind the body)
            c.Add(Paint.RoundRect(30, 60 + by, 12, 34, 4), Paint.Hex("8A5530"));
            c.Flush();
            c.Line(Paint.Hex("D8C8A8"), 2f, 33, 61 + by, 30, 52 + by);
            c.Line(Paint.Hex("D8C8A8"), 2f, 38, 61 + by, 38, 51 + by);
            c.Fill(Paint.Poly(27, 50 + by, 33, 50 + by, 30, 45 + by), Paint.Hex("D9443A"));
            c.Fill(Paint.Poly(35, 49 + by, 41, 49 + by, 38, 44 + by), Paint.Hex("F5F0E6"));
            // Body: green tunic with a belt
            c.Add(Paint.RoundRect(42, 70 + by, 42, 30, 11), tunic);
            c.Flush();
            c.Fill(Paint.RoundRect(42, 88 + by, 42, 5, 2), Paint.Hex("4A3020"));
            c.Fill(Paint.RoundRect(60, 87 + by, 7, 7, 2), Paint.Hex("E3B341"));
            c.Line(Paint.Darker(tunic, 0.3f), 2f, 63, 72 + by, 63, 87 + by);

            // Head
            var hx = 64f;
            var hy = 54f + by;
            c.Add(Paint.Ellipse(hx, hy, 21, 19), skin);
            c.Flush();
            // Face: eyes looking right, small determined smile, rosy cheeks
            if (blink)
            {
                c.Line(Paint.Ink, 2.5f, hx - 2, hy + 1, hx + 6, hy + 1);
                c.Line(Paint.Ink, 2.5f, hx + 12, hy + 1, hx + 20, hy + 1);
            }
            else
            {
                c.Eye(hx + 2, hy + 1, 4.5f, 5.5f, 1f, 0f);
                c.Eye(hx + 16, hy + 1, 4.5f, 5.5f, 1f, 0f);
            }
            c.Blush(hx - 4, hy + 9);
            c.Blush(hx + 20, hy + 9);
            if (robin)
            {
                // Confident grin and a little pointed goatee
                c.Line(Paint.Ink, 2.2f, hx + 4, hy + 11, hx + 9, hy + 14, hx + 15, hy + 10);
                c.Fill(Paint.Poly(hx + 6, hy + 16, hx + 13, hy + 16, hx + 9, hy + 22), Paint.Hex("7A4A26"));
                // Robin Hood cap: green felt, pointed at the front, brim turned up at the back, long red feather
                RobinHat(c, hx + 2, hy - 9, 1f);
            }
            else
            {
                c.Line(Paint.Ink, 2.2f, hx + 5, hy + 12, hx + 9, hy + 14, hx + 14, hy + 12);
                // Chin strap, then the conical straw hat (nón lá): wide cone, woven rings, a dark rim band
                c.Line(Paint.Hex("7A5A30"), 1.6f, hx - 18, hy - 4, hx - 6, hy + 18, hx + 8, hy + 19);
                var top = 12f + by;
                var brimY = 46f + by;
                c.Add(Paint.Poly(hx - 44, brimY, hx + 44, brimY, hx + 3, top), straw);
                c.Flush();
                using (var pen = new Pen(Color.FromArgb(120, 170, 130, 60), 1.6f))
                {
                    for (var k = 1; k <= 3; k++)
                    {
                        var t = k / 4f;
                        var y = top + (brimY - top) * t;
                        c.G.DrawLine(pen, hx + 3 - 44 * t, y, hx + 3 + 41 * t, y);
                    }
                    for (var k = -3; k <= 3; k++)
                        c.G.DrawLine(pen, hx + 3, top + 2, hx + k * 12, brimY - 1);
                }
                c.Fill(Paint.Poly(hx - 44, brimY, hx + 44, brimY, hx + 40, brimY + 3, hx - 40, brimY + 3), Paint.Hex("B08A48"));
                c.Shine(hx - 8, top + 18, 8, 3, 110);
            }

            // Bow in front (bulging forward; raised high and glowing in the ultimate), string, arms
            var gripX = 102f;
            var gripY = ult ? 66f : 80f + by;
            if (ult)
                using (var aura = new Pen(Color.FromArgb(150, 170, 255, 120), 14f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    c.G.DrawArc(aura, gripX - 24, gripY - 28, 24, 56, -75, 150);
            using (var ink = new Pen(Paint.Ink, 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                c.G.DrawArc(ink, gripX - 24, gripY - 28, 24, 56, -75, 150);
            using (var bow = new Pen(ult ? Paint.Hex("7FE05A") : wood, 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                c.G.DrawArc(bow, gripX - 24, gripY - 28, 24, 56, -75, 150);
            var endX = gripX - 12 + 12 * (float)Math.Cos(75 * Math.PI / 180);
            var endTop = gripY - 28 * (float)Math.Sin(75 * Math.PI / 180);
            var endBottom = gripY + 28 * (float)Math.Sin(75 * Math.PI / 180);
            var pullX = shooting ? 76f : endX;
            c.Line(Color.FromArgb(230, 245, 240, 225), 1.6f, endX, endTop, pullX, gripY, endX, endBottom);
            if (shooting)
            {
                // Arrow nocked on the pulled string
                c.Line(Paint.Hex("3FD84A"), 2.6f, pullX, gripY, gripX + 14, gripY);
                c.Fill(Paint.Poly(gripX + 12, gripY - 4, gripX + 21, gripY, gripX + 12, gripY + 4), Paint.Hex("B8FF7A"));
                c.Fill(Paint.Poly(pullX, gripY, pullX + 6, gripY - 4, pullX + 8, gripY), Paint.Hex("D9443A"));
                c.Fill(Paint.Poly(pullX, gripY, pullX + 6, gripY + 4, pullX + 8, gripY), Paint.Hex("D9443A"));
                // Back hand at the string
                c.Limb(tunic, 8, 76, 76 + by, pullX + 1, gripY);
                c.Add(Paint.Ellipse(pullX, gripY, 5, 5), skin);
            }
            // Front arm holding the bow
            c.Limb(tunic, 8, 78, 78 + by, gripX - 4, gripY);
            c.Add(Paint.Ellipse(gripX - 2, gripY, 5.5f, 5.5f), skin);
            c.Flush();
            c.Save(P(file + f));
        }
    }

    // Robin Hood cap (facing right): green felt, pointed at the front, brim turned up at the back, a darker band and
    // a long red feather sweeping up and back. (cx, bottom) = middle of its lower edge, s = size.
    static void RobinHat(Canvas c, float cx, float bottom, float s)
    {
        var felt = Paint.Hex("3E9A3A");
        // Feather behind the cap
        var feather = Paint.Smooth(cx - 14 * s, bottom - 18 * s, cx - 30 * s, bottom - 32 * s, cx - 44 * s, bottom - 40 * s,
            cx - 34 * s, bottom - 24 * s);
        c.Add(feather, Paint.Hex("E0453A"));
        c.Flush();
        c.Line(Paint.Hex("FFD0B0"), 1.4f * s, cx - 16 * s, bottom - 19 * s, cx - 40 * s, bottom - 37 * s);
        // Cap: back flap up, round crown, long point at the front
        var cap = Paint.Smooth(cx - 26 * s, bottom, cx - 29 * s, bottom - 13 * s, cx - 10 * s, bottom - 25 * s,
            cx + 12 * s, bottom - 18 * s, cx + 34 * s, bottom - 7 * s, cx + 22 * s, bottom + 1 * s);
        c.Add(cap, felt);
        c.Flush();
        // Band along the bottom + a little gold buckle, crease, shine
        c.Line(Paint.Darker(felt, 0.35f), 3.5f * s, cx - 25 * s, bottom - 2 * s, cx, bottom - 1 * s, cx + 22 * s, bottom - 1 * s);
        c.Fill(Paint.RoundRect(cx - 4 * s, bottom - 5 * s, 6 * s, 6 * s, 1.5f * s), Paint.Hex("E3B341"));
        c.Line(Paint.Darker(felt, 0.25f), 1.6f * s, cx - 22 * s, bottom - 6 * s, cx - 12 * s, bottom - 20 * s);
        c.Shine(cx - 6 * s, bottom - 18 * s, 6 * s, 2.5f * s, 100);
    }

    // Arrow pointing right, bright green so it stands out on the sand: lime head, green shaft and fletching.
    static void ArrowSprite()
    {
        using (var c = new Canvas(112, 28, 2f))
        {
            c.Limb(Paint.Hex("3FD84A"), 4.5f, 18, 14, 92, 14);
            c.Add(Paint.Poly(88, 6, 108, 14, 88, 22, 92, 14), Paint.Hex("B8FF7A"));
            c.Add(Paint.Poly(6, 5, 24, 11, 30, 14, 12, 14), Paint.Hex("1FA64A"));
            c.Add(Paint.Poly(6, 23, 24, 17, 30, 14, 12, 14), Paint.Hex("9CF26B"));
            c.Flush();
            c.Shine(97, 11, 4, 1.5f, 150);
            c.Save(P("projectile_arrow"));
        }
    }

    // ---------- Companion (fusion turtle mage + Chi Pheo): rocket gunner, red suit, goggles, bazooka (faces right) ----------
    // 0-3 idle (breathing bob), 4 firing (recoil, back blast, muzzle flash), 5 blink (glint on the goggles).
    static void Rocketeer(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("F2C49A");
            var suit = Paint.Hex("D9342B");
            var dark = Paint.Hex("3A2626");
            var white = Paint.Hex("F4F4F2");
            var firing = f == 4;
            var blink = f == 5;
            float[] bobs = { 0f, 1f, 2f, 1f };
            var by = f <= 3 ? bobs[f] : 0f;
            var kick = firing ? -3f : 0f;   // recoil pushes the bazooka back

            // Back blast smoke (firing)
            if (firing)
            {
                c.Add(Paint.Ellipse(14, 80, 10, 9), Paint.Hex("D8D4CC"));
                c.Add(Paint.Ellipse(8, 90, 7, 6), Paint.Hex("C8C4BC"));
                c.Flush();
            }
            // Boots and legs
            c.Add(Paint.Ellipse(50, 116, 10, 5), dark);
            c.Add(Paint.Ellipse(77, 116, 10, 5), dark);
            c.Add(Paint.Poly(45, 96, 58, 96, 57, 114, 45, 114), Paint.Darker(suit, 0.15f));
            c.Add(Paint.Poly(68, 96, 81, 96, 82, 114, 70, 114), Paint.Darker(suit, 0.15f));
            c.Flush();
            // Red jumpsuit: belt, zip, shoulder badge
            c.Add(Paint.RoundRect(42, 70 + by, 42, 30, 11), suit);
            c.Flush();
            c.Fill(Paint.RoundRect(42, 88 + by, 42, 5, 2), dark);
            c.Fill(Paint.RoundRect(60, 87 + by, 7, 7, 2), Paint.Hex("E3B341"));
            c.Line(Paint.Darker(suit, 0.35f), 2f, 63, 72 + by, 63, 87 + by);
            c.Fill(Paint.Star(50, 78 + by, 4.5f, 2f, 5, -90f), white);

            // Head
            var hx = 64f;
            var hy = 54f + by;
            c.Add(Paint.Ellipse(hx, hy, 21, 19), skin);
            c.Flush();
            // Red helmet (top half of the head) with a white stripe
            c.Add(Paint.Pie(hx, hy + 1, 24, 180, 180), suit);
            c.Flush();
            c.Line(white, 3f, hx - 2, hy - 22, hx + 2, hy - 1);
            c.Shine(hx - 9, hy - 14, 6, 2.5f, 120);
            // Goggles: strap + two big dark round lenses with gold rims
            c.Line(dark, 4f, hx - 22, hy + 1, hx + 22, hy + 1);
            foreach (var lx in new[] { hx + 3f, hx + 17f })
            {
                using (var rim = new SolidBrush(Paint.Hex("E3B341"))) c.G.FillEllipse(rim, lx - 8, hy - 7, 16, 15);
                using (var ink = new Pen(Paint.Ink, 2f)) c.G.DrawEllipse(ink, lx - 8, hy - 7, 16, 15);
                using (var lens = new SolidBrush(Paint.Hex("26303E"))) c.G.FillEllipse(lens, lx - 5.5f, hy - 4.5f, 11, 10);
                using (var glint = new SolidBrush(Color.FromArgb(blink ? 255 : 170, 255, 255, 255)))
                {
                    c.G.FillEllipse(glint, lx - 3.5f, hy - 3f, blink ? 5f : 3.5f, blink ? 4f : 3f);
                    if (blink) c.G.FillEllipse(glint, lx + 1f, hy + 1.5f, 2f, 2f);
                }
            }
            // Grin
            c.Line(Paint.Ink, 2.2f, hx + 4, hy + 12, hx + 10, hy + 15, hx + 16, hy + 11);

            // Bazooka on the shoulder: white tube with red bands, dark ends, rocket nose peeking out of the front
            var bx0 = 36f + kick;
            var by0 = 84f + by;
            var bx1 = 98f + kick;
            var by1 = 76f + by;
            if (!firing)
            {
                c.Add(Paint.Smooth(bx1 - 3, by1 - 9, bx1 + 8, by1 - 6, bx1 + 14, by1, bx1 + 8, by1 + 6, bx1 - 3, by1 + 9), suit); // fat rocket nose
                c.Flush();
            }
            c.Limb(white, 18f, bx0, by0, bx1, by1);
            foreach (var t in new[] { 0.25f, 0.75f })
            {
                var x = bx0 + (bx1 - bx0) * t;
                var y = by0 + (by1 - by0) * t;
                c.Line(suit, 6f, x - 1.6f, y - 8.6f, x + 1.6f, y + 8.6f);
            }
            c.Fill(Paint.Ellipse(bx0, by0, 6f, 10f), dark);       // back end
            c.Fill(Paint.Ellipse(bx1, by1, 5f, 9.5f), dark);      // muzzle
            // Sight + grip with the hand
            c.Add(Paint.RoundRect(62 + kick, by0 - 20, 9, 6, 2), dark);
            c.Add(Paint.RoundRect(70 + kick, by0 - 2, 6, 12, 2), dark);
            c.Flush();
            c.Limb(suit, 8f, 78, 76 + by, 74 + kick, by0 + 8);
            c.Add(Paint.Ellipse(74 + kick, by0 + 8, 5.5f, 5.5f), skin);
            c.Flush();
            if (firing)
            {
                c.Fill(Paint.Star(bx1 + 10, by1 - 1, 12, 5, 8, 0f), Paint.Hex("FFD25A"));
                c.Fill(Paint.Ellipse(bx1 + 8, by1 - 1, 5, 5), Color.White);
            }
            c.Save(P("companion_rocketeer_" + f));
        }
    }

    // Rocket pointing right: white body with a red band, red nose and fins, dark nozzle.
    static void RocketSprite()
    {
        // Short and chubby: fat round body, big rounded nose, stubby fins.
        using (var c = new Canvas(96, 48, 2.5f))
        {
            var red = Paint.Hex("E0342C");
            c.Add(Paint.Poly(30, 12, 8, 2, 16, 15), red);                    // upper fin
            c.Add(Paint.Poly(30, 36, 8, 46, 16, 33), red);                   // lower fin
            c.Add(Paint.RoundRect(9, 17, 10, 14, 3), Paint.Hex("3A3A40"));   // nozzle
            c.Add(Paint.RoundRect(17, 9, 52, 30, 14), Paint.Hex("F4F4F2"));  // body
            c.Add(Paint.Smooth(62, 9, 80, 12, 91, 24, 80, 36, 62, 39), red); // nose
            c.Flush();
            c.Fill(Paint.RoundRect(34, 9, 8, 30, 1), red);                   // band
            c.Fill(Paint.Ellipse(53, 24, 5, 5), Paint.Hex("5AB4E8"));        // window
            c.Shine(44, 15, 16, 3, 170);
            c.Save(P("projectile_rocket"));
        }
    }

    // Fiery explosion (fills the image, base slightly below the middle): 0 flash, 1 fireball, 2 fire + smoke, 3 smoke.
    static void Boom(int f)
    {
        using (var c = new Canvas(128, 128, 0f))
        {
            var g = c.G;
            if (f == 0)
            {
                using (var b = new SolidBrush(Color.FromArgb(230, 255, 214, 90))) g.FillEllipse(b, 34, 34, 60, 60);
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, 46, 46, 36, 36);
            }
            else if (f == 1)
            {
                using (var b = new SolidBrush(Color.FromArgb(240, 214, 52, 32))) g.FillPath(b, Paint.Star(64, 64, 62, 44, 12, 0f));
                using (var b = new SolidBrush(Color.FromArgb(250, 255, 130, 30))) g.FillEllipse(b, 16, 16, 96, 96);
                using (var b = new SolidBrush(Color.FromArgb(255, 255, 214, 80))) g.FillEllipse(b, 32, 32, 64, 64);
                using (var b = new SolidBrush(Color.FromArgb(255, 255, 250, 220))) g.FillEllipse(b, 48, 48, 32, 32);
            }
            else if (f == 2)
            {
                using (var b = new SolidBrush(Color.FromArgb(210, 90, 80, 76)))
                {
                    g.FillEllipse(b, 18, 8, 44, 40);
                    g.FillEllipse(b, 58, 4, 50, 44);
                    g.FillEllipse(b, 38, 0, 40, 36);
                }
                using (var b = new SolidBrush(Color.FromArgb(235, 230, 70, 30))) g.FillEllipse(b, 14, 26, 100, 92);
                using (var b = new SolidBrush(Color.FromArgb(240, 255, 150, 40))) g.FillEllipse(b, 30, 42, 68, 64);
                using (var b = new SolidBrush(Color.FromArgb(240, 255, 220, 110))) g.FillEllipse(b, 46, 58, 36, 32);
            }
            else
            {
                using (var b = new SolidBrush(Color.FromArgb(170, 120, 112, 106)))
                {
                    g.FillEllipse(b, 10, 34, 50, 46);
                    g.FillEllipse(b, 64, 30, 54, 50);
                    g.FillEllipse(b, 36, 12, 56, 50);
                    g.FillEllipse(b, 34, 58, 60, 50);
                }
                using (var b = new SolidBrush(Color.FromArgb(150, 255, 120, 40))) g.FillEllipse(b, 48, 60, 32, 26);
            }
            c.Save(P("fx_boom_" + f));
        }
    }

    // ---------- Companion (fusion pig + monk): Buddha seated on a lotus, ornate golden halo ----------
    // Black hair with a top knot, fair round face, red dot, bare chest with a gold necklace, a red scarf flowing to
    // both sides, teal trousers, crossed legs on a pink lotus with a golden base.
    // 0-1 chanting (mouth open / closed), 2 tap (halo glows brighter), 3 raising the right palm (ultimate).
    static void Buddha(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("F7D3B0");
            var gold = Paint.Hex("F2C23A");
            var scarf = Paint.Hex("D9302A");
            var pants = Paint.Hex("2F8A96");
            var lotus = Paint.Hex("F7A6A0");
            var hair = Paint.Hex("2A2430");
            var palm = f == 3;
            var bright = f == 2 || palm;
            var hx = 64f;
            var hy = 44f;

            // Ornate halo: a glowing disc, a gold ring and small gold wheels around it
            using (var glow = new SolidBrush(Color.FromArgb(bright ? 170 : 110, 255, 210, 90))) c.G.FillEllipse(glow, hx - 34, hy - 34, 68, 68);
            using (var ring = new Pen(Color.FromArgb(255, 200, 140, 30), 7f)) c.G.DrawEllipse(ring, hx - 30, hy - 30, 60, 60);
            using (var ring = new Pen(gold, 4f)) c.G.DrawEllipse(ring, hx - 30, hy - 30, 60, 60);
            for (var k = 0; k < 7; k++)
            {
                var a = (-180f + k * 30f) * (float)Math.PI / 180f;      // the upper half, left to right
                var wx = hx + (float)Math.Cos(a) * 32f;
                var wy = hy + (float)Math.Sin(a) * 32f;
                c.Add(Paint.Ellipse(wx, wy, 6.5f, 6.5f), gold);
            }
            c.Flush();
            for (var k = 0; k < 7; k++)
            {
                var a = (-180f + k * 30f) * (float)Math.PI / 180f;
                using (var hole = new SolidBrush(Paint.Hex("B07A1E")))
                    c.G.FillEllipse(hole, hx + (float)Math.Cos(a) * 32f - 2.5f, hy + (float)Math.Sin(a) * 32f - 2.5f, 5, 5);
            }

            // Scarf ends flowing out to both sides (behind the body)
            c.Add(Paint.Smooth(44, 74, 26, 84, 14, 98, 22, 100, 34, 90, 46, 84), scarf);
            c.Add(Paint.Smooth(84, 74, 102, 84, 114, 98, 106, 100, 94, 90, 82, 84), scarf);
            c.Flush();
            // Golden lotus base, pink petals, crossed teal legs
            c.Add(Paint.RoundRect(42, 114, 44, 9, 4), gold);
            c.Flush();
            for (var k = -2; k <= 2; k++)
                c.Add(Paint.Ellipse(64 + k * 13, 110, 9, 7), k % 2 == 0 ? lotus : Paint.Lighter(lotus, 0.2f));
            c.Flush();
            c.Add(Paint.Ellipse(64, 101, 27, 10), pants);
            c.Add(Paint.Ellipse(44, 103, 7, 4), skin);
            c.Add(Paint.Ellipse(84, 103, 7, 4), skin);
            c.Flush();
            // Bare chest, gold necklace, scarf over the shoulders
            c.Add(Paint.Smooth(46, 98, 46, 78, 64, 68, 82, 78, 82, 98), skin);
            c.Flush();
            c.Line(gold, 3f, 54, 74, 64, 80, 74, 74);
            c.Fill(Paint.Ellipse(64, 81, 2.5f, 2.5f), Paint.Hex("D9302A"));
            c.Fill(Paint.Smooth(44, 80, 52, 70, 64, 72, 76, 70, 84, 80, 76, 76, 64, 77, 52, 76), scarf);
            // Hands: resting in the lap, or the right palm raised and glowing
            if (palm)
            {
                c.Limb(skin, 8f, 80, 82, 98, 58);
                c.Add(Paint.RoundRect(91, 34, 15, 22, 6), skin);
                c.Flush();
                using (var g2 = new Pen(Color.FromArgb(190, 255, 225, 110), 4f)) c.G.DrawEllipse(g2, 86, 28, 25, 34);
            }
            c.Add(Paint.Ellipse(64, 95, 8, 4), skin);
            c.Flush();

            // Head: round fair face, black hair with a top knot, red dot, eyes, little smile
            c.Add(Paint.Ellipse(hx - 17, hy + 4, 3.5f, 6), skin);
            c.Add(Paint.Ellipse(hx + 17, hy + 4, 3.5f, 6), skin);
            c.Add(Paint.Ellipse(hx, hy + 2, 17, 17), skin);
            c.Flush();
            c.Add(Paint.Pie(hx, hy - 2, 18, 180, 180), hair);
            c.Add(Paint.Ellipse(hx, hy - 20, 8, 7), hair);
            c.Flush();
            c.Fill(Paint.Ellipse(hx, hy - 20, 9, 2.5f), gold);                  // gold band on the knot
            c.Fill(Paint.Ellipse(hx, hy + 1, 1.8f, 1.8f), Paint.Hex("D9302A")); // red dot
            if (f == 0 || f == 1 || palm)
            {
                c.Fill(Paint.Ellipse(hx - 6, hy + 5, 1.9f, 2.3f), Paint.Ink);
                c.Line(Paint.Ink, 1.3f, hx - 9, hy + 2, hx - 6, hy + 1.2f, hx - 3, hy + 2);
                c.Fill(Paint.Ellipse(hx + 6, hy + 5, 1.9f, 2.3f), Paint.Ink);
                c.Line(Paint.Ink, 1.3f, hx + 3, hy + 2, hx + 6, hy + 1.2f, hx + 9, hy + 2);
            }
            else
            {
                c.Line(Paint.Ink, 1.6f, hx - 9, hy + 5, hx - 3, hy + 5);
                c.Line(Paint.Ink, 1.6f, hx + 3, hy + 5, hx + 9, hy + 5);
            }
            c.Blush(hx - 10, hy + 10);
            c.Blush(hx + 10, hy + 10);
            if (f == 0) c.Fill(Paint.Ellipse(hx, hy + 13, 2.4f, 1.8f), Paint.Hex("A0402E"));
            else c.Line(Paint.Hex("A0402E"), 1.6f, hx - 3, hy + 12, hx, hy + 13.5f, hx + 3, hy + 12);
            c.Shine(hx - 7, hy - 12, 5, 1.6f, 90);
            c.Save(P("companion_buddha_" + f));
        }
    }

    // Giant golden palm of the ultimate: a glowing energy hand (fingers up, thumb out to the left), see-through
    // golden inside, a thick bright rim and a soft outer glow.
    static void BuddhaPalm()
    {
        using (var c = new Canvas(170, 210, 0f))
        {
            var g = c.G;
            var parts = PalmParts(0f);
            var inner = PalmParts(5.5f);
            // Outer glow: wide soft strokes around every part
            foreach (var w in new[] { 26f, 16f })
                using (var pen = new Pen(Color.FromArgb(w > 20f ? 50 : 90, 255, 210, 80), w) { LineJoin = LineJoin.Round })
                    foreach (var p in parts) g.DrawPath(pen, p);
            // Bright rim (the whole shape), then the see-through inside replaces it, leaving a thick rim
            using (var rim = new SolidBrush(Paint.Hex("FFE06A")))
                foreach (var p in parts) g.FillPath(rim, p);
            g.CompositingMode = CompositingMode.SourceCopy;
            using (var fill = new SolidBrush(Color.FromArgb(120, 255, 196, 60)))
                foreach (var p in inner) g.FillPath(fill, p);
            g.CompositingMode = CompositingMode.SourceOver;
            // Light strokes down the fingers and a soft glow in the palm
            using (var pen = new Pen(Color.FromArgb(110, 255, 250, 210), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, 49, 44, 49, 90);
                g.DrawLine(pen, 78, 28, 78, 86);
                g.DrawLine(pen, 107, 34, 107, 88);
                g.DrawLine(pen, 134, 56, 134, 92);
            }
            using (var glow = new SolidBrush(Color.FromArgb(60, 255, 245, 200))) g.FillEllipse(glow, 62, 116, 60, 50);
            c.Save(P("fx_buddha_palm"));
        }
    }

    // The palm's shapes (4 fingers, palm, thumb), shrunk by `inset` pixels for the see-through inside.
    static List<GraphicsPath> PalmParts(float inset)
    {
        var list = new List<GraphicsPath>();
        float[][] boxes =
        {
            new[] { 36f, 30f, 26f, 90f },   // index
            new[] { 65f, 14f, 26f, 104f },  // middle
            new[] { 94f, 20f, 26f, 98f },   // ring
            new[] { 123f, 42f, 23f, 76f },  // little
            new[] { 34f, 88f, 114f, 96f },  // palm
        };
        foreach (var b in boxes)
        {
            var w = b[2] - inset * 2f;
            var h = b[3] - inset * 2f;
            var r = Mathf2.Min(w, h) * 0.5f;
            list.Add(Paint.RoundRect(b[0] + inset, b[1] + inset, w, h, b == boxes[4] ? Mathf2.Min(34f - inset, h * 0.5f) : r));
        }
        // Thumb: a capsule leaning out to the left from the bottom of the palm
        var thumb = Paint.RoundRect(-13f + inset, -58f + inset, 26f - inset * 2f, 72f - inset * 2f, 13f - inset);
        var m = new Matrix();
        m.Translate(52f, 152f);
        m.Rotate(-42f);
        thumb.Transform(m);
        list.Insert(list.Count - 1, thumb); // before the palm: the palm's inside then covers the thumb's rim where they join
        return list;
    }

    static class Mathf2
    {
        public static float Min(float a, float b) { return a < b ? a : b; }
    }

    static void FireBottle()
    {
        using (var c = new Canvas(48, 72, 2.5f))
        {
            Bottle(c, 22, 70, 1f);
            c.Save(P("projectile_firebottle"));
        }
    }

    // Flame (64x96, base at the bottom), 4 frames that flicker when cycled.
    static void Fire(int f)
    {
        using (var c = new Canvas(64, 96, 0f))
        {
            float[] sway = { 0f, 4f, -3f, 2f };
            float[] tall = { 0f, -6f, 4f, -2f };
            var s = sway[f];
            var t = tall[f];
            c.Fill(Paint.Smooth(32 + s * 1.4f, 6 + t, 54, 52, 50, 84, 32, 93, 14, 84, 10, 52), Color.FromArgb(235, 255, 110, 30));
            c.Fill(Paint.Smooth(32 + s, 26 + t, 46, 58, 44, 84, 32, 90, 20, 84, 18, 58), Color.FromArgb(245, 255, 190, 50));
            c.Fill(Paint.Smooth(32 + s * 0.6f, 48 + t * 0.5f, 40, 66, 39, 84, 32, 88, 25, 84, 24, 66), Color.FromArgb(255, 255, 250, 200));
            c.Save(P("fx_fire_" + f));
        }
    }

    // White arrow pointing right with an ink outline (HUD warning arrow, tinted by the UI).
    // Home screen icons (white, tinted in the UI): ui_gear (settings), ui_energy (lightning bolt), ui_lock.
    static void UiIcons()
    {
        using (var c = new Canvas(128, 128, 0f))
        {
            using (var b = new SolidBrush(Color.White))
            {
                for (var i = 0; i < 8; i++)
                {
                    var a = i * Math.PI / 4;
                    var p = new GraphicsPath();
                    p.AddRectangle(new RectangleF(-11, -60, 22, 30));
                    using (var m = new System.Drawing.Drawing2D.Matrix())
                    {
                        m.Translate(64, 64);
                        m.Rotate((float)(a * 180 / Math.PI));
                        p.Transform(m);
                    }
                    c.G.FillPath(b, p);
                }
                c.G.FillEllipse(b, 18, 18, 92, 92);
            }
            using (var hole = new SolidBrush(Color.Transparent))
            {
                c.G.CompositingMode = CompositingMode.SourceCopy;
                c.G.FillEllipse(hole, 44, 44, 40, 40);
                c.G.CompositingMode = CompositingMode.SourceOver;
            }
            c.Save(PU("ui_gear"));
        }
        using (var c = new Canvas(128, 128, 0f))
        {
            c.Fill(Paint.Poly(76, 4, 22, 72, 58, 72, 46, 124, 106, 50, 68, 50, 84, 4), Color.White);
            c.Save(PU("ui_energy"));
        }
        using (var c = new Canvas(128, 128, 0f))
        {
            using (var pen = new Pen(Color.White, 14f))
                c.G.DrawArc(pen, 34, 10, 60, 70, 180, 180);
            c.G.FillRectangle(Brushes.White, 34, 44, 14, 14);
            c.G.FillRectangle(Brushes.White, 80, 44, 14, 14);
            c.Fill(Paint.RoundRect(18, 54, 92, 66, 12), Color.White);
            c.G.CompositingMode = CompositingMode.SourceCopy;
            using (var hole = new SolidBrush(Color.Transparent))
            {
                c.G.FillEllipse(hole, 56, 72, 16, 16);
                c.G.FillRectangle(hole, 60, 84, 8, 20);
            }
            c.G.CompositingMode = CompositingMode.SourceOver;
            c.Save(PU("ui_lock"));
        }
        // ui_gem: the gem currency, a cut diamond in its own colors (not tinted).
        using (var c = new Canvas(128, 128, 0f))
        {
            c.Fill(Paint.Poly(8, 44, 36, 14, 92, 14, 120, 44, 64, 120), Paint.Hex("1E78C8"));
            c.Fill(Paint.Poly(14, 44, 38, 18, 90, 18, 114, 44, 64, 112), Paint.Hex("3FC4FF"));
            c.Fill(Paint.Poly(14, 44, 38, 18, 50, 44), Paint.Hex("9BE8FF"));
            c.Fill(Paint.Poly(50, 44, 64, 18, 78, 44), Paint.Hex("CFF6FF"));
            c.Fill(Paint.Poly(78, 44, 90, 18, 114, 44), Paint.Hex("7AD8FF"));
            c.Fill(Paint.Poly(14, 44, 50, 44, 64, 112), Paint.Hex("2FA6EA"));
            c.Fill(Paint.Poly(78, 44, 114, 44, 64, 112), Paint.Hex("1F8AD6"));
            c.Fill(Paint.Poly(30, 30, 38, 22, 44, 26, 36, 36), Color.FromArgb(220, 255, 255, 255));
            c.Save(PU("ui_gem"));
        }
        // ui_chest: the chapter rewards button, a wooden chest with gold bands (own colors, not tinted).
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("3A2416");
            var gold = Paint.Hex("F6C445");
            c.Fill(Paint.RoundRect(10, 50, 108, 68, 10), ink);
            c.Fill(Paint.RoundRect(14, 54, 100, 60, 7), Paint.Hex("A8642E"));
            c.Fill(Paint.RoundRect(14, 54, 100, 10, 4), Paint.Hex("C47B3C"));
            c.Fill(Paint.RoundRect(12, 16, 104, 44, 18), ink);
            c.Fill(Paint.RoundRect(16, 20, 96, 36, 14), Paint.Hex("8C4F22"));
            c.Fill(Paint.RoundRect(20, 22, 88, 10, 5), Paint.Hex("B06A32"));
            c.G.FillRectangle(new SolidBrush(ink), 10, 52, 108, 8);
            c.G.FillRectangle(new SolidBrush(gold), 10, 53, 108, 6);
            c.G.FillRectangle(new SolidBrush(gold), 26, 18, 10, 98);
            c.G.FillRectangle(new SolidBrush(gold), 92, 18, 10, 98);
            c.Fill(Paint.RoundRect(52, 46, 24, 30, 6), ink);
            c.Fill(Paint.RoundRect(55, 49, 18, 24, 4), gold);
            c.G.FillEllipse(new SolidBrush(ink), 60, 55, 8, 8);
            c.G.FillRectangle(new SolidBrush(ink), 62, 60, 4, 8);
            c.Save(PU("ui_chest"));
        }
        // ui_gold: the gold currency, a coin with a star (own colors, not tinted).
        using (var c = new Canvas(128, 128, 0f))
        {
            c.G.FillEllipse(new SolidBrush(Paint.Hex("8A5A10")), 8, 8, 112, 112);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("E9A520")), 13, 13, 102, 102);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("FFD54A")), 22, 22, 84, 84);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("F2B830")), 30, 30, 68, 68);
            var star = new float[20];
            for (var i = 0; i < 10; i++)
            {
                var a = -Math.PI / 2 + i * Math.PI / 5;
                var r = i % 2 == 0 ? 26f : 11f;
                star[i * 2] = 64f + (float)Math.Cos(a) * r;
                star[i * 2 + 1] = 66f + (float)Math.Sin(a) * r;
            }
            c.Fill(Paint.Poly(star), Paint.Hex("FFF1A8"));
            c.G.FillEllipse(new SolidBrush(Color.FromArgb(170, 255, 255, 255)), 30, 24, 20, 12);
            c.Save(PU("ui_gold"));
        }
        // ui_patrol: the patrol income (AFK) button, an hourglass with a gold coin in front (own colors, not tinted).
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("3A2416");
            var sand = Paint.Hex("F6C445");
            // Glass: two bulbs meeting at the neck.
            c.Fill(Paint.Poly(28, 20, 96, 20, 96, 30, 68, 62, 96, 96, 96, 108, 28, 108, 28, 96, 56, 62, 28, 30), ink);
            c.Fill(Paint.Poly(33, 24, 91, 24, 91, 29, 64, 60, 91, 99, 91, 104, 33, 104, 33, 99, 60, 60, 33, 29),
                Paint.Hex("BFEAFF"));
            // Sand: a little left on top, a pile below and the falling stream.
            c.Fill(Paint.Poly(46, 42, 78, 42, 64, 56), sand);
            c.Fill(Paint.Poly(36, 102, 88, 102, 76, 84, 64, 80, 52, 84), sand);
            c.G.FillRectangle(new SolidBrush(sand), 62, 58, 4, 26);
            c.G.FillEllipse(new SolidBrush(Color.FromArgb(200, 255, 255, 255)), 38, 30, 8, 16);
            // Wooden caps.
            c.Fill(Paint.RoundRect(18, 8, 88, 16, 6), ink);
            c.Fill(Paint.RoundRect(21, 11, 82, 10, 4), Paint.Hex("A8642E"));
            c.Fill(Paint.RoundRect(18, 104, 88, 16, 6), ink);
            c.Fill(Paint.RoundRect(21, 107, 82, 10, 4), Paint.Hex("A8642E"));
            // Coin, bottom right.
            c.G.FillEllipse(new SolidBrush(Paint.Hex("8A5A10")), 74, 74, 50, 50);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("E9A520")), 77, 77, 44, 44);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("FFD54A")), 83, 83, 32, 32);
            c.G.FillRectangle(new SolidBrush(Paint.Hex("E9A520")), 96, 88, 6, 22);
            c.Save(PU("ui_patrol"));
        }
        // ui_exp: account EXP (player level), a green star in a dark ring (own colors, not tinted).
        using (var c = new Canvas(128, 128, 0f))
        {
            c.G.FillEllipse(new SolidBrush(Paint.Hex("1B3A2A")), 6, 6, 116, 116);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("2F8F5B")), 12, 12, 104, 104);
            var star = new float[20];
            for (var i = 0; i < 10; i++)
            {
                var a = -Math.PI / 2 + i * Math.PI / 5;
                var r = i % 2 == 0 ? 46f : 20f;
                star[i * 2] = 64f + (float)Math.Cos(a) * r;
                star[i * 2 + 1] = 68f + (float)Math.Sin(a) * r;
            }
            c.Fill(Paint.Poly(star), Paint.Hex("B8FF7A"));
            c.G.FillEllipse(new SolidBrush(Color.FromArgb(150, 255, 255, 255)), 30, 22, 22, 12);
            c.Save(PU("ui_exp"));
        }
        // ui_edit: rename, a pencil (white, tinted in the UI).
        using (var c = new Canvas(128, 128, 0f))
        {
            c.Fill(Paint.Poly(86, 12, 116, 42, 46, 112, 16, 82), Color.White);
            c.Fill(Paint.Poly(16, 82, 46, 112, 10, 118), Color.White);
            c.G.CompositingMode = CompositingMode.SourceCopy;
            using (var cut = new Pen(Color.Transparent, 6f))
                c.G.DrawLine(cut, 72, 26, 102, 56);
            c.G.CompositingMode = CompositingMode.SourceOver;
            c.Save(PU("ui_edit"));
        }
        // Home bottom tabs (own colors, not tinted): ui_tab_shop (market stall), ui_tab_gear (sword over a shield),
        // ui_tab_chapter (flag on a green hill).
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("3A2416");
            c.Fill(Paint.RoundRect(16, 52, 96, 66, 8), ink);
            c.Fill(Paint.RoundRect(20, 56, 88, 58, 6), Paint.Hex("C47B3C"));
            c.Fill(Paint.RoundRect(28, 70, 40, 44, 4), Paint.Hex("6FD3FF"));
            c.Fill(Paint.RoundRect(74, 70, 26, 44, 4), Paint.Hex("8C4F22"));
            // Striped awning with a scalloped edge.
            c.Fill(Paint.Poly(14, 22, 114, 22, 122, 56, 6, 56), ink);
            for (var i = 0; i < 6; i++)
            {
                var x0 = 10f + i * 18f;
                c.Fill(Paint.Poly(x0 + 6, 25, x0 + 24, 25, x0 + 24, 52, x0, 52),
                    i % 2 == 0 ? Paint.Hex("E8453C") : Paint.Hex("FFF4E0"));
                c.G.FillEllipse(new SolidBrush(i % 2 == 0 ? Paint.Hex("E8453C") : Paint.Hex("FFF4E0")), x0, 44, 18, 16);
            }
            c.G.FillEllipse(new SolidBrush(Paint.Hex("8A5A10")), 84, 84, 30, 30);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("FFD54A")), 88, 88, 22, 22);
            c.Save(PU("ui_tab_shop"));
        }
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("1C2433");
            c.Fill(Paint.Poly(24, 22, 104, 22, 104, 64, 64, 120, 24, 64), ink);
            c.Fill(Paint.Poly(30, 28, 98, 28, 98, 62, 64, 112, 30, 62), Paint.Hex("F6C445"));
            c.Fill(Paint.Poly(38, 36, 90, 36, 90, 60, 64, 100, 38, 60), Paint.Hex("3F7FD6"));
            c.Fill(Paint.Poly(64, 36, 90, 36, 90, 60, 64, 100), Paint.Hex("2F64B0"));
            // Sword, blade from top right to bottom left.
            c.Fill(Paint.Poly(108, 4, 122, 6, 120, 20, 46, 94, 34, 82), ink);
            c.Fill(Paint.Poly(110, 8, 118, 10, 116, 18, 46, 88, 40, 82), Paint.Hex("E6EEF5"));
            c.Fill(Paint.Poly(26, 76, 52, 102, 46, 108, 20, 82), ink);
            c.Fill(Paint.Poly(28, 80, 48, 100, 46, 102, 26, 82), Paint.Hex("F6C445"));
            c.Fill(Paint.Poly(36, 96, 24, 116, 14, 116, 14, 106, 32, 92), Paint.Hex("8C4F22"));
            c.Save(PU("ui_tab_gear"));
        }
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("1B3A2A");
            c.G.FillEllipse(new SolidBrush(ink), 4, 70, 120, 64);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("5BBF4F")), 9, 75, 110, 56);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("7FD866")), 24, 80, 50, 16);
            c.G.FillRectangle(new SolidBrush(ink), 56, 10, 10, 76);
            c.G.FillRectangle(new SolidBrush(Paint.Hex("E6EEF5")), 59, 12, 4, 72);
            c.Fill(Paint.Poly(64, 12, 114, 26, 64, 46), ink);
            c.Fill(Paint.Poly(66, 16, 106, 27, 66, 41), Paint.Hex("E8453C"));
            c.G.FillEllipse(new SolidBrush(Paint.Hex("F6C445")), 54, 4, 14, 14);
            c.Save(PU("ui_tab_chapter"));
        }
    }

    // ---------- Gear (Home > Trang bị): one picture per slot, own colors ----------
    // ui_equip_weapon (cutlass), _helmet (bandana), _armor (sailor vest), _gloves, _boots, _necklace (shell pendant).

    // Only the tutorial pictures (quick regeneration without touching the other files).
    public static void RunTutorial(string outputDir)
    {
        dir = outputDir;
        UiTutorial();
    }

    // ui_tutorial_hand: white cartoon glove pointing up, fingertip at (70, 16) = (0.27, 0.94) of the picture.
    // ui_tutorial_panel: white rounded box for the tutorial text (tinted in Unity, 9-sliced with a 40 px border).
    static void UiTutorial()
    {
        using (var c = new Canvas(256, 256, 0f))
        {
            var glove = Paint.Hex("FFFFFF");
            Inked(c, Paint.RoundRect(116, 96, 34, 70, 17), glove);   // folded fingers, back to front
            Inked(c, Paint.RoundRect(146, 104, 34, 66, 17), glove);
            Inked(c, Paint.RoundRect(174, 116, 32, 58, 16), glove);
            Inked(c, Paint.RoundRect(50, 14, 40, 150, 20), glove);   // pointing finger
            Inked(c, Paint.Smooth(28, 150, 52, 130, 84, 150, 82, 196, 52, 200), glove); // thumb
            Inked(c, Paint.RoundRect(52, 128, 156, 92, 36), glove);   // palm
            c.Fill(Paint.RoundRect(60, 22, 12, 56, 6), Paint.Hex("E4EAF2")); // finger shine
            Inked(c, Paint.RoundRect(64, 206, 136, 36, 12), Paint.Hex("3F8CE8")); // cuff
            c.Fill(Paint.RoundRect(72, 214, 120, 8, 4), Paint.Hex("8FC2FF"));
            c.Save(PU("ui_tutorial_hand"));
        }
        using (var c = new Canvas(128, 128, 0f))
        {
            c.Fill(Paint.RoundRect(2, 2, 124, 124, 34), Color.White);
            c.Save(PU("ui_tutorial_panel"));
        }
    }

    // Only the gear icons (quick regeneration without touching the other files).
    public static void RunEquip(string outputDir)
    {
        dir = outputDir;
        UiEquipIcons();
    }

    // Filled shape with a thick ink border.
    static void Inked(Canvas c, GraphicsPath p, Color color)
    {
        using (var pen = new Pen(Paint.Ink, 12f) { LineJoin = LineJoin.Round }) c.G.DrawPath(pen, p);
        c.Fill(p, color);
    }

    static void UiEquipIcons()
    {
        // Cutlass: curved steel blade up to the right, gold guard, brown grip.
        using (var c = new Canvas(256, 256, 0f))
        {
            var blade = Paint.Smooth(70, 176, 120, 120, 172, 62, 222, 26, 196, 82, 146, 142, 90, 190);
            Inked(c, blade, Paint.Hex("DDE6EE"));
            c.Fill(Paint.Smooth(84, 178, 132, 126, 186, 62, 212, 40, 184, 84, 138, 140), Paint.Hex("F7FBFF"));
            Inked(c, Paint.Smooth(44, 162, 70, 150, 104, 190, 92, 214, 64, 200), Paint.Hex("F2B632"));
            using (var m = new Matrix())
            {
                var grip = Paint.RoundRect(-14, 0, 28, 64, 10);
                m.Translate(70, 186);
                m.Rotate(40);
                grip.Transform(m);
                Inked(c, grip, Paint.Hex("8C4F22"));
            }
            Inked(c, Paint.Ellipse(36, 236, 16, 16), Paint.Hex("F2B632"));
            c.Save(PU("ui_equip_weapon"));
        }
        // Bandana: red cloth cap with white dots and two knot tails on the right.
        using (var c = new Canvas(256, 256, 0f))
        {
            Inked(c, Paint.Smooth(190, 150, 238, 186, 222, 214, 196, 176), Paint.Hex("C8302C"));
            Inked(c, Paint.Smooth(184, 160, 214, 222, 186, 236, 176, 186), Paint.Hex("C8302C"));
            Inked(c, Paint.Smooth(34, 168, 56, 86, 128, 46, 200, 86, 222, 168, 128, 186), Paint.Hex("E5413B"));
            Inked(c, Paint.RoundRect(26, 154, 204, 36, 16), Paint.Hex("B02824"));
            var dot = new SolidBrush(Color.FromArgb(235, 255, 255, 255));
            c.G.FillEllipse(dot, 74, 96, 22, 22);
            c.G.FillEllipse(dot, 120, 70, 22, 22);
            c.G.FillEllipse(dot, 166, 100, 22, 22);
            c.G.FillEllipse(dot, 104, 122, 16, 16);
            c.G.FillEllipse(dot, 146, 128, 16, 16);
            c.Save(PU("ui_equip_helmet"));
        }
        // Sailor vest: striped shirt body with short sleeves and a blue collar.
        using (var c = new Canvas(256, 256, 0f))
        {
            var body = Paint.Poly(84, 40, 172, 40, 236, 86, 210, 132, 184, 116, 184, 226, 72, 226, 72, 116, 46, 132, 20, 86);
            Inked(c, body, Paint.Hex("F4F4F0"));
            using (var clip = new Region(body))
            {
                c.G.Clip = clip;
                var stripe = new SolidBrush(Paint.Hex("2F6FD0"));
                for (var y = 70; y < 230; y += 34) c.G.FillRectangle(stripe, 0, y, 256, 14);
                c.G.ResetClip();
            }
            Inked(c, Paint.Poly(84, 40, 172, 40, 150, 92, 128, 108, 106, 92), Paint.Hex("1E4E9C"));
            Inked(c, Paint.Poly(112, 92, 144, 92, 128, 128), Paint.Hex("E5413B"));
            c.Save(PU("ui_equip_armor"));
        }
        // Leather glove: palm, four fingers, thumb, a gold cuff band.
        using (var c = new Canvas(256, 256, 0f))
        {
            var leather = Paint.Hex("B9733A");
            for (var i = 0; i < 4; i++) Inked(c, Paint.RoundRect(72 + i * 30, 30 + (i == 0 || i == 3 ? 22 : 0), 30, 92, 15), leather);
            Inked(c, Paint.Smooth(36, 132, 58, 110, 86, 132, 76, 168), leather);
            Inked(c, Paint.RoundRect(66, 98, 130, 102, 34), leather);
            Inked(c, Paint.RoundRect(62, 186, 138, 48, 14), Paint.Hex("F2B632"));
            c.Fill(Paint.RoundRect(70, 196, 122, 12, 6), Paint.Hex("FFE08A"));
            c.Save(PU("ui_equip_gloves"));
        }
        // Tall boot: shaft, foot pointing right, folded top, sole.
        using (var c = new Canvas(256, 256, 0f))
        {
            var brown = Paint.Hex("7A4422");
            Inked(c, Paint.Poly(74, 40, 160, 40, 160, 160, 226, 176, 232, 214, 74, 214), brown);
            Inked(c, Paint.RoundRect(64, 26, 108, 44, 14), Paint.Hex("A0602F"));
            Inked(c, Paint.RoundRect(66, 208, 172, 24, 10), Paint.Hex("3A2416"));
            c.Fill(Paint.RoundRect(92, 84, 16, 90, 8), Paint.Hex("9A5A2E"));
            Inked(c, Paint.RoundRect(70, 120, 94, 20, 6), Paint.Hex("F2B632"));
            c.Save(PU("ui_equip_boots"));
        }
        // Shell necklace: a cord hanging in a V with a pink scallop shell and two beads.
        using (var c = new Canvas(256, 256, 0f))
        {
            c.Line(Paint.Ink, 14f, 40, 30, 80, 120, 128, 150, 176, 120, 216, 30);
            c.Line(Paint.Hex("C98A4B"), 7f, 40, 30, 80, 120, 128, 150, 176, 120, 216, 30);
            Inked(c, Paint.Ellipse(80, 116, 14, 14), Paint.Hex("4FC1E9"));
            Inked(c, Paint.Ellipse(176, 116, 14, 14), Paint.Hex("4FC1E9"));
            var shell = new GraphicsPath();
            shell.AddPie(68, 140, 120, 120, 200, 140);
            Inked(c, shell, Paint.Hex("F7A6B8"));
            for (var i = 0; i < 5; i++)
            {
                var deg = 215 + i * 27.5f;
                var rad = deg * (float)Math.PI / 180f;
                c.Line(Paint.Hex("D9748C"), 5f, 128, 200, 128 + (float)Math.Cos(rad) * 56, 200 + (float)Math.Sin(rad) * 56);
            }
            Inked(c, Paint.RoundRect(110, 192, 36, 22, 8), Paint.Hex("F7A6B8"));
            c.Save(PU("ui_equip_necklace"));
        }
    }

    // ---------- Shop (Home > Cửa hàng): own colors, not tinted ----------
    // ui_shop_gems_1..6: gem packs, from a few gems to a chest full. ui_shop_gold_1..3: patrol gold offers.

    // Only the shop icons (quick regeneration without touching the other files).
    public static void RunShop(string outputDir)
    {
        dir = outputDir;
        UiShopIcons();
    }

    static void UiShopIcons()
    {
        var ink = Paint.Hex("3A2416");
        // 1-3: piles that grow.
        using (var c = new Canvas(256, 256, 0f))
        {
            GemPile(c, 128, 210, 2, 74);
            c.Save(PU("ui_shop_gems_1"));
        }
        using (var c = new Canvas(256, 256, 0f))
        {
            GemPile(c, 128, 220, 3, 64);
            c.Save(PU("ui_shop_gems_2"));
        }
        using (var c = new Canvas(256, 256, 0f))
        {
            GemPile(c, 128, 230, 4, 54);
            ShopGem(c, 34, 222, 40);
            ShopGem(c, 222, 224, 40);
            c.Save(PU("ui_shop_gems_3"));
        }
        // 4: a cloth sack, open, gems on top and spilled in front.
        using (var c = new Canvas(256, 256, 0f))
        {
            Sack(c, 128, 232, 150, 150, Paint.Hex("C99A5B"));
            GemPile(c, 128, 112, 2, 44);
            ShopGem(c, 46, 226, 46);
            ShopGem(c, 208, 228, 46);
            ShopGem(c, 178, 236, 36);
            c.Save(PU("ui_shop_gems_4"));
        }
        // 5: a wooden bucket heaped with gems.
        using (var c = new Canvas(256, 256, 0f))
        {
            c.G.FillEllipse(new SolidBrush(ink), 36, 96, 184, 44);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("5A3418")), 44, 102, 168, 32);
            GemPile(c, 128, 124, 3, 46);
            c.Fill(Paint.Poly(32, 116, 224, 116, 200, 236, 56, 236), ink);
            c.Fill(Paint.Poly(40, 122, 216, 122, 194, 228, 62, 228), Paint.Hex("B9733A"));
            for (var i = 1; i < 5; i++)
            {
                var x = 40f + i * 35f;
                c.Line(Paint.Hex("8C5226"), 3f, x, 124, 62f + i * 26.4f, 226);
            }
            c.G.FillRectangle(new SolidBrush(ink), 38, 140, 180, 14);
            c.G.FillRectangle(new SolidBrush(Paint.Hex("9AA4B0")), 40, 143, 176, 8);
            c.G.FillRectangle(new SolidBrush(ink), 50, 200, 156, 14);
            c.G.FillRectangle(new SolidBrush(Paint.Hex("9AA4B0")), 52, 203, 152, 8);
            ShopGem(c, 30, 230, 40);
            ShopGem(c, 228, 232, 38);
            c.Save(PU("ui_shop_gems_5"));
        }
        // 6: an open chest overflowing with gems.
        using (var c = new Canvas(256, 256, 0f))
        {
            ChestBack(c);
            GemPile(c, 128, 140, 4, 44);
            ChestFront(c);
            ShopGem(c, 24, 232, 40);
            ShopGem(c, 232, 230, 42);
            ShopGem(c, 200, 244, 30);
            c.Save(PU("ui_shop_gems_6"));
        }

        // Gold 1: three short coin stacks and a coin standing in front.
        using (var c = new Canvas(256, 256, 0f))
        {
            CoinStack(c, 72, 200, 5, 74);
            CoinStack(c, 184, 204, 4, 74);
            CoinStack(c, 128, 216, 7, 74);
            ShopCoin(c, 70, 206, 70);
            ShopCoin(c, 188, 212, 62);
            c.Save(PU("ui_shop_gold_1"));
        }
        // Gold 2: a fat coin sack, coins spilling around it.
        using (var c = new Canvas(256, 256, 0f))
        {
            CoinPile(c, 128, 236, 3, 66);
            Sack(c, 128, 214, 150, 160, Paint.Hex("A8743E"));
            CoinPile(c, 128, 92, 2, 50);
            ShopCoin(c, 40, 212, 64);
            ShopCoin(c, 214, 216, 60);
            c.Save(PU("ui_shop_gold_2"));
        }
        // Gold 3: an open chest heaped with coins, stacks beside it.
        using (var c = new Canvas(256, 256, 0f))
        {
            ChestBack(c);
            CoinPile(c, 128, 140, 4, 52);
            ChestFront(c);
            CoinStack(c, 26, 236, 6, 50);
            CoinStack(c, 232, 236, 8, 50);
            ShopCoin(c, 196, 230, 54);
            c.Save(PU("ui_shop_gold_3"));
        }
    }

    // The ui_gem diamond, centred on (cx, cy), `size` wide.
    static void ShopGem(Canvas c, float cx, float cy, float size)
    {
        var s = size / 120f;
        c.G.TranslateTransform(cx - 64f * s, cy - 66f * s);
        c.G.ScaleTransform(s, s);
        c.Fill(Paint.Poly(2, 44, 34, 8, 94, 8, 126, 44, 64, 128), Paint.Hex("123A66"));
        c.Fill(Paint.Poly(8, 44, 36, 14, 92, 14, 120, 44, 64, 120), Paint.Hex("1E78C8"));
        c.Fill(Paint.Poly(14, 44, 38, 18, 90, 18, 114, 44, 64, 112), Paint.Hex("3FC4FF"));
        c.Fill(Paint.Poly(14, 44, 38, 18, 50, 44), Paint.Hex("9BE8FF"));
        c.Fill(Paint.Poly(50, 44, 64, 18, 78, 44), Paint.Hex("CFF6FF"));
        c.Fill(Paint.Poly(78, 44, 90, 18, 114, 44), Paint.Hex("7AD8FF"));
        c.Fill(Paint.Poly(14, 44, 50, 44, 64, 112), Paint.Hex("2FA6EA"));
        c.Fill(Paint.Poly(78, 44, 114, 44, 64, 112), Paint.Hex("1F8AD6"));
        c.Fill(Paint.Poly(30, 30, 38, 22, 44, 26, 36, 36), Color.FromArgb(220, 255, 255, 255));
        c.G.ResetTransform();
    }

    // A heap of gems: `rows` rows, the bottom one widest; bottom edge at baseY. Back rows are drawn first.
    static void GemPile(Canvas c, float cx, float baseY, int rows, float size)
    {
        for (var r = rows - 1; r >= 0; r--)
        {
            var count = rows - r + 1;
            var y = baseY - size * 0.5f - r * size * 0.42f;
            for (var i = 0; i < count; i++)
            {
                var x = cx + (i - (count - 1) * 0.5f) * size * 0.66f;
                var jitter = (i * 37 + r * 11) % 7 - 3;
                ShopGem(c, x, y + jitter, size * (0.92f + ((i + r) % 3) * 0.06f));
            }
        }
    }

    // A gold coin seen from the front (like ui_gold), centred, `d` across.
    static void ShopCoin(Canvas c, float cx, float cy, float d)
    {
        var s = d / 112f;
        c.G.TranslateTransform(cx - 64f * s, cy - 64f * s);
        c.G.ScaleTransform(s, s);
        c.G.FillEllipse(new SolidBrush(Paint.Hex("5A3A08")), 4, 4, 120, 120);
        c.G.FillEllipse(new SolidBrush(Paint.Hex("8A5A10")), 8, 8, 112, 112);
        c.G.FillEllipse(new SolidBrush(Paint.Hex("E9A520")), 13, 13, 102, 102);
        c.G.FillEllipse(new SolidBrush(Paint.Hex("FFD54A")), 22, 22, 84, 84);
        c.G.FillEllipse(new SolidBrush(Paint.Hex("F2B830")), 30, 30, 68, 68);
        c.Fill(Paint.Star(64, 66, 26, 11, 5, -90), Paint.Hex("FFF1A8"));
        c.G.FillEllipse(new SolidBrush(Color.FromArgb(170, 255, 255, 255)), 30, 24, 20, 12);
        c.G.ResetTransform();
    }

    // A coin lying flat (an ellipse with its edge), centred on (cx, cy), `w` across.
    static void FlatCoin(Canvas c, float cx, float cy, float w)
    {
        var h = w * 0.42f;
        var t = w * 0.11f;
        c.G.FillEllipse(new SolidBrush(Paint.Hex("5A3A08")), cx - w / 2 - 2, cy - h / 2 - 2, w + 4, h + t + 4);
        c.G.FillEllipse(new SolidBrush(Paint.Hex("B57A12")), cx - w / 2, cy - h / 2 + t, w, h);
        c.G.FillRectangle(new SolidBrush(Paint.Hex("B57A12")), cx - w / 2, cy, w, t);
        c.G.FillEllipse(new SolidBrush(Paint.Hex("E9A520")), cx - w / 2, cy - h / 2, w, h);
        c.G.FillEllipse(new SolidBrush(Paint.Hex("FFD54A")), cx - w * 0.36f, cy - h * 0.36f, w * 0.72f, h * 0.72f);
        c.G.FillEllipse(new SolidBrush(Color.FromArgb(150, 255, 255, 255)), cx - w * 0.28f, cy - h * 0.3f, w * 0.2f, h * 0.22f);
    }

    // A stack of `count` flat coins, bottom coin centred at (cx, bottomY).
    static void CoinStack(Canvas c, float cx, float bottomY, int count, float w)
    {
        for (var i = 0; i < count; i++) FlatCoin(c, cx + ((i * 5) % 3 - 1) * 2f, bottomY - i * w * 0.13f, w);
    }

    // A heap of flat coins (rows, bottom widest), bottom edge at baseY.
    static void CoinPile(Canvas c, float cx, float baseY, int rows, float w)
    {
        for (var r = rows - 1; r >= 0; r--)
        {
            var count = rows - r + 1;
            var y = baseY - w * 0.3f - r * w * 0.24f;
            for (var i = 0; i < count; i++)
                FlatCoin(c, cx + (i - (count - 1) * 0.5f) * w * 0.72f, y + ((i * 13 + r * 7) % 5 - 2), w);
        }
        ShopCoin(c, cx + w * 0.2f, baseY - w * 0.5f - rows * w * 0.24f, w * 0.8f);
    }

    // A cloth sack (open top, rope at the neck); bottom at `bottom`.
    static void Sack(Canvas c, float cx, float bottom, float w, float h, Color cloth)
    {
        var ink = Paint.Hex("3A2416");
        var top = bottom - h;
        c.G.FillEllipse(new SolidBrush(ink), cx - w / 2 - 5, top + h * 0.22f - 5, w + 10, h * 0.78f + 10);
        c.G.FillEllipse(new SolidBrush(cloth), cx - w / 2, top + h * 0.22f, w, h * 0.78f);
        c.G.FillEllipse(new SolidBrush(Paint.Darker(cloth, 0.2f)), cx - w * 0.3f, top + h * 0.55f, w * 0.75f, h * 0.42f);
        c.G.FillEllipse(new SolidBrush(Paint.Lighter(cloth, 0.25f)), cx - w * 0.36f, top + h * 0.34f, w * 0.22f, h * 0.2f);
        // Neck + rope.
        c.Fill(Paint.Poly(cx - w * 0.26f, top + h * 0.3f, cx + w * 0.26f, top + h * 0.3f, cx + w * 0.36f, top + h * 0.06f,
            cx - w * 0.36f, top + h * 0.06f), ink);
        c.Fill(Paint.Poly(cx - w * 0.22f, top + h * 0.3f, cx + w * 0.22f, top + h * 0.3f, cx + w * 0.32f, top + h * 0.08f,
            cx - w * 0.32f, top + h * 0.08f), cloth);
        c.G.FillRectangle(new SolidBrush(ink), cx - w * 0.3f, top + h * 0.24f, w * 0.6f, 12);
        c.G.FillRectangle(new SolidBrush(Paint.Hex("E8453C")), cx - w * 0.29f, top + h * 0.24f + 3, w * 0.58f, 6);
        // Open mouth.
        c.G.FillEllipse(new SolidBrush(ink), cx - w * 0.4f, top, w * 0.8f, h * 0.16f);
        c.G.FillEllipse(new SolidBrush(Paint.Darker(cloth, 0.45f)), cx - w * 0.36f, top + 4, w * 0.72f, h * 0.16f - 8);
    }

    // Open chest: lid (tilted back) and the inside, drawn before what is in it.
    static void ChestBack(Canvas c)
    {
        var ink = Paint.Hex("3A2416");
        c.Fill(Paint.Poly(34, 132, 222, 132, 236, 62, 20, 62), ink);
        c.Fill(Paint.Poly(42, 128, 214, 128, 226, 68, 30, 68), Paint.Hex("8C4F22"));
        c.G.FillRectangle(new SolidBrush(Paint.Hex("F6C445")), 66, 68, 14, 60);
        c.G.FillRectangle(new SolidBrush(Paint.Hex("F6C445")), 176, 68, 14, 60);
        c.G.FillRectangle(new SolidBrush(Paint.Hex("3A2010")), 30, 124, 196, 20);
    }

    // Chest box in front of what is in it.
    static void ChestFront(Canvas c)
    {
        var ink = Paint.Hex("3A2416");
        var gold = Paint.Hex("F6C445");
        c.Fill(Paint.RoundRect(22, 134, 212, 106, 12), ink);
        c.Fill(Paint.RoundRect(28, 140, 200, 94, 8), Paint.Hex("A8642E"));
        c.G.FillRectangle(new SolidBrush(Paint.Hex("C47B3C")), 28, 140, 200, 14);
        c.G.FillRectangle(new SolidBrush(ink), 22, 134, 212, 12);
        c.G.FillRectangle(new SolidBrush(gold), 22, 136, 212, 8);
        c.G.FillRectangle(new SolidBrush(gold), 62, 136, 16, 100);
        c.G.FillRectangle(new SolidBrush(gold), 178, 136, 16, 100);
        c.Fill(Paint.RoundRect(110, 150, 36, 44, 8), ink);
        c.Fill(Paint.RoundRect(114, 154, 28, 36, 6), gold);
        c.G.FillEllipse(new SolidBrush(ink), 122, 162, 12, 12);
        c.G.FillRectangle(new SolidBrush(ink), 125, 170, 6, 12);
    }

    // Enhance tab + talent icons (Home > Cường hóa): own colors, not tinted.
    static void UiTalentIcons()
    {
        // ui_tab_enhance: green potion bottle with a gold up arrow.
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("1B3A2A");
            c.Fill(Paint.RoundRect(44, 6, 40, 20, 6), ink);
            c.Fill(Paint.RoundRect(48, 9, 32, 14, 4), Paint.Hex("A8642E"));
            c.Fill(Paint.Poly(46, 24, 82, 24, 82, 44, 112, 74, 112, 104, 96, 122, 32, 122, 16, 104, 16, 74, 46, 44), ink);
            c.Fill(Paint.Poly(52, 28, 76, 28, 76, 46, 106, 76, 106, 102, 93, 116, 35, 116, 22, 102, 22, 76, 52, 46), Paint.Hex("CFF6FF"));
            c.Fill(Paint.Poly(22, 84, 106, 84, 106, 102, 93, 116, 35, 116, 22, 102), Paint.Hex("4FCB5A"));
            c.Fill(Paint.Poly(64, 50, 92, 80, 76, 80, 76, 108, 52, 108, 52, 80, 36, 80), ink);
            c.Fill(Paint.Poly(64, 56, 85, 77, 72, 77, 72, 104, 56, 104, 56, 77, 43, 77), Paint.Hex("F6C445"));
            c.G.FillEllipse(new SolidBrush(Color.FromArgb(170, 255, 255, 255)), 28, 60, 12, 20);
            c.Save(PU("ui_tab_enhance"));
        }
        // ui_talent_atk: a raised sword.
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("1C2433");
            c.Fill(Paint.Poly(64, 4, 80, 22, 80, 84, 48, 84, 48, 22), ink);
            c.Fill(Paint.Poly(64, 10, 74, 24, 74, 80, 54, 80, 54, 24), Paint.Hex("E6EEF5"));
            c.Fill(Paint.Poly(64, 10, 74, 24, 74, 80, 64, 80), Paint.Hex("B9C6D2"));
            c.Fill(Paint.RoundRect(26, 80, 76, 16, 6), ink);
            c.Fill(Paint.RoundRect(30, 83, 68, 10, 4), Paint.Hex("F6C445"));
            c.Fill(Paint.RoundRect(54, 94, 20, 22, 4), ink);
            c.Fill(Paint.RoundRect(57, 96, 14, 18, 3), Paint.Hex("8C4F22"));
            c.G.FillEllipse(new SolidBrush(ink), 52, 110, 24, 16);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("F6C445")), 55, 112, 18, 11);
            c.Save(PU("ui_talent_atk"));
        }
        // ui_talent_hp: a red heart with a white plus.
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("5A1010");
            c.G.FillEllipse(new SolidBrush(ink), 8, 14, 62, 62);
            c.G.FillEllipse(new SolidBrush(ink), 58, 14, 62, 62);
            c.Fill(Paint.Poly(12, 58, 116, 58, 64, 122), ink);
            var red = Paint.Hex("E8453C");
            c.G.FillEllipse(new SolidBrush(red), 14, 20, 52, 52);
            c.G.FillEllipse(new SolidBrush(red), 62, 20, 52, 52);
            c.Fill(Paint.Poly(18, 58, 110, 58, 64, 114), red);
            c.G.FillEllipse(new SolidBrush(Color.FromArgb(150, 255, 255, 255)), 26, 30, 18, 12);
            c.G.FillRectangle(new SolidBrush(Paint.Hex("FFF4E0")), 56, 38, 16, 50);
            c.G.FillRectangle(new SolidBrush(Paint.Hex("FFF4E0")), 39, 55, 50, 16);
            c.Save(PU("ui_talent_hp"));
        }
        // ui_talent_def: a blue shield with a gold rim.
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("1C2433");
            c.Fill(Paint.Poly(64, 4, 116, 22, 112, 70, 64, 124, 16, 70, 12, 22), ink);
            c.Fill(Paint.Poly(64, 10, 110, 26, 106, 68, 64, 116, 22, 68, 18, 26), Paint.Hex("F6C445"));
            c.Fill(Paint.Poly(64, 20, 100, 32, 97, 66, 64, 104, 31, 66, 28, 32), Paint.Hex("3F7FD6"));
            c.Fill(Paint.Poly(64, 20, 100, 32, 97, 66, 64, 104), Paint.Hex("2F64B0"));
            c.Fill(Paint.Star(64, 60, 20, 9, 5, -90), Paint.Hex("FFF1A8"));
            c.Save(PU("ui_talent_def"));
        }
        // ui_talent_regen: a roasted drumstick (healing food).
        using (var c = new Canvas(128, 128, 0f))
        {
            var ink = Paint.Hex("3A2416");
            c.G.FillEllipse(new SolidBrush(ink), 10, 8, 80, 80);
            c.Fill(Paint.Poly(58, 70, 70, 58, 104, 92, 92, 104), ink);
            c.G.FillEllipse(new SolidBrush(ink), 92, 82, 30, 30);
            c.G.FillEllipse(new SolidBrush(ink), 82, 92, 30, 30);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("B5652A")), 15, 13, 70, 70);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("D9873E")), 22, 18, 52, 46);
            c.G.FillEllipse(new SolidBrush(Color.FromArgb(150, 255, 230, 190)), 30, 24, 20, 12);
            c.Fill(Paint.Poly(62, 70, 70, 62, 100, 92, 92, 100), Paint.Hex("FFF4E0"));
            c.G.FillEllipse(new SolidBrush(Paint.Hex("FFF4E0")), 96, 86, 22, 22);
            c.G.FillEllipse(new SolidBrush(Paint.Hex("FFF4E0")), 86, 96, 22, 22);
            c.Save(PU("ui_talent_regen"));
        }
        // ui_talent_crit: a yellow spiky burst with a white spark (crit rate).
        using (var c = new Canvas(128, 128, 0f))
        {
            c.Fill(Paint.Star(64, 64, 62, 34, 10, -90), Paint.Hex("5A3A08"));
            c.Fill(Paint.Star(64, 64, 54, 30, 10, -90), Paint.Hex("F6C445"));
            c.Fill(Paint.Star(64, 64, 36, 20, 10, -90), Paint.Hex("FFE58A"));
            c.Fill(Paint.Star(64, 64, 22, 7, 4, -90), Color.White);
            c.Save(PU("ui_talent_crit"));
        }
        // ui_talent_critdmg: a red burst with a sword across it (crit damage).
        using (var c = new Canvas(128, 128, 0f))
        {
            c.Fill(Paint.Star(64, 64, 62, 36, 9, -90), Paint.Hex("5A1010"));
            c.Fill(Paint.Star(64, 64, 54, 31, 9, -90), Paint.Hex("E8453C"));
            c.Fill(Paint.Star(64, 64, 34, 20, 9, -90), Paint.Hex("FF8A5C"));
            var ink = Paint.Hex("1C2433");
            c.Fill(Paint.Poly(100, 16, 112, 28, 50, 90, 38, 78), ink);
            c.Fill(Paint.Poly(102, 21, 107, 26, 50, 84, 44, 78), Paint.Hex("E6EEF5"));
            c.Fill(Paint.Poly(28, 74, 54, 100, 48, 106, 22, 80), ink);
            c.Fill(Paint.Poly(30, 78, 50, 98, 48, 100, 28, 80), Paint.Hex("F6C445"));
            c.Fill(Paint.Poly(36, 94, 24, 114, 14, 114, 14, 104, 32, 90), Paint.Hex("8C4F22"));
            c.Save(PU("ui_talent_critdmg"));
        }
    }

    static void UiArrow()
    {
        using (var c = new Canvas(96, 96, 4f))
        {
            c.AddFlat(Paint.Poly(10, 34, 52, 34, 52, 14, 88, 48, 52, 82, 52, 62, 10, 62), Color.White);
            c.Flush();
            c.Save(PU("ui_arrow"));
            c.Save(P("ui_arrow")); // also in the game atlas, for SpriteCatalog (drawn in the world / from code)
        }
    }

    // Long pheasant plume for the monkey king's crown, lying horizontally: base at the left edge, tip at the right,
    // gently curving up. The game rotates it around its base and sways it.
    static void Plume()
    {
        using (var c = new Canvas(220, 44, 2.5f))
        {
            const int n = 24;
            var top = new List<float>();
            var bottom = new List<float>();
            for (var i = 0; i <= n; i++)
            {
                var t = i / (float)n;
                var x = 6 + t * 206;
                var y = 30 - 18 * t * t;                                    // curves up toward the tip
                var w = t < 0.15f ? 2.5f + t * 18f : 5.2f * (1f - t) + 1f;  // thin base, wide body, thin tip
                top.Add(x); top.Add(y - w);
                bottom.Insert(0, y + w); bottom.Insert(0, x);
            }
            top.AddRange(bottom);
            c.Add(Paint.Poly(top.ToArray()), Paint.Hex("D9442B"));
            c.Flush();
            // Dark bands across the feather, lighter tip
            for (var i = 3; i < n - 2; i += 2)
            {
                var t = i / (float)n;
                var x = 6 + t * 206;
                var y = 30 - 18 * t * t;
                var w = 5.2f * (1f - t) + 1f;
                c.Line(Paint.Hex("7A2416"), 2.2f, x - 2, y - w + 1, x + 2, y + w - 1);
            }
            c.Fill(Paint.Ellipse(205, 12.5f, 7, 2.6f), Paint.Hex("FFD24A"));
            c.Line(Color.FromArgb(130, 255, 230, 200), 1.4f, 20, 28, 80, 26, 150, 18);
            c.Save(P("fx_plume"));
        }
    }

    // Long red staff with gold bands at both ends, lying horizontally (spun by the game).
    // Boss (king crab) big claw for the claw-swipe skill: arm from the left, pincer pointing right (+x).
    // f 0 = open, 1 = snapped shut.
    static void BossClaw(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var shell = Paint.Hex("E8333A");
            var dark = Paint.Darker(shell, 0.2f);
            // Arm: two segments with a joint
            c.Limb(dark, 16, 2, 70, 30, 62, 52, 64);
            c.Add(Paint.Ellipse(32, 63, 11, 11), shell);
            c.Flush();
            // Pincer: a circle with a wedge cut out facing right (GDI angles: 0 = right)
            var open = f == 0 ? 62f : 10f;
            c.Add(Paint.Pie(80, 64, 34, open / 2f, 360f - open), shell);
            c.Flush();
            // Teeth on both jaws
            for (var i = 0; i < 3; i++)
            {
                var x = 88 + i * 9;
                var gap = f == 0 ? 14f + i * 7f : 4f;
                c.Fill(Paint.Poly(x, 64 - gap, x + 5, 64 - gap + 6, x + 9, 64 - gap), Paint.Hex("FFF2D8"));
                c.Fill(Paint.Poly(x, 64 + gap, x + 5, 64 + gap - 6, x + 9, 64 + gap), Paint.Hex("FFF2D8"));
            }
            c.Shine(70, 46, 14, 6, 90);
            c.Fill(Paint.Ellipse(66, 80, 4, 4), Paint.Lighter(shell, 0.4f));
            c.Fill(Paint.Ellipse(56, 70, 3, 3), Paint.Lighter(shell, 0.4f));
            c.Save(P("fx_bossclaw_" + f));
        }
    }

    static void Staff()
    {
        using (var c = new Canvas(256, 40, 3f))
        {
            var red = Paint.Hex("D9342B");
            var gold = Paint.Hex("FFC83A");
            c.Add(Paint.RoundRect(8, 13, 240, 14, 7), red);
            c.Add(Paint.RoundRect(4, 9, 34, 22, 6), gold);
            c.Add(Paint.RoundRect(218, 9, 34, 22, 6), gold);
            c.Flush();
            c.Line(Color.FromArgb(140, 255, 255, 255), 3f, 40, 16, 216, 16);
            c.Line(Paint.Darker(gold, 0.3f), 2f, 16, 11, 16, 29);
            c.Line(Paint.Darker(gold, 0.3f), 2f, 240, 11, 240, 29);
            c.Save(P("projectile_staff"));
        }
    }

    // White five-point star with an ink outline (tinted gold / gray by the UI).
    static void StarIcon()
    {
        using (var c = new Canvas(64, 64, 3f))
        {
            c.AddFlat(Paint.Star(32, 34, 28, 12.5f, 5, -90f), Color.White);
            c.Flush();
            c.Save(PU("ui_star"));
            c.Save(P("ui_star")); // also in the game atlas, for SpriteCatalog (drawn in the world / from code)
        }
    }

    // Four-point golden sparkle centered at (x, y) with arm length r.
    static void Sparkle(Canvas c, float x, float y, float r)
    {
        var w = r * 0.28f;
        c.Fill(Paint.Poly(x, y - r, x + w, y - w, x + r, y, x + w, y + w, x, y + r, x - w, y + w, x - r, y, x - w, y - w),
            Paint.Hex("FFE066"));
        c.Fill(Paint.Ellipse(x, y, w * 0.8f, w * 0.8f), Color.White);
    }

    // ---------- Item icons for the level-up item cards (128x128, facing right) ----------
    static void ItemIcons()
    {
        // Boots with a little wing
        using (var c = new Canvas(128, 128, 3.5f))
        {
            var blue = Paint.Hex("3FA9F5");
            c.Add(Paint.Smooth(30, 22, 62, 22, 64, 70, 104, 78, 110, 96, 108, 106, 30, 106, 26, 70), blue);   // boot
            c.Add(Paint.RoundRect(24, 100, 88, 12, 5), Paint.Hex("2B4C7E"));                                    // sole
            c.Add(Paint.Poly(28, 34, 6, 22, 14, 36, 2, 40, 16, 48, 6, 56, 28, 54), Color.White);                 // wing
            c.Flush();
            c.Fill(Paint.RoundRect(30, 22, 34, 10, 4), Paint.Hex("BFE4FF"));                                     // cuff
            c.Line(Color.FromArgb(150, 255, 255, 255), 3f, 40, 40, 44, 84);                                       // shine
            c.Line(Paint.Hex("BFE4FF"), 3f, 70, 82, 76, 76);
            c.Line(Paint.Hex("BFE4FF"), 3f, 80, 86, 86, 80);
            c.Save(P("item_shoes"));
        }
        // Horseshoe magnet with silver tips
        using (var c = new Canvas(128, 128, 3.5f))
        {
            var red = Paint.Hex("E8443A");
            var u = new GraphicsPath();
            u.AddArc(24, 18, 80, 80, 180, 180);             // outer arc: left -> over the top -> right
            u.AddLine(104, 58, 104, 96);
            u.AddLine(104, 96, 80, 96);
            u.AddLine(80, 96, 80, 58);
            u.AddArc(48, 42, 32, 32, 0, -180);              // inner arc: right -> over the top -> left
            u.AddLine(48, 58, 48, 96);
            u.AddLine(48, 96, 24, 96);
            u.CloseFigure();
            c.Add(u, red);
            c.Add(Paint.RoundRect(24, 92, 24, 18, 3), Paint.Hex("D9DEE6"));
            c.Add(Paint.RoundRect(80, 92, 24, 18, 3), Paint.Hex("D9DEE6"));
            c.Flush();
            c.Line(Color.FromArgb(150, 255, 255, 255), 4f, 34, 70, 36, 46, 50, 30);
            // pull sparks
            c.Line(Paint.Hex("FFD24A"), 3f, 30, 118, 26, 124);
            c.Line(Paint.Hex("FFD24A"), 3f, 64, 116, 64, 124);
            c.Line(Paint.Hex("FFD24A"), 3f, 98, 118, 102, 124);
            c.Save(P("item_magnet"));
        }
        // Heart
        using (var c = new Canvas(128, 128, 3.5f))
        {
            var heart = new GraphicsPath();
            heart.AddBezier(64, 112, 20, 84, 8, 56, 18, 36);
            heart.AddBezier(18, 36, 28, 16, 56, 16, 64, 38);
            heart.AddBezier(64, 38, 72, 16, 100, 16, 110, 36);
            heart.AddBezier(110, 36, 120, 56, 108, 84, 64, 112);
            heart.CloseFigure();
            c.Add(heart, Paint.Hex("FF4D6D"));
            c.Flush();
            c.Fill(Paint.Ellipse(40, 42, 9, 12), Color.FromArgb(150, 255, 255, 255));
            c.Fill(Paint.Ellipse(52, 34, 4, 4), Color.FromArgb(150, 255, 255, 255));
            c.Save(P("item_heart"));
        }
        // Sword (diagonal, big)
        using (var c = new Canvas(128, 128, 3.5f))
        {
            const float x = 38, y = 92, len = 78;
            var a = 45 * Math.PI / 180.0;
            float dx = (float)Math.Cos(a), dy = -(float)Math.Sin(a);
            float px = -dy, py = dx;
            const float w = 8f;
            c.Limb(Paint.Hex("6B3E22"), 9, x - dx * 22, y - dy * 22, x, y);                                  // grip
            c.Add(Paint.Ellipse(x - dx * 25, y - dy * 25, 7, 7), Paint.Hex("F2B632"));                       // pommel
            float bx = x + dx * 6, by = y + dy * 6, mx = bx + dx * (len - 16), my = by + dy * (len - 16);
            c.Add(Paint.Poly(bx + px * w, by + py * w, mx + px * w, my + py * w, bx + dx * len, by + dy * len,
                mx - px * w, my - py * w, bx - px * w, by - py * w), Paint.Hex("DCE6F2"));                      // blade
            c.Flush();
            c.Line(Color.FromArgb(220, 255, 255, 255), 2.5f, bx + dx * 6 + px * 2, by + dy * 6 + py * 2, mx + px * 2, my + py * 2);
            c.Limb(Paint.Hex("F2B632"), 9, x + px * 18, y + py * 18, x - px * 18, y - py * 18);             // guard
            c.Save(P("item_sword"));
        }
        // Regeneration potion: round flask with green liquid, cork, a plus and bubbles
        using (var c = new Canvas(128, 128, 3.5f))
        {
            c.Add(Paint.RoundRect(52, 10, 24, 16, 4), Paint.Hex("B07A45"));                                     // cork
            var flask = new GraphicsPath();
            flask.AddPath(Paint.RoundRect(48, 22, 32, 30, 6), false);
            flask.AddPath(Paint.Ellipse(64, 80, 40, 38), false);
            flask.FillMode = FillMode.Winding;
            c.Add(flask, Paint.Hex("DDF3FF"));                                                                   // glass
            c.Flush();
            var liquid = new GraphicsPath();
            liquid.AddPie(26, 44, 76, 74, -15, 210);                                                             // lower part filled
            liquid.CloseFigure();
            c.Fill(liquid, Paint.Hex("3CD670"));
            c.Fill(Paint.Ellipse(64, 70, 36, 7), Paint.Hex("7CF2A2"));                                           // surface
            var plus = new GraphicsPath();
            plus.AddPath(Paint.RoundRect(59, 76, 10, 28, 3), false);
            plus.AddPath(Paint.RoundRect(50, 85, 28, 10, 3), false);
            plus.FillMode = FillMode.Winding;
            c.Fill(plus, Color.White);
            c.Fill(Paint.Ellipse(44, 64, 5, 9), Color.FromArgb(170, 255, 255, 255));                             // shine
            c.Fill(Paint.Ellipse(88, 92, 4, 4), Color.FromArgb(200, 255, 255, 255));                             // bubbles
            c.Fill(Paint.Ellipse(82, 104, 2.5f, 2.5f), Color.FromArgb(200, 255, 255, 255));
            c.Save(P("item_regen"));
        }
        // Armor: silver breastplate (tapered), domed shoulder guards on top, gold trim
        using (var c = new Canvas(128, 128, 3.5f))
        {
            var steel = Paint.Hex("C9D3E0");
            var dark = Paint.Hex("98A6BB");
            c.Add(Paint.Poly(32, 28, 50, 22, 64, 34, 78, 22, 96, 28, 94, 66, 84, 100, 64, 114, 44, 100, 34, 66), steel); // plate
            c.Flush();
            c.Add(Paint.Pie(30, 42, 20, 180, 180), dark);                                                       // left shoulder dome
            c.Add(Paint.Pie(98, 42, 20, 180, 180), dark);                                                       // right shoulder dome
            c.Flush();
            c.Line(Paint.Hex("F2B632"), 4f, 50, 24, 64, 36, 78, 24);                                              // neck trim
            c.Line(Paint.Hex("F2B632"), 4f, 46, 100, 64, 111, 82, 100);                                           // bottom trim
            c.Line(Paint.Hex("8F9DB3"), 3f, 64, 40, 64, 104);                                                     // center ridge
            c.Line(Paint.Hex("8F9DB3"), 2.5f, 40, 64, 56, 70);
            c.Line(Paint.Hex("8F9DB3"), 2.5f, 88, 64, 72, 70);
            c.Line(Color.FromArgb(150, 255, 255, 255), 3f, 18, 38, 30, 30);                                       // shoulder shine
            c.Line(Color.FromArgb(150, 255, 255, 255), 3f, 82, 38, 94, 30);
            c.Fill(Paint.Ellipse(48, 52, 6, 11), Color.FromArgb(170, 255, 255, 255));                             // plate shine
            c.Fill(Paint.Star(64, 84, 10, 4, 4, 0), Paint.Hex("F2B632"));                                         // emblem
            c.Save(P("item_armor"));
        }
        // Round backdrop behind every card icon (white: the game tints it per screen)
        using (var c = new Canvas(256, 256, 0f))
        {
            c.Fill(Paint.Ellipse(128, 128, 124, 124), Color.FromArgb(255, 255, 255, 255));
            c.Fill(Paint.Ellipse(128, 128, 112, 112), Color.FromArgb(255, 70, 70, 70));
            c.Fill(Paint.Ellipse(128, 118, 100, 92), Color.FromArgb(255, 92, 92, 92));
            c.Save(PU("ui_icon_ring"));
            c.Save(P("ui_icon_ring")); // also in the game atlas, for SpriteCatalog (drawn in the world / from code)
        }
    }

    // Wooden spiked club from its grip at (x, y) pointing at deg (0 = right, 90 = up), length len.
    static void Club(Canvas c, float x, float y, float deg, float len)
    {
        var a = deg * Math.PI / 180.0;
        float dx = (float)Math.Cos(a), dy = -(float)Math.Sin(a);
        float px = -dy, py = dx;
        var wood = Paint.Hex("9C6233");
        var iron = Paint.Hex("C9D1DC");
        // Thin handle
        float ex = x + dx * len * 0.55f, ey = y + dy * len * 0.55f;
        c.Add(Paint.Poly(x - dx * 7 + px * 3.5f, y - dy * 7 + py * 3.5f, ex + px * 4.5f, ey + py * 4.5f,
            ex - px * 4.5f, ey - py * 4.5f, x - dx * 7 - px * 3.5f, y - dy * 7 - py * 3.5f), wood);
        // Heavy oval head with iron spikes all around it
        float cx = x + dx * len * 0.78f, cy = y + dy * len * 0.78f;
        float ra = len * 0.26f, rb = 11f;   // half-length along the club, half-width across
        Func<double, float, PointF> rim = (ang, grow) =>
        {
            float u = (float)Math.Cos(ang) * (ra + grow), v = (float)Math.Sin(ang) * (rb + grow);
            return new PointF(cx + dx * u + px * v, cy + dy * u + py * v);
        };
        const int spikes = 8;
        for (var i = 0; i < spikes; i++)
        {
            var ang = Math.PI * 2 * (i + 0.5) / spikes;
            if (Math.Cos(ang) < -0.75) continue;            // none on the handle side
            var tip = rim(ang, 7f);
            var l = rim(ang - 0.28, 0f);
            var r = rim(ang + 0.28, 0f);
            c.Add(Paint.Poly(l.X, l.Y, tip.X, tip.Y, r.X, r.Y), iron);
        }
        var head = new List<float>();
        for (var i = 0; i < 24; i++)
        {
            var p = rim(Math.PI * 2 * i / 24, 0f);
            head.Add(p.X);
            head.Add(p.Y);
        }
        c.Add(Paint.Poly(head.ToArray()), wood);
        c.Flush();
        // Wood grain highlight and grip wrap
        c.Line(Color.FromArgb(110, 255, 230, 190), 2.2f, cx - dx * ra * 0.5f + px * 4, cy - dy * ra * 0.5f + py * 4,
            cx + dx * ra * 0.5f + px * 4, cy + dy * ra * 0.5f + py * 4);
        c.Line(Paint.Hex("6B3E22"), 2f, x - dx * 4, y - dy * 4, x + dx * 6, y + dy * 6);
    }

    // Sword from its hilt at (x, y) pointing at deg (0 = right, 90 = up), blade length len.
    static void Sword(Canvas c, float x, float y, float deg, float len)
    {
        var a = deg * Math.PI / 180.0;
        float dx = (float)Math.Cos(a), dy = -(float)Math.Sin(a);
        float px = -dy, py = dx;
        const float w = 4.5f;
        c.Limb(Paint.Hex("6B3E22"), 5, x - dx * 10, y - dy * 10, x, y);  // handle
        float bx = x + dx * 4, by = y + dy * 4;
        float mx = bx + dx * (len - 9), my = by + dy * (len - 9);
        c.Add(Paint.Poly(bx + px * w, by + py * w, mx + px * w, my + py * w, bx + dx * len, by + dy * len,
            mx - px * w, my - py * w, bx - px * w, by - py * w), Paint.Hex("DCE6F2"));
        c.Flush();
        c.Line(Color.FromArgb(200, 255, 255, 255), 1.6f, bx + dx * 4 + px * 1.2f, by + dy * 4 + py * 1.2f,
            mx + px * 1.2f, my + py * 1.2f);
        c.Limb(Paint.Hex("F2B632"), 5, x + px * 9, y + py * 9, x - px * 9, y - py * 9);  // guard
    }

    // ---------- Slash effect: a sword slash sweeping the 120-degree fan, centered on the image, pointing right ----------
    // White so the game can tint it. The blade sweeps from -60 (bottom) to +60 (top): a bright crescent at the rim
    // (thickest at the blade, thin at its tail) leaves a soft trail over the fan it has swept, brightest just behind
    // the blade and toward the rim. No hard lines on the fan's sides.
    // 0-3 = the sweep, 4-5 = the trail fading after the cut.
    const int SlashFrames = 6;
    static void Slash(int f)
    {
        using (var c = new Canvas(256, 256, 0f))
        {
            const float cx = 128, cy = 128, outer = 120;
            const float a0 = -60f;
            var heads = new[] { -20f, 20f, 50f, 60f, 60f, 60f };   // blade angle per frame
            var tails = new[] { -60f, -60f, -55f, -40f, -5f, 30f }; // where the rim crescent starts
            var trails = new[] { 1f, 1f, 1f, 0.9f, 0.55f, 0.25f };  // trail strength
            var thicks = new[] { 0.75f, 1f, 1f, 0.85f, 0.55f, 0.35f };
            var head = heads[f];

            // Trail over the swept fan, per pixel: brightest just behind the blade and toward the rim, every edge soft.
            var trail = trails[f];
            for (var py = 0; py < 256; py++)
                for (var px = 0; px < 256; px++)
                {
                    float dx = px + 0.5f - cx, dy = cy - (py + 0.5f);
                    var d = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (d < 4f || d > outer + 1f) continue;
                    var ang = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                    if (ang < a0 || ang > head) continue;
                    var u = (ang - a0) / (head - a0);                  // 0 at the start of the swing, 1 at the blade
                    var along = (float)Math.Pow(u, 1.4) * Smooth01((head - ang) / 7f) * Smooth01((ang - a0) / 10f);
                    var rr = d / outer;
                    var across = (float)Math.Pow(Smooth01((rr - 0.08f) / 0.92f), 1.3) * Math.Min(1f, (outer + 1f - d) / 2f);
                    var al = (int)(175 * trail * along * across);
                    if (al > 0) c.Bitmap.SetPixel(px, py, Color.FromArgb(al, 225, 240, 255));
                }

            // Blade crescent at the rim.
            var tail = tails[f];
            var th = thicks[f];
            var alpha = f < 4 ? 245 : f == 4 ? 190 : 120;
            c.Fill(BladeArc(cx, cy, outer + 5, tail, head, 44 * th), Color.FromArgb(alpha / 4, 255, 255, 255)); // glow
            c.Fill(BladeArc(cx, cy, outer, tail, head, 30 * th), Color.FromArgb(alpha, 225, 242, 255));
            c.Fill(BladeArc(cx, cy, outer - 3, tail, head, 11 * th), Color.FromArgb(Math.Min(255, alpha + 10), 255, 255, 255));

            // Glint at the blade tip while it sweeps.
            if (f < 3)
            {
                var r = head * Math.PI / 180.0;
                float hx = cx + (float)Math.Cos(r) * (outer - 12), hy = cy - (float)Math.Sin(r) * (outer - 12);
                c.Shine(hx, hy, 13, 13, 70);
                c.Shine(hx, hy, 6, 6, 200);
            }
            c.Save(P("fx_slash_" + f));
        }
    }

    static float Smooth01(float t)
    {
        t = Math.Max(0f, Math.Min(1f, t));
        return t * t * (3f - 2f * t);
    }

    // Rim band from angle a0 (tail) to a1 (blade): thin at the tail, thickest near the blade, sharp at the blade.
    static GraphicsPath BladeArc(float cx, float cy, float outer, float a0, float a1, float maxWidth)
    {
        const int steps = 40;
        var pts = new List<PointF>();
        var inner = new List<PointF>();
        for (var i = 0; i <= steps; i++)
        {
            var u = i / (float)steps;
            var deg = a0 + (a1 - a0) * u;
            var width = maxWidth * (float)(Math.Pow(u, 1.3) * Math.Sqrt(Math.Max(0.0, 1 - Math.Pow(u, 10)))) + 0.5f;
            var r = deg * Math.PI / 180.0;
            float cos = (float)Math.Cos(r), sin = (float)Math.Sin(r);
            pts.Add(new PointF(cx + cos * outer, cy - sin * outer));
            inner.Add(new PointF(cx + cos * (outer - width), cy - sin * (outer - width)));
        }
        inner.Reverse();
        pts.AddRange(inner);
        var path = new GraphicsPath();
        path.AddPolygon(pts.ToArray());
        return path;
    }

    // ---------- Companion: turtle mage (faces right) ----------
    // 0-3 = idle loop (breathing, gem glow pulsing), 4 = cast (staff thrust forward, gem flaring), 5 = blink.
    static void Turtle(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("8FD48A");
            var shell = Paint.Hex("3E9B5A");
            var plate = Paint.Hex("6CC27A");
            var hat = Paint.Hex("7A4FD8");
            var gem = Paint.Hex("D86BFF");
            var cast = f == 4;
            var blink = f == 5;
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            int[] glow = { 70, 100, 130, 100 };
            var bob = f <= 3 ? breathe[f] : 0f;
            var lean = cast ? 3f : 0f;

            // Staff behind the arm: upright when idle, thrust forward when casting.
            float sx0 = cast ? 98 : 108, sy0 = 112, sx1 = cast ? 118 : 110, sy1 = cast ? 46 : 50 + bob;
            c.Limb(Paint.Hex("8A5A30"), 5, sx0, sy0, sx1, sy1 + 6);

            // Feet, shell, belly rim
            c.Add(Paint.Ellipse(40, 110, 9, 6), skin);
            c.Add(Paint.Ellipse(74, 112, 9, 6), skin);
            c.Add(Paint.Ellipse(26, 96 + bob * 0.5f, 7, 5), skin);  // little tail
            c.Add(Paint.Ellipse(56, 90 + bob * 0.5f, 32, 24 - bob * 0.3f), shell);
            c.Flush();
            c.Fill(Paint.Ellipse(56, 82 + bob * 0.5f, 10, 8), plate);
            c.Fill(Paint.Ellipse(40, 90 + bob * 0.5f, 8, 7), plate);
            c.Fill(Paint.Ellipse(72, 90 + bob * 0.5f, 8, 7), plate);
            c.Fill(Paint.Ellipse(56, 99 + bob * 0.5f, 9, 5), plate);
            c.Fill(Paint.RoundRect(26, 104 + bob * 0.5f, 62, 6, 3), Paint.Hex("F2E2A6"));

            // Head
            var hx = 88 + lean;
            var hy = 66 + bob;
            c.Add(Paint.Ellipse(hx, hy, 18, 16), skin);
            c.Flush();
            if (blink)
            {
                c.Smile(hx + 4, hy - 2, 10, 3.5f);
            }
            else
            {
                c.Eye(hx + 4, hy - 1, 5f, 6.5f, cast ? 0.9f : 0.5f, 0f);
            }
            c.Smile(hx + 8, hy + 8, 9, 3);
            c.Blush(hx - 6, hy + 6);

            // Wizard hat with a star, tip flopping back
            c.Add(Paint.Smooth(hx - 16, hy - 10, hx - 4, hy - 34, hx - 14, hy - 50, hx - 2, hy - 44, hx + 8, hy - 26, hx + 16, hy - 10), hat);
            c.Add(Paint.Ellipse(hx, hy - 10, 21, 5), hat);
            c.Flush();
            c.Fill(Paint.Star(hx + 1, hy - 24, 6, 2.6f, 5, -90), Paint.Hex("FFD93A"));

            // Arm holding the staff
            c.Limb(skin, 8, 74 + lean, 86 + bob * 0.5f, cast ? 104 : 108, cast ? 80 : 86 + bob * 0.5f);

            // Gem on top of the staff with a glow
            var ga = cast ? 200 : glow[Math.Min(f, 3)];
            using (var b = new SolidBrush(Color.FromArgb(ga, 230, 150, 255)))
            {
                var gr = cast ? 15f : 10f;
                c.G.FillEllipse(b, sx1 - gr, sy1 - gr, gr * 2, gr * 2);
            }
            c.Add(Paint.Ellipse(sx1, sy1, 6, 6), gem);
            c.Flush();
            c.Shine(sx1 - 2, sy1 - 2, 2, 2, 230);
            if (cast)
            {
                c.Fill(Paint.Star(sx1 - 14, sy1 + 12, 4, 1.5f, 4, 0), Color.White);
                c.Fill(Paint.Star(sx1 + 2, sy1 - 16 + 4, 3, 1.2f, 4, 0), Color.White);
            }
            c.Save(P("companion_turtle_" + f));
        }
    }

    // Magic orb: glowing pink-violet ball with a white core. Two frames shimmer.
    static void MagicOrb(int f)
    {
        using (var c = new Canvas(64, 64, 0f))
        {
            var g = f == 0 ? 0f : 3f;
            c.Fill(Paint.Ellipse(32, 32, 28 + g * 0.5f, 28 + g * 0.5f), Color.FromArgb(70, 210, 120, 255));
            c.Fill(Paint.Ellipse(32, 32, 20, 20), Color.FromArgb(220, 200, 100, 255));
            c.Fill(Paint.Ellipse(32, 32, 13, 13), Color.FromArgb(255, 245, 180, 255));
            c.Fill(Paint.Ellipse(32, 32, 7, 7), Color.White);
            c.Fill(Paint.Star(f == 0 ? 18 : 46, f == 0 ? 18 : 20, 6, 1.6f, 4, 0), Color.White);
            c.Fill(Paint.Star(f == 0 ? 46 : 20, f == 0 ? 44 : 46, 4, 1.2f, 4, 0), Color.FromArgb(220, 255, 255, 255));
            c.Save(P("projectile_orb_" + f));
        }
    }

    // Magic explosion, centered, filling the image at its largest:
    // 0 = bright flash, 1 = big starry burst, 2 = ring of puffs, 3 = thin fading ring with sparkles.
    static void Blast(int f)
    {
        using (var c = new Canvas(256, 256, 0f))
        {
            const float cx = 128, cy = 128;
            var violet = Color.FromArgb(200, 190, 90, 255);
            var pink = Color.FromArgb(230, 255, 140, 230);
            switch (f)
            {
                case 0:
                    c.Fill(Paint.Ellipse(cx, cy, 70, 70), Color.FromArgb(120, 210, 130, 255));
                    c.Fill(Paint.Star(cx, cy, 64, 26, 8, -90), pink);
                    c.Fill(Paint.Ellipse(cx, cy, 30, 30), Color.White);
                    break;
                case 1:
                    c.Fill(Paint.Ellipse(cx, cy, 118, 118), Color.FromArgb(90, 190, 90, 255));
                    c.Fill(Paint.Star(cx, cy, 116, 62, 12, -90), violet);
                    c.Fill(Paint.Ellipse(cx, cy, 64, 64), pink);
                    c.Fill(Paint.Ellipse(cx, cy, 34, 34), Color.FromArgb(240, 255, 255, 255));
                    break;
                case 2:
                    for (var i = 0; i < 10; i++)
                    {
                        var a = i * Math.PI * 2 / 10;
                        float px = cx + (float)Math.Cos(a) * 92, py = cy + (float)Math.Sin(a) * 92;
                        c.Fill(Paint.Ellipse(px, py, 22, 22), Color.FromArgb(150, 200, 110, 255));
                        c.Fill(Paint.Ellipse(px, py, 11, 11), Color.FromArgb(170, 255, 190, 245));
                    }
                    c.Fill(Paint.Ellipse(cx, cy, 70, 70), Color.FromArgb(70, 230, 160, 255));
                    break;
                default:
                    using (var pen = new Pen(Color.FromArgb(160, 230, 170, 255), 7f))
                        c.G.DrawEllipse(pen, cx - 116, cy - 116, 232, 232);
                    for (var i = 0; i < 8; i++)
                    {
                        var a = (i + 0.5) * Math.PI * 2 / 8;
                        c.Fill(Paint.Star(cx + (float)Math.Cos(a) * 100, cy + (float)Math.Sin(a) * 100, 9, 3, 4, 0),
                            Color.FromArgb(200, 255, 255, 255));
                    }
                    break;
            }
            c.Save(P("fx_blast_" + f));
        }
    }

    // ---------- Companion: little gunner (faces right; the gun is a separate sprite that aims) ----------
    // 0-3 = idle loop (breathing), 4 = blink.
    static void Gunner(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("F6C9A0");
            var camo = Paint.Hex("5A86C8");
            var camoDark = Paint.Hex("3E5F9A");
            var camoLight = Paint.Hex("9DBFEA");
            var boots = Paint.Hex("4A3A32");
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var blink = f == 4;

            // Backpack, legs, boots
            c.Add(Paint.RoundRect(34, 74 + bob, 16, 24, 5), Paint.Hex("7A6A4A"));
            c.Add(Paint.Ellipse(54, 114, 10, 6), boots);
            c.Add(Paint.Ellipse(76, 114, 10, 6), boots);
            c.Add(Paint.RoundRect(49, 98, 10, 14, 3), camoDark);
            c.Add(Paint.RoundRect(69, 98, 10, 14, 3), camoDark);
            c.Flush();
            // Body: camo shirt with belt
            c.Add(Paint.RoundRect(44, 72 + bob, 40, 30 - bob * 0.5f, 10), camo);
            c.Flush();
            c.Fill(Paint.Ellipse(54, 82 + bob, 5, 4), camoDark);
            c.Fill(Paint.Ellipse(72, 90 + bob, 6, 4), camoDark);
            c.Fill(Paint.Ellipse(62, 94 + bob, 4, 3), camoLight);
            c.Fill(Paint.RoundRect(44, 96 + bob * 0.5f, 40, 5, 2), Paint.Hex("4A3A32"));

            // Head
            var hy = 50 + bob;
            c.Add(Paint.Ellipse(64, hy, 28, 25), skin);
            c.Flush();
            // Camo helmet: dome + brim, with patches and a chin strap
            var helmet = new GraphicsPath();
            helmet.AddArc(34, hy - 34, 60, 50, 180, 180);
            helmet.CloseFigure();
            c.Add(helmet, camo);
            c.Add(Paint.RoundRect(32, hy - 12, 66, 8, 4), camoDark);
            c.Flush();
            c.Fill(Paint.Ellipse(50, hy - 22, 7, 5), camoDark);
            c.Fill(Paint.Ellipse(72, hy - 26, 6, 4), camoLight);
            c.Fill(Paint.Ellipse(82, hy - 17, 5, 4), camoDark);
            c.Fill(Paint.Ellipse(62, hy - 16, 4, 3), camoLight);
            c.Line(Paint.Ink, 2f, 38, hy - 4, 42, hy + 14);

            // Face, looking right
            if (blink)
            {
                c.Smile(60, hy + 4, 11, 4);
                c.Smile(77, hy + 4, 11, 4);
            }
            else
            {
                c.Eye(60, hy + 5, 5.5f, 7.5f, 0.7f, 0.1f);
                c.Eye(77, hy + 5, 5.5f, 7.5f, 0.7f, 0.1f);
            }
            c.Blush(52, hy + 15);
            c.Blush(86, hy + 15);
            c.Smile(70, hy + 15, 10, 4);

            // Hands in front, where the gun is held
            c.Add(Paint.Ellipse(80, 86 + bob, 6, 6), skin);
            c.Add(Paint.Ellipse(90, 84 + bob, 6, 6), skin);
            c.Flush();
            c.Save(P("companion_gunner_" + f));
        }
    }

    // Compact Uzi-style machine pistol pointing right: boxy receiver, short threaded barrel, the grip straight down
    // with the long magazine inside it, a trigger guard in front, and a folded wire stock hooked over the back.
    static void Smg()
    {
        using (var c = new Canvas(128, 64, 3f))
        {
            var metal = Paint.Hex("3F4652");
            var dark = Paint.Hex("262B33");
            var black = Paint.Hex("1A1E24");

            // Folded wire stock: a loop over the back of the receiver.
            c.Line(Paint.Ink, 5.4f, 32, 13, 30, 5);
            c.Line(Paint.Ink, 5.4f, 30, 5, 10, 5);
            c.Line(Paint.Ink, 5.4f, 10, 5, 7, 12);
            c.Line(Paint.Ink, 5.4f, 7, 12, 14, 15);
            c.Line(dark, 2.4f, 32, 13, 30, 5);
            c.Line(dark, 2.4f, 30, 5, 10, 5);
            c.Line(dark, 2.4f, 10, 5, 7, 12);
            c.Line(dark, 2.4f, 7, 12, 14, 15);

            c.Add(Paint.RoundRect(43, 46, 13, 18, 2), dark);          // magazine (sticks out under the grip)
            c.Add(Paint.Poly(40, 28, 58, 28, 57, 50, 42, 50), metal); // grip, straight down
            c.Add(Paint.RoundRect(14, 13, 86, 17, 3), metal);         // receiver
            c.Add(Paint.RoundRect(98, 16, 14, 9, 2), dark);           // barrel
            c.Add(Paint.RoundRect(110, 15, 10, 11, 2), black);        // threaded muzzle
            c.Add(Paint.RoundRect(86, 9, 6, 6, 1), dark);             // front sight
            c.Add(Paint.RoundRect(20, 9, 8, 6, 1), dark);             // rear sight
            c.Flush();

            // Trigger guard and trigger.
            c.Line(Paint.Ink, 5f, 58, 30, 70, 30, 72, 34, 70, 40, 60, 40);
            c.Line(dark, 2.4f, 58, 30, 70, 30, 72, 34, 70, 40, 60, 40);
            c.Line(Paint.Hex("5A6372"), 2.2f, 62, 30, 61, 36);

            // Receiver details: grooves on the side, cocking knob on top, magazine base plate, grip texture.
            var groove = Color.FromArgb(170, 20, 24, 30);
            c.Line(groove, 1.6f, 34, 19, 74, 19);
            c.Line(groove, 1.6f, 34, 23, 74, 23);
            c.Fill(Paint.RoundRect(62, 9, 7, 5, 1.5f), black);
            c.Fill(Paint.RoundRect(42, 59, 15, 4, 1), black);
            for (var i = 0; i < 4; i++) c.Line(Color.FromArgb(90, 0, 0, 0), 1.2f, 44, 33 + i * 4, 55, 33 + i * 4);
            for (var i = 0; i < 3; i++) c.Line(Color.FromArgb(150, 10, 12, 16), 1f, 113 + i * 2.5f, 16, 113 + i * 2.5f, 25);

            // Highlights along the top edge.
            c.Line(Color.FromArgb(110, 255, 255, 255), 1.6f, 18, 15, 96, 15);
            c.Line(Color.FromArgb(70, 255, 255, 255), 1.2f, 100, 17, 109, 17);
            c.Save(P("weapon_smg"));
        }
    }

    // ---------- Companion: frog with a slingshot (faces right) ----------
    // 0-3 = idle loop (breathing, slingshot held up), 4 = shot (arm forward, band snapped), 5 = blink.
    static void Frog(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("6FCF5B");
            var belly = Paint.Hex("E9F5B8");
            var wood = Paint.Hex("9A6234");
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var shot = f == 4;
            var blink = f == 5;

            // Back leg + feet
            c.Add(Paint.Ellipse(42, 108, 14, 9), skin);
            c.Add(Paint.Ellipse(50, 116, 11, 5), skin);
            c.Add(Paint.Ellipse(78, 116, 11, 5), skin);
            // Round body
            c.Add(Paint.Ellipse(62, 92 + bob * 0.5f, 26, 22 - bob * 0.3f), skin);
            c.Flush();
            c.Fill(Paint.Ellipse(66, 96 + bob * 0.5f, 16, 14), belly);
            // Little red scarf
            c.Fill(Paint.RoundRect(42, 70 + bob, 42, 7, 3), Paint.Hex("E8443A"));
            c.Fill(Paint.Poly(46, 72 + bob, 34, 80 + bob, 40, 84 + bob), Paint.Hex("E8443A"));

            // Head: wide with two eye bumps on top
            var hy = 54 + bob;
            c.Add(Paint.Ellipse(64, hy, 30, 20), skin);
            c.Add(Paint.Ellipse(52, hy - 16, 11, 11), skin);
            c.Add(Paint.Ellipse(78, hy - 16, 11, 11), skin);
            c.Flush();
            // Aviator goggles pushed up on the forehead strap
            c.Fill(Paint.RoundRect(36, hy - 8, 56, 5, 2), Paint.Hex("5A3A22"));
            if (blink)
            {
                c.Smile(52, hy - 17, 11, 4);
                c.Smile(78, hy - 17, 11, 4);
            }
            else
            {
                c.Eye(52, hy - 16, 6, 7, shot ? 0.9f : 0.5f, 0f);
                c.Eye(78, hy - 16, 6, 7, shot ? 0.9f : 0.5f, 0f);
            }
            c.Smile(68, hy + 6, 13, 5);   // small cheerful smile
            c.Blush(44, hy + 4);
            c.Blush(88, hy + 4);

            // Slingshot: big Y-shaped wooden fork with a rubber band, held in front (s = size; 1 = the old tiny one).
            const float s = 2.5f;
            float hx = shot ? 104 : 98, hy2 = shot ? 96 : 100 + bob * 0.5f;    // hand on the handle
            float jy = hy2 - 11 * s;                                           // where the fork splits
            float ty = hy2 - 22 * s;                                           // top of the prongs
            float half = 7 * s;                                                // prong spread
            c.Limb(wood, 4 * s * 0.9f, hx, hy2 + 4, hx, jy);
            c.Limb(wood, 3.2f * s * 0.9f, hx, jy, hx - half, ty);
            c.Limb(wood, 3.2f * s * 0.9f, hx, jy, hx + half, ty);
            using (var band = new Pen(Paint.Hex("C8302A"), 2.2f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (shot) c.G.DrawLine(band, hx - half, ty, hx + half, ty);   // snapped straight after the shot
                else c.G.DrawLines(band, new[] { new PointF(hx - half, ty), new PointF(hx - 15, jy + 6), new PointF(hx + half, ty) }); // pulled back to the chest
            }
            if (!shot) c.Fill(Paint.Ellipse(hx - 15, jy + 6, 5, 5), Paint.Hex("FF6A3A")); // pellet in the pouch
            // Hand holding the handle
            c.Add(Paint.Ellipse(hx, hy2, 8, 8), skin);
            c.Flush();
            c.Save(P("companion_frog_" + f));
        }
    }

    // Rubber pellet: small glossy orange-red ball.
    static void Pellet()
    {
        using (var c = new Canvas(32, 32, 2.5f))
        {
            c.Add(Paint.Ellipse(16, 16, 11, 11), Paint.Hex("FF6A3A"));
            c.Flush();
            c.Shine(12, 12, 4, 3, 200);
            c.Save(P("projectile_pellet"));
        }
    }

    // Heal effect: a chunky green plus sign with a soft glow (the game tints and fades it).
    static void HealPlus()
    {
        using (var c = new Canvas(64, 64, 3f))
        {
            c.Fill(Paint.Ellipse(32, 32, 28, 28), Color.FromArgb(60, 140, 255, 140));          // glow
            var plus = new GraphicsPath();
            plus.AddPath(Paint.RoundRect(24, 10, 16, 44, 5), false);
            plus.AddPath(Paint.RoundRect(10, 24, 44, 16, 5), false);
            plus.FillMode = FillMode.Winding;
            c.Add(plus, Paint.Hex("4CD964"));
            c.Flush();
            c.Shine(28, 18, 4, 5, 170);
            c.Save(P("fx_heal_plus"));
        }
    }

    // Barbed-wire fence segment for the boss arena wall: a wooden post on the left, two sagging wires with barbs.
    // Tiles left-to-right (the next segment's post closes the wires), drawn along each side of the arena.
    static void BarbedFence()
    {
        using (var c = new Canvas(256, 96, 3f))
        {
            var wood = Paint.Hex("8A5A30");
            var wire = Paint.Hex("5E6672");
            var dark = Paint.Hex("3A3F48");
            // Two wires with a slight sag, from this post to the next one (x = 256 is the next post).
            float[] wireY = { 34, 62 };
            foreach (var y in wireY)
            {
                c.Line(Paint.Ink, 6f, 0, y, 128, y + 6, 256, y);
                c.Line(wire, 3.5f, 0, y, 128, y + 6, 256, y);
                // Barbs: little twisted X knots along the wire
                for (var bx = 40; bx < 256; bx += 54)
                {
                    var sag = 6f * (float)Math.Sin(bx / 256.0 * Math.PI);
                    var by = y + sag;
                    c.Line(Paint.Ink, 4.5f, bx - 7, by - 7, bx + 7, by + 7);
                    c.Line(Paint.Ink, 4.5f, bx - 7, by + 7, bx + 7, by - 7);
                    c.Line(dark, 2.5f, bx - 7, by - 7, bx + 7, by + 7);
                    c.Line(dark, 2.5f, bx - 7, by + 7, bx + 7, by - 7);
                    c.Fill(Paint.Ellipse(bx, by, 3, 3), wire);
                }
            }
            // Wooden post (rough top), drawn over the wire ends
            c.Add(Paint.Poly(14, 90, 14, 14, 20, 8, 28, 12, 32, 16, 32, 90), wood);
            c.Flush();
            c.Fill(Paint.RoundRect(17, 22, 3, 60, 1), Paint.Hex("A8743F"));   // grain highlight
            c.Fill(Paint.Ellipse(23, 50, 3, 2), Paint.Hex("6B4424"));          // knot
            c.Save(P("fx_barbed_fence"));
        }
    }

    // Damage number font: digits 0-9 side by side, chunky white with a dark outline (the game tints them).
    // Saved to Assets/Resources/DigitFont.png, loaded by DigitFont.cs.
    static void DigitAtlas()
    {
        const int cellW = 48, cellH = 64;
        using (var bmp = new Bitmap(cellW * 10, cellH, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        using (var family = new FontFamily("Arial Black"))
        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        using (var outline = new Pen(Paint.Ink, 9f) { LineJoin = LineJoin.Round })
        using (var white = new SolidBrush(Color.White))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (var d = 0; d < 10; d++)
            {
                using (var path = new GraphicsPath())
                {
                    path.AddString(d.ToString(), family, (int)FontStyle.Regular, 50f,
                        new RectangleF(d * cellW, 3, cellW, cellH), format);
                    g.DrawPath(outline, path);
                    g.FillPath(white, path);
                }
            }
            var file = Path.Combine(dir, "..", "Resources", "DigitFont.png");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            bmp.Save(file, ImageFormat.Png);
        }
    }

    // White upside-down triangle shown over the hero's head: the game colors it (PlayerTuning > Marker Tint, blue by
    // default), so it can be any color.
    static void HeroMarker()
    {
        using (var c = new Canvas(64, 64, 3.5f))
        {
            c.Add(Paint.Poly(8, 12, 56, 12, 32, 54), Paint.Hex("FFFFFF"));
            c.Flush();
            c.Save(P("ui_hero_marker"));
        }
    }

    // Plump crescent banana centered on (cx, cy): thick in the middle, tapering to both tips.
    static GraphicsPath BananaPath(float cx, float cy, float s)
    {
        return Paint.Smooth(cx - 33 * s, cy - 17 * s, cx - 24 * s, cy + 4 * s, cx, cy + 17 * s, cx + 24 * s, cy + 9 * s,
            cx + 34 * s, cy - 12 * s, cx + 20 * s, cy - 8 * s, cx, cy - 4 * s, cx - 20 * s, cy - 10 * s);
    }

    static void Banana()
    {
        using (var c = new Canvas(64, 64, 2.5f))
        {
            const float s = 0.86f, cx = 31f, cy = 30f;
            // Stem at the right tip (behind the fruit)
            c.Limb(Paint.Hex("7A5A2A"), 5f, cx + 26 * s, cy - 10 * s, cx + 34 * s, cy - 18 * s);
            c.Add(BananaPath(cx, cy, s), Paint.Hex("FFD43A"));
            c.Flush();
            // Ridge line along the fruit, a softer shadow on the belly, dark tips
            c.Line(Color.FromArgb(110, 200, 140, 20), 2f, cx - 24 * s, cy - 4 * s, cx, cy + 6 * s, cx + 24 * s, cy);
            c.Fill(Paint.Ellipse(cx - 30 * s, cy - 15 * s, 3f, 3f), Paint.Hex("6B4A22"));
            c.Fill(Paint.Ellipse(cx + 35 * s, cy - 19 * s, 2.8f, 2.8f), Paint.Hex("5A3E1C"));
            // Glossy highlight on the upper side
            c.Shine(cx - 4 * s, cy - 1 * s, 10f, 2.6f, 150);
            c.Save(P("projectile_banana"));
        }
    }

    // ---------- Muzzle flash (cone pointing right, starts at the left edge) ----------
    static void MuzzleFlash(int f)
    {
        using (var c = new Canvas(128, 64, 0f))
        {
            var len = f == 0 ? 118f : 92f;
            var spread = f == 0 ? 26f : 18f;
            c.Fill(Paint.Smooth(4, 32, len * 0.55f, 32 - spread, len, 32, len * 0.55f, 32 + spread), Color.FromArgb(230, 255, 140, 30));
            c.Fill(Paint.Smooth(4, 32, len * 0.45f, 32 - spread * 0.55f, len * 0.8f, 32, len * 0.45f, 32 + spread * 0.55f), Color.FromArgb(255, 255, 220, 80));
            c.Fill(Paint.Ellipse(14, 32, 12, 10), Color.FromArgb(255, 255, 255, 220));
            // Side sparks
            c.Fill(Paint.Poly(30, 32, 46, 8 + f * 6, 40, 30), Color.FromArgb(220, 255, 180, 60));
            c.Fill(Paint.Poly(30, 32, 46, 56 - f * 6, 40, 34), Color.FromArgb(220, 255, 180, 60));
            c.Save(P("fx_muzzle_" + f));
        }
    }

    static void Cannonball()
    {
        using (var c = new Canvas(64, 64, 2.5f))
        {
            c.Add(Paint.Ellipse(32, 32, 22, 22), Paint.Hex("3A3F52"));
            c.Flush();
            c.Shine(25, 24, 7, 5, 170);
            c.Save(P("weapon_cannonball"));
        }
    }

    static void Anchor()
    {
        using (var c = new Canvas(96, 96, 3f))
        {
            var steel = Paint.Hex("9AA8BC");
            c.Limb(steel, 8, 48, 26, 48, 80);
            c.Limb(steel, 7, 30, 36, 66, 36);
            c.Limb(steel, 7, 20, 62, 30, 80, 48, 86, 66, 80, 76, 62);
            c.Add(Paint.Poly(14, 58, 26, 58, 20, 70), steel);
            c.Add(Paint.Poly(70, 58, 82, 58, 76, 70), steel);
            c.Add(Paint.Ellipse(48, 18, 9, 9), steel);
            c.Flush();
            using (var b = new SolidBrush(Paint.Ink)) c.G.FillEllipse(b, 45, 15, 6, 6);
            c.Save(P("weapon_anchor"));
        }
    }

    // ---------- Beach decorations ----------
    static void Palm()
    {
        using (var c = new Canvas(256, 256, 3.5f))
        {
            var trunk = Paint.Hex("B98552");
            for (var i = 0; i < 9; i++)
            {
                var t = i / 8f;
                var x = 128 + (float)Math.Sin(t * 1.6) * 30;
                var y = 240 - t * 150;
                c.Add(Paint.Ellipse(x, y, 13 - t * 3, 11), Paint.Lighter(trunk, i % 2 == 0 ? 0f : 0.12f));
            }
            c.Flush();
            var topX = 128 + (float)Math.Sin(1.6) * 30;
            const float topY = 90;
            var leaf = Paint.Hex("3DBE5A");
            float[][] leaves =
            {
                new[] { -95f, 20f }, new[] { -60f, -38f }, new[] { 5f, -55f }, new[] { 70f, -30f }, new[] { 100f, 25f }
            };
            foreach (var l in leaves)
            {
                var ex = topX + l[0];
                var ey = topY + l[1];
                var mx = (topX + ex) / 2;
                var my = (topY + ey) / 2 - 18;
                c.Add(Paint.Smooth(topX, topY, mx - 16, my - 18, ex, ey, mx + 12, my + 16), leaf);
            }
            c.Flush();
            c.Add(Paint.Ellipse(topX - 10, topY + 10, 9, 9), Paint.Hex("7A4A2A"));
            c.Add(Paint.Ellipse(topX + 8, topY + 12, 9, 9), Paint.Hex("7A4A2A"));
            c.Flush();
            c.Save(P("deco_palm"));
        }
    }

    static void Rock()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            c.Add(Paint.Smooth(18, 96, 26, 58, 52, 38, 88, 42, 110, 70, 108, 100, 64, 108), Paint.Hex("9CA3B0"));
            c.Flush();
            c.Shine(52, 54, 18, 8, 80);
            c.Save(P("deco_rock"));
        }
    }

    // ---------- Jungle (chapter 2 scenery): ground tile + props ----------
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

    // Seamless mossy forest floor: soft green blotches, mud patches, fallen leaves, grass blades.
    static void JungleGround()
    {
        const int size = 256;
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Paint.Hex("6E9442"));
            var rnd = new Random(7);
            for (var i = 0; i < 30; i++)
            {
                var x = (float)rnd.NextDouble() * size;
                var y = (float)rnd.NextDouble() * size;
                var r = 16 + (float)rnd.NextDouble() * 34;
                Color col;
                switch (rnd.Next(3))
                {
                    case 0: col = Color.FromArgb(24, 40, 80, 25); break;
                    case 1: col = Color.FromArgb(16, 170, 210, 110); break;
                    default: col = Color.FromArgb(20, 120, 85, 45); break;
                }
                Wrapped(g, col, x, y, r, r * 0.7f, size);
            }
            // Mud patches.
            for (var i = 0; i < 5; i++)
            {
                var x = (float)rnd.NextDouble() * size;
                var y = (float)rnd.NextDouble() * size;
                var r = 10 + (float)rnd.NextDouble() * 14;
                Wrapped(g, Color.FromArgb(45, 110, 78, 44), x, y, r, r * 0.6f, size);
            }
            // Fallen leaves: small rotated ellipses in greens, yellows and browns.
            Color[] leafColors =
            {
                Color.FromArgb(150, 70, 120, 40), Color.FromArgb(140, 150, 170, 60), Color.FromArgb(130, 160, 120, 50),
                Color.FromArgb(120, 120, 80, 40), Color.FromArgb(140, 95, 145, 55)
            };
            for (var i = 0; i < 90; i++)
            {
                var x = (float)rnd.NextDouble() * size;
                var y = (float)rnd.NextDouble() * size;
                var len = 3f + (float)rnd.NextDouble() * 4f;
                var angle = (float)rnd.NextDouble() * 180f;
                var col = leafColors[rnd.Next(leafColors.Length)];
                for (var ox = -1; ox <= 1; ox++)
                for (var oy = -1; oy <= 1; oy++)
                {
                    var st = g.Save();
                    g.TranslateTransform(x + ox * size, y + oy * size);
                    g.RotateTransform(angle);
                    using (var b = new SolidBrush(col)) g.FillEllipse(b, -len, -len * 0.4f, len * 2, len * 0.8f);
                    g.Restore(st);
                }
            }
            // Grass blades.
            for (var i = 0; i < 160; i++)
            {
                var x = (float)rnd.NextDouble() * size;
                var y = (float)rnd.NextDouble() * size;
                var h = 3f + (float)rnd.NextDouble() * 4f;
                var lean = ((float)rnd.NextDouble() - 0.5f) * 3f;
                var col = rnd.Next(2) == 0 ? Color.FromArgb(110, 150, 200, 90) : Color.FromArgb(100, 50, 85, 30);
                using (var pen = new Pen(col, 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    for (var ox = -1; ox <= 1; ox++)
                    for (var oy = -1; oy <= 1; oy++)
                        g.DrawLine(pen, x + ox * size, y + oy * size, x + lean + ox * size, y - h + oy * size);
            }
            // Speckles.
            for (var i = 0; i < 300; i++)
            {
                var x = (float)rnd.NextDouble() * size;
                var y = (float)rnd.NextDouble() * size;
                var r = 0.7f + (float)rnd.NextDouble() * 1.3f;
                var col = rnd.Next(3) == 0 ? Color.FromArgb(90, 200, 225, 140) : Color.FromArgb(80, 60, 80, 35);
                Wrapped(g, col, x, y, r, r, size);
            }
            var path = Path.Combine(dir, "Ground", "ground_jungle.png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bmp.Save(path, ImageFormat.Png);
        }
    }

    // Big tropical tree: twisted trunk with roots, layered round canopy, a hanging vine.
    static void JungleTree()
    {
        using (var c = new Canvas(256, 256, 3.5f))
        {
            var bark = Paint.Hex("7B5634");
            c.Add(Paint.Poly(104, 248, 86, 252, 108, 222, 112, 140, 144, 140, 148, 222, 170, 252, 152, 248, 128, 236), bark);
            c.Add(Paint.Poly(108, 236, 72, 250, 104, 222), bark);
            c.Add(Paint.Poly(148, 236, 186, 250, 152, 222), bark);
            c.Flush();
            c.Line(Paint.Darker(bark, 0.25f), 3f, 122, 230, 120, 190, 124, 150);
            c.Line(Paint.Darker(bark, 0.25f), 3f, 136, 228, 138, 186, 134, 150);

            var dark = Paint.Hex("2F7A35");
            var mid = Paint.Hex("3E9A3F");
            var light = Paint.Hex("5CBB4E");
            c.Add(Paint.Ellipse(80, 112, 52, 44), dark);
            c.Add(Paint.Ellipse(176, 112, 52, 44), dark);
            c.Add(Paint.Ellipse(128, 128, 60, 40), dark);
            c.Add(Paint.Ellipse(128, 72, 64, 52), mid);
            c.Add(Paint.Ellipse(86, 86, 40, 34), mid);
            c.Add(Paint.Ellipse(170, 86, 40, 34), mid);
            c.Flush();
            c.Fill(Paint.Ellipse(112, 52, 30, 20), light);
            c.Fill(Paint.Ellipse(76, 78, 18, 12), light);
            c.Fill(Paint.Ellipse(166, 74, 20, 13), light);
            c.Shine(110, 44, 16, 7, 70);
            // Hanging vine with leaves.
            c.Line(Paint.Hex("2E6B2A"), 3f, 70, 128, 66, 160, 72, 190);
            c.Fill(Paint.Ellipse(64, 158, 5, 3), light);
            c.Fill(Paint.Ellipse(74, 178, 5, 3), light);
            c.Save(P("deco_jungle_tree"));
        }
    }

    static void JungleFern()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var leaf = Paint.Hex("4FAE45");
            float[][] fronds =
            {
                new[] { 16f, 70f }, new[] { 30f, 34f }, new[] { 64f, 14f }, new[] { 98f, 34f }, new[] { 112f, 70f }
            };
            foreach (var f in fronds)
            {
                var mx = (64 + f[0]) / 2;
                var my = (118 + f[1]) / 2;
                c.Add(Paint.Smooth(64, 118, mx - 12, my - 6, f[0], f[1], mx + 12, my + 6), leaf);
            }
            c.Flush();
            foreach (var f in fronds) c.Line(Paint.Hex("2F7A30"), 2f, 64, 116, f[0], f[1]);
            c.Shine(60, 40, 8, 5, 70);
            c.Save(P("deco_jungle_fern"));
        }
    }

    static void JungleMushrooms()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var stem = Paint.Hex("F1E6CF");
            c.Add(Paint.RoundRect(38, 70, 16, 44, 6), stem);
            c.Add(Paint.RoundRect(74, 82, 13, 32, 5), stem);
            c.Add(Paint.RoundRect(96, 98, 9, 18, 4), stem);
            c.Flush();
            c.Add(Paint.Pie(46, 74, 30, 180, 180), Paint.Hex("E5483B"));
            c.Add(Paint.Pie(80, 86, 22, 180, 180), Paint.Hex("E5483B"));
            c.Add(Paint.Pie(100, 100, 14, 180, 180), Paint.Hex("A86BEA"));
            c.Flush();
            c.Fill(Paint.Ellipse(36, 60, 5, 4), Color.White);
            c.Fill(Paint.Ellipse(54, 56, 4, 3), Color.White);
            c.Fill(Paint.Ellipse(48, 68, 3, 3), Color.White);
            c.Fill(Paint.Ellipse(76, 74, 4, 3), Color.White);
            c.Fill(Paint.Ellipse(88, 78, 3, 2.5f), Color.White);
            c.Fill(Paint.Ellipse(100, 94, 3, 2), Paint.Hex("E9D4FF"));
            c.Shine(40, 56, 9, 4, 90);
            c.Save(P("deco_jungle_mushrooms"));
        }
    }

    static void JungleStump()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var bark = Paint.Hex("85603A");
            c.Add(Paint.Poly(28, 112, 34, 52, 94, 52, 100, 112, 112, 118, 16, 118), bark);
            c.Flush();
            c.Add(Paint.Ellipse(64, 52, 30, 11), Paint.Hex("D9B27A"));
            c.Flush();
            c.Fill(Paint.Ellipse(64, 52, 20, 7), Paint.Hex("C49A62"));
            c.Fill(Paint.Ellipse(64, 52, 9, 3), Paint.Hex("B08550"));
            c.Line(Paint.Darker(bark, 0.25f), 2.5f, 46, 66, 44, 108);
            c.Line(Paint.Darker(bark, 0.25f), 2.5f, 80, 64, 84, 108);
            // Moss.
            c.Fill(Paint.Smooth(30, 70, 40, 60, 54, 66, 48, 80, 34, 82), Paint.Hex("5DA845"));
            c.Fill(Paint.Smooth(76, 92, 92, 86, 100, 100, 86, 106), Paint.Hex("5DA845"));
            // Little sprout.
            c.Line(Paint.Hex("3E8A35"), 2.5f, 84, 48, 86, 34);
            c.Fill(Paint.Ellipse(80, 34, 6, 3.5f), Paint.Hex("6CC152"));
            c.Fill(Paint.Ellipse(92, 32, 6, 3.5f), Paint.Hex("6CC152"));
            c.Save(P("deco_jungle_stump"));
        }
    }

    static void JungleMossRock()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            c.Add(Paint.Smooth(18, 100, 24, 62, 50, 40, 90, 44, 112, 72, 108, 102, 64, 110), Paint.Hex("8F969E"));
            c.Flush();
            c.Fill(Paint.Smooth(26, 66, 48, 44, 88, 46, 108, 70, 84, 66, 62, 72, 40, 70), Paint.Hex("5FAA45"));
            c.Fill(Paint.Ellipse(70, 58, 10, 4), Paint.Hex("7EC75E"));
            c.Shine(46, 80, 12, 6, 60);
            c.Save(P("deco_jungle_mossrock"));
        }
    }

    // Carnivorous plant: open jaws with teeth on a stem.
    static void JungleFlytrap()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var green = Paint.Hex("5DB548");
            c.Add(Paint.Smooth(64, 118, 30, 104, 22, 92, 46, 100), green);
            c.Add(Paint.Smooth(64, 118, 98, 104, 106, 92, 82, 100), green);
            c.Flush();
            c.Limb(Paint.Hex("3F8E36"), 6, 64, 116, 60, 90, 66, 66);
            // Jaws.
            c.Add(Paint.Pie(66, 60, 30, 190, 160), green);
            c.Add(Paint.Pie(66, 54, 30, 10, 160), green);
            c.Flush();
            c.Fill(Paint.Pie(66, 60, 24, 192, 156), Paint.Hex("E0507A"));
            c.Fill(Paint.Pie(66, 54, 24, 12, 156), Paint.Hex("E0507A"));
            for (var i = 0; i < 5; i++)
            {
                var x = 46 + i * 10;
                c.Fill(Paint.Poly(x, 46, x + 4, 46, x + 2, 52), Color.White);
                c.Fill(Paint.Poly(x + 3, 68, x + 7, 68, x + 5, 62), Color.White);
            }
            c.Fill(Paint.Ellipse(58, 36, 3, 3), Paint.Hex("FFE15A"));
            c.Fill(Paint.Ellipse(76, 34, 3, 3), Paint.Hex("FFE15A"));
            c.Save(P("deco_jungle_flytrap"));
        }
    }

    // Spider web lying on the ground (flat prop).
    static void JungleWeb()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var thread = Color.FromArgb(200, 245, 245, 255);
            const float cx = 64, cy = 64;
            for (var k = 0; k < 8; k++)
            {
                var a = k * Math.PI / 4 + 0.2;
                c.Line(thread, 1.6f, cx, cy, cx + (float)Math.Cos(a) * 58, cy + (float)Math.Sin(a) * 50);
            }
            for (var ring = 1; ring <= 4; ring++)
            {
                var r = ring * 13f;
                var pts = new List<float>();
                for (var k = 0; k <= 8; k++)
                {
                    var a = k * Math.PI / 4 + 0.2;
                    pts.Add(cx + (float)Math.Cos(a) * r);
                    pts.Add(cy + (float)Math.Sin(a) * r * 0.86f);
                }
                using (var pen = new Pen(thread, 1.3f))
                    for (var k = 0; k < 8; k++)
                        c.G.DrawBezier(pen, pts[k * 2], pts[k * 2 + 1],
                            (pts[k * 2] + cx) / 2 * 0.15f + pts[k * 2] * 0.85f, (pts[k * 2 + 1] + cy) / 2 * 0.15f + pts[k * 2 + 1] * 0.85f,
                            (pts[k * 2 + 2] + cx) / 2 * 0.15f + pts[k * 2 + 2] * 0.85f, (pts[k * 2 + 3] + cy) / 2 * 0.15f + pts[k * 2 + 3] * 0.85f,
                            pts[k * 2 + 2], pts[k * 2 + 3]);
            }
            c.Fill(Paint.Ellipse(86, 48, 2.5f, 2.5f), Color.FromArgb(220, 200, 230, 255)); // dew drop
            c.Save(P("deco_jungle_web"));
        }
    }

    // A small pile of fallen leaves (flat prop).
    static void JungleLeaves()
    {
        using (var c = new Canvas(128, 128, 2.5f))
        {
            Color[] colors = { Paint.Hex("C9902E"), Paint.Hex("9EB443"), Paint.Hex("B5622E"), Paint.Hex("6FA83F"), Paint.Hex("D9B13C") };
            var rnd = new Random(3);
            for (var i = 0; i < 9; i++)
            {
                var x = 28 + (float)rnd.NextDouble() * 72;
                var y = 44 + (float)rnd.NextDouble() * 44;
                var a = (float)rnd.NextDouble() * 180f;
                var st = c.G.Save();
                c.G.TranslateTransform(x, y);
                c.G.RotateTransform(a);
                c.Add(Paint.Smooth(-16, 0, 0, -7, 16, 0, 0, 7), colors[i % colors.Length]);
                c.Flush();
                c.Line(Paint.Darker(colors[i % colors.Length], 0.3f), 1.5f, -14, 0, 14, 0);
                c.G.Restore(st);
            }
            c.Save(P("deco_jungle_leaves"));
        }
    }

    // A patch of small tropical flowers (flat prop).
    static void JungleFlowers()
    {
        using (var c = new Canvas(128, 128, 2.5f))
        {
            var rnd = new Random(11);
            Color[] petals = { Paint.Hex("FF6FA8"), Paint.Hex("FFB23F"), Paint.Hex("B57BFF"), Paint.Hex("FF6FA8") };
            for (var i = 0; i < 6; i++)
            {
                var x = 26 + (float)rnd.NextDouble() * 76;
                var y = 40 + (float)rnd.NextDouble() * 50;
                c.Add(Paint.Smooth(x - 10, y + 6, x, y + 2, x + 10, y + 6, x, y + 9), Paint.Hex("4FA445"));
                c.Flush();
                for (var k = 0; k < 5; k++)
                {
                    var a = k * Math.PI * 2 / 5;
                    c.Add(Paint.Ellipse(x + (float)Math.Cos(a) * 5, y + (float)Math.Sin(a) * 4, 4.5f, 4f), petals[i % petals.Length]);
                }
                c.Flush();
                c.Fill(Paint.Ellipse(x, y, 2.5f, 2.5f), Paint.Hex("FFE680"));
            }
            c.Save(P("deco_jungle_flowers"));
        }
    }

    // ---------- Seamless sand tile ----------
    static void Sand()
    {
        const int size = 256;
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Paint.Hex("F6DDA4"));
            var rnd = new Random(42);
            // Soft blotches and speckles, drawn 3x3 times with wrap-around so the tile repeats seamlessly.
            for (var i = 0; i < 26; i++)
            {
                var x = (float)rnd.NextDouble() * size;
                var y = (float)rnd.NextDouble() * size;
                var r = 18 + (float)rnd.NextDouble() * 30;
                var col = rnd.Next(2) == 0 ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(22, 190, 140, 70);
                Wrapped(g, col, x, y, r, r * 0.7f, size);
            }
            for (var i = 0; i < 420; i++)
            {
                var x = (float)rnd.NextDouble() * size;
                var y = (float)rnd.NextDouble() * size;
                var r = 0.8f + (float)rnd.NextDouble() * 1.6f;
                var col = rnd.Next(3) == 0 ? Color.FromArgb(120, 255, 250, 235) : Color.FromArgb(90, 196, 150, 90);
                Wrapped(g, col, x, y, r, r, size);
            }
            var path = Path.Combine(dir, "Ground", "ground_sand.png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bmp.Save(path, ImageFormat.Png);
        }
    }

    static void Wrapped(Graphics g, Color col, float x, float y, float rx, float ry, int size)
    {
        using (var b = new SolidBrush(col))
            for (var ox = -1; ox <= 1; ox++)
            for (var oy = -1; oy <= 1; oy++)
                g.FillEllipse(b, x + ox * size - rx, y + oy * size - ry, rx * 2, ry * 2);
    }

    // ---------- Loading screen background (Assets/Resources/Loading/loading_bg.png) ----------
    // 1440x2560 (9:16), shown with "cover" scaling: a 9:20 phone sees the middle 1152 px of the width, a 3:4 iPad the
    // middle 1920 px of the height, so everything important sits in the safe centre 1152x1920 (x 144..1296,
    // y 320..2240). The edges only carry scenery that may be cut. The bottom is darker for the progress bar.
    public static void RunLoading(string outputDir)
    {
        dir = outputDir;
        LoadingBackground();
    }

    const int LoadW = 1440, LoadH = 2560;

    // Runs a sprite drawing (which saves one or more canvases) at `scale` and returns its first picture.
    static Bitmap Capture(float scale, Action draw)
    {
        Canvas.Scale = scale;
        Canvas.Captured = new List<Bitmap>();
        try
        {
            draw();
            for (var i = 1; i < Canvas.Captured.Count; i++) Canvas.Captured[i].Dispose();
            return Canvas.Captured[0];
        }
        finally
        {
            Canvas.Scale = 1f;
            Canvas.Captured = null;
        }
    }

    // Draws `bmp` centred on x with its row `footFrac` (0 top .. 1 bottom) on y.
    static void Place(Graphics g, Bitmap bmp, float x, float y, float footFrac, bool flip)
    {
        if (flip) bmp.RotateFlip(RotateFlipType.RotateNoneFlipX);
        g.DrawImage(bmp, x - bmp.Width / 2f, y - bmp.Height * footFrac, bmp.Width, bmp.Height);
        bmp.Dispose();
    }

    static void GroundShadow(Graphics g, float x, float y, float rx, float ry)
    {
        using (var path = Paint.Ellipse(x, y, rx, ry))
        using (var brush = new PathGradientBrush(path))
        {
            brush.CenterColor = Color.FromArgb(90, 120, 80, 30);
            brush.SurroundColors = new[] { Color.FromArgb(0, 120, 80, 30) };
            g.FillPath(brush, path);
        }
    }

    static void Cloud(Canvas c, float x, float y, float s)
    {
        c.Add(Paint.Ellipse(x - 70 * s, y + 10 * s, 60 * s, 42 * s), Color.White);
        c.Add(Paint.Ellipse(x, y - 18 * s, 78 * s, 62 * s), Color.White);
        c.Add(Paint.Ellipse(x + 78 * s, y + 8 * s, 58 * s, 44 * s), Color.White);
        c.Add(Paint.RoundRect(x - 120 * s, y + 4 * s, 250 * s, 50 * s, 25 * s), Color.White);
        c.Flush();
        c.Shine(x - 20 * s, y - 40 * s, 40 * s, 16 * s, 120);
    }

    static void LoadingBackground()
    {
        const float horizon = 1260f, shore = 1610f;
        using (var c = new Canvas(LoadW, LoadH, 5f))
        {
            var g = c.G;
            var rnd = new Random(7);

            // Sky: deep blue at the top to a warm glow at the horizon.
            using (var sky = new LinearGradientBrush(new RectangleF(0, -1, LoadW, horizon + 2), Color.Black, Color.Black, 90f))
            {
                var blend = new ColorBlend();
                blend.Colors = new[] { Paint.Hex("2A5FC9"), Paint.Hex("4FA6EC"), Paint.Hex("9EDDF7"), Paint.Hex("FFE6B0") };
                blend.Positions = new[] { 0f, 0.42f, 0.78f, 1f };
                sky.InterpolationColors = blend;
                g.FillRectangle(sky, 0, 0, LoadW, horizon + 1);
            }

            // Soft sun rays from behind the heroes.
            const float rayX = LoadW / 2f, rayY = 1180f;
            using (var ray = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
                for (var i = 0; i < 18; i++)
                {
                    var a = i * 20f;
                    using (var p = Paint.Pie(rayX, rayY, 2200, a, 9f)) g.FillPath(ray, p);
                }

            // Sun with a glow.
            const float sunX = 1040f, sunY = 640f;
            for (var i = 5; i >= 1; i--)
                using (var b = new SolidBrush(Color.FromArgb(22, 255, 240, 180)))
                    g.FillEllipse(b, sunX - 120 - i * 40, sunY - 120 - i * 40, 240 + i * 80, 240 + i * 80);
            c.Add(Paint.Ellipse(sunX, sunY, 120, 120), Paint.Hex("FFE066"));
            c.Flush();
            c.Shine(sunX - 40, sunY - 45, 38, 22, 150);

            // Clouds (some reach past the edges: fine to crop).
            Cloud(c, 260, 420, 1.25f);
            Cloud(c, 1240, 300, 0.95f);
            Cloud(c, 620, 830, 0.7f);
            Cloud(c, 1330, 980, 0.8f);
            Cloud(c, 90, 1040, 0.75f);

            // Distant islands on the horizon.
            using (var far = new SolidBrush(Paint.Hex("6BBFA8")))
            {
                using (var p = Paint.Ellipse(250, horizon + 30, 330, 110)) g.FillPath(far, p);
                using (var p = Paint.Ellipse(1220, horizon + 40, 300, 90)) g.FillPath(far, p);
            }
            using (var nearIsle = new SolidBrush(Paint.Hex("4FA88E")))
                using (var p = Paint.Ellipse(1110, horizon + 40, 170, 70)) g.FillPath(nearIsle, p);

            // Sea.
            using (var sea = new LinearGradientBrush(new RectangleF(0, horizon - 1, LoadW, shore - horizon + 2),
                Paint.Hex("3CC6E0"), Paint.Hex("1B8CC4"), 90f))
                g.FillRectangle(sea, 0, horizon, LoadW, shore - horizon + 40);
            using (var glare = new SolidBrush(Color.FromArgb(70, 255, 245, 200)))
                for (var i = 0; i < 14; i++)
                {
                    var y = horizon + 18 + i * 22;
                    var w = 260 - i * 12;
                    g.FillEllipse(glare, sunX - w / 2f + (float)rnd.NextDouble() * 40 - 20, y, w, 7);
                }
            for (var i = 0; i < 26; i++)
            {
                var x = (float)rnd.NextDouble() * LoadW;
                var y = horizon + 40 + (float)rnd.NextDouble() * (shore - horizon - 90);
                var w = 40 + (float)rnd.NextDouble() * 60;
                c.Line(Color.FromArgb(110, 255, 255, 255), 5f, x - w, y, x - w / 2, y - 8, x, y);
            }

            // Beach.
            using (var sand = new LinearGradientBrush(new RectangleF(0, shore - 1, LoadW, LoadH - shore + 2),
                Paint.Hex("F8E2AC"), Paint.Hex("E6BE78"), 90f))
                g.FillRectangle(sand, 0, shore, LoadW, LoadH - shore);
            for (var i = 0; i < 60; i++)
            {
                var x = (float)rnd.NextDouble() * LoadW;
                var y = shore + 30 + (float)rnd.NextDouble() * (LoadH - shore);
                var r = 30 + (float)rnd.NextDouble() * 70;
                using (var b = new SolidBrush(rnd.Next(2) == 0 ? Color.FromArgb(30, 255, 255, 255) : Color.FromArgb(24, 190, 140, 70)))
                    g.FillEllipse(b, x - r, y - r * 0.4f, r * 2, r * 0.8f);
            }
            for (var i = 0; i < 900; i++)
            {
                var x = (float)rnd.NextDouble() * LoadW;
                var y = shore + (float)rnd.NextDouble() * (LoadH - shore);
                var r = 1.5f + (float)rnd.NextDouble() * 3f;
                using (var b = new SolidBrush(rnd.Next(3) == 0 ? Color.FromArgb(130, 255, 250, 235) : Color.FromArgb(90, 196, 150, 90)))
                    g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
            }

            // Foam where the waves meet the sand.
            var foam = new List<float>();
            for (var x = -40; x <= LoadW + 40; x += 80)
            {
                foam.Add(x);
                foam.Add(shore + (x / 80 % 2 == 0 ? -10 : 12));
            }
            c.Line(Color.FromArgb(235, 255, 255, 255), 26f, foam.ToArray());
            for (var i = 1; i < foam.Count; i += 2) foam[i] += 46;
            c.Line(Color.FromArgb(90, 255, 255, 255), 12f, foam.ToArray());

            // Palms at both edges (may be cropped on tall phones), rocks at their feet.
            Place(g, Capture(4.2f, Palm), 160, 1800, 0.94f, true); // flipped: the leaf the sprite canvas cuts goes off-screen
            Place(g, Capture(3.6f, Palm), 1290, 1740, 0.94f, false);
            Place(g, Capture(3f, Rock), 250, 1820, 0.84f, false);
            Place(g, Capture(2.2f, Rock), 1220, 1760, 0.84f, true);

            // Crabs scuttling in from the sides.
            GroundShadow(g, 190, 1995, 90, 22);
            Place(g, Capture(1.8f, () => Crab("crab", 0, 128, Paint.Hex("FF6B4A"), false)), 190, 2000, 0.9f, false);
            GroundShadow(g, 1260, 2025, 80, 20);
            Place(g, Capture(1.6f, () => Crab("crab", 1, 128, Paint.Hex("FF6B4A"), false)), 1260, 2030, 0.9f, true);

            // The hero with two pals: the middle of the picture, inside the safe area.
            GroundShadow(g, 405, 1805, 140, 32);
            Place(g, Capture(4.2f, () => Monkey(0)), 405, 1810, 0.92f, false);
            GroundShadow(g, 1045, 1805, 140, 32);
            Place(g, Capture(4.2f, () => Otter(0)), 1045, 1810, 0.92f, true);
            GroundShadow(g, 720, 1875, 195, 40);
            Place(g, Capture(5.8f, () => PlayerIdle(0)), 720, 1885, 0.9f, false);

            // Sparkles in the sky.
            for (var i = 0; i < 22; i++)
            {
                var x = (float)rnd.NextDouble() * LoadW;
                var y = 80 + (float)rnd.NextDouble() * 1000;
                var r = 6 + (float)rnd.NextDouble() * 10;
                using (var p = Paint.Star(x, y, r, r * 0.35f, 4, -90))
                    c.Fill(p, Color.FromArgb(170, 255, 255, 240));
            }

            // Darker bottom so the progress bar and tips read well.
            using (var shade = new LinearGradientBrush(new RectangleF(0, 1900, LoadW, 340 + 1),
                Color.FromArgb(0, 20, 30, 50), Color.FromArgb(150, 20, 30, 50), 90f))
            {
                g.FillRectangle(shade, 0, 1901, LoadW, 339);
                using (var deep = new SolidBrush(Color.FromArgb(150, 20, 30, 50))) g.FillRectangle(deep, 0, 2240, LoadW, LoadH - 2240);
            }

            var path = Path.Combine(dir, "..", "Resources", "Loading", "loading_bg.png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            c.Bitmap.Save(path, ImageFormat.Png);
        }
    }
}
