// Art generator: every sprite, UI picture, ground and the loading screen of the game, drawn from code to PNG.
//   ArtCanvas.cs = the drawing core (lit, inflated shapes with an ink outline); ArtGen.cs = the job list, companions,
//   weapons, items; ArtHero.cs = hero and big bosses; ArtEnemies.cs; ArtFx.cs = effects and bullets; ArtWorld.cs =
//   grounds and props; ArtUi.cs = UI icons, banner, loading screen, damage digits.
// Written for the C# 5 compiler that ships with Windows (csc.exe), so no newer syntax here.
// Run Tools/AssetGen/generate.ps1. A picture replaced by hand goes into HandMade below, so it is never overwritten.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

static partial class ArtGen
{
    static string dir;

    // Pictures replaced by hand after they were first generated: never overwritten.
    static readonly HashSet<string> HandMade = new HashSet<string>
    {
        // e.g. "ui_gem"
    };

    public static bool IsHandMade(string path)
    {
        return HandMade.Contains(Path.GetFileNameWithoutExtension(path));
    }

    sealed class Job
    {
        public string Name;
        public Action Draw;
        public Color Iris, Sclera;
        public float EyeScale, Vibrance;
        public int Level;
        public bool Flat, Boxy, Cut;
    }

    static readonly List<Job> jobs = new List<Job>();
    static Color jobIris, jobSclera;
    static float jobEyeScale, jobVibrance;
    static bool jobFlat;   // the jobs added next use the flat cartoon look (Canvas.Flat)
    static bool jobBoxy;   // ... and are characters: blocky shapes, small eyes (Paint.Boxy)
    static bool jobCut;    // ... or UI, icons and items: cut corners, no shine spots (Paint.Cut)

    static void One(string name, Action draw)
    {
        jobs.Add(new Job { Name = name, Draw = draw, Iris = jobIris, Sclera = jobSclera, EyeScale = jobEyeScale, Vibrance = jobVibrance, Level = jobLevel, Flat = jobFlat, Boxy = jobBoxy, Cut = jobCut });
    }

    static void Many(string name, int frames, Action<int> draw)
    {
        for (var i = 0; i < frames; i++)
        {
            var f = i;
            One(name, () => draw(f));
        }
    }

    // Eye color of the jobs added next. Friends have warm or clear eyes on white, enemies burning ones on pale yellow.
    static void Eyes(string iris, string sclera, float scale)
    {
        jobEyeScale = scale;
        jobIris = Paint.Hex(iris);
        jobSclera = Paint.Hex(sclera);
    }

    // Draws everything, or only the jobs whose name contains `only`, on a few threads.
    public static void Run(string outputDir, string only)
    {
        dir = outputDir;
        AddJobs();
        var todo = jobs.FindAll(j => string.IsNullOrEmpty(only) || Array.Exists(only.Split(','), o => j.Name.Contains(o)));
        var options = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) };
        System.Threading.Tasks.Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(todo, true), options, job =>
        {
            Canvas.Iris = job.Iris;
            Canvas.Sclera = job.Sclera;
            Canvas.EyeScale = job.EyeScale;
            Canvas.Vibrance = job.Vibrance;
            Canvas.Flat = job.Flat;
            Canvas.OwnColors = false;
            Paint.Boxy = job.Boxy;
            Paint.Cut = job.Cut;
            lv = job.Level;
            job.Draw();
        });
        DropMirroredFrames();
    }

    // Breathing in and out: idle frame 3 of most companions is the same picture as frame 1. It is not kept (atlas space);
    // ArtSetup.Frames uses frame 1 in its place.
    static void DropMirroredFrames()
    {
        foreach (var path in Directory.GetFiles(Path.Combine(dir, "Sprites"), "companion_*_3.png"))
        {
            var one = path.Substring(0, path.Length - 5) + "1.png";
            if (!File.Exists(one) || !File.Exists(path.Substring(0, path.Length - 5) + "4.png")) continue;
            byte[] a = File.ReadAllBytes(one), b = File.ReadAllBytes(path);
            if (a.Length != b.Length || !System.Linq.Enumerable.SequenceEqual(a, b)) continue;
            File.Delete(path);
            if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
        }
    }

    public const float Calm = 0.74f, CalmUi = 0.82f;   // color strength of characters, weapons and items: muted, so they look tougher

    public const float Lift = 0.085f;   // how much every picture is brightened at the end (Canvas.Lift); grounds take a third

    static void AddJobs()
    {
        jobFlat = true;   // everything: one color and one hard shade per part
        jobVibrance = CalmUi;
        // Big pictures first, so they do not finish last on their own.
        One("loading", LoadingBackground);
        One("appicon", AppIcon);
        One("ground", Sand);
        One("jungle", JungleArt);

        jobBoxy = true;
        jobVibrance = Calm;
        Eyes("7A4218", "FFFFFF", 1.1f);
        Many("player", 4, Player);
        Many("player", 5, PlayerIdle);

        Eyes("FF3D1A", "FFF3C0", 1.18f);
        Many("crab", 2, SmallCrab);
        Many("flyfish", 2, SmallFlyingFish);
        Many("seagull", 2, SmallSeagull);
        Many("spider", 2, SmallSpider);
        Many("mantis_", 2, SmallMantis);
        One("chapter2boss", Chapter2BossArt);
        Many("jelly", 3, SmallJelly);
        Many("starfish", 2, SmallStarfish);
        Many("octopus", 3, SmallOctopus);
        Many("hermit", 2, SmallHermit);
        Many("kingcrab", 2, f => Crab("enemy6_kingcrab_" + f, f, 256, Paint.Hex("E8333A"), true));
        Many("squid", 3, SmallSquid);
        Many("hammerhead", 2, Hammerhead);
        Many("mantisshrimp", 2, MantisShrimp);
        Many("swordfish", 2, SmallSwordfish);

        Eyes("9C4E16", "FFFFFF", 1.28f);
        Many("lightningorb", 5, LightningOrb);
        Many("lasersoldier", 5, LaserSoldier);
        Many("redmech", 5, RedMech);
        Many("kangaroo", 6, KangarooBoxer);
        Many("stormowl", 6, StormOwl);
        Many("boltkangaroo", 7, BoltKangaroo);
        Many("monkey", 6, Monkey);
        Many("otter", 7, Otter);
        Many("turtle", 6, Turtle);
        Many("gunner", 5, Gunner);
        Many("frog", 6, Frog);
        Many("pig", 9, Pig);
        Many("wukong", 9, Wukong);
        Many("companion_bear", 6, Bear);
        Many("cowboy", 5, Cowboy);
        Many("flamebear", 6, FlameBear);
        Many("monk_", 3, Monk);
        Many("drunk", 6, Drunkard);
        Many("archer", 6, Archer);
        Many("robinhood", 7, RobinHood);
        Many("rocketeer", 6, Rocketeer);
        Many("buddha", 4, Buddha);
        AddLevelJobs();
        Many("fx_aura", 4, FusionAura);

        jobBoxy = false;
        One("weapon", LaserRifle);
        One("weapon", Gun);
        One("weapon", Smg);
        One("weapon", Rifle);
        One("weapon", Flamethrower);
        One("weapon", Anchor);
        One("weapon", Cannonball);
        Many("weapon", 3, Gatling);

        One("projectile", BoxingGlove);
        One("projectile", Pellet);
        One("projectile", Banana);
        One("projectile", Staff);
        One("projectile", FireBottle);
        One("projectile", ArrowSprite);
        One("projectile", RocketSprite);
        One("projectile", InkBlob);
        One("projectile", SwordBill);
        Many("projectile", 2, MagicOrb);
        jobVibrance = 0.92f;   // effects stay the brightest thing on screen

        Many("fx_slash", SlashFrames, Slash);
        Many("fx_blast", 4, Blast);
        Many("fx_muzzle", 2, MuzzleFlash);
        Many("fx_boom", 4, Boom);
        Many("fx_fire", 4, Fire);
        Many("fx_bossclaw", 2, BossClaw);
        One("fx_plume", Plume);
        One("fx_palm", BuddhaPalm);
        One("fx_heal", HealPlus);
        One("fx_fence", BarbedFence);

        jobVibrance = CalmUi;
        One("pickup", Pearl);
        jobCut = true;
        One("pickup", Chest);
        One("pickup", Meat);
        One("pickup", Magnet);
        One("item", ItemIcons);
        jobCut = false;
        One("deco", Palm);
        One("deco", Rock);
        One("deco", BeachGrass);
        One("deco", Shells);
        One("deco", SandCastle);
        One("deco", Umbrella);
        One("deco", Barrel);

        One("ui", HeroMarker);
        One("ui", StarIcon);
        One("digits", DigitAtlas);
        jobCut = true;
        One("ui", UiArrow);
        One("ui", HomeIcons);
        One("ui", HomeTabs);
        One("ui", HomeShop);
        One("ui", HomeButtons);
        jobCut = false;
        One("ui", PageBackgrounds);
        jobCut = true;
        One("ui", UiTalentIcons);
        One("equip", UiEquipIcons);
        One("ui", UiExpIcon);
        One("ui", UiSkullIcon);
        One("ui", UiPauseIcons);
        One("ui", UiPatrolArt);
        One("ui", UiTutorial);
        jobCut = false;
    }

    static string P(string name)
    {
        if (lv > 1) name = "level" + lv + "_" + name.Replace("companion_", "");   // see ArtLevels.cs
        return Path.Combine(dir, "Sprites", name + ".png");
    }

    // UI pictures used directly by the UI prefabs: Assets/Art/UI, outside the game sprite atlas, so a prefab using one
    // does not pull the whole atlas into its Addressables bundle.
    static string PU(string name)
    {
        return Path.Combine(dir, "UI", name + ".png");
    }

    // Patrol income popup (bright look): a beach banner (the hero walks over it, drawn by the UI), the blue title tab,
    // a divider with a diamond, a stopwatch, a light reward cell (tinted per reward kind by the UI), green and orange
    // buttons, the close button and a white 9-slice rounded box (tinted by the UI for panels and pills).
    static void UiPatrolArt()
    {
        Paint.Cut = false;   // a landscape
        PatrolBanner();
        Paint.Cut = true;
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


    // Blue title tab: wide at the top, a point at the bottom middle (620 x 124).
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
    // Light reward cell: white rim, soft white-to-grey inside, so the UI can tint it per reward kind (152 x 152).
    // Glossy button with a darker base (360 x 130): light top colour, main colour, base, outline.
    // Round-cornered blue square with a white X (120 x 120).
    // ui_skull: the HUD kill counter, a bone-white skull with a dark outline (own colors, not tinted).
    // ui_tab_challenge (Home > Thử thách, Boss Rush): gold trophy over two crossed swords, red star. Own colors.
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


    // ---------- Crab (also the boss with crown and spikes) ----------

    // ---------- Flying fish ----------

    // ---------- Poison spider (enemy type 11): white, purple markings, leaves a poison pool ----------
    // Front view like the crab. Frame 0 / 1 = legs stepping.

    // ---------- Praying mantis (enemy type 12): green, folded scythe arms ----------
    // Front view like the crab. Frame 0 / 1 = scythes raised / swinging down a little, legs stepping.

    // ---------- Lightning orb companion: frames 0-3 crackling idle, 4 = bright flash when it strikes ----------
    // ---------- Laser soldier companion: frames 0-3 idle (breathing), 4 = blink. Rifle drawn separately. ----------
    static void LaserSoldier(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex("F6C9A0");
            var camo = T("5E8C4A", "2FA7B8", "F07A2A", "6A46C8", "F4F4FF");
            var camoDark = T("3F6533", "1E7284", "B84A14", "40288A", "B8BCDC");
            var camoLight = T("9CC27A", "8AE4E8", "FFB870", "A88AF4", "FFFFFF");
            var boots = Paint.Hex("3A3430");
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var blink = f == 4;

            var glow = T("5AC8FF", "7AFFE0", "FFE45A", "FF4FD0", "FFB01E");
            c.Body();
            LaserBack(c, bob);
            // Power pack on the back (blue glow), legs, boots.
            c.Add(Paint.RoundRect(30, 72 + bob, 18, 26, 5), Paint.Hex("6E7684"));
            c.Flush();
            c.Fill(Paint.RoundRect(35, 78 + bob, 8, 14, 3), T("5AC8FF", "7AFFE0", "FFE45A", "FF4FD0", "FFB01E"));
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
            c.Fill(Paint.Ellipse(74, 80 + bob, 3.5f, 3.5f), T("5AC8FF", "7AFFE0", "FFE45A", "FF4FD0", "FFB01E"));

            LaserBody(c, bob, glow);
            c.Head(64, 75 + bob);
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
            c.Fill(Paint.Ellipse(61, hy - 16.5f, 7, 4), T("5AC8FF", "7AFFE0", "FFE45A", "FF4FD0", "FFB01E"));
            c.Fill(Paint.Ellipse(79, hy - 16.5f, 7, 4), T("5AC8FF", "7AFFE0", "FFE45A", "FF4FD0", "FFB01E"));
            c.Fill(Paint.Ellipse(59, hy - 18, 2.5f, 1.5f), Color.White);
            c.Fill(Paint.Ellipse(77, hy - 18, 2.5f, 1.5f), Color.White);
            c.Add(Paint.Ellipse(38, hy + 2, 6, 8), Paint.Hex("3C4250"));
            c.Flush();
            c.Line(Paint.Hex("3C4250"), 2.5f, 40, hy + 8, 50, hy + 16);

            LaserHat(c, hy, glow);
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
            FaceMask(c, 64, hy, 28, 25, T("2C3A2C", "14404A", "5A2A18", "2A1E4A", "3A3C58"));

            c.Whole();
            // Hands in front, where the rifle is held.
            c.Add(Paint.RoundRect(74, 80 + bob, 12, 12, 4), Paint.Hex("2E2C30"));
            c.Add(Paint.RoundRect(85, 78 + bob, 11, 12, 4), Paint.Hex("2E2C30"));
            c.Flush();
            c.Save(P("companion_lasersoldier_" + f));
        }
    }

    // Laser rifle pointing right: white body, blue energy coils, glowing emitter at the tip.
    static void LaserRifle()
    {
        using (var c = new Canvas(160, 64, 3f))
        {
            var white = T("E8ECF3", "BFF0F0", "FF9A3E", "4A3A80", "FFC42E");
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
                c.Fill(Paint.RoundRect(x, 20, 7, 18, 3), T("3FA9FF", "1ED0B0", "FFD02E", "FF3FC0", "FF5A3A"));
                c.Fill(Paint.RoundRect(x + 2, 22, 3, 14, 1.5f), T("CFF0FF", "E0FFF6", "FFF6C0", "FFD0F4", "FFE0C0"));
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
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            float[] bounce = { 0f, -2f, -3.5f, -2f };
            var bob = f <= 3 ? bounce[f] : 0f;
            KangarooFigure(c, T("C98A55", "D09A62", "B87448", "6E6A88", "F4B84A"), T("F2D7B0", "F2D7B0", "F2D7B0", "D8D4EA", "FFF0C8"),
                T("E0302A", "2F7BE8", "2FB860", "9A46F0", "FFC42E"), Color.White,
                f == 4 ? 2 : 0, bob, f == 5, false, f);
            c.Save(P("companion_kangaroo_" + f));
        }
    }

    // ---------- Bolt kangaroo (fusion): frames 0-3 idle (sparks on the gloves), 4 = running, 5 = punching, 6 = blink ----------
    // A kangaroo superhero of our own: tan fur, red bodysuit, short cape, orange mask, belt, boots and gloves, white star
    // on an orange shield. Orange sparks.
    static void BoltKangaroo(int f)
    {
        Canvas.Sclera = Blank;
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
            KangarooFigure(c, Paint.Hex("DD9248"), Paint.Hex("FFE2B4"), Paint.Hex("FF8A2A"), Paint.Hex("FFF4E6"),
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
        c.Fit(0.93f, 66, 122);   // room for the ears

        if (electric)
        {
            BoltBack(c, bx, bob, pose == 1 ? 6f : 0f);
            // Short cape behind, flying back more when it runs.
            var flutter = pose == 1 ? 14f : (frame % 2) * 3f;
            c.Add(Paint.Smooth(bx - 6, 66 + bob, bx - 22 - flutter, 80 + bob, bx - 30 - flutter, 102 + bob - flutter * 0.4f,
                bx - 12, 98 + bob, bx + 2, 72 + bob), Paint.Darker(suit, 0.25f));
            c.Flush();
        }

        if (!electric) KangarooBack(c, bx, bob);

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
            c.Patch(Paint.Ellipse(bx + 4, 88 + bob, 11, 15), belly);
            KangarooBody(c, bx, bob);
        }

        if (electric) BoltArmor(c, bx, bob);

        // Head with long ears.
        var hx = 66 + lean;
        var hy = 46 + bob;
        c.Add(Paint.Smooth(hx - 15, hy - 10, hx - 22, hy - 36, hx - 14, hy - 42, hx - 6, hy - 14), fur);
        c.Add(Paint.Smooth(hx + 1, hy - 14, hx + 1, hy - 40, hx + 10, hy - 43, hx + 11, hy - 14), fur);
        c.Flush();
        var inner = Paint.Hex("F3A9A0");
        c.Patch(Paint.Smooth(hx - 14, hy - 16, hx - 18, hy - 33, hx - 14, hy - 37, hx - 9, hy - 18), inner);
        c.Patch(Paint.Smooth(hx + 4, hy - 18, hx + 4, hy - 36, hx + 8, hy - 38, hx + 8, hy - 18), inner);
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

        if (electric) BoltCrest(c, hx, hy);
        else KangarooHat(c, hx, hy);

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
                Zap(c, x1, y1, x3, y3, 5f, 40 + frame * 7 + k);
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
            var red = T("E0302A", "2F7BE8", "2FB860", "9A46F0", "FFC42E");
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
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            var body = T("6A5FB0", "2F98C0", "34488E", "8E2A3E", "FFF4DA");
            var light = T("B9B2EA", "C4F0F4", "A8C0F4", "F4AE98", "FFDC84");
            var cloud = T("C9CDE0", "E0F4FA", "94A0C4", "6A5468", "FFDC7A");
            float[] flaps = { 0f, -6f, -11f, -6f };
            var cast = f == 4;
            var flap = f <= 3 ? flaps[f] : 0f;
            var bob = f <= 3 ? flaps[f] * 0.15f : -2f;

            // Storm cloud it rides on.
            c.Add(Paint.Ellipse(44, 108, 18, 11), cloud);
            c.Add(Paint.Ellipse(84, 108, 18, 11), cloud);
            c.Add(Paint.Ellipse(64, 104, 22, 14), cloud);
            c.Flush();
            c.Fill(Paint.Ellipse(64, 112, 34, 4), T("A2A8C4", "B0D4E0", "6A769E", "46344A", "F0B03A"));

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
            c.Patch(Paint.Ellipse(64, 88 + bob, 15, 12), light);
            for (var k = 0; k < 3; k++)
                c.Line(Paint.Darker(light, 0.25f), 2f, 56 + k * 8, 84 + bob, 59 + k * 8, 88 + bob, 62 + k * 8, 84 + bob);

            OwlBody(c, bob);
            // Face disc, eyes, beak.
            c.Patch(Paint.Ellipse(55, 62 + bob, 12, 11), light);
            c.Patch(Paint.Ellipse(73, 62 + bob, 12, 11), light);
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

            OwlHat(c, bob);
            // Gold bolt badge on the chest.
            if (lv <= 2) c.Fill(Paint.Poly(66, 92 + bob, 60, 101 + bob, 64, 101 + bob, 61, 109 + bob, 70, 98 + bob, 66, 98 + bob, 69, 92 + bob),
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
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            var red = Paint.Hex("D9342B");
            var redDark = Paint.Hex("9E1F1A");
            var steel = Paint.Hex("C3D2EA");
            var steelDark = Paint.Hex("66789C");
            var cyan = Paint.Hex("4FE4FF");
            var firing = f == 4;
            c.Matter = Matter.Shiny;
            float[] flames = { 10f, 14f, 8f, 12f, 16f };
            var flame = flames[f];

            MechBack(c, firing);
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
            c.Patch(Paint.RoundRect(47, 63, 34, 27, 9), steel);
            c.Patch(Paint.RoundRect(42, 89, 44, 6, 3), Paint.Hex("FFC02E"));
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
            c.Glow(64, 76, hexR + (firing ? 16 : 9), hexR + (firing ? 16 : 9), Color.FromArgb(glow + 80, 60, 220, 255));
            c.Add(Paint.Poly(hex.ToArray()), firing ? Paint.Hex("E8FAFF") : cyan);
            c.Flush();
            c.Fill(Paint.Ellipse(64, 76, hexR * 0.45f, hexR * 0.45f), Color.White);
            // Shoulder pads with yellow lights.
            c.Add(Paint.Ellipse(36, 62, 13, 10), redDark);
            c.Add(Paint.Ellipse(92, 62, 13, 10), redDark);
            c.Flush();
            c.Patch(Paint.Ellipse(32, 60, 4, 3.5f), Paint.Hex("FFD24A"));
            c.Patch(Paint.Ellipse(96, 60, 4, 3.5f), Paint.Hex("FFD24A"));
            // Helmet: rounded block with ear fins, one glowing visor band, an antenna.
            c.Limb(steelDark, 3f, 72, 24, 76, 12);
            c.Glow(76, 10, 11, 11, Color.FromArgb(150, 80, 230, 255));
            c.Add(Paint.Ellipse(76, 10, 4.5f, 4.5f), firing ? Color.White : cyan);
            c.Flush();
            c.Add(Paint.Poly(36, 40, 30, 30, 40, 34), steel);
            c.Add(Paint.Poly(92, 40, 98, 30, 88, 34), steel);
            c.Add(Paint.RoundRect(40, 22, 48, 38, 15), red);
            c.Flush();
            c.Patch(Paint.RoundRect(47, 50, 34, 8, 4), steel);
            for (var k = 0; k < 4; k++) c.Line(steelDark, 1.8f, 54 + k * 6.6f, 52, 54 + k * 6.6f, 56);
            c.FillFlat(Paint.RoundRect(43, 31, 42, 16, 7), Paint.Ink);
            c.Gradient(Paint.RoundRect(45, 33, 38, 12, 5), Paint.Hex("0C3A78"), Paint.Hex("1470C8"), 90f);
            // Two glowing eyes with an angry slant
            c.Glow(56, 39, 11, 9, Color.FromArgb(200, 60, 230, 255));
            c.Glow(73, 39, 11, 9, Color.FromArgb(200, 60, 230, 255));
            c.FillFlat(Paint.Poly(50, 35, 61, 39, 60, 43, 51, 43), firing ? Color.White : Paint.Hex("9FF6FF"));
            c.FillFlat(Paint.Poly(79, 35, 68, 39, 69, 43, 78, 43), firing ? Color.White : Paint.Hex("9FF6FF"));
            MechCrest(c);
            c.Save(P("companion_redmech_" + f));
        }
    }

    // ---------- Chapter 2 bosses, their minions and skill pictures ----------
    static void Chapter2BossArt()
    {
        for (var f = 0; f < 2; f++) FlytrapQueen(f);
        for (var f = 0; f < 2; f++) MushroomKing(f);
        for (var f = 0; f < 2; f++) SmallSprout(f);
        for (var f = 0; f < 2; f++) SmallMushling(f);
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

    // Boss: a huge purple mushroom with glowing spots and an angry face on its stem. Frame 1 = cap squashed (breathing).

    // Minion: a small carnivorous plant that spits seeds. Frame 0 = open, 1 = shut a bit.

    // Minion: a small purple mushroom with little feet that shoots spores. Frames = stepping.

    // Flytrap Queen's roots: thorny brown roots bursting up, leaves at the tips, dirt clods at the base.
    // Mushroom King's roots: white mycelium threads curling up with glowing tips and a mushroom popping out.
    // Flytrap Queen's bullet: a spiky green seed pointing right (+x = flight direction).
    // Mushroom King's bullet: a glowing purple spore.
    // ---------- Seagull (enemy type 10, only for the flying swarms) ----------
    // Side view facing right. Frame 0 = wings up, frame 1 = wings down.
    static void Seagull(int f)
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var up = f == 0;
            var white = Paint.Hex("F7F9FC");
            var grey = Paint.Hex("7FB4F0");
            var farGrey = Paint.Hex("5A8CD8");
            var tip = Paint.Hex("2C3E86");
            var beak = Paint.Hex("FFA51E");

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

    // ---------- Spiky starfish ----------

    // ---------- Octopus ----------
    // ---------- Enemy: ink-spitting squid (ranged), enemy7_squid_0..2 ----------
    // Pointed purple mantle with fins, big eyes, a little spout mouth; tentacles sway between frames.
    // ---------- Boss 2: hammerhead shark (enemy8, 256 px) ----------
    // Chibi front view: wide hammer head with an eye at each end, toothy grin, white belly, tail swaying (f 0 / 1).

    // ---------- Boss 3: giant mantis shrimp (enemy9, 256 px) ----------
    // Side view facing right: blue tail fan, striped green abdomen, big head with two stalk eyes and antennae,
    // pink punching clubs in front (f 0 = cocked, f 1 = thrown forward), little orange legs pedalling.

    // Ranged enemy (enemy7): teal squid with a long siphon snout pointing forward (sprites face right = toward
    // the hero). Its shots come out of the snout tip: <Id>_Settings Muzzle Offset (~ 1.0, 0.11 body radii).

    // Ranged enemy (enemy17): deep-blue swordfish facing right, tall crescent sail, silver belly, long pointed bill.
    // It launches the bill as a lance: <Id>_Settings Muzzle Offset (~ 0.45, 0.02 body radii) = base of the bill.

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

    // ---------- Hermit crab in a spiral shell (tank) ----------

    // ---------- Pickups ----------
    static void Chest()
    {
        using (var c = new Canvas(128, 128, 3f))
        {
            var wood = Paint.Hex("A8642E");
            var gold = Paint.Hex("FFC93C");
            c.Add(Paint.RoundRect(18, 58, 92, 52, 8), wood);
            var lid = Paint.Poly(18, 58, 18, 42, 32, 26, 96, 26, 110, 42, 110, 58);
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
            var u = Paint.Poly(18, 30, 34, 30, 34, 53, 42, 62, 54, 62, 62, 53, 62, 30, 78, 30, 78, 60, 61, 78, 35, 78, 18, 60);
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
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            var fur = T("B8682A", "B8682A", "A05A34", "6E5A78", "F5AE34");
            var face = T("F2C99A", "F2C99A", "F2C99A", "E8CDBE", "FFEEC4");
            var throwing = f == 4;
            var blink = f == 5;
            var idle = throwing ? 0 : (blink ? 0 : f);
            float[] breathe = { 0f, 1.5f, 3f, 1.5f };   // head/body sink a little on the out-breath
            float[] tailSway = { 0f, -3f, -5f, -3f };
            var bob = throwing ? -3f : breathe[idle];
            var sway = throwing ? 2f : tailSway[idle];
            var widen = throwing ? 0f : breathe[idle] * 0.5f;  // belly gets a bit wider as it sinks
            c.Body();
            MonkeyBack(c, bob);
            // Curly tail behind
            c.Limb(fur, 7, 40, 96, 22 + sway * 0.4f, 92, 16 + sway, 76, 26 + sway, 66 + sway * 0.3f, 34 + sway * 0.6f, 72);
            // Body and feet
            c.Add(Paint.Ellipse(50, 112, 9, 6), fur);
            c.Add(Paint.Ellipse(78, 112, 9, 6), fur);
            c.Add(Paint.Ellipse(64, 92 + bob * 0.5f, 24 + widen, 22 - widen * 0.5f), fur);
            c.Flush();
            c.Patch(Paint.Ellipse(64, 96 + bob * 0.5f, 14 + widen * 0.5f, 13), face);
            MonkeyBody(c, bob);
            // Arm: down holding the banana (swinging a little), or raised to throw
            if (!throwing) c.Limb(fur, 9, 84, 86 + bob * 0.5f, 96, 98 + bob * 0.4f);
            else c.Limb(fur, 9, 82, 80 + bob, 98, 56);
            c.Flush();
            c.Head(64, 76 + bob);
            // Head with big ears
            c.Add(Paint.Ellipse(36, 50 + bob, 11, 11), fur);
            c.Add(Paint.Ellipse(92, 50 + bob, 11, 11), fur);
            c.Add(Paint.Ellipse(64, 52 + bob, 28, 25), fur);
            c.Flush();
            c.Patch(Paint.Ellipse(36, 50 + bob, 6, 6), face);
            c.Patch(Paint.Ellipse(92, 50 + bob, 6, 6), face);
            c.Patch(Paint.Smooth(44, 50 + bob, 64, 40 + bob, 84, 50 + bob, 80, 70 + bob, 64, 76 + bob, 48, 70 + bob), face);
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
            c.Laugh(66, 64 + bob, 14, 6.5f);
            c.Blush(48, 64 + bob);
            c.Blush(82, 64 + bob);
            MonkeyHat(c, 64, 52 + bob);
            c.Whole();
            // Banana in the hand
            var bx = throwing ? 100f : 98f;
            var by = throwing ? 50f : 100f + bob * 0.4f;
            c.Add(BananaPath(bx, by, 0.55f), T("FFD93A", "FFD93A", "B8E03A", "FF9A2E", "FFF27A"));
            c.Flush();
            c.Save(P("companion_monkey_" + f));
        }
    }

    // ---------- Companion: otter swordsman (faces right) ----------
    // 0-3 = idle loop (breathing, sword on the shoulder), 4 = dash (leaning in, sword held back),
    // 5 = slash (sword swung forward), 6 = blink.
    static void Otter(int f)
    {
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            var fur = T("9C6038", "7E6A62", "9C6038", "7A86A0", "F0D8B0");
            var belly = T("F3E2C4", "EFE4D4", "F3E2C4", "EEF2F8", "FFFFFF");
            var band = lv == 2 ? Paint.Hex("2F7BE8") : Paint.Hex("E8443A");
            var dash = f == 4;
            var slash = f == 5;
            var blink = f == 6;
            var buff = f >= 7;                      // 7-8 = buff: club raised high, happy hop (alternating)
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : f == 7 ? -4f : f == 8 ? 1f : 0f;
            var lean = dash ? 7f : slash ? 4f : 0f;   // upper body leans toward the enemy

            c.Body();
            OtterBack(c, bob, lean);
            if (dash) Sword(c, 46, 86, 195f, 36);    // held back, behind the body
            // Tail and feet
            c.Limb(fur, 10, 48, 104, 32, 109 - bob * 0.5f, 18, 100 - bob);
            c.Add(Paint.Ellipse(52, 114, 10, 6), fur);
            c.Add(Paint.Ellipse(76, 114, 10, 6), fur);
            // Body
            c.Add(Paint.Ellipse(64 + lean * 0.5f, 92 + bob * 0.5f, 22 + bob * 0.4f, 22 - bob * 0.2f), fur);
            c.Flush();
            c.Patch(Paint.Ellipse(67 + lean * 0.5f, 95 + bob * 0.5f, 14, 15), belly);

            OtterBody(c, bob, lean);
            c.Head(62 + lean, 76 + bob);
            // Head with small round ears
            var hx = 62 + lean;
            var hy = 52 + bob;
            c.Add(Paint.Ellipse(hx - 21, hy - 19, 8, 8), fur);
            c.Add(Paint.Ellipse(hx + 21, hy - 19, 8, 8), fur);
            c.Add(Paint.Ellipse(hx, hy, 29, 25), fur);
            c.Flush();
            c.Patch(Paint.Ellipse(hx - 21, hy - 19, 4, 4), belly);
            c.Patch(Paint.Ellipse(hx + 21, hy - 19, 4, 4), belly);
            // Red headband with tails flying behind
            if (lv <= 2)
            {
            c.Add(Paint.Poly(hx - 26, hy - 12, hx - 42, hy - 20 - (dash ? 5 : 0), hx - 38, hy - 6), band);
            c.Add(Paint.Poly(hx - 26, hy - 10, hx - 40, hy - 2 - (dash ? 3 : 0), hx - 32, hy + 2), band);
            c.Add(Paint.Smooth(hx - 29, hy - 14, hx, hy - 20, hx + 29, hy - 14, hx + 29, hy - 6, hx, hy - 11, hx - 29, hy - 6), band);
            c.Flush();
            }
            else OtterHat(c, hx, hy);
            // Muzzle, eyes, whiskers
            c.Patch(Paint.Ellipse(hx + 5, hy + 10, 15, 11), belly);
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
            c.Laugh(hx + 6, hy + 11.5f, 10, 5);
            c.Line(Paint.Ink, 1.5f, hx + 16, hy + 9, hx + 27, hy + 6);
            c.Line(Paint.Ink, 1.5f, hx + 16, hy + 12, hx + 27, hy + 13);
            c.Blush(hx - 12, hy + 10);

            c.Whole();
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
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = T("F4A3B4", "F4A3B4", "EE8C8C", "B484B8", "FFC0B4");
            var dark = T("E07F95", "E07F95", "CC5E62", "8A5A94", "F08A8A");
            var belly = T("FCD3DC", "FCD3DC", "FFC8BC", "E0C0E4", "FFE6D8");
            var dash = f == 4;
            var smash = f == 5;
            var blink = f == 6;
            var buff = f >= 7;                      // 7-8 = buff: club raised high, happy hop (alternating)
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : f == 7 ? -4f : f == 8 ? 1f : 0f;
            var lean = dash ? 6f : smash ? 5f : 0f;

            c.Body();
            PigBack(c, bob, lean);
            if (dash) Club(c, 50, 70, 130f, 40);     // raised behind the head
            // Curly tail and feet
            c.Limb(dark, 4f, 42, 98 - bob * 0.5f, 32, 99 - bob, 25, 92 - bob, 30, 86 - bob, 34, 91 - bob);
            c.Add(Paint.Ellipse(52, 114, 10, 6), dark);
            c.Add(Paint.Ellipse(76, 114, 10, 6), dark);
            // Round body
            c.Add(Paint.Ellipse(64 + lean * 0.5f, 92 + bob * 0.5f, 25 + bob * 0.4f, 23 - bob * 0.2f), skin);
            c.Flush();
            c.Patch(Paint.Ellipse(68 + lean * 0.5f, 96 + bob * 0.5f, 15, 14), belly);

            PigBody(c, bob, lean);
            c.Head(62 + lean, 77 + bob);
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

            PigHat(c, hx, hy);
            c.Whole();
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
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            var fur = Paint.Hex("D9963E");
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

            c.Body();
            WukongBack(c, bob);
            // Red cape flowing behind, curly tail
            c.Add(Paint.Smooth(52, 74 + bob, 30, 84 + cape, 14, 108 + cape * 0.5f, 30, 112, 50, 104), red);
            c.Limb(fur, 7, 42, 100, 24, 98, 18 + cape * 0.3f, 80, 28, 74);
            // Feet, body
            c.Add(Paint.Ellipse(52, 113, 9, 6), fur);
            c.Add(Paint.Ellipse(78, 113, 9, 6), fur);
            c.Add(Paint.Ellipse(64, 92 + bob * 0.5f, 23, 21), fur);
            c.Flush();
            c.Patch(Paint.Ellipse(66, 96 + bob * 0.5f, 13, 12), face);
            WukongArmor(c, bob);

            c.Whole();
            // Staff held upright in the front hand (idle / blink)
            if (holding)
            {
                c.Add(Paint.RoundRect(93, 20 + bob * 0.6f, 8, 98, 4), red);
                c.Add(Paint.RoundRect(91, 16 + bob * 0.6f, 12, 12, 3), gold);
                c.Add(Paint.RoundRect(91, 108 + bob * 0.6f, 12, 12, 3), gold);
                c.Flush();
                c.Line(Color.FromArgb(120, 255, 255, 255), 2f, 95, 30 + bob * 0.6f, 95, 104 + bob * 0.6f);
            }

            c.Head(64, 75 + bob);
            // Head with ears
            var hy = 50 + bob;
            c.Add(Paint.Ellipse(36, hy, 10, 10), fur);
            c.Add(Paint.Ellipse(92, hy, 10, 10), fur);
            c.Add(Paint.Ellipse(64, hy + 2, 28, 25), fur);
            c.Flush();
            c.Patch(Paint.Ellipse(36, hy, 5.5f, 5.5f), face);
            c.Patch(Paint.Ellipse(92, hy, 5.5f, 5.5f), face);
            c.Patch(Paint.Smooth(44, hy, 64, hy - 10, 84, hy, 80, hy + 20, 64, hy + 26, 48, hy + 20), face);
            // Golden circlet across the forehead with a jewel and two upswept tips
            c.Add(Paint.RoundRect(38, hy - 16, 52, 7, 3.5f), gold);
            c.Add(Paint.Poly(38, hy - 13, 30, hy - 26, 42, hy - 15), gold);
            c.Add(Paint.Poly(90, hy - 13, 98, hy - 26, 86, hy - 15), gold);
            c.Flush();
            c.Fill(Paint.Ellipse(64, hy - 12.5f, 3.5f, 3.5f), red);
            WukongCrown(c, hy);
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
            else c.Laugh(66, hy + 14, 15, 6.5f);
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

            c.Whole();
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
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            var fur = T("C07A3C", "A8703E", "8A6044", "F0F4FC", "F0AA34");
            var light = T("FFE0B0", "FFE0B0", "F2D4AC", "D4E2F6", "FFF2C8");
            var cap = Paint.Hex("F07A2A");
            float[] breathe = { 0f, 1.3f, 2.6f, 1.3f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var blink = f == 4;
            var reload = f == 5;

            c.Body();
            BearBack(c, bob);
            // Feet, round body with a strap
            c.Add(Paint.Ellipse(50, 114, 11, 6.5f), fur);
            c.Add(Paint.Ellipse(78, 114, 11, 6.5f), fur);
            c.Add(Paint.Ellipse(64, 92 + bob * 0.5f, 27 + bob * 0.3f, 23 - bob * 0.2f), fur);
            c.Flush();
            c.Patch(Paint.Ellipse(66, 96 + bob * 0.5f, 16, 14), light);
            BearBody(c, bob);
            if (lv < 5)
            {
            c.Limb(Paint.Hex("7A4426"), 6f, 45, 76 + bob * 0.5f, 62, 94 + bob * 0.5f, 84, 105 + bob * 0.5f);
            for (var k = 0; k < 4; k++)
                c.Add(Paint.RoundRect(49 + k * 8, 78 + k * 6.5f + bob * 0.5f, 5, 10, 2.5f), Paint.Hex("FFC02E"), Matter.Shiny);   // bullets on the strap
            c.FlushThin(0.55f);
            }

            c.Head(64, 75 + bob);
            // Head with round ears and an orange hunter cap
            var hy = 50 + bob;
            c.Add(Paint.Ellipse(40, hy - 18, 9, 9), fur);
            c.Add(Paint.Ellipse(88, hy - 18, 9, 9), fur);
            c.Add(Paint.Ellipse(64, hy, 30, 26), fur);
            c.Flush();
            c.Patch(Paint.Ellipse(40, hy - 18, 4.5f, 4.5f), light);
            c.Patch(Paint.Ellipse(88, hy - 18, 4.5f, 4.5f), light);
            if (!BearHat(c, hy))
            {
            var dome = new GraphicsPath();
            dome.AddArc(40, hy - 32, 48, 34, 180, 180);
            dome.CloseFigure();
            c.Add(dome, cap);
            c.Add(Paint.RoundRect(62, hy - 18, 36, 7, 3.5f), Paint.Darker(cap, 0.15f));   // brim to the right
            c.Flush();
            c.Fill(Paint.Ellipse(64, hy - 31, 3.5f, 3.5f), Paint.Darker(cap, 0.25f));
            }
            // Muzzle, nose, eyes
            c.Patch(Paint.Ellipse(70, hy + 10, 15, 11), light);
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
            else c.Laugh(71, hy + 12.5f, 11, 5);
            c.Blush(48, hy + 10);
            c.Blush(92, hy + 10);

            c.Whole();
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
            var wood = T("A0602E", "5E8A3E", "6A5A4A", "2F6FC8", "FFFFFF");
            var metal = T("4A505C", "4A505C", "5A7048", "B8C4D8", "FFC42E");
            var dark = T("2C3038", "2C3038", "2C3038", "4A5878", "B8720E");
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
            var hat = Paint.Hex("4A3A6A");
            var vest = Paint.Hex("4A3A6A");
            var shirt = Paint.Hex("C82A3A");
            var jeans = Paint.Hex("3A3456");
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var blink = f == 4;

            c.Body();
            CowboyBack(c, bob);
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
            CowboyGear(c, bob);

            c.Head(64, 75 + bob);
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
            CowboyHat(c, hy);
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
            FaceMask(c, 64, hy, 27, 24, Paint.Hex("B8282E"));
            c.Blush(50, hy + 13);
            c.Blush(86, hy + 13);
            c.Whole();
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

    // ---------- Companion: drunken flame bear (fusion of the bear hunter + Chi Pheo; faces right) ----------
    // 0-3 = idle loop (tipsy sway), 4 = blink, 5 = firing (shouting). The flamethrower is drawn by the game.
    static void FlameBear(int f)
    {
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            var fur = Paint.Hex("C8502A");
            var light = Paint.Hex("FFD08A");
            var tank = Paint.Hex("D8342C");
            float[] breathe = { 0f, 1.3f, 2.6f, 1.3f };
            float[] sway = { 0f, 1.5f, 0f, -1.5f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var sx = f <= 3 ? sway[f] : 0f;
            var blink = f == 4;
            var firing = f == 5;

            FlameMane(c, 64 + sx, 50 + bob, f);
            c.Body();
            // Fuel tank on its back (behind the body), with a yellow hazard band and a valve on top
            c.Add(Paint.RoundRect(23, 55 + bob * 0.5f, 12, 12, 3), Paint.Hex("7C8798"), Matter.Shiny);
            c.Add(Paint.RoundRect(17, 62 + bob * 0.5f, 24, 43, 10), tank, Matter.Shiny);
            c.Flush();
            c.Fill(Paint.RoundRect(17, 78 + bob * 0.5f, 24, 9, 1), Paint.Hex("FFC928"));

            // Feet, round belly
            c.Add(Paint.Ellipse(50, 114, 11, 6.5f), fur);
            c.Add(Paint.Ellipse(78, 114, 11, 6.5f), fur);
            c.Add(Paint.Ellipse(64 + sx * 0.4f, 92 + bob * 0.5f, 27 + bob * 0.3f, 23 - bob * 0.2f), fur);
            c.Flush();
            c.Patch(Paint.Ellipse(66 + sx * 0.4f, 96 + bob * 0.5f, 16, 14), light);
            c.Limb(Paint.Hex("5B6478"), 4.5f, 40, 77 + bob * 0.5f, 56, 87 + bob * 0.5f, 84, 91 + bob * 0.5f);   // hose

            FlameBearBody(c, sx, bob);
            c.Head(64 + sx, 75 + bob);
            // Head, tilted a little with the sway; red headband tied at the back (Chi Pheo style)
            var hx = 64 + sx;
            var hy = 50 + bob;
            c.Add(Paint.Ellipse(hx - 24, hy - 18, 9, 9), fur);
            c.Add(Paint.Ellipse(hx + 24, hy - 18, 9, 9), fur);
            c.Add(Paint.Ellipse(hx, hy, 30, 26), fur);
            c.Flush();
            c.Patch(Paint.Ellipse(hx - 24, hy - 18, 4.5f, 4.5f), light);
            c.Patch(Paint.Ellipse(hx + 24, hy - 18, 4.5f, 4.5f), light);
            var band = Paint.Hex("3A2A3A");
            c.Add(Paint.Smooth(hx - 31, hy - 12, hx, hy - 18, hx + 31, hy - 12, hx + 30, hy - 4, hx, hy - 9, hx - 30, hy - 4), band);
            c.Flush();
            c.Add(Paint.Poly(hx - 28, hy - 12, hx - 42, hy - 20, hx - 40, hy - 8), band);   // knot tails
            c.Add(Paint.Poly(hx - 28, hy - 10, hx - 44, hy - 4, hx - 36, hy + 2), band);
            c.Flush();
            FlameBearHorns(c, hx, hy);
            // Muzzle, big red drunk nose, droopy eyes
            c.Patch(Paint.Ellipse(hx + 6, hy + 10, 15, 11), light);
            c.Add(Paint.Ellipse(hx + 8, hy + 5, 6, 4.5f), Paint.Hex("FF4238"), Matter.Shiny);
            c.FlushThin(0.6f);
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
            else c.Laugh(hx + 7, hy + 12.5f, 11, 5);
            // Strong drunk blush
            c.Blush(hx - 16, hy + 10);
            c.Blush(hx + 24, hy + 9);

            c.Whole();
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
            var robe = T("F2A230", "D8482E", "4A8AE0", "8A46C8", "FFF8EA");
            var sash = T("C9561E", "FFC42E", "FFF4E0", "FFC42E", "FFB01E");
            var wood = T("A8482A", "8A5A2A", "2F6FA8", "B8242E", "FFC42E");
            var hit = f == 2;
            var sway = f == 1 ? 1f : 0f;

            MonkBack(c, 46 + sway);
            // Crossed legs: a wide robe base, feet tucked in
            c.Add(Paint.Ellipse(58, 106, 40, 14), robe);
            c.Add(Paint.Ellipse(38, 108, 9, 5), skin);
            c.Add(Paint.Ellipse(76, 110, 9, 5), skin);
            // Body in the robe, sash over one shoulder
            c.Add(Paint.Smooth(36, 104, 38, 76 + sway, 58, 66 + sway, 78, 76 + sway, 82, 104), robe);
            c.Flush();
            c.Fill(Paint.Poly(44, 70 + sway, 54, 66 + sway, 80, 100, 70, 104), sash);
            c.Line(Paint.Darker(robe, 0.2f), 2f, 40, 104, 58, 112, 78, 106);

            MonkBase(c);
            // Wooden fish drum in front (round, with a carved mouth slit)
            c.Add(Paint.Ellipse(100, 106, 17, 13), wood);
            c.Flush();
            c.Line(T("5A2414", "4A2A14", "143A66", "5A0E20", "A85A0E"), 3f, 88, 104, 104, 101, 114, 106);
            c.Shine(96, 99, 7, 3, 110);
            if (hit)
            {
                // Little impact lines
                c.Line(Paint.Hex("FFE680"), 2.5f, 110, 84, 114, 78);
                c.Line(Paint.Hex("FFE680"), 2.5f, 118, 90, 125, 87);
                c.Line(Paint.Hex("FFE680"), 2.5f, 100, 82, 100, 75);
            }

            MonkBody(c, sway);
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

            MonkHat(c, hy);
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
            var shirt = T("A8622C", "3F9A4E", "2F78D0", "4A4666", "FFC42E");
            var pants = T("4A5684", "7A5A3A", "E8E0D0", "2E2A40", "C8242E");
            var throwing = f == 4;
            var hic = f == 5;
            float[] leanX = { 0f, 3f, 1f, -3f };
            float[] leanY = { 0f, 1.5f, 3f, 1.5f };
            var lx = f <= 3 ? leanX[f] : throwing ? 4f : -2f;
            var ly = f <= 3 ? leanY[f] : 0f;

            c.Body();
            DrunkBack(c, lx, ly);
            // Legs apart (unsteady), bare feet
            c.Add(Paint.Ellipse(46, 116, 9, 5), skin);
            c.Add(Paint.Ellipse(80, 116, 9, 5), skin);
            c.Add(Paint.Poly(42, 96, 56, 96, 52, 114, 40, 114), pants);
            c.Add(Paint.Poly(70, 96, 84, 96, 86, 114, 74, 114), pants);
            c.Flush();
            // Torso in an open brown peasant shirt
            c.Add(Paint.RoundRect(42 + lx * 0.5f, 68 + ly, 44, 32, 11), shirt);
            c.Flush();
            c.Patch(Paint.Smooth(56 + lx * 0.5f, 69 + ly, 73 + lx * 0.5f, 69 + ly, 69 + lx * 0.5f, 84 + ly, 65 + lx * 0.5f, 92 + ly, 60 + lx * 0.5f, 84 + ly), skin);   // open shirt
            c.Add(Paint.RoundRect(41 + lx * 0.5f, 90 + ly * 0.6f, 46, 9, 4), T("E8352E", "F0B830", "E8352E", "B45AFF", "FFFFFF"));   // red sash
            c.Add(Paint.Spike(48 + lx * 0.5f, 94 + ly * 0.6f, 56 + lx * 0.5f, 96 + ly * 0.6f, 44 + lx, 112, 0.1f), T("E8352E", "F0B830", "E8352E", "B45AFF", "FFFFFF"));
            c.Flush();

            DrunkBody(c, lx, ly);
            c.Head(64 + lx, 70 + ly);
            // Head: shaved, stubble, red nose and cheeks, scar, sleepy eyes, crooked grin
            var hx = 64 + lx;
            var hy = 46 + ly;
            c.Add(Paint.Ellipse(hx, hy, 25, 24), skin);
            c.Add(Paint.Ellipse(hx - 24, hy + 2, 5, 7), skin);
            c.Flush();
            // Messy black topknot tied with a red cord, sideburns
            var hair = T("3B2A48", "3B2A48", "C8401E", "7A3FE0", "F4F0FF");
            if (lv < 5)
            {
            c.Add(Paint.Spike(hx - 12, hy - 20, hx + 4, hy - 24, hx - 16, hy - 40, 0.2f), hair);
            c.Add(Paint.Spike(hx - 8, hy - 21, hx + 8, hy - 22, hx + 6, hy - 42, -0.15f), hair);
            }
            c.Add(Paint.Smooth(hx - 26, hy + 2, hx - 25, hy - 14, hx - 8, hy - 26, hx + 12, hy - 25, hx + 25, hy - 10,
                hx + 14, hy - 13, hx + 4, hy - 11, hx - 8, hy - 13, hx - 17, hy - 6, hx - 20, hy + 5), hair);
            c.Flush();
            if (lv < 5) c.Add(Paint.RoundRect(hx - 9, hy - 27, 16, 6, 3), T("FF3B34", "FF3B34", "FFC42E", "FFC42E", "FF3B34"));
            c.Flush();
            c.Blush(hx - 10, hy + 9);
            c.Blush(hx + 18, hy + 9);
            c.Line(Paint.Hex("C2503E"), 2f, hx - 19, hy + 2, hx - 11, hy + 11);             // scar
            c.Line(Paint.Hex("C2503E"), 1.6f, hx - 18, hy + 8, hx - 13, hy + 5);
            // Half-closed drunk eyes (heavy lids)
            foreach (var ex in new[] { hx - 3, hx + 15 })
            {
                c.Eye(ex, hy, 5f, 5f, 0.4f, 0.5f);
                c.Patch(Paint.Pie(ex, hy - 1, 7.6f, 180, 180), skin);
                c.Line(Paint.Ink, 2.4f, ex - 7, hy - 1, ex + 7, hy - 1);
            }
            c.Add(Paint.Ellipse(hx + 7, hy + 6.5f, 5.4f, 4.6f), Paint.Hex("FF5A48"), Matter.Shiny);   // red nose
            c.FlushThin(0.5f);
            if (hic)
            {
                c.Fill(Paint.Ellipse(hx + 8, hy + 16, 4, 4), Paint.Hex("7A2E26"));          // "hic!" mouth
                using (var bubble = new SolidBrush(Color.FromArgb(200, 255, 255, 255))) c.G.FillEllipse(bubble, hx + 20, hy - 30, 14, 14);
                using (var pen = new Pen(Paint.Ink, 1.5f)) c.G.DrawEllipse(pen, hx + 20, hy - 30, 14, 14);
            }
            else c.Laugh(hx + 7, hy + 13, 13, 5);

            DrunkHat(c, hx, hy);
            c.Whole();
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
        var glass = T("3FBF4A", "38A8E8", "FF5A3A", "B84FF0", "FFC42E");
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
            var tunic = robin ? Paint.Hex("3F8F36") : T("9A6234", "3F86E0", "B8322A", "4A4468", "FFF8EA"); // Robin in green, the plain archer in brown
            var pants = robin ? Paint.Hex("5A3E26") : T("4E3A2A", "3A4A78", "4E2A2A", "2E2A40", "C83A2E");
            var wood = T("9A5A2A", "E8D0A0", "E03A2A", "A84FF0", "FFB01E");
            var straw = T("EED9A0", "F4E4B4", "E04A34", "4A4070", "FFC42E");
            var ult = robin && f == 6;
            var shooting = f == 4 || ult;
            var blink = f == 5;
            if (ult)
                using (var glow = new SolidBrush(Color.FromArgb(90, 140, 255, 110))) c.G.FillEllipse(glow, 6, 8, 116, 116);
            float[] bobs = { 0f, 1f, 2f, 1f };
            var by = f <= 3 ? bobs[f] : 0f;

            c.Body();
            if (robin) RobinBack(c, by);
            else ArcherBack(c, by);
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

            if (robin) RobinArmor(c, by);
            else ArcherBody(c, by);
            c.Head(64, 78 + by);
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
                c.Fill(Paint.Poly(hx - 44, brimY, hx + 44, brimY, hx + 40, brimY + 3, hx - 40, brimY + 3), T("B08A48", "4A7AC0", "8A1E1E", "2A2244", "D8800E"));
                c.Shine(hx - 8, top + 18, 8, 3, 110);
                ArcherHat(c, hx, top, brimY);
            }

            c.Whole();
            // Bow in front (bulging forward; raised high and glowing in the ultimate), string, arms
            var gripX = 102f;
            var gripY = ult ? 66f : 80f + by;
            if (ult)
                using (var aura = new Pen(Color.FromArgb(150, 170, 255, 120), 14f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    c.G.DrawArc(aura, gripX - 24, gripY - 28, 24, 56, -75, 150);
            using (var ink = new Pen(Paint.Ink, 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                c.G.DrawArc(ink, gripX - 24, gripY - 28, 24, 56, -75, 150);
            using (var bow = new Pen(ult ? Paint.Hex("B8FF7A") : robin ? Paint.Hex("5FD84A") : wood, 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                c.G.DrawArc(bow, gripX - 24, gripY - 28, 24, 56, -75, 150);
            var endX = gripX - 12 + 12 * (float)Math.Cos(75 * Math.PI / 180);
            var endTop = gripY - 28 * (float)Math.Sin(75 * Math.PI / 180);
            var endBottom = gripY + 28 * (float)Math.Sin(75 * Math.PI / 180);
            if (robin) RobinBowTips(c, endX, endTop, endBottom);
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
            c.Body();
            RocketeerBack(c, by);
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

            RocketeerArmor(c, by);
            c.Head(64, 77 + by);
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
            RocketeerHelmet(c, hx, hy);
            // Goggles: strap + two big dark round lenses with gold rims
            c.Limb(Paint.Hex("6A4030"), 4f, hx - 23, hy + 1, hx + 22, hy + 1);
            foreach (var lx in new[] { hx + 3f, hx + 17f })
            {
                c.Add(Paint.Ellipse(lx, hy + 0.5f, 9f, 8.6f), Paint.Hex("FFC02E"), Matter.Shiny);
                c.Flush();
                c.FillFlat(Paint.Ellipse(lx, hy + 0.5f, 6.7f, 6.4f), Paint.Ink);
                c.Gradient(Paint.Ellipse(lx, hy + 0.5f, 5.9f, 5.6f), Paint.Hex("0C4FB8"), Paint.Hex("5BE8FF"), 90f);
                using (var glint = new SolidBrush(Color.FromArgb(blink ? 255 : 170, 255, 255, 255)))
                {
                    c.G.FillEllipse(glint, lx - 3.5f, hy - 3f, blink ? 5f : 3.5f, blink ? 4f : 3f);
                    if (blink) c.G.FillEllipse(glint, lx + 1f, hy + 1.5f, 2f, 2f);
                }
            }
            // Grin
            c.Laugh(hx + 9, hy + 11, 11, 4.5f);

            c.Whole();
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
            c.Limb(Paint.Hex("4A5470"), 20f, bx0, by0, bx1, by1);
            foreach (var t in new[] { 0.25f, 0.75f })
            {
                var x = bx0 + (bx1 - bx0) * t;
                var y = by0 + (by1 - by0) * t;
                c.Line(Gold, 6f, x - 1.6f, y - 9.4f, x + 1.6f, y + 9.4f);
            }
            c.Add(Paint.Ellipse(bx0 - 6, by0, 5f, 10.5f), Paint.Hex("7C8798"), Matter.Shiny);       // back end
            c.Flush();
            c.FillFlat(Paint.Ellipse(bx0 - 6.5f, by0, 3f, 7.5f), Paint.Ink);
            // Sight + grip with the hand
            c.Add(Paint.RoundRect(87 + kick, by1 - 17, 10, 8, 2), Paint.Hex("7C8798"), Matter.Shiny);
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

            BuddhaArms(c, bright);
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
            BuddhaCrown(c, hx, hy);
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
    // White arrow pointing right with an ink outline (HUD warning arrow, tinted by the UI).
    // Home screen icons (white, tinted in the UI): ui_gear (settings), ui_energy (lightning bolt), ui_lock.
    // ---------- Gear (Home > Trang bị): one picture per slot, own colors ----------
    // ui_equip_weapon (cutlass), _helmet (bandana), _armor (sailor vest), _gloves, _boots, _necklace (shell pendant).

    // ui_tutorial_hand: white cartoon glove pointing up, fingertip at (70, 16) = (0.27, 0.94) of the picture.
    // ui_tutorial_panel: white rounded box for the tutorial text (tinted in Unity, 9-sliced with a 40 px border).
    // Filled shape with a thick ink border.
    // ---------- Shop (Home > Cửa hàng): own colors, not tinted ----------
    // ui_shop_gems_1..6: gem packs, from a few gems to a chest full. ui_shop_gold_1..3: patrol gold offers.

    // The ui_gem diamond, centred on (cx, cy), `size` wide.
    // A heap of gems: `rows` rows, the bottom one widest; bottom edge at baseY. Back rows are drawn first.
    // A gold coin seen from the front (like ui_gold), centred, `d` across.
    // A coin lying flat (an ellipse with its edge), centred on (cx, cy), `w` across.
    // A stack of `count` flat coins, bottom coin centred at (cx, bottomY).
    // A heap of flat coins (rows, bottom widest), bottom edge at baseY.
    // A cloth sack (open top, rope at the neck); bottom at `bottom`.
    // Open chest: lid (tilted back) and the inside, drawn before what is in it.
    // Chest box in front of what is in it.
    // Enhance tab + talent icons (Home > Cường hóa): own colors, not tinted.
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
            c.Line(Paint.Hex("BFE4FF"), 3f, 70, 82, 76, 76);
            c.Line(Paint.Hex("BFE4FF"), 3f, 80, 86, 86, 80);
            c.Save(P("item_shoes"));
        }
        // Horseshoe magnet with silver tips
        using (var c = new Canvas(128, 128, 3.5f))
        {
            var red = Paint.Hex("E8443A");
            var u = Paint.Poly(24, 96, 24, 42, 46, 18, 82, 18, 104, 42, 104, 96, 80, 96, 80, 52, 70, 42, 58, 42, 48, 52, 48, 96);
            c.Add(u, red);
            c.Add(Paint.RoundRect(24, 92, 24, 18, 3), Paint.Hex("D9DEE6"));
            c.Add(Paint.RoundRect(80, 92, 24, 18, 3), Paint.Hex("D9DEE6"));
            c.Flush();
            // pull sparks
            c.Line(Paint.Hex("FFD24A"), 3f, 30, 118, 26, 124);
            c.Line(Paint.Hex("FFD24A"), 3f, 64, 116, 64, 124);
            c.Line(Paint.Hex("FFD24A"), 3f, 98, 118, 102, 124);
            c.Save(P("item_magnet"));
        }
        // Heart
        using (var c = new Canvas(128, 128, 3.5f))
        {
            c.Add(HeartPath(64, 62, 1.02f), Paint.Hex("FF4D6D"));
            c.Flush();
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
            flask.AddPath(Paint.Facet(64, 80, 40, 38, 8), false);
            flask.FillMode = FillMode.Winding;
            c.Add(flask, Paint.Hex("DDF3FF"));                                                                   // glass
            c.Flush();
            c.Fill(Paint.Poly(27, 72, 101, 72, 101, 94.5f, 79.5f, 115, 48.5f, 115, 27, 94.5f), Paint.Hex("3CD670"));                          // liquid
            c.Fill(Paint.Poly(27, 72, 101, 72, 101, 78, 27, 78), Paint.Hex("7CF2A2"));                           // surface
            var plus = new GraphicsPath();
            plus.AddPath(Paint.RoundRect(59, 76, 10, 28, 3), false);
            plus.AddPath(Paint.RoundRect(50, 85, 28, 10, 3), false);
            plus.FillMode = FillMode.Winding;
            c.Fill(plus, Color.White);
            c.Save(P("item_regen"));
        }
        // Armor: silver breastplate (tapered), domed shoulder guards on top, gold trim
        using (var c = new Canvas(128, 128, 3.5f))
        {
            var steel = Paint.Hex("C9D3E0");
            var dark = Paint.Hex("98A6BB");
            c.Add(Paint.Poly(32, 28, 50, 22, 64, 34, 78, 22, 96, 28, 94, 66, 84, 100, 64, 114, 44, 100, 34, 66), steel); // plate
            c.Flush();
            c.Add(Paint.Poly(10, 42, 14, 28, 26, 21, 40, 23, 50, 42), dark);                                                       // left shoulder dome
            c.Add(Paint.Poly(118, 42, 114, 28, 102, 21, 88, 23, 78, 42), dark);                                                       // right shoulder dome
            c.Flush();
            c.Line(Paint.Hex("F2B632"), 4f, 50, 24, 64, 36, 78, 24);                                              // neck trim
            c.Line(Paint.Hex("F2B632"), 4f, 46, 100, 64, 111, 82, 100);                                           // bottom trim
            c.Line(Paint.Hex("8F9DB3"), 3f, 64, 40, 64, 104);                                                     // center ridge
            c.Line(Paint.Hex("8F9DB3"), 2.5f, 40, 64, 56, 70);
            c.Line(Paint.Hex("8F9DB3"), 2.5f, 88, 64, 72, 70);
            c.Line(Color.FromArgb(150, 255, 255, 255), 3f, 18, 38, 30, 30);                                       // shoulder shine
            c.Line(Color.FromArgb(150, 255, 255, 255), 3f, 82, 38, 94, 30);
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
        var wood = T("9C6233", "7A8AA0", "8A3A2A", "3A3650", "FFC42E");
        var iron = T("C9D1DC", "E8EEF8", "FFB03A", "FF4A4A", "FFFFFF");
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
            mx - px * w, my - py * w, bx - px * w, by - py * w), T("DCE6F2", "BFE0FF", "FFD8C8", "E8F2FF", "C89AFF"));
        c.Flush();
        c.Line(Color.FromArgb(200, 255, 255, 255), 1.6f, bx + dx * 4 + px * 1.2f, by + dy * 4 + py * 1.2f,
            mx + px * 1.2f, my + py * 1.2f);
        c.Limb(T("F2B632", "2F7BE8", "F2B632", "3A62D8", "FFD23A"), 5, x + px * 9, y + py * 9, x - px * 9, y - py * 9);  // guard
    }

    // ---------- Slash effect: a sword slash sweeping the 120-degree fan, centered on the image, pointing right ----------
    // White so the game can tint it. The blade sweeps from -60 (bottom) to +60 (top): a bright crescent at the rim
    // (thickest at the blade, thin at its tail) leaves a soft trail over the fan it has swept, brightest just behind
    // the blade and toward the rim. No hard lines on the fan's sides.
    // 0-3 = the sweep, 4-5 = the trail fading after the cut.
    static float Smooth01(float t)
    {
        t = Math.Max(0f, Math.Min(1f, t));
        return t * t * (3f - 2f * t);
    }

    // Rim band from angle a0 (tail) to a1 (blade): thin at the tail, thickest near the blade, sharp at the blade.
    // ---------- Companion: turtle mage (faces right) ----------
    // 0-3 = idle loop (breathing, gem glow pulsing), 4 = cast (staff thrust forward, gem flaring), 5 = blink.
    static void Turtle(int f)
    {
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = T("8FD48A", "7CCBE0", "F2B878", "A89AE0", "F8E4A8");
            var shell = T("3E9B5A", "2F78D0", "D8482E", "4A3890", "F0A81E");
            var plate = T("6CC27A", "6CC8F4", "FF9A3E", "8A62E8", "FFE27A");
            var hat = T("7A4FD8", "2456D0", "C8281E", "3A2C78", "FFFFFF");
            var gem = T("D86BFF", "4FE0FF", "FFB02E", "FF4FA8", "FF5AB8");
            var cast = f == 4;
            var blink = f == 5;
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            int[] glow = { 70, 100, 130, 100 };
            var bob = f <= 3 ? breathe[f] : 0f;
            var lean = cast ? 3f : 0f;

            // Staff behind the arm: upright when idle, thrust forward when casting.
            float sx0 = cast ? 98 : 108, sy0 = 112, sx1 = cast ? 118 : 110, sy1 = cast ? 46 : 50 + bob;
            c.Limb(T("8A5A30", "5A7AA0", "7A2A1E", "3A3450", "FFC42E"), 5, sx0, sy0, sx1, sy1 + 6);

            TurtleBack(c, bob);
            // Feet, shell, belly rim
            c.Add(Paint.Ellipse(40, 110, 9, 6), skin);
            c.Add(Paint.Ellipse(74, 112, 9, 6), skin);
            c.Add(Paint.Ellipse(26, 96 + bob * 0.5f, 7, 5), skin);  // little tail
            c.Add(Paint.Ellipse(56, 90 + bob * 0.5f, 32, 24 - bob * 0.3f), shell);
            c.Flush();
            c.Patch(Paint.Ellipse(56, 82 + bob * 0.5f, 10, 8), plate);
            c.Patch(Paint.Ellipse(40, 90 + bob * 0.5f, 8, 7), plate);
            c.Patch(Paint.Ellipse(72, 90 + bob * 0.5f, 8, 7), plate);
            c.Patch(Paint.Ellipse(56, 99 + bob * 0.5f, 9, 5), plate);
            c.Fill(Paint.RoundRect(36, 103 + bob * 0.5f, 40, 6, 3), Paint.Hex("F2E2A6"));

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

            TurtleFace(c, hx, hy);
            // Wizard hat with a star, tip flopping back
            c.Add(Paint.Smooth(hx - 16, hy - 10, hx - 4, hy - 34, hx - 14, hy - 50, hx - 2, hy - 44, hx + 8, hy - 26, hx + 16, hy - 10), hat);
            c.Add(Paint.Ellipse(hx, hy - 10, 21, 5), hat);
            c.Flush();
            TurtleHat(c, hx, hy);

            // Arm holding the staff
            c.Limb(skin, 8, 74 + lean, 86 + bob * 0.5f, cast ? 104 : 108, cast ? 80 : 86 + bob * 0.5f);

            // Gem on top of the staff with a glow
            var ga = cast ? 200 : glow[Math.Min(f, 3)];
            using (var b = new SolidBrush(Paint.Alpha(Paint.Light(gem, 0.6f), ga)))
            {
                var gr = cast ? 15f : 10f;
                c.G.FillEllipse(b, sx1 - gr, sy1 - gr, gr * 2, gr * 2);
            }
            c.Add(Paint.Ellipse(sx1, sy1, 5.5f + Math.Max(1, lv) * 0.6f, 5.5f + Math.Max(1, lv) * 0.6f), gem);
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
    // Magic explosion, centered, filling the image at its largest:
    // 0 = bright flash, 1 = big starry burst, 2 = ring of puffs, 3 = thin fading ring with sparkles.
    // ---------- Companion: little gunner (faces right; the gun is a separate sprite that aims) ----------
    // 0-3 = idle loop (breathing), 4 = blink.
    static void Gunner(int f)
    {
        Canvas.OwnColors = lv <= 1;
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = Paint.Hex(lv <= 1 ? "D9A67E" : "F6C9A0");
            var camo = T("5C6B4A", "E0B45E", "6E8A46", "4A5068", "F4F2FA");
            var camoDark = T("49573C", "A87A3A", "4A6230", "2E3246", "3A3456");
            var camoLight = T("7C8A62", "F6DC9A", "A8C070", "6E7690", "FFFFFF");
            var boots = Paint.Hex("4A3A32");
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var blink = f == 4;

            c.Body();
            GunnerBack(c, bob);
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

            GunnerBody(c, bob);
            c.Head(64, 75 + bob);
            // Head
            var hy = 50 + bob;
            c.Add(Paint.Ellipse(64, hy, 28, 25), skin);
            c.Flush();
            // Camo helmet: dome + brim, with patches and a chin strap
            if (lv <= 2 || lv == 4)
            {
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

            }
            GunnerHat(c, hy);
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
            if (lv < 5) FaceMask(c, 64, hy, 28, 25, T("2E2C30", "9A3028", "2C2A30", "3A3C52", "FFFFFF"));
            else c.Laugh(70, hy + 14, 12, 5.5f);

            c.Whole();
            // Hands in front, where the gun is held
            c.Add(Paint.RoundRect(74, 80 + bob, 12, 12, 4), Paint.Hex("2E2C30"));
            c.Add(Paint.RoundRect(85, 78 + bob, 11, 12, 4), Paint.Hex("2E2C30"));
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
            var metal = T("3F4652", "A8803E", "4E6B3A", "5A6078", "FFC42E");
            var dark = T("262B33", "5A4224", "262B33", "B8242E", "B8720E");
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
        Canvas.Sclera = Blank;
        using (var c = new Canvas(128, 128, 3f))
        {
            var skin = T("6FCF5B", "4ECBA8", "3F86F4", "F0604A", "FFC93A");
            var belly = T("E9F5B8", "E8FCDC", "FFE766", "FFE4C4", "FFF9DC");
            var wood = T("9A6234", "C8903E", "5E78A8", "4A4666", "FFFFFF");
            float[] breathe = { 0f, 1.2f, 2.4f, 1.2f };
            var bob = f <= 3 ? breathe[f] : 0f;
            var shot = f == 4;
            var blink = f == 5;

            c.Body();
            FrogBack(c, bob);
            // Back leg + feet
            c.Add(Paint.Ellipse(42, 108, 14, 9), skin);
            c.Add(Paint.Ellipse(50, 116, 11, 5), skin);
            c.Add(Paint.Ellipse(78, 116, 11, 5), skin);
            // Round body
            c.Add(Paint.Ellipse(62, 92 + bob * 0.5f, 26, 22 - bob * 0.3f), skin);
            c.Flush();
            c.Patch(Paint.Ellipse(66, 96 + bob * 0.5f, 16, 14), belly);
            FrogBody(c, bob);
            // Little red scarf
            c.Add(Paint.Spike(48, 74 + bob, 42, 78 + bob, 26, 90 + bob, 0.15f), T("E02F36", "E08A1E", "D8A81E", "2A2440", "C82A3E"));
            c.Add(Paint.RoundRect(39, 68 + bob, 48, 11, 5.5f), T("FF4038", "FFB02E", "FFD03A", "3A3456", "FF4A5E"));
            c.Flush();

            c.Head(64, 77 + bob);
            // Head: wide with two eye bumps on top
            var hy = 54 + bob;
            c.Add(Paint.Ellipse(64, hy, 30, 20), skin);
            c.Add(Paint.Ellipse(52, hy - 16, 11, 11), skin);
            c.Add(Paint.Ellipse(78, hy - 16, 11, 11), skin);
            c.Flush();
            c.Patch(Paint.Ellipse(66, hy + 9, 21, 9), belly);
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
            c.Laugh(68, hy + 4, 20, 8);   // small cheerful smile
            c.Blush(44, hy + 4);
            c.Blush(88, hy + 4);

            FrogHat(c, hy);
            c.Whole();
            // Slingshot: big Y-shaped wooden fork with a rubber band, held in front (s = size; 1 = the old tiny one).
            const float s = 2.5f;
            float hx = shot ? 104 : 98, hy2 = shot ? 96 : 100 + bob * 0.5f;    // hand on the handle
            float jy = hy2 - 11 * s;                                           // where the fork splits
            float ty = hy2 - 22 * s;                                           // top of the prongs
            float half = 7 * s;                                                // prong spread
            c.Limb(wood, 4 * s * 0.9f, hx, hy2 + 4, hx, jy);
            c.Limb(wood, 3.2f * s * 0.9f, hx, jy, hx - half, ty);
            c.Limb(wood, 3.2f * s * 0.9f, hx, jy, hx + half, ty);
            var band = Paint.Hex("FF4A3A");
            if (shot) c.Limb(band, 3.6f, hx - half, ty, hx + half, ty);   // snapped straight after the shot
            else
            {
                c.Limb(band, 3.6f, hx + half, ty, hx - 15, jy + 6);       // pulled back to the chest
                c.Limb(band, 3.6f, hx - half, ty, hx - 15, jy + 6);
                c.Add(Paint.Ellipse(hx - 15, jy + 6, 6, 6), Paint.Hex("FF8A1E"), Matter.Shiny); // pellet in the pouch
                c.Flush();
            }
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
    // ---------- Jungle (chapter 2 scenery): ground tile + props ----------
    // Seamless mossy forest floor: soft green blotches, mud patches, fallen leaves, grass blades.
    // Big tropical tree: twisted trunk with roots, layered round canopy, a hanging vine.
    // Carnivorous plant: open jaws with teeth on a stem.
    // Spider web lying on the ground (flat prop).
    // A small pile of fallen leaves (flat prop).
    // A patch of small tropical flowers (flat prop).
    // ---------- Seamless sand tile ----------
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
    const int LoadW = 1440, LoadH = 2560;

    // Runs a sprite drawing (which saves one or more canvases) at `scale` and returns its first picture.
    static Bitmap Capture(float scale, Action draw)
    {
        var flat = Canvas.Flat;
        var own = Canvas.OwnColors;
        Canvas.OwnColors = false;
        Canvas.Flat = true;   // the characters and props placed in big pictures look like the ones in the run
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
            Canvas.Flat = flat;
            Canvas.OwnColors = own;
            Canvas.Scale = 1f;
            Canvas.Captured = null;
        }
    }

    // Same for a character: with the blocky shapes, small eyes and muted colors of the run.
    static Bitmap Figure(float scale, Action draw)
    {
        Paint.Boxy = true;
        Canvas.OwnColors = false;
        try { return Capture(scale, draw); }
        finally { Paint.Boxy = false; }
    }

    // Set as Canvas.Sclera: small blank white eyes with a dot (animals and monsters); people have two dark dots.
    static readonly Color Blank = Color.FromArgb(255, 255, 243, 192);

    // Lower half of a head covered by a mask or scarf. (cx, hy) = middle of the head, rx / ry its half size.
    static void FaceMask(Canvas c, float cx, float hy, float rx, float ry, Color color)
    {
        c.Add(Paint.Poly(cx - rx - 0.5f, hy + 11, cx, hy + 13.5f, cx + rx + 0.5f, hy + 11, cx + rx, hy + ry * 0.75f, cx + rx * 0.72f, hy + ry + 1.5f, cx - rx * 0.72f, hy + ry + 1.5f, cx - rx, hy + ry * 0.75f), color, Matter.Cloth);
        c.Flush();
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

}
