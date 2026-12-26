// The hero and the chapter 1 bosses. Written for C# 5 (see ArtGen.cs).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

static partial class ArtGen
{
    // Young pirate captain: swept auburn hair held by a teal band, red scarf over the mouth, dark coat, gloves and boots.
    // bob = the body sinks (y down), step = walking swing, flutter = band and coat tails in the wind.
    static void DrawPlayer(string name, float bob, float step, float flutter, bool blink)
    {
        using (var c = new Canvas(128, 128, 3.1f))
        {
            c.Fit(0.95f, 64, 124);   // room above the hair
            Canvas.OwnColors = true;
            Color skin = Paint.Hex("E3B08A"), hair = Paint.Hex("A8431F"), band = Paint.Hex("1F7F80"), scarf = Paint.Hex("B8282E");
            Color coat = Paint.Hex("2C3C63"), dark = Paint.Hex("33272B"), gold = Paint.Hex("D9A534"), leather = Paint.Hex("5A3522");
            float b = bob, wind = flutter + Math.Abs(step) * 0.8f;
            c.Matter = Matter.Cloth;

            // Band tails and coat tails, blown to the left
            c.Add(Paint.Poly(40, 34 + b, 13, 25 + b - wind, 18, 33 + b - wind * 0.7f, 8, 41 + b - wind * 0.5f, 38, 44 + b), band);
            c.Flush();
            c.Add(Paint.Poly(44, 72 + b, 86, 72 + b, 95, 110, 80, 105, 66, 110, 51, 105, 33 - wind * 0.6f, 111 - wind * 0.4f), Paint.Shadow(coat, 0.6f));
            c.Flush();

            // Legs in tall boots with gold cuffs
            foreach (var x in new[] { 48f + step, 70f - step })
            {
                c.Add(Paint.RoundRect(x, 98, 13, 22, 3), dark);
                c.Flush();
                c.Patch(Paint.RoundRect(x, 103, 13, 4, 1), gold);
            }

            // Coat, shirt front, belt
            c.Add(Paint.Poly(43, 70 + b, 88, 70 + b, 90, 101 + b * 0.4f, 41, 101 + b * 0.4f), coat);
            c.Flush();
            c.Patch(Paint.Poly(57, 70 + b, 76, 70 + b, 70, 92 + b * 0.6f, 63, 92 + b * 0.6f), Paint.Hex("D8D2C4"));
            c.Patch(Paint.RoundRect(42, 91 + b * 0.5f, 47, 6, 1), leather);
            c.Patch(Paint.RoundRect(61, 89.5f + b * 0.5f, 11, 9, 2), gold);

            // Arms and gloves
            c.AddLimb(coat, 11, 43, 77 + b, 35, 90 + b + step * 0.4f);
            c.AddLimb(coat, 11, 89, 77 + b, 96, 90 + b - step * 0.4f);
            c.Flush();
            c.Add(Paint.RoundRect(28, 87 + b + step * 0.4f, 13, 12, 4), dark);
            c.Add(Paint.RoundRect(90, 87 + b - step * 0.4f, 13, 12, 4), dark);
            c.Flush();

            // Head with a square jaw, scarf over the mouth
            c.Add(Paint.RoundRect(39, 27 + b, 54, 44, 12), skin);
            c.Flush();
            c.Add(Paint.Poly(36, 59 + b, 66, 63 + b, 96, 58 + b, 93, 76 + b, 66, 82 + b, 41, 77 + b), scarf);
            c.Flush();
            if (blink)
            {
                c.Line(Paint.Ink, 2.8f, 55, 53 + b, 63, 53 + b);
                c.Line(Paint.Ink, 2.8f, 78, 53 + b, 86, 53 + b);
            }
            else
                foreach (var x in new[] { 59f, 82f })
                    using (var p = Paint.Round(x, 52 + b, 3.7f, 4.8f)) c.FillFlat(p, Paint.Ink);

            // Hair: a few straight locks and the fringe, held by the band
            c.Add(Paint.Poly(36, 41 + b, 24, 36 + b, 33, 29 + b, 21, 19 + b, 38, 18 + b, 37, 5 + b, 53, 11 + b, 64, 1 + b, 72, 11 + b, 88, 6 + b, 89, 17 + b, 102, 20 + b,
                95, 29 + b, 100, 41 + b, 90, 40 + b, 82, 45 + b, 74, 39 + b, 62, 46 + b, 52, 39 + b, 44, 54 + b, 38, 54 + b), hair);
            c.Flush();
            c.Add(Paint.Poly(35, 28 + b, 66, 22 + b, 97, 28 + b, 97, 38 + b, 66, 32 + b, 35, 38 + b), band);
            c.Flush();
            c.Patch(Paint.Round(74, 28.5f + b, 4.8f, 4.8f), gold);

            c.Save(P(name));
            // The idle frames also go to Art/UI for the Home hero page (prefabs never use the game atlas).
            if (name.StartsWith("hero_idle_")) c.Save(PU("ui_" + name));
            // The walk frames too: the hero walking in the patrol popup banner.
            if (name.StartsWith("player_")) c.Save(PU("ui_hero_walk_" + name.Substring(7)));
        }
    }

    // ---------- Crab (also the boss: golden crown, spiked shell, huge claws) ----------
    static void Crab(string name, int f, int size, Color shell, bool king)
    {
        var s = size / 128f;
        using (var c = new Canvas(size, size, king ? 2.2f : 2.8f))
        {
            // The king is drawn at 86% and centered, so its claws and legs keep a margin from the edges.
            var fit = king ? 0.88f : 0.95f;
            c.G.TranslateTransform(size * (1f - fit) / 2f, size * (1f - fit) / 2f);
            c.G.ScaleTransform(s * fit, s * fit);
            c.Matter = new Matter { Gloss = 0.75f, Rim = 0.65f, Relief = 1f };
            var claw = f == 0 ? 0f : -6f;
            var leg = f == 0 ? 0f : 3f;
            var dark = Paint.Shadow(shell, 0.45f);
            var belly = Paint.Light(Paint.Mix(shell, Paint.Hex("FFE2B0"), 0.62f), 0.2f);

            // Legs: two joints, darker towards the pointed tip
            for (var i = 0; i < 3; i++)
            {
                var y = 80 + i * 7;
                var l = i % 2 == 0 ? leg : -leg;
                foreach (var m in new[] { -1f, 1f })
                {
                    var d = l * m * -1f;
                    c.Limb(dark, 6, 64 + m * 32, y, 64 + m * (47 - i * 2), y + 3 + d);
                    c.Add(Paint.Spike(64 + m * (44 - i * 2), y + 1 + d, 64 + m * (50 - i * 2), y + 5 + d, 64 + m * (51 - i * 5), y + 22 + d, 0.12f * m), shell);
                    c.Flush();
                }
            }
            // Eye stalks (the king's eyes sit on its shell, below the crown)
            if (!king)
            {
                c.Limb(shell, 6, 52, 58, 49, 38);
                c.Limb(shell, 6, 76, 58, 79, 38);
            }
            // Arms + pincers (the king's are bigger, with teeth)
            var open = f == 0 ? 46f : 16f;
            var big = king ? 21f : 18f;
            foreach (var m in new[] { -1f, 1f })
            {
                float x = 64 + m * (king ? 45 : 44), y = 46 + claw;
                c.Limb(dark, 9, 64 + m * 31, 70, 64 + m * 42, 60 + claw * 0.6f);
                c.Add(Paint.Pie(x, y, big, 270 + m * 12 + open / 2, 360 - open), shell);
                c.Flush();
                var a = (270 + m * 12) * Math.PI / 180;
                for (var k = 0; k < (king ? 3 : 2); k++)
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var e = a + side * open / 2 * Math.PI / 180;
                        float r = big * (0.45f + k * 0.2f), ex = x + (float)Math.Cos(e) * r, ey = y + (float)Math.Sin(e) * r;
                        c.Fill(Paint.Ellipse(ex, ey, king ? 2.4f : 2f, king ? 2.4f : 2f), Paint.Hex("FFF3DC"));
                    }
                c.Shine(x - 6, y + 1, 5, 3, 130);
                c.Fill(Paint.Ellipse(x + m * 5, y + big * 0.5f, 2.4f, 2f), Paint.Light(shell, 0.8f));
            }

            // Body
            if (king)
            {
                for (var i = 0; i < 4; i++)
                    foreach (var m in new[] { -1f, 1f })
                        c.Add(Paint.Spike(64 + m * (36 - i * 7), 72 - i * 5, 64 + m * (28 - i * 7), 58 - i * 2, 64 + m * (49 - i * 8), 54 - i * 6, 0), Paint.Hex("FFE9C4"));
                c.Flush();
            }
            c.Add(Paint.Smooth(20, 74, 30, 56, 64, 48, 98, 56, 108, 74, 98, 94, 64, 104, 30, 94), shell);
            c.Flush();
            // Pale belly plate and shell dots
            c.Patch(Paint.Smooth(36, 90, 64, 84, 92, 90, 82, 99, 64, 102, 46, 99), belly);
            foreach (var p in new[] { new[] { 34f, 72f, 4f }, new[] { 42f, 63f, 2.6f }, new[] { 94f, 72f, 4f }, new[] { 87f, 63f, 2.6f } })
                c.Fill(Paint.Ellipse(p[0], p[1], p[2], p[2] * 0.8f), Paint.Light(shell, 0.9f));
            c.Shine(50, 58, 13, 5, 120);
            c.Blush(40, 84);
            c.Blush(88, 84);

            // Eyes on stalks
            if (king)
            {
                c.Glow(48, 67, 17, 17, Color.FromArgb(190, 70, 0, 40));
                c.Glow(80, 67, 17, 17, Color.FromArgb(190, 70, 0, 40));
                c.Eye(48, 67, 9.5f, 10, 0.35f, 0.2f);
                c.Eye(80, 67, 9.5f, 10, -0.35f, 0.2f);
                c.Brow(35, 53, 57, 62);
                c.Brow(93, 53, 71, 62);
                Roar(c, 64, 85, 32, 14, 5);
            }
            else
            {
                c.Eye(49, 34, 9, 10, 0.45f, 0.25f);
                c.Eye(79, 34, 9, 10, -0.15f, 0.25f);
                c.Brow(39, 21, 57, 28);
                c.Brow(89, 21, 71, 28);
                c.Laugh(64, 77, 20, 7.5f);   // a cheeky grin
            }

            if (king)
            {
                c.G.TranslateTransform(0, -8);
                // Golden crown with jewels
                c.Matter = Matter.Shiny;
                c.Add(Paint.Poly(42, 54, 39, 30, 51, 42, 64, 23, 77, 42, 89, 30, 86, 54, 64, 58), Paint.Hex("FFC22E"));
                c.Add(Paint.Ellipse(39, 29, 3.4f, 3.4f), Paint.Hex("FFE27A"));
                c.Add(Paint.Ellipse(64, 21, 4f, 4f), Paint.Hex("FFE27A"));
                c.Add(Paint.Ellipse(89, 29, 3.4f, 3.4f), Paint.Hex("FFE27A"));
                c.Flush();
                c.Patch(Paint.Smooth(41, 50, 64, 54, 87, 50, 87, 55, 64, 59.5f, 41, 55), Paint.Hex("FF9E1F"));
                c.Add(Paint.Ellipse(64, 45, 5, 5.6f), Paint.Hex("28B4FF"));
                c.Add(Paint.Ellipse(51, 48, 3.4f, 3.6f), Paint.Hex("FF4FA8"));
                c.Add(Paint.Ellipse(77, 48, 3.4f, 3.6f), Paint.Hex("FF4FA8"));
                c.Flush();
            }
            c.Save(P(name));
        }
    }

    // Wide open mouth with two rows of fangs.
    static void Roar(Canvas c, float cx, float cy, float w, float h, int teeth)
    {
        using (var p = Paint.Smooth(cx - w / 2, cy + h * 0.15f, cx - w * 0.25f, cy - h * 0.32f, cx + w * 0.25f, cy - h * 0.32f, cx + w / 2, cy + h * 0.15f, cx + w * 0.3f, cy + h * 0.85f, cx - w * 0.3f, cy + h * 0.85f))
        {
            using (var pen = new Pen(Paint.Ink, 3.4f) { LineJoin = LineJoin.Round }) c.G.DrawPath(pen, p);
            c.FillFlat(p, Paint.Hex("5E0D30"));
            var saved = c.G.Save();
            c.G.SetClip(p, CombineMode.Intersect);
            c.FillFlat(Paint.Ellipse(cx, cy + h * 0.8f, w * 0.26f, h * 0.38f), Paint.Hex("FF5C78"));
            var step = w / teeth;
            for (var i = 0; i < teeth; i++)
            {
                var x = cx - w / 2 + step * (i + 0.5f);
                var k = 1f - Math.Abs(i - (teeth - 1) / 2f) / teeth * 0.5f;
                c.FillFlat(Paint.Poly(x - step * 0.52f, cy - h * 0.5f, x + step * 0.52f, cy - h * 0.5f, x, cy - h * 0.12f + h * 0.36f * k), Color.White);
                c.FillFlat(Paint.Poly(x, cy + h, x + step, cy + h, x + step * 0.5f, cy + h * 0.50f), Paint.Hex("E9E4F6"));
            }
            c.G.Restore(saved);
        }
    }

    // ---------- Hammerhead boss: broad steel-blue brute with battle scars and glowing gills ----------
    static void Hammerhead(int f)
    {
        const int size = 256;
        const float s = 2f, fit = 0.90f;
        using (var c = new Canvas(size, size, 2.2f))
        {
            c.G.TranslateTransform(size * (1f - fit) / 2f, size * (1f - fit) / 2f);
            c.G.ScaleTransform(s * fit, s * fit);
            c.Matter = new Matter { Gloss = 0.7f, Rim = 0.9f, Relief = 1f };
            var body = Paint.Hex("4C86C6");
            var dark = Paint.Hex("33619E");
            var belly = Paint.Hex("EAF4FF");
            var sway = f == 0 ? -6f : 6f;
            var fin = f == 0 ? 0f : 5f;

            // Tail, dorsal fin, side fins
            c.Add(Paint.Smooth(58, 100, 50 + sway, 112, 36 + sway, 124, 56 + sway * 0.6f, 120, 64, 113, 72 + sway * 0.6f, 120, 92 + sway, 124, 78 + sway, 112, 70, 100), dark);
            c.Add(Paint.Spike(50, 36, 80, 36, 72, 0, -0.10f), dark);
            c.Add(Paint.Spike(38, 66, 40, 90, 3, 98 + fin, 0.16f), dark);
            c.Add(Paint.Spike(90, 66, 88, 90, 125, 98 + fin, -0.16f), dark);
            c.Flush();

            // Body with a white belly
            c.Add(Paint.Smooth(64, 34, 90, 44, 100, 74, 88, 102, 64, 110, 40, 102, 28, 74, 38, 44), body);
            c.Flush();
            c.Patch(Paint.Smooth(64, 70, 84, 76, 82, 98, 64, 106, 46, 98, 44, 76), belly);
            for (var i = 0; i < 3; i++)
                foreach (var m in new[] { -1f, 1f })
                {
                    c.Line(Paint.Shadow(dark, 1.4f), 3f, 64 + m * (32 - i * 4), 66, 64 + m * (33.5f - i * 4), 73, 64 + m * (31 - i * 4), 80);
                    c.Line(Paint.Hex("5CF0FF"), 1.3f, 64 + m * (32 - i * 4), 67, 64 + m * (33.5f - i * 4), 73, 64 + m * (31 - i * 4), 79);
                }

            // Hammer head: thick bar with rounded, drooping ends
            c.Add(Paint.Smooth(5, 40, 12, 24, 38, 22, 64, 18, 90, 22, 116, 24, 123, 40, 114, 54, 90, 50, 64, 54, 38, 50, 14, 54), body);
            c.Flush();
            c.Shine(42, 27, 20, 3.4f, 150);
            c.Fill(Paint.Ellipse(58, 41, 1.8f, 1.4f), Paint.Shadow(dark, 1.4f));
            c.Fill(Paint.Ellipse(70, 41, 1.8f, 1.4f), Paint.Shadow(dark, 1.4f));
            // Scars
            c.Line(Paint.Hex("BFE0FF"), 2f, 78, 25, 88, 36);
            c.Line(Paint.Hex("BFE0FF"), 1.4f, 79, 32, 86, 28);
            c.Line(Paint.Hex("BFE0FF"), 1.8f, 38, 56, 45, 63);

            c.Eye(20, 39, 8.4f, 9, 0.45f, 0.15f);
            c.Eye(108, 39, 8.4f, 9, -0.45f, 0.15f);
            c.Brow(9, 26, 33, 33);
            c.Brow(119, 26, 95, 33);
            Roar(c, 64, 59, 42, 17, 6);
            c.Save(P("enemy8_hammerhead_" + f));
        }
    }

    // ---------- Mantis shrimp boss: rainbow armor, boxing clubs charged with energy ----------
    static void MantisShrimp(int f)
    {
        const int size = 256;
        const float s = 2f, fit = 0.88f;
        using (var c = new Canvas(size, size, 2.2f))
        {
            c.G.TranslateTransform(size * (1f - fit) / 2f, size * (1f - fit) / 2f);
            c.G.ScaleTransform(s * fit, s * fit);
            c.Matter = new Matter { Gloss = 0.85f, Rim = 0.9f, Relief = 1f };
            var club = Paint.Hex("FF3F6C");
            var leg = Paint.Hex("FF9A3A");
            var step = f == 0 ? 0f : 3f;
            var punch = f == 0 ? 0f : 6f;
            var bands = new[] { "3D6BFF", "18A7E8", "14C39A", "5ACB3C" };

            // Antennae, little legs
            c.Limb(leg, 2f, 98, 48, 114, 32, 127, 28);
            c.Limb(leg, 2f, 92, 46, 104, 20, 116, 6);
            for (var i = 0; i < 4; i++)
            {
                var x = 44 + i * 11;
                var k = i % 2 == 0 ? step : -step;
                c.Limb(leg, 4.5f, x, 86, x - 4 + k, 98, x + 1 + k, 108);
            }

            // Tail fan
            c.Add(Paint.Spike(26, 70, 24, 82, 0, 52, 0.22f), Paint.Hex("7A4CFF"));
            c.Add(Paint.Spike(24, 74, 24, 86, -3, 80, 0.10f), Paint.Hex("FF5FB0"));
            c.Add(Paint.Spike(22, 80, 30, 88, 6, 106, -0.18f), Paint.Hex("7A4CFF"));
            c.Flush();
            c.Fill(Paint.Ellipse(9, 63, 3, 3), Paint.Hex("FFE14A"));
            c.Fill(Paint.Ellipse(12, 95, 3, 3), Paint.Hex("FFE14A"));

            // Abdomen: overlapping plates, blue to green
            var segX = new float[] { 27, 40, 53, 66 };
            var segR = new float[] { 13, 15.5f, 18, 20 };
            for (var i = 0; i < 4; i++)
            {
                c.Add(Paint.Ellipse(segX[i], 77 - i * 2.4f, segR[i], segR[i] * 0.92f), Paint.Hex(bands[i]));
                c.Flush();
                c.Line(Paint.Hex("FFE14A"), 2.6f, segX[i] - segR[i] * 0.55f, 68 - i * 3.2f, segX[i], 65 - i * 3.6f, segX[i] + segR[i] * 0.5f, 68 - i * 3.2f);
            }

            // Back club (behind the head)
            var backClub = Paint.Shadow(club, 0.6f);
            c.Limb(backClub, 6f, 84, 84, 98, 98, 103 + punch, 84 + punch * 0.3f);
            c.Add(Paint.Ellipse(105 + punch, 76 + punch * 0.5f, 8, 9.5f), backClub);
            c.Flush();

            // Head / carapace
            var green = Paint.Hex("8AD62E");
            c.Add(Paint.Smooth(62, 52, 84, 40, 104, 46, 112, 64, 102, 84, 76, 92, 58, 74), green);
            c.Flush();
            c.Patch(Paint.Smooth(70, 80, 88, 74, 104, 74, 98, 85, 78, 91), Paint.Hex("E8F59A"));
            c.Shine(80, 50, 12, 4, 140);
            c.Fill(Paint.Ellipse(70, 62, 4, 4), Paint.Hex("FF7A2E"));
            c.Fill(Paint.Ellipse(76, 71, 2.6f, 2.6f), Paint.Hex("FF7A2E"));
            c.Fill(Paint.Ellipse(68, 72, 2.2f, 2.2f), Paint.Hex("FF7A2E"));

            // Eye stalks + huge eyes
            c.Limb(green, 5f, 80, 50, 77, 38, 76, 32);
            c.Limb(green, 5f, 94, 50, 99, 40, 102, 34);
            c.Add(Paint.Round(74, 24, 13, 13), Paint.Hex("FF5FB0"));
            c.Add(Paint.Round(103, 26, 13, 13), Paint.Hex("FF5FB0"));
            c.Flush();
            c.Eye(74.5f, 24, 8.8f, 8.8f, 0.55f, 0.2f);
            c.Eye(103.5f, 26, 8.8f, 8.8f, 0.35f, 0.2f);
            c.Brow(62, 10, 84, 17);
            c.Brow(115, 12, 95, 18);
            Roar(c, 99, 63, 19, 9, 4);

            // Front club, glowing when it strikes
            if (f == 1) c.Glow(116 + punch - 4, 78, 20, 20, Color.FromArgb(200, 255, 220, 90));
            c.Limb(club, 7f, 88, 85, 103, 101, 111 + punch, 87 + punch * 0.3f);
            c.Add(Paint.Round(113 + punch, 77 + punch * 0.5f, 10.5f, 12), club);
            c.Flush();
            c.Shine(109 + punch, 71 + punch * 0.5f, 4, 3, 200);
            c.Line(Paint.Hex("FFD54A"), 2.4f, 105 + punch, 83 + punch * 0.5f, 113 + punch, 86 + punch * 0.5f, 121 + punch, 83 + punch * 0.5f);
            c.Save(P("enemy9_mantisshrimp_" + f));
        }
    }
}
