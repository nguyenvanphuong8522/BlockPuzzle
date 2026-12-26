// The drawing core of the art generator (see ArtGen.cs): colors, path helpers and the Canvas every sprite is drawn on.
// Every part added to a Canvas is inflated like a balloon (a small Poisson solve gives its height and normals) and lit
// per pixel: warm key light from the top left, hue-shifted shadows, a cool rim light and a glossy highlight. Parts also
// drop a soft contact shadow on what is below them. So a drawing function only says shapes and colors.
// With Canvas.Flat (characters, weapons, items, props) the same shapes get a flat cartoon look instead: see that field.
// Written for the C# 5 compiler that ships with Windows (csc.exe), so no newer syntax here.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

static class Paint
{
    public static readonly Color Ink = Color.FromArgb(255, 38, 20, 48);

    public static Color Lighter(Color c, float k)
    {
        return Color.FromArgb(c.A, (int)(c.R + (255 - c.R) * k), (int)(c.G + (255 - c.G) * k), (int)(c.B + (255 - c.B) * k));
    }

    public static Color Darker(Color c, float k)
    {
        return Color.FromArgb(c.A, (int)(c.R * (1 - k)), (int)(c.G * (1 - k)), (int)(c.B * (1 - k)));
    }

    public static Color Mix(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    public static Color Alpha(Color c, int a)
    {
        return Color.FromArgb(a, c.R, c.G, c.B);
    }

    public static Color Hex(string hex)
    {
        return ColorTranslator.FromHtml("#" + hex);
    }

    public static Color Hsv(float h, float s, float v, int a)
    {
        h = ((h % 360f) + 360f) % 360f;
        s = Math.Max(0f, Math.Min(1f, s));
        v = Math.Max(0f, Math.Min(1f, v));
        var c = v * s;
        var x = c * (1 - Math.Abs(h / 60f % 2 - 1));
        var m = v - c;
        float r = 0, g = 0, b = 0;
        if (h < 60) { r = c; g = x; }
        else if (h < 120) { r = x; g = c; }
        else if (h < 180) { g = c; b = x; }
        else if (h < 240) { g = x; b = c; }
        else if (h < 300) { r = x; b = c; }
        else { r = c; b = x; }
        return Color.FromArgb(a, (int)((r + m) * 255 + 0.5f), (int)((g + m) * 255 + 0.5f), (int)((b + m) * 255 + 0.5f));
    }

    // Painter's shadow / light of a color: the hue slides away from yellow in the shadow and towards it in the light, and
    // shadows get richer instead of just blacker. Grays and whites take a lavender shadow.
    public static Color Shadow(Color c, float amount)
    {
        float h = c.GetHue(), max = Math.Max(c.R, Math.Max(c.G, c.B)) / 255f, min = Math.Min(c.R, Math.Min(c.G, c.B)) / 255f;
        var s = max <= 0 ? 0 : (max - min) / max;
        if (s < 0.14f)
        {
            var v = max * (1 - 0.36f * amount);
            return Hsv(s < 0.03f ? 252f : h * 0.4f + 252f * 0.6f, 0.05f + 0.17f * amount, v + 0.02f, c.A);
        }
        var shift = h >= 60 && h <= 250 ? 20f : -17f;
        if (h > 250 && h < 330) shift = -10f;
        // Skin, sand and fur: a warm rosy shadow, never a muddy brown.
        if (h > 12 && h < 48 && s < 0.55f && max > 0.75f) return Hsv(h - 14f * amount, s + 0.20f * amount, max * (1 - 0.17f * amount), c.A);
        return Hsv(h + shift * amount, s + (1 - s) * 0.30f * amount, max * (1 - 0.32f * amount), c.A);
    }

    public static Color Light(Color c, float amount)
    {
        float h = c.GetHue(), max = Math.Max(c.R, Math.Max(c.G, c.B)) / 255f, min = Math.Min(c.R, Math.Min(c.G, c.B)) / 255f;
        var s = max <= 0 ? 0 : (max - min) / max;
        if (s < 0.08f) return Hsv(45f, 0.02f, max + (1 - max) * 0.6f * amount, c.A);
        var shift = h > 60 && h < 240 ? -13f : 11f;
        if (h >= 240 && h < 330) shift = 9f;
        return Hsv(h + shift * amount, s * (1 - 0.36f * amount), max + (1 - max) * 0.8f * amount, c.A);
    }

    // Characters are cut from flat facets: large round parts (heads, shells) come out as chiselled polygons, curves as
    // straighter edges, boxes with tight corners, feet as boots. Never as rounded squares: that looks like toy bricks.
    // Set per job; a drawing can switch it off for something that must stay round.
    [ThreadStatic] public static bool Boxy;

    // UI, icons and items: corners are cut straight instead of rounded, curves become facets, no white shine spots.
    // Coins, clocks and medals stay true circles (Ellipse); a round body that should be faceted uses Facet.
    [ThreadStatic] public static bool Cut;

    // Box with its four corners cut off, `r` = the radius a rounded box would have.
    public static GraphicsPath Chamfer(float x, float y, float w, float h, float r)
    {
        var k = Math.Min(r, Math.Min(w, h) / 2f) * 0.5f;
        return Poly(x + k, y, x + w - k, y, x + w, y + k, x + w, y + h - k, x + w - k, y + h, x + k, y + h, x, y + h - k, x, y + k);
    }

    // Round body cut into straight facets: flat top and bottom, upright sides.
    public static GraphicsPath Facet(float cx, float cy, float rx, float ry, int sides)
    {
        var pts = new PointF[sides];
        for (var i = 0; i < sides; i++)
        {
            var a = (i + 0.5) * 2 * Math.PI / sides + Math.PI / 2;
            pts[i] = new PointF(cx + (float)Math.Cos(a) * rx * 1.04f, cy + (float)Math.Sin(a) * ry * 1.04f);
        }
        var p = new GraphicsPath();
        p.AddPolygon(pts);
        return p;
    }

    public static GraphicsPath Ellipse(float cx, float cy, float rx, float ry)
    {
        var p = new GraphicsPath();
        if (Boxy && cy > 108f && cy < 124f && rx >= 8f && rx <= 14f && ry <= 8f) return RoundRect(cx - rx * 0.86f, cy - ry, rx * 1.72f, ry * 2f, 3f);
        if (Boxy && rx >= 12f && ry >= 9f)
        {
            var pts = new PointF[10];   // flat top and bottom, upright sides
            for (var i = 0; i < pts.Length; i++)
            {
                var a = (18 + i * 36) * Math.PI / 180;
                pts[i] = new PointF(cx + (float)Math.Cos(a) * rx * 1.05f, cy + (float)Math.Sin(a) * ry * 1.05f);
            }
            p.AddClosedCurve(pts, 0.26f);
            return p;
        }
        p.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
        return p;
    }

    // Always a true ellipse, also on blocky characters: eyes, spots, balls.
    public static GraphicsPath Round(float cx, float cy, float rx, float ry)
    {
        var p = new GraphicsPath();
        p.AddEllipse(cx - rx, cy - ry, rx * 2, ry * 2);
        return p;
    }

    public static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
    {
        if (Cut) return Chamfer(x, y, w, h, r);
        var p = new GraphicsPath();
        r = Math.Min(r, Math.Min(w, h) / 2f);
        if (Boxy && r > 4f) r = 4f + (r - 4f) * 0.35f;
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
        var p = new GraphicsPath();
        p.AddPolygon(Points(xy));
        return p;
    }

    public static GraphicsPath Smooth(params float[] xy)
    {
        var p = new GraphicsPath();
        p.AddClosedCurve(Points(xy), Cut ? 0.06f : Boxy ? 0.22f : 0.5f);
        return p;
    }

    public static PointF[] Points(float[] xy)
    {
        var pts = new PointF[xy.Length / 2];
        for (var i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
        return pts;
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

    // Lock of hair / flame / leaf: a curved spike from a base (x0,y0)-(x1,y1) to a tip, bulging by `bend` to one side.
    public static GraphicsPath Spike(float x0, float y0, float x1, float y1, float tx, float ty, float bend)
    {
        float mx = (x0 + x1) / 2, my = (y0 + y1) / 2, dx = tx - mx, dy = ty - my;
        float px = -dy * bend, py = dx * bend;
        var p = new GraphicsPath();
        p.AddBezier(x0, y0, x0 + dx * 0.35f + px, y0 + dy * 0.35f + py, x0 + dx * 0.7f + px, y0 + dy * 0.7f + py, tx, ty);
        p.AddBezier(tx, ty, x1 + dx * 0.6f + px * 0.6f, y1 + dy * 0.6f + py * 0.6f, x1 + dx * 0.3f + px * 0.5f, y1 + dy * 0.3f + py * 0.5f, x1, y1);
        p.CloseFigure();
        return p;
    }
}

// How a part reacts to light.
sealed class Matter
{
    public float Gloss, Rim, Relief;
    public static readonly Matter Soft = new Matter { Gloss = 0.40f, Rim = 0.50f, Relief = 1f };     // toy vinyl (default)
    public static readonly Matter Cloth = new Matter { Gloss = 0.10f, Rim = 0.42f, Relief = 0.9f };
    public static readonly Matter Shiny = new Matter { Gloss = 0.95f, Rim = 0.75f, Relief = 1.1f };  // metal, glass, shell
    public static readonly Matter Matte = new Matter { Gloss = 0f, Rim = 0.25f, Relief = 0.7f };
}

// One sprite canvas. Parts are collected into groups; Flush() draws the dark outline of the whole group first and the lit
// fills on top, so overlapping parts share one clean outer outline.
sealed class Canvas : IDisposable
{
    sealed class Part
    {
        public GraphicsPath Path;
        public float Stroke;      // > 0: the path is a line this wide (limbs)
        public Color Color;
        public bool Shade;
        public Matter Matter;
    }

    public readonly Bitmap Bitmap;
    public readonly Graphics G;
    readonly float outline;
    readonly int logicalW, logicalH;
    readonly float k;              // working pixels per logical unit
    readonly List<Part> parts = new List<Part>();

    // This drawing already uses the muted palette: Save() does not grade its colors. Reset before every job.
    [ThreadStatic] public static bool OwnColors;

    // Set by ArtGen.Capture: canvases are drawn this many times bigger (vector, so still sharp) and Save() hands the
    // bitmap to `Captured` instead of writing a file. Used to reuse the sprite drawings in big pictures (loading screen).
    [ThreadStatic] static float scale;
    public static float Scale { get { return scale <= 0f ? 1f : scale; } set { scale = value; } }
    [ThreadStatic] public static List<Bitmap> Captured;
    // Iris color for the eyes of the sprite being drawn; set per job in ArtGen.Run, or by the drawing itself.
    [ThreadStatic] public static Color Iris;
    [ThreadStatic] public static Color Sclera;
    [ThreadStatic] public static float EyeScale;
    // Color saturation of the finished sprite; 0 = unchanged (1). Set per job like the eyes.
    [ThreadStatic] public static float Vibrance;
    // Flat cartoon look (hero, companions, enemies, bosses, their weapons): one color and one hard-edged shade per part, an
    // even near-black outline, plain eyes; no gloss, rim light, soft shadow or gradient. Off = the inflated, glossy look
    // (items, effects, props, UI). Set per job in ArtGen.AddJobs.
    [ThreadStatic] public static bool Flat;
    static readonly Color FlatInk = Color.FromArgb(255, 26, 16, 32);

    // Edge roundness in logical units: 0 = fully inflated; a small value = flat face with rounded edges (buttons, boxes).
    public float Bevel;
    public Matter Matter = global::Matter.Soft;
    public float ShadowStrength = 0.42f;

    const float FlatEdge = 0.02f;   // flat look: where the shade starts (higher = more shade)
    const float LightX = -0.46f, LightY = -0.66f, LightZ = 0.595f;

    public Canvas(int w, int h, float outlineWidth)
    {
        logicalW = w;
        logicalH = h;
        k = Captured != null ? Scale : Math.Max(w, h) <= 300 ? 4f : Math.Max(w, h) <= 1000 ? 2f : 1f;
        Bitmap = new Bitmap((int)Math.Ceiling(w * k), (int)Math.Ceiling(h * k), PixelFormat.Format32bppArgb);
        G = Graphics.FromImage(Bitmap);
        if (k != 1f) G.ScaleTransform(k, k);
        G.SmoothingMode = SmoothingMode.AntiAlias;
        G.PixelOffsetMode = PixelOffsetMode.HighQuality;
        G.CompositingQuality = CompositingQuality.HighQuality;
        G.InterpolationMode = InterpolationMode.HighQualityBicubic;
        G.Clear(Color.Transparent);
        // Outline of the flat look = 2.3 to 2.9 % of the sprite's size. Big bosses need a bolder line to get there.
        var bolder = Flat && outline > 0f && Math.Max(w, h) > 128 && Math.Max(w, h) <= 512;   // not panels and big scenes: they must fill the picture
        outline = bolder ? outlineWidth * 1.3f : outlineWidth;
        if (bolder && Captured == null) Fit(0.965f, w * 0.5f, h * 0.5f);   // room for it
    }

    public void Add(GraphicsPath path, Color color)
    {
        parts.Add(new Part { Path = path, Color = color, Shade = true, Matter = Matter });
    }

    public void Add(GraphicsPath path, Color color, Matter m)
    {
        parts.Add(new Part { Path = path, Color = color, Shade = true, Matter = m });
    }

    public void AddFlat(GraphicsPath path, Color color)
    {
        parts.Add(new Part { Path = path, Color = color, Shade = false, Matter = Matter });
    }

    // Lit thick stroke that belongs to the current group.
    public void AddLimb(Color color, float width, params float[] xy)
    {
        parts.Add(new Part { Path = Curve(xy), Stroke = width, Color = color, Shade = true, Matter = Matter });
    }

    static GraphicsPath Curve(float[] xy)
    {
        var pts = Paint.Points(xy);
        var p = new GraphicsPath();
        if (pts.Length == 2) p.AddLine(pts[0], pts[1]);
        else p.AddCurve(pts, 0.5f);
        return p;
    }

    static Color OutlineOf(Color c)
    {
        if (Flat) return FlatInk;
        return Paint.Alpha(Paint.Mix(Paint.Ink, Paint.Shadow(Paint.Shadow(c, 1f), 1.2f), 0.30f), 255);
    }

    // Same as Flush with the outline scaled down: teeth and other small bits.
    public void FlushThin(float width)
    {
        outlineScale = width;
        Flush();
        outlineScale = 1f;
    }
    float outlineScale = 1f;

    // Shrinks everything drawn next towards the point (cx, cy): room at the edges for tall ears, hats, wide arms.
    public void Fit(float s, float cx, float cy)
    {
        G.TranslateTransform(cx * (1 - s), cy * (1 - s));
        G.ScaleTransform(s, s);
    }

    // Older proportions for the companions: Body() = a longer body and legs, Head() = a smaller head on top of it,
    // Whole() = back to normal (hands and what they hold: the game puts the weapons there).
    Matrix whole;
    public void Body()
    {
        if (whole == null) whole = G.Transform;
        G.Transform = whole;
        G.TranslateTransform(0f, 120f * (1f - 1.2f));
        G.ScaleTransform(1f, 1.2f);
    }

    public void Head(float cx, float neck)
    {
        G.Transform = whole;
        G.TranslateTransform(cx * 0.16f, neck * 0.16f - (120f - neck) * 0.2f);
        G.ScaleTransform(0.84f, 0.84f);
    }

    public void Whole()
    {
        G.Transform = whole;
    }

    public void Flush()
    {
        if (outline > 0f)
            foreach (var part in parts)
                using (var pen = new Pen(OutlineOf(part.Color), outline * outlineScale * 2 + part.Stroke) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    G.DrawPath(pen, part.Path);
        foreach (var part in parts)
        {
            if (part.Shade) DrawLit(part, true);
            else using (var brush = new SolidBrush(part.Color)) G.FillPath(brush, part.Path);
        }
        parts.Clear();
    }

    // ---------- lighting ----------

    // Grid cells across the longest side of a part for the inflation solve.
    const int Grid = 112;

    void DrawLit(Part part, bool castShadow)
    {
        Rectangle box;
        float[] mask;
        using (var world = G.Transform)
        using (var flat = (GraphicsPath)part.Path.Clone())
        {
            flat.Transform(world);
            var b = flat.GetBounds();
            var e = world.Elements;
            var s = (float)Math.Sqrt(Math.Abs(e[0] * e[3] - e[1] * e[2]));
            var grow = part.Stroke * s * 0.5f + 2;
            box = Rectangle.FromLTRB((int)Math.Floor(b.Left - grow), (int)Math.Floor(b.Top - grow), (int)Math.Ceiling(b.Right + grow), (int)Math.Ceiling(b.Bottom + grow));
            if (box.Width < 3 || box.Height < 3 || box.Width > 6000 || box.Height > 6000) return;
            mask = Rasterize(part, box, world);
        }
        int w = box.Width, h = box.Height;

        // Low resolution copy of the mask, then the height field u: lap(u) - u / bevel^2 = -1 inside, 0 outside.
        var cell = Math.Max(1f, Math.Max(w, h) / (float)Grid);
        int gw = (int)Math.Ceiling(w / cell) + 2, gh = (int)Math.Ceiling(h / cell) + 2;
        var inside = new float[gw * gh];
        var count = new float[gw * gh];
        for (var y = 0; y < h; y++)
        {
            var gy = (int)(y / cell) + 1;
            for (var x = 0; x < w; x++)
            {
                var i = gy * gw + (int)(x / cell) + 1;
                inside[i] += mask[y * w + x];
                count[i] += 1f;
            }
        }
        for (var i = 0; i < inside.Length; i++) inside[i] = count[i] > 0 ? inside[i] / count[i] : 0;
        var u = new float[gw * gh];
        var bevel = Bevel * k / cell;
        var decay = bevel > 0f ? 1f / (bevel * bevel) : 0f;
        const float omega = 1.88f;
        for (var it = 0; it < 130; it++)
            for (var y = 1; y < gh - 1; y++)
                for (var x = 1 + ((y + it) & 1); x < gw - 1; x += 1)
                {
                    var i = y * gw + x;
                    if (inside[i] < 0.02f) continue;
                    var target = (u[i - 1] + u[i + 1] + u[i - gw] + u[i + gw] + 1f) / (4f + decay) * Math.Min(1f, inside[i] * 1.5f);
                    u[i] += (target - u[i]) * omega;
                    if (u[i] < 0f) u[i] = 0f;
                }

        G.Flush(FlushIntention.Sync);
        var full = new Rectangle(0, 0, Bitmap.Width, Bitmap.Height);
        if (castShadow && ShadowStrength > 0f && !Flat) ContactShadow(mask, box, full);

        var clip = Rectangle.Intersect(box, full);
        if (clip.Width <= 0 || clip.Height <= 0) return;
        if (normals == null) normals = new float[Bitmap.Width * Bitmap.Height * 3];
        var tones = new Tones(part.Color, part.Matter);
        var relief = 2.7f * part.Matter.Relief;
        var data = Bitmap.LockBits(clip, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var row = new byte[clip.Width * 4];
        for (var y = clip.Top; y < clip.Bottom; y++)
        {
            var ptr = new IntPtr(data.Scan0.ToInt64() + (long)(y - clip.Top) * data.Stride);
            Marshal.Copy(ptr, row, 0, row.Length);
            for (var x = clip.Left; x < clip.Right; x++)
            {
                var a = mask[(y - box.Top) * w + (x - box.Left)];
                if (a <= 0.002f) continue;

                // Height and slope, bilinear.
                var fx = (x - box.Left + 0.5f) / cell + 0.5f;
                var fy = (y - box.Top + 0.5f) / cell + 0.5f;
                int ix = Math.Max(1, Math.Min(gw - 3, (int)fx)), iy = Math.Max(1, Math.Min(gh - 3, (int)fy));
                float tx = Math.Max(0f, Math.Min(1f, fx - ix)), ty = Math.Max(0f, Math.Min(1f, fy - iy));
                var j = iy * gw + ix;
                float w00 = (1 - tx) * (1 - ty), w10 = tx * (1 - ty), w01 = (1 - tx) * ty, w11 = tx * ty;
                var uu = u[j] * w00 + u[j + 1] * w10 + u[j + gw] * w01 + u[j + gw + 1] * w11;
                var ux = 0.5f * ((u[j + 1] - u[j - 1]) * w00 + (u[j + 2] - u[j]) * w10 + (u[j + gw + 1] - u[j + gw - 1]) * w01 + (u[j + gw + 2] - u[j + gw]) * w11);
                var uy = 0.5f * ((u[j + gw] - u[j - gw]) * w00 + (u[j + gw + 1] - u[j - gw + 1]) * w10
                    + (Below(u, j, gw) - u[j]) * w01 + (Below(u, j + 1, gw) - u[j + 1]) * w11);
                float nx = -relief * ux * 0.5f, ny = -relief * uy * 0.5f, nz = (float)Math.Sqrt(relief * uu) + 0.10f;
                var len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx /= len; ny /= len; nz /= len;

                if (a > 0.5f)
                {
                    var n = (y * Bitmap.Width + x) * 3;
                    normals[n] = nx; normals[n + 1] = ny; normals[n + 2] = nz;
                }
                float r, g, bl;
                tones.Shade(nx, ny, nz, out r, out g, out bl);
                Over(row, (x - clip.Left) * 4, r, g, bl, a * part.Color.A / 255f);
            }
            Marshal.Copy(row, 0, ptr, row.Length);
        }
        Bitmap.UnlockBits(data);
    }

    float[] normals;   // per working pixel: the normal of the surface on top (0,0,0 = nothing lit here)

    sealed class Tones
    {
        readonly Color baseC, light, shadow, deep, rimC;
        readonly Matter matter;

        public Tones(Color c, Matter m)
        {
            baseC = c;
            matter = m;
            shadow = Paint.Shadow(c, 1.0f);
            deep = Paint.Shadow(shadow, 0.75f);
            light = Paint.Light(c, 1.0f);
            rimC = Paint.Light(Paint.Mix(c, Color.FromArgb(255, 150, 215, 255), 0.55f), 0.8f);
        }

        public void Shade(float nx, float ny, float nz, out float r, out float g, out float bl)
        {
            var d = nx * LightX + ny * LightY + nz * LightZ;
            if (Flat)
            {
                var dark = 1f - Smooth(FlatEdge - 0.035f, FlatEdge + 0.035f, d);
                r = baseC.R + (shadow.R - baseC.R) * dark; g = baseC.G + (shadow.G - baseC.G) * dark; bl = baseC.B + (shadow.B - baseC.B) * dark;
                return;
            }
            var toShadow = 1f - Smooth(-0.22f, 0.42f, d);
            var toDeep = 1f - Smooth(-0.95f, -0.12f, d);
            var toLight = Smooth(0.62f, 0.98f, d);
            r = baseC.R; g = baseC.G; bl = baseC.B;
            r += (light.R - r) * toLight; g += (light.G - g) * toLight; bl += (light.B - bl) * toLight;
            r += (shadow.R - r) * toShadow; g += (shadow.G - g) * toShadow; bl += (shadow.B - bl) * toShadow;
            r += (deep.R - r) * toDeep; g += (deep.G - g) * toDeep; bl += (deep.B - bl) * toDeep;

            // Rim light from the lower right, against the shadow side.
            var rim = Smooth(0.30f, 0.85f, nx * 0.80f + ny * 0.42f) * Smooth(0.25f, 0.9f, 1f - nz) * matter.Rim;
            r += (rimC.R - r) * rim; g += (rimC.G - g) * rim; bl += (rimC.B - bl) * rim;

            // Gloss: half vector between the light and the viewer.
            var hd = nx * -0.2575f + ny * -0.3695f + nz * 0.8930f;
            var spec = Smooth(0.955f, 0.992f, hd) * matter.Gloss * 0.62f;
            r += (255 - r) * spec; g += (255 - g) * spec; bl += (255 - bl) * spec;
        }
    }

    // Paints a color on the surface below it: belts, stripes and spots keep the light and shadow of the body they are on.
    void Decal(Part part)
    {
        Rectangle box;
        float[] mask;
        using (var world = G.Transform)
        using (var flat = (GraphicsPath)part.Path.Clone())
        {
            flat.Transform(world);
            var b = flat.GetBounds();
            var e = world.Elements;
            var grow = part.Stroke * (float)Math.Sqrt(Math.Abs(e[0] * e[3] - e[1] * e[2])) * 0.5f + 2;
            box = Rectangle.FromLTRB((int)Math.Floor(b.Left - grow), (int)Math.Floor(b.Top - grow), (int)Math.Ceiling(b.Right + grow), (int)Math.Ceiling(b.Bottom + grow));
            box.Intersect(new Rectangle(0, 0, Bitmap.Width, Bitmap.Height));
            if (box.Width < 1 || box.Height < 1) return;
            mask = Rasterize(part, box, world);
        }
        G.Flush(FlushIntention.Sync);
        var tones = new Tones(part.Color, global::Matter.Cloth);
        var data = Bitmap.LockBits(box, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var row = new byte[box.Width * 4];
        for (var y = 0; y < box.Height; y++)
        {
            var ptr = new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride);
            Marshal.Copy(ptr, row, 0, row.Length);
            for (var x = 0; x < box.Width; x++)
            {
                var a = mask[y * box.Width + x];
                if (a <= 0.002f) continue;
                var n = ((y + box.Y) * Bitmap.Width + x + box.X) * 3;
                float r = part.Color.R, g = part.Color.G, bl = part.Color.B;
                if (normals[n + 2] > 0f) tones.Shade(normals[n], normals[n + 1], normals[n + 2], out r, out g, out bl);
                Over(row, x * 4, r, g, bl, a * part.Color.A / 255f);
            }
            Marshal.Copy(row, 0, ptr, row.Length);
        }
        Bitmap.UnlockBits(data);
    }

    static float Below(float[] u, int j, int gw)
    {
        var i = j + gw * 2;
        return i < u.Length ? u[i] : 0f;
    }

    static float Smooth(float a, float b, float x)
    {
        var t = (x - a) / (b - a);
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;
        return t * t * (3 - 2 * t);
    }

    static void Over(byte[] row, int i, float r, float g, float b, float a)
    {
        var da = row[i + 3] / 255f;
        var oa = a + da * (1 - a);
        if (oa <= 0f) return;
        var kd = da * (1 - a);
        row[i] = Clamp((b * a + row[i] * kd) / oa);
        row[i + 1] = Clamp((g * a + row[i + 1] * kd) / oa);
        row[i + 2] = Clamp((r * a + row[i + 2] * kd) / oa);
        row[i + 3] = Clamp(oa * 255f);
    }

    static byte Clamp(float v)
    {
        return (byte)(v <= 0 ? 0 : v >= 255 ? 255 : v + 0.5f);
    }

    float[] Rasterize(Part part, Rectangle box, Matrix world)
    {
        int w = box.Width, h = box.Height;
        var mask = new float[w * h];
        using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (var m = world.Clone())
            {
                m.Translate(-box.X, -box.Y, MatrixOrder.Append);
                g.Transform = m;
            }
            using (var region = G.Clip)
                if (!region.IsInfinite(G)) g.Clip = region;
            if (part.Stroke > 0f)
                using (var pen = new Pen(Color.White, part.Stroke) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawPath(pen, part.Path);
            else g.FillPath(Brushes(), part.Path);
            g.Flush(FlushIntention.Sync);
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var row = new byte[w * 4];
            for (var y = 0; y < h; y++)
            {
                Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, row.Length);
                for (var x = 0; x < w; x++) mask[y * w + x] = row[x * 4 + 3] / 255f;
            }
            bmp.UnlockBits(data);
        }
        return mask;
    }

    [ThreadStatic] static SolidBrush white;
    static SolidBrush Brushes()
    {
        return white ?? (white = new SolidBrush(Color.White));
    }

    // Soft shadow of a part on what is already drawn (never outside it).
    void ContactShadow(float[] mask, Rectangle box, Rectangle full)
    {
        var radius = Math.Max(1, (int)(2.6f * k * logicalScale()));
        int dx = (int)(1.0f * k * logicalScale()), dy = (int)(3.0f * k * logicalScale());
        int pad = radius * 2, w = box.Width + pad * 2, h = box.Height + pad * 2;
        var a = new float[w * h];
        for (var y = 0; y < box.Height; y++) Array.Copy(mask, y * box.Width, a, (y + pad) * w + pad, box.Width);
        Blur(a, w, h, radius);
        Blur(a, w, h, radius);
        var area = Rectangle.Intersect(new Rectangle(box.X - pad + dx, box.Y - pad + dy, w, h), full);
        if (area.Width <= 0 || area.Height <= 0) return;
        var data = Bitmap.LockBits(area, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var row = new byte[area.Width * 4];
        for (var y = area.Top; y < area.Bottom; y++)
        {
            var ptr = new IntPtr(data.Scan0.ToInt64() + (long)(y - area.Top) * data.Stride);
            Marshal.Copy(ptr, row, 0, row.Length);
            for (var x = area.Left; x < area.Right; x++)
            {
                var i = (x - area.Left) * 4;
                if (row[i + 3] == 0) continue;
                var s = a[(y - (box.Y - pad + dy)) * w + (x - (box.X - pad + dx))] * ShadowStrength;
                if (s <= 0.004f) continue;
                row[i] = Clamp(row[i] * (1 - s * 0.62f));
                row[i + 1] = Clamp(row[i + 1] * (1 - s * 0.95f));
                row[i + 2] = Clamp(row[i + 2] * (1 - s * 0.80f));
            }
            Marshal.Copy(row, 0, ptr, row.Length);
        }
        Bitmap.UnlockBits(data);
    }

    // Shadows grow with the canvas: 1 for a 128 sprite, 2 for a 256 one drawn at the same detail.
    float logicalScale()
    {
        return Math.Max(0.5f, Math.Min(6f, outline > 0f ? outline / 3f : Math.Max(logicalW, logicalH) / 128f));
    }

    static void Blur(float[] a, int w, int h, int r)
    {
        var tmp = new float[Math.Max(w, h)];
        var n = 1f / (r * 2 + 1);
        for (var y = 0; y < h; y++)
        {
            var o = y * w;
            float sum = 0;
            for (var x = -r; x < w; x++)
            {
                if (x + r < w) sum += a[o + x + r];
                if (x - r - 1 >= 0) sum -= a[o + x - r - 1];
                if (x >= 0) tmp[x] = sum * n;
            }
            Array.Copy(tmp, 0, a, o, w);
        }
        for (var x = 0; x < w; x++)
        {
            float sum = 0;
            for (var y = -r; y < h; y++)
            {
                if (y + r < h) sum += a[(y + r) * w + x];
                if (y - r - 1 >= 0) sum -= a[(y - r - 1) * w + x];
                if (y >= 0) tmp[y] = sum * n;
            }
            for (var y = 0; y < h; y++) a[y * w + x] = tmp[y];
        }
    }

    // ---------- details ----------

    // Glossy highlight blob, fading downwards.
    public void Shine(float cx, float cy, float rx, float ry, int alpha)
    {
        if (Paint.Cut) return;
        var rect = new RectangleF(cx - rx, cy - ry - 0.5f, rx * 2, ry * 2 + 1);
        if (rect.Width <= 0 || rect.Height <= 0) return;
        if (Flat)
        {
            // One small light spot with a hard edge
            using (var p = Paint.Ellipse(cx - rx * 0.1f, cy, rx * 0.62f, ry * 0.62f)) FillFlat(p, Color.FromArgb(90, 255, 255, 255));
            return;
        }
        using (var b = new LinearGradientBrush(rect, Color.FromArgb(alpha, 255, 255, 255), Color.FromArgb(alpha / 4, 255, 255, 255), 90f))
            G.FillEllipse(b, cx - rx, cy - ry, rx * 2, ry * 2);
    }

    public void Fill(GraphicsPath p, Color c)
    {
        if (normals != null && c.R + c.G + c.B > 150) Decal(new Part { Path = p, Color = c });
        else FillFlat(p, c);
    }

    // Exactly this color, no light: eyes, mouths, glows.
    public void FillFlat(GraphicsPath p, Color c)
    {
        using (var b = new SolidBrush(c)) G.FillPath(b, p);
    }

    // Lit fill without an outline: muzzles, belly patches, soles, straps.
    public void Patch(GraphicsPath p, Color c)
    {
        DrawLit(new Part { Path = p, Color = c, Shade = true, Matter = Matter }, false);
    }

    public void Patch(GraphicsPath p, Color c, Matter m)
    {
        DrawLit(new Part { Path = p, Color = c, Shade = true, Matter = m }, false);
    }

    // Erases everything outside a shape, with a smooth edge.
    public void KeepInside(GraphicsPath shape)
    {
        using (var brush = new SolidBrush(Color.Black))
        using (var mask = new Bitmap(Bitmap.Width, Bitmap.Height, PixelFormat.Format32bppArgb))
        {
            using (var mg = Graphics.FromImage(mask))
            {
                mg.SmoothingMode = SmoothingMode.AntiAlias;
                mg.ScaleTransform(k, k);
                mg.FillPath(brush, shape);
            }
            G.Flush(FlushIntention.Sync);
            var area = new Rectangle(0, 0, Bitmap.Width, Bitmap.Height);
            var d = Bitmap.LockBits(area, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            var m = mask.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] px = new byte[d.Stride * d.Height], mx = new byte[m.Stride * m.Height];
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            Marshal.Copy(m.Scan0, mx, 0, mx.Length);
            for (var i = 3; i < px.Length; i += 4) px[i] = (byte)(px[i] * mx[i] / 255);
            Marshal.Copy(px, 0, d.Scan0, px.Length);
            Bitmap.UnlockBits(d);
            mask.UnlockBits(m);
        }
    }

    // Paints every working pixel from a function of its logical position (over what is already there).
    public void Pixels(Func<float, float, Color> shade)
    {
        G.Flush(FlushIntention.Sync);
        var data = Bitmap.LockBits(new Rectangle(0, 0, Bitmap.Width, Bitmap.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var row = new byte[Bitmap.Width * 4];
        for (var y = 0; y < Bitmap.Height; y++)
        {
            var ptr = new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride);
            Marshal.Copy(ptr, row, 0, row.Length);
            for (var x = 0; x < Bitmap.Width; x++)
            {
                var c = shade((x + 0.5f) / k, (y + 0.5f) / k);
                if (c.A > 0) Over(row, x * 4, c.R, c.G, c.B, c.A / 255f);
            }
            Marshal.Copy(row, 0, ptr, row.Length);
        }
        Bitmap.UnlockBits(data);
    }

    // Two-color fill, top to bottom (angle 90) or any direction.
    public void Gradient(GraphicsPath p, Color a, Color b, float angle)
    {
        var r = p.GetBounds();
        r.Inflate(1, 1);
        if (Flat && a.A != b.A && a.R + a.G + a.B > 740) return;   // a gloss: not on flat pictures
        if (Flat && a.A == b.A)
        {
            // Flat bands instead of a smooth change; small shapes get one color
            var bands = angle != 90f || r.Height < 170f ? 1 : r.Height < 420f ? 4 : 7;
            if (bands == 1)
            {
                FillFlat(p, Paint.Mix(a, b, 0.4f));
                return;
            }
            var saved = G.Save();
            G.SetClip(p, CombineMode.Intersect);
            for (var i = 0; i < bands; i++)
                using (var br = new SolidBrush(Paint.Mix(a, b, i / (bands - 1f)))) G.FillRectangle(br, r.X, r.Y + r.Height * i / bands, r.Width, r.Height * (bands - i) / bands);
            G.Restore(saved);
            return;
        }
        using (var br = new LinearGradientBrush(r, a, b, angle)) G.FillPath(br, p);
    }

    // Soft round light (or shade) fading to nothing at its edge.
    public void Glow(float cx, float cy, float rx, float ry, Color c)
    {
        if (Flat) return;   // no soft light on flat sprites
        using (var p = Paint.Ellipse(cx, cy, rx, ry))
        using (var b = new PathGradientBrush(p))
        {
            var blend = new ColorBlend();
            blend.Colors = new[] { Paint.Alpha(c, 0), Paint.Alpha(c, c.A / 6), Paint.Alpha(c, c.A / 2), c };
            blend.Positions = new[] { 0f, 0.35f, 0.7f, 1f };
            b.InterpolationColors = blend;
            G.FillPath(b, p);
        }
    }

    public void Line(Color c, float width, params float[] xy)
    {
        if (normals != null && c.A == 255 && c.R + c.G + c.B > 150)
        {
            Decal(new Part { Path = Curve(xy), Stroke = width, Color = c });
            return;
        }
        using (var pen = new Pen(c, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (var p = Curve(xy)) G.DrawPath(pen, p);
    }

    // Outlined, lit thick stroke (tentacles, stalks, arms).
    public void Limb(Color c, float width, params float[] xy)
    {
        var part = new Part { Path = Curve(xy), Stroke = width, Color = c, Shade = true, Matter = Matter };
        Line(OutlineOf(c), width + outline * 2, xy);
        DrawLit(part, true);
    }

    // Big glossy cartoon eye looking slightly in (lookX, lookY): white with a shaded lid, a large colored iris that glows
    // at the bottom, a dark pupil, two highlights and a thick upper lash line.
    public void Eye(float cx, float cy, float rx, float ry, float lookX, float lookY)
    {
        rx *= EyeScale <= 0f ? 1.1f : EyeScale;
        ry *= EyeScale <= 0f ? 1.1f : EyeScale;
        if (Flat)
        {
            FlatEye(cx, cy, rx, ry, lookX, lookY);
            return;
        }
        var line = Math.Max(1.1f, rx * 0.15f);
        var iris = Iris.A == 0 ? Color.FromArgb(255, 122, 66, 24) : Iris;
        var scl = Sclera.A == 0 ? Color.White : Sclera;
        using (var p = Paint.Ellipse(cx, cy, rx + line, ry + line)) FillFlat(p, Paint.Ink);
        using (var p = Paint.Ellipse(cx, cy, rx, ry))
        {
            Gradient(p, Paint.Mix(scl, Color.FromArgb(255, 150, 150, 215), 0.38f), scl, 90f);
            var saved = G.Save();
            G.SetClip(p, CombineMode.Intersect);
            float ir = rx * 0.76f, iy = ry * 0.76f;
            float px = cx + lookX * rx * 0.30f, py = cy + lookY * ry * 0.26f + ry * 0.04f;
            using (var q = Paint.Ellipse(px, py, ir + line * 0.35f, iy + line * 0.35f)) FillFlat(q, Paint.Shadow(Paint.Shadow(iris, 1.2f), 1f));
            using (var q = Paint.Ellipse(px, py, ir, iy)) Gradient(q, Paint.Shadow(iris, 1.3f), Paint.Light(iris, 0.55f), 90f);
            using (var q = Paint.Ellipse(px, py + iy * 0.52f, ir * 0.62f, iy * 0.34f)) FillFlat(q, Paint.Alpha(Paint.Light(iris, 1f), 150));
            using (var q = Paint.Ellipse(px, py - iy * 0.05f, ir * 0.54f, iy * 0.58f)) FillFlat(q, Color.FromArgb(255, 24, 12, 34));
            using (var q = Paint.Ellipse(px - ir * 0.34f, py - iy * 0.42f, ir * 0.38f, iy * 0.33f)) FillFlat(q, Color.White);
            using (var q = Paint.Ellipse(px + ir * 0.40f, py + iy * 0.40f, ir * 0.18f, iy * 0.16f)) FillFlat(q, Color.FromArgb(230, 255, 255, 255));
            G.Restore(saved);
        }
        using (var pen = new Pen(Paint.Ink, line * 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            G.DrawArc(pen, cx - rx - line * 0.4f, cy - ry - line * 0.4f, rx * 2 + line * 0.8f, ry * 2 + line * 0.8f, 200, 140);
    }

    // Older, tougher faces: people and light-colored animals have two dark dots, dark-colored ones and enemies a small blank
    // white eye with a dot. The picture below decides, so call it after the face is drawn. (Was: white oval. Friends: a big dark pupil with one highlight. Enemies (their eyes are not white): a
    // small pupil in a flat iris.)
    void FlatEye(float cx, float cy, float rx, float ry, float lookX, float lookY)
    {
        if (Paint.Boxy)
        {
            var at = new[] { new PointF(cx, cy) };
            G.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, at);
            G.Flush(FlushIntention.Sync);
            var skin = Bitmap.GetPixel(Math.Max(0, Math.Min(Bitmap.Width - 1, (int)at[0].X)), Math.Max(0, Math.Min(Bitmap.Height - 1, (int)at[0].Y)));
            var bright = skin.R * 0.3f + skin.G * 0.59f + skin.B * 0.11f;
            var foe = Sclera.A != 0 && Sclera.R + Sclera.G + Sclera.B <= 760;
            if (!foe && bright > 118f)
            {
                using (var p = Paint.Round(cx + lookX * rx * 0.2f, cy, rx * 0.40f, ry * 0.42f)) FillFlat(p, FlatInk);
                return;
            }
            float r = Math.Min(rx, ry) * (foe ? 0.92f : 0.70f), rim = Math.Max(1.6f, r * 0.2f);
            using (var p = Paint.Round(cx, cy, r + rim, r + rim)) FillFlat(p, FlatInk);
            using (var p = Paint.Round(cx, cy, r, r)) FillFlat(p, Color.FromArgb(255, 244, 241, 230));
            using (var p = Paint.Round(cx + lookX * r * 0.35f, cy + lookY * r * 0.3f, r * 0.30f, r * 0.30f)) FillFlat(p, FlatInk);
            return;
        }
        var line = Math.Max(1.2f, rx * 0.17f);
        var friend = Sclera.A == 0 || Sclera.R + Sclera.G + Sclera.B > 760;
        using (var p = Paint.Round(cx, cy, rx + line, ry + line)) FillFlat(p, FlatInk);
        using (var p = Paint.Round(cx, cy, rx, ry)) FillFlat(p, Color.White);
        float px = cx + lookX * rx * 0.34f, py = cy + lookY * ry * 0.26f + ry * 0.06f;
        if (!friend) using (var p = Paint.Round(px, py, rx * 0.60f, ry * 0.62f)) FillFlat(p, Iris.A == 0 ? Color.FromArgb(255, 255, 61, 26) : Iris);
        float pr = friend ? 0.60f : 0.32f;
        using (var p = Paint.Round(px, py, rx * pr, ry * (pr + 0.06f))) FillFlat(p, FlatInk);
        if (friend) using (var p = Paint.Round(px - rx * 0.20f, py - ry * 0.27f, rx * 0.21f, ry * 0.21f)) FillFlat(p, Color.White);
    }

    // Eyebrow above an eye: thick towards the first... second point (the inner end), thin outside.
    public void Brow(float x1, float y1, float x2, float y2)
    {
        float dx = x2 - x1, dy = y2 - y1, len = (float)Math.Sqrt(dx * dx + dy * dy);
        if (len < 0.01f) return;
        float nx = -dy / len, ny = dx / len;
        if (ny < 0) { nx = -nx; ny = -ny; }
        using (var p = new GraphicsPath())
        {
            p.AddBezier(x1, y1, x1 + dx * 0.3f - nx * 3.4f, y1 + dy * 0.3f - ny * 3.4f, x1 + dx * 0.7f - nx * 3.6f, y1 + dy * 0.7f - ny * 3.6f, x2 - nx * 2.0f, y2 - ny * 2.0f);
            p.AddLine(x2 - nx * 2.0f, y2 - ny * 2.0f, x2 + nx * 2.2f, y2 + ny * 2.2f);
            p.AddBezier(x2 + nx * 2.2f, y2 + ny * 2.2f, x1 + dx * 0.7f + nx * 1.4f, y1 + dy * 0.7f + ny * 1.4f, x1 + dx * 0.3f + nx * 0.6f, y1 + dy * 0.3f + ny * 0.6f, x1, y1);
            p.CloseFigure();
            using (var pen = new Pen(Paint.Ink, 1.6f) { LineJoin = LineJoin.Round }) G.DrawPath(pen, p);
            FillFlat(p, Paint.Ink);
        }
    }

    public void Smile(float cx, float cy, float w, float h)
    {
        if (Paint.Boxy)
        {
            Line(FlatInk, 2.6f, cx - w * 0.36f, cy + h * 0.4f, cx + w * 0.36f, cy + h * 0.4f);   // closed eye or a closed mouth
            return;
        }
        using (var pen = new Pen(Paint.Ink, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            G.DrawArc(pen, cx - w / 2, cy - h, w, h * 2, 20, 140);
    }

    // Open laughing mouth: flat on top, tongue at the bottom, a row of teeth.
    public void Laugh(float cx, float cy, float w, float h)
    {
        if (Paint.Boxy)
        {
            Line(FlatInk, 2.6f, cx - w * 0.26f, cy + h * 0.35f, cx + w * 0.30f, cy + h * 0.2f);   // a dry half smile
            return;
        }
        using (var p = new GraphicsPath())
        {
            p.AddBezier(cx - w / 2, cy, cx - w * 0.2f, cy + h * 0.12f, cx + w * 0.2f, cy + h * 0.12f, cx + w / 2, cy);
            p.AddBezier(cx + w / 2, cy, cx + w * 0.46f, cy + h * 1.25f, cx - w * 0.46f, cy + h * 1.25f, cx - w / 2, cy);
            p.CloseFigure();
            using (var pen = new Pen(Paint.Ink, 3f) { LineJoin = LineJoin.Round }) G.DrawPath(pen, p);
            FillFlat(p, Color.FromArgb(255, 122, 22, 52));
            var saved = G.Save();
            G.SetClip(p, CombineMode.Intersect);
            using (var t = Paint.Ellipse(cx, cy + h * 0.95f, w * 0.32f, h * 0.42f)) FillFlat(t, Color.FromArgb(255, 255, 112, 124));
            using (var t = Paint.RoundRect(cx - w * 0.4f, cy - h * 0.3f, w * 0.8f, h * 0.58f, h * 0.1f)) FillFlat(t, Color.White);
            G.Restore(saved);
        }
    }

    public void Blush(float cx, float cy)
    {
        if (Paint.Boxy) return;
        if (Flat)
        {
            using (var p = Paint.Ellipse(cx, cy, 5.2f, 3.2f)) FillFlat(p, Color.FromArgb(120, 255, 84, 110));
            return;
        }
        Glow(cx, cy, 8.5f, 5.5f, Color.FromArgb(190, 255, 84, 110));
    }

    // ---------- output ----------

    // Output size of a file relative to the logical size. Game sprites are written larger than their logical size (the
    // game draws them by world height, so only the sharpness changes) but no larger than a tall phone shows them, so they
    // all fit one 4096 atlas page. Nine-slice UI pictures keep their exact size: their borders are in pixels.
    static float OutScale(string path, int w, int h)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (name.StartsWith("ui_hero_idle") || name.StartsWith("ui_hero_walk")) return 2f;   // shown big on Home
        if (name == "ui_tutorial_hand") return 1f;
        if (name == "ui_round" || name == "ui_card" || name.StartsWith("UICommon_Button_") || name.StartsWith("UICommon_Side") || name == "ui_tutorial_panel" || name.StartsWith("ui_button") || name == "ui_reward_cell" || name == "ui_title_tab") return 1f;
        if (name.StartsWith("fx_slash")) return 1f;
        // Companion looks of levels 2-5 are many and share one atlas page: only the first frame (also the picture on the cards) is
        // large, the others are just big enough for the world (about 70 px tall on a 1080 px wide screen).
        if (name.StartsWith("level") && !name.Contains("_weapon_") && !name.Contains("_projectile_")) return name.EndsWith("_0") ? 1.375f : 1f;
        if (name.StartsWith("level")) return 1f;
        if (Path.GetFileName(Path.GetDirectoryName(path)) == "UI") return Math.Max(w, h) <= 128 ? 2f : 1f;
        if (name.StartsWith("deco_") && Math.Max(w, h) > 128) return 1.25f;
        return Math.Max(w, h) <= 256 ? 1.5f : 1f;
    }

    public void Save(string path)
    {
        if (Captured != null)
        {
            var copy = new Bitmap(Bitmap);
            if (!OwnColors) Saturate(copy, Paint.Boxy ? ArtGen.Calm : ArtGen.CalmUi);
            Captured.Add(copy);
            return;
        }
        if (ArtGen.IsHandMade(path)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var s = OutScale(path, logicalW, logicalH);
        G.Flush(FlushIntention.Sync);
        using (var small = Downsample(Bitmap, (int)Math.Round(logicalW * s), (int)Math.Round(logicalH * s)))
        {
            if (Vibrance > 0f && !OwnColors) Saturate(small, Vibrance);
            Lift(small, Vibrance > 0.9f ? ArtGen.Lift * 0.5f : ArtGen.Lift);   // effects are bright already
            small.Save(path, ImageFormat.Png);
        }
    }

    // Mutes what has been drawn so far (big pictures: the scenery, before the muted characters are placed on it).
    public void Mute(float amount)
    {
        G.Flush(FlushIntention.Sync);
        Saturate(Bitmap, amount);
    }

    // amount < 1 = muted: strong colors also get darker (skin, whites and grays hardly change).
    static void Saturate(Bitmap bmp, float amount)
    {
        var d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var px = new byte[d.Stride * bmp.Height];
        Marshal.Copy(d.Scan0, px, 0, px.Length);
        var strength = Math.Min(1f, Math.Max(0f, (1f - amount) / 0.26f));   // 1 = as muted as the characters
        for (var i = 0; i < px.Length; i += 4)
        {
            var lum = px[i] * 0.11f + px[i + 1] * 0.59f + px[i + 2] * 0.30f;
            float top = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])), low = Math.Min(px[i], Math.Min(px[i + 1], px[i + 2]));
            float k = amount, dim = 1f, warm = 0f;
            if (amount < 1f && top > low)
            {
                // Gold and skin (blue lowest, green high) stay warmer and lighter than the other colors, or they turn olive.
                if (px[i] == low) warm = (Math.Min(px[i + 1], px[i + 2]) - low) / (top - low) * (px[i + 2] >= px[i + 1] ? 1f : 0.5f);
                if (px[i + 2] < top) k -= 0.16f * strength * (1f - warm);   // greens, blues and purples: grayer
                k += 0.2f * warm;
                dim = 1f - 0.36f * strength * (top - low) / top * (1f - 0.7f * warm);
            }
            for (var j = 0; j < 3; j++)
            {
                var tint = amount >= 1f ? 1f : j == 0 ? 1f - 0.06f * strength * Math.Min(1f, (top - low) / 40f) : j == 1 ? 1f - 0.05f * strength * warm : 1f;   // a little earthy
                px[i + j] = Clamp((lum + (px[i + j] - lum) * k) * dim * tint);
            }
        }
        Marshal.Copy(px, 0, d.Scan0, px.Length);
        bmp.UnlockBits(d);
    }

    // Last step of every picture: brightens the middle tones by up to `amount` and keeps the ink outline and the whites, so
    // the muted colors do not look dull on a phone.
    public static void Lift(Bitmap bmp, float amount)
    {
        var d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var px = new byte[d.Stride * bmp.Height];
        Marshal.Copy(d.Scan0, px, 0, px.Length);
        for (var i = 0; i < px.Length; i += 4)
        {
            var v = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])) / 255f;
            if (v <= 0.14f) continue;
            var t = Math.Min(1f, (v - 0.14f) / 0.2f);
            t = t * t * (3 - 2 * t);
            float k = 1f + amount * 4f * (1f - v) * t, lum = px[i] * 0.11f + px[i + 1] * 0.59f + px[i + 2] * 0.30f, s = 1f - amount * 0.2f * t;   // lighter, not louder
            for (var j = 0; j < 3; j++) px[i + j] = Clamp((lum + (px[i + j] - lum) * s) * k);
        }
        Marshal.Copy(px, 0, d.Scan0, px.Length);
        bmp.UnlockBits(d);
    }

    // Area average in premultiplied alpha.
    public static Bitmap Downsample(Bitmap src, int w, int h)
    {
        var result = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var sd = src.LockBits(new Rectangle(0, 0, src.Width, src.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var from = new byte[sd.Stride * src.Height];
        Marshal.Copy(sd.Scan0, from, 0, from.Length);
        src.UnlockBits(sd);
        var dd = result.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        var to = new byte[dd.Stride * h];
        float kx = src.Width / (float)w, ky = src.Height / (float)h;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                int x0 = (int)(x * kx), x1 = Math.Max(x0 + 1, Math.Min(src.Width, (int)((x + 1) * kx)));
                int y0 = (int)(y * ky), y1 = Math.Max(y0 + 1, Math.Min(src.Height, (int)((y + 1) * ky)));
                float r = 0, g = 0, b = 0, a = 0;
                for (var yy = y0; yy < y1; yy++)
                    for (var xx = x0; xx < x1; xx++)
                    {
                        var i = yy * sd.Stride + xx * 4;
                        float al = from[i + 3];
                        b += from[i] * al; g += from[i + 1] * al; r += from[i + 2] * al; a += al;
                    }
                var o = y * dd.Stride + x * 4;
                if (a > 0) { to[o] = Clamp(b / a); to[o + 1] = Clamp(g / a); to[o + 2] = Clamp(r / a); }
                to[o + 3] = Clamp(a / ((x1 - x0) * (y1 - y0)));
            }
        Marshal.Copy(to, 0, dd.Scan0, to.Length);
        result.UnlockBits(dd);
        return result;
    }

    public void Dispose()
    {
        G.Dispose();
        Bitmap.Dispose();
    }
}
