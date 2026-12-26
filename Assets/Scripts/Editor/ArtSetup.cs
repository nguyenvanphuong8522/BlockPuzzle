using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Survivor;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

// Menu "Survivor/Setup Art & Audio": configures import settings, builds the sprite atlas and fills
// SpriteCatalog / AudioCatalog from file names. Run it again after adding or replacing art.
//
// File naming:
//   Assets/Art/Sprites/player_0.png, player_1.png ...          player animation frames
//   Assets/Art/Sprites/enemy3_starfish_0.png ...               enemy type 3 (GameConfig.Enemies order)
//   Assets/Art/Sprites/weapon_cannonball.png, weapon_anchor.png
//   Assets/Art/Sprites/pickup_pearl / chest / meat / magnet.png
//   Assets/Art/Sprites/deco_*.png                              beach props (rock, palm)
//   Assets/Art/Ground/ground_sand.png                          seamless ground tile
//   Assets/Audio/sfx_<name>.wav (sfx_enemy_die.wav = Sfx.EnemyDie), music_*.wav
public static class ArtSetup
{
    const string SpritesDir = "Assets/Art/Sprites";
    const string GroundPath = "Assets/Art/Ground/ground_sand.png";
    const string AudioDir = "Assets/Audio";
    const string AtlasPath = "Assets/Art/GameSprites.spriteatlasv2";
    const string UiAtlasPath = "Assets/Art/UiSprites.spriteatlasv2";
    const string UiDir = "Assets/Art/UI";
    const string SpriteCatalogPath = "Assets/Resources/SpriteCatalog.asset";
    const string AudioCatalogPath = "Assets/Resources/AudioCatalog.asset";
    const string GemPickupSettingsPath = "Assets/Resources/GemPickupSettings.asset";
    const string PlayerTuningPath = "Assets/Resources/PlayerTuning.asset";
    const string GunSettingsPath = "Assets/Resources/GunSettings.asset";

    static readonly (string name, float height)[] Decorations =
    {
        // Empty on purpose: props on the beach hide the experience gems. Add ("deco_palm", 3.8f) for example to bring one back.
    };

    [MenuItem("Survivor/Setup Art & Audio")]
    public static void Run()
    {
        AssetDatabase.Refresh();
        ConfigureSprites();
        ConfigureGround();
        ConfigureAudio();
        CreateAtlas();
        FillSpriteCatalog();
        FillAudioCatalog();
        LoadOrCreate<GemPickupSettings>(GemPickupSettingsPath); // created once with defaults, never overwritten
        LoadOrCreate<PlayerTuning>(PlayerTuningPath);
        LoadOrCreate<GunSettings>(GunSettingsPath);
        var drops = LoadOrCreate<Survivor.EnemyDropSettings>("Assets/Resources/EnemyDropSettings.asset"); // keeps edited values
        EditorUtility.SetDirty(drops);
        AssetDatabase.SaveAssets();
        Debug.Log("Survivor: art & audio setup done.");
    }

    // Re-links SpriteCatalog / AudioCatalog from file names without touching import settings.
    // Called automatically by ArtAutoSetup whenever art or audio files change.
    public static void RefreshCatalogs()
    {
        FillSpriteCatalog();
        FillAudioCatalog();
        AssetDatabase.SaveAssets();
    }

    static IEnumerable<string> Files(string dir, string pattern) =>
        Directory.Exists(dir)
            ? Directory.GetFiles(dir, pattern).Select(p => p.Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal)
            : Enumerable.Empty<string>();

    static void ConfigureSprites()
    {
        foreach (var path in Files(SpritesDir, "*.png"))
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 128;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
    }

    // Every ground tile in Assets/Art/Ground (beach sand, chapter grounds such as ground_jungle) repeats seamlessly.
    static void ConfigureGround()
    {
        foreach (var path in Files("Assets/Art/Ground", "*.png"))
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
    }

    static void ConfigureAudio()
    {
        foreach (var path in Files(AudioDir, "*.wav"))
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) continue;
            var settings = importer.defaultSampleSettings;
            var isMusic = Path.GetFileName(path).StartsWith("music", StringComparison.Ordinal);
            settings.loadType = isMusic ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = isMusic ? 0.6f : 0.8f;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = true;
            importer.SaveAndReimport();
        }
    }

    // One atlas for all sprites: they share one texture, so the renderer keeps them in a few draw calls.
    // GameSprites = every game sprite (Assets/Art/Sprites); UiSprites = the pictures the UI prefabs use (Assets/Art/UI),
    // kept apart so a prefab never pulls the big game atlas into its Addressables bundle, while the UI images still
    // share one texture (fewer UI draw calls).
    static void CreateAtlas()
    {
        CreateAtlas(AtlasPath, SpritesDir);
        FitOnePage(AtlasPath);
        CreateAtlas(UiAtlasPath, UiDir);
    }

    // All game sprites must share one texture (the World layer sorts by depth per texture), and they need up to 4096.
    // Compressed, that page takes about the memory of an uncompressed 2048 one.
    static void FitOnePage(string atlasPath)
    {
        if (!(AssetImporter.GetAtPath(atlasPath) is SpriteAtlasImporter importer)) return;
        // Mipmaps: the sprites are stored for tall phones; on a small canvas (web) they are drawn 3-4 times smaller and
        // would look jagged without them. Wider padding so neighbors do not bleed into the smaller levels.
        var packing = importer.packingSettings;
        packing.padding = 8;
        importer.packingSettings = packing;
        var texture = importer.textureSettings;
        texture.generateMipMaps = true;
        texture.filterMode = FilterMode.Trilinear;
        importer.textureSettings = texture;
        var platform = importer.GetPlatformSettings("DefaultTexturePlatform");
        platform.maxTextureSize = 4096;
        platform.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SetPlatformSettings(platform);
        importer.SaveAndReimport();
    }

    static void CreateAtlas(string atlasPath, string folder)
    {
        if (!File.Exists(atlasPath))
        {
            var atlas = new SpriteAtlasAsset();
            atlas.Add(new UnityEngine.Object[] { AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder) });
            SpriteAtlasAsset.Save(atlas, atlasPath);
            AssetDatabase.Refresh();
        }

        if (!(AssetImporter.GetAtPath(atlasPath) is SpriteAtlasImporter importer)) return;
        importer.packingSettings = new SpriteAtlasPackingSettings
        {
            blockOffset = 1, padding = 4, enableRotation = false, enableTightPacking = false
        };
        importer.textureSettings = new SpriteAtlasTextureSettings
        {
            readable = false, generateMipMaps = false, sRGB = true, filterMode = FilterMode.Bilinear
        };
        importer.includeInBuild = true;
        importer.SaveAndReimport();
    }

    static void FillSpriteCatalog()
    {
        var catalog = LoadOrCreate<SpriteCatalog>(SpriteCatalogPath);
        var enemyCount = new GameConfig().Enemies.Length;

        catalog.Player = new SpriteAnim { Frames = Frames("player_"), Fps = 8f };
        catalog.PlayerIdle = new SpriteAnim { Frames = Frames("hero_idle_"), Fps = 5f };
        catalog.Enemies = new SpriteAnim[enemyCount];
        for (var i = 0; i < enemyCount; i++)
            catalog.Enemies[i] = new SpriteAnim { Frames = Frames($"enemy{i}_"), Fps = 5f };

        catalog.HeroMarker = Single("ui_hero_marker");
        catalog.Gun = Single("weapon_gun");
        catalog.Monkey = new SpriteAnim { Frames = Frames("companion_monkey_"), Fps = 6f };
        catalog.Banana = Single("projectile_banana");
        catalog.Otter = new SpriteAnim { Frames = Frames("companion_otter_"), Fps = 6f };
        catalog.Pig = new SpriteAnim { Frames = Frames("companion_pig_"), Fps = 6f };
        catalog.Wukong = new SpriteAnim { Frames = Frames("companion_wukong_"), Fps = 6f };
        catalog.Staff = Single("projectile_staff");
        catalog.Plume = Single("fx_plume");
        catalog.Star = Single("ui_star");
        catalog.Bear = new SpriteAnim { Frames = Frames("companion_bear_"), Fps = 6f };
        catalog.Rifle = Single("weapon_rifle");
        catalog.Cowboy = new SpriteAnim { Frames = Frames("companion_cowboy_"), Fps = 6f };
        catalog.Gatling = new SpriteAnim { Frames = Frames("weapon_gatling_"), Fps = 30f };
        catalog.FlameBear = new SpriteAnim { Frames = Frames("companion_flamebear_"), Fps = 6f };
        catalog.Flamethrower = Single("weapon_flamethrower");
        catalog.Monk = new SpriteAnim { Frames = Frames("companion_monk_"), Fps = 3f };
        catalog.Drunk = new SpriteAnim { Frames = Frames("companion_drunk_"), Fps = 4f };
        catalog.FireBottle = Single("projectile_firebottle");
        catalog.Archer = new SpriteAnim { Frames = Frames("companion_archer_"), Fps = 6f };
        catalog.LightningOrb = new SpriteAnim { Frames = Frames("companion_lightningorb_"), Fps = 8f };
        catalog.LaserSoldier = new SpriteAnim { Frames = Frames("companion_lasersoldier_"), Fps = 6f };
        catalog.LaserRifle = Single("weapon_laserrifle");
        catalog.RedMech = new SpriteAnim { Frames = Frames("companion_redmech_"), Fps = 8f };
        catalog.Kangaroo = new SpriteAnim { Frames = Frames("companion_kangaroo_"), Fps = 7f };
        catalog.BoxingGlove = Single("projectile_boxingglove");
        catalog.StormOwl = new SpriteAnim { Frames = Frames("companion_stormowl_"), Fps = 8f };
        catalog.BoltKangaroo = new SpriteAnim { Frames = Frames("companion_boltkangaroo_"), Fps = 7f };
        catalog.Arrow = Single("projectile_arrow");
        catalog.FrogArcher = new SpriteAnim { Frames = Frames("companion_robinhood_"), Fps = 6f };
        catalog.Rocketeer = new SpriteAnim { Frames = Frames("companion_rocketeer_"), Fps = 5f };
        catalog.Rocket = Single("projectile_rocket");
        catalog.Boom = new SpriteAnim { Frames = Frames("fx_boom_"), Fps = 10f };
        catalog.Buddha = new SpriteAnim { Frames = Frames("companion_buddha_"), Fps = 3f };
        catalog.BuddhaPalm = Single("fx_buddha_palm");
        catalog.InkBlob = Single("projectile_ink");
        catalog.Fire = new SpriteAnim { Frames = Frames("fx_fire_"), Fps = 12f };
        catalog.Slash = new SpriteAnim { Frames = Frames("fx_slash_"), Fps = 20f };
        catalog.BossClaw = new SpriteAnim { Frames = Frames("fx_bossclaw_"), Fps = 1f };
        catalog.Turtle = new SpriteAnim { Frames = Frames("companion_turtle_"), Fps = 6f };
        catalog.MagicOrb = new SpriteAnim { Frames = Frames("projectile_orb_"), Fps = 10f };
        catalog.Blast = new SpriteAnim { Frames = Frames("fx_blast_"), Fps = 12f };
        catalog.Gunner = new SpriteAnim { Frames = Frames("companion_gunner_"), Fps = 6f };
        catalog.Smg = Single("weapon_smg");
        catalog.Frog = new SpriteAnim { Frames = Frames("companion_frog_"), Fps = 6f };
        catalog.Pellet = Single("projectile_pellet");
        catalog.LevelLooks = LevelLooks(catalog);
        catalog.FusionAura = new SpriteAnim { Frames = Frames("fx_aura_"), Fps = 9f };
        catalog.BarbedFence = Single("fx_barbed_fence");
        catalog.HealPlus = Single("fx_heal_plus");
        catalog.ItemShoes = Single("item_shoes");
        catalog.ItemMagnet = Single("item_magnet");
        catalog.ItemHeart = Single("item_heart");
        catalog.ItemSword = Single("item_sword");
        catalog.ItemRegen = Single("item_regen");
        catalog.ItemArmor = Single("item_armor");
        catalog.IconRing = Single("ui_icon_ring");
        catalog.MuzzleFlash = new SpriteAnim { Frames = Frames("fx_muzzle_"), Fps = 30f };
        catalog.MagicBolt = Single("weapon_cannonball");
        catalog.OrbitBlade = Single("weapon_anchor");
        catalog.Gem = Single("pickup_pearl");
        catalog.Chest = Single("pickup_chest");
        catalog.UiArrow = Single("ui_arrow");
        catalog.Decorations = Decorations.Select(d => Single(d.name)).ToArray();
        catalog.DecorationHeights = Decorations.Select(d => d.height).ToArray();
        catalog.Heal = Single("pickup_meat");
        catalog.Magnet = Single("pickup_magnet");

        catalog.GroundTile = AssetDatabase.LoadAssetAtPath<Texture2D>(GroundPath);
        catalog.GroundTileSize = 14f;
        catalog.SpriteScale = 1.5f;

        EditorUtility.SetDirty(catalog);
    }

    // Looks of levels 2-5: level2_monkey_0.png ..., level2_weapon_smg.png (Tools/AssetGen/ArtLevels.cs). An idle frame 3
    // without a file is the same picture as frame 1.
    static CompanionLook[] LevelLooks(SpriteCatalog c)
    {
        var all = new (CompanionKind kind, string name, SpriteAnim first, string weapon)[]
        {
            (CompanionKind.Monkey, "monkey", c.Monkey, null), (CompanionKind.SwordOtter, "otter", c.Otter, null),
            (CompanionKind.TurtleMage, "turtle", c.Turtle, null), (CompanionKind.Gunner, "gunner", c.Gunner, "weapon_smg"),
            (CompanionKind.SlingFrog, "frog", c.Frog, null), (CompanionKind.PigMace, "pig", c.Pig, null),
            (CompanionKind.BearRifle, "bear", c.Bear, "weapon_rifle"), (CompanionKind.Monk, "monk", c.Monk, null),
            (CompanionKind.ChiPheo, "drunk", c.Drunk, null), (CompanionKind.Archer, "archer", c.Archer, null),
            (CompanionKind.LightningOrb, "lightningorb", c.LightningOrb, null),
            (CompanionKind.LaserSoldier, "lasersoldier", c.LaserSoldier, "weapon_laserrifle"),
            (CompanionKind.KangarooBoxer, "kangaroo", c.Kangaroo, "projectile_boxingglove"),
            (CompanionKind.StormOwl, "stormowl", c.StormOwl, null),
        };
        var looks = new List<CompanionLook>();
        foreach (var (kind, name, first, weapon) in all)
            for (var level = 2; level <= Companion.MaxLevel; level++)
            {
                var frames = new Sprite[first.Frames.Length];
                for (var i = 0; i < frames.Length; i++)
                {
                    frames[i] = Single($"level{level}_{name}_{i}");
                    if (frames[i] == null && i == 3) frames[i] = frames[1];
                }
                if (frames.Length == 0 || frames.Any(f => f == null))
                {
                    Debug.LogWarning($"Survivor: level {level} look of {name} is missing pictures, level 1 is used.");
                    continue;
                }
                looks.Add(new CompanionLook
                {
                    Kind = kind, Level = level, Anim = new SpriteAnim { Frames = frames, Fps = first.Fps },
                    Weapon = weapon == null ? null : Single($"level{level}_{weapon}")
                });
            }
        return looks.ToArray();
    }

    static void FillAudioCatalog()
    {
        var catalog = LoadOrCreate<AudioCatalog>(AudioCatalogPath);
        var old = (catalog.Sounds ?? new AudioCatalog.Entry[0]).Where(e => e != null).ToDictionary(e => e.Id, e => e);

        var entries = new List<AudioCatalog.Entry>();
        foreach (Sfx id in Enum.GetValues(typeof(Sfx)))
        {
            var file = $"{AudioDir}/sfx_{SnakeCase(id.ToString())}.wav";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(file);
            if (clip == null) continue;
            entries.Add(new AudioCatalog.Entry
            {
                Id = id, Clip = clip,
                // Keep values you tuned; new sounds get defaults.
                Volume = old.TryGetValue(id, out var o) ? o.Volume : DefaultVolume(id),
                MaxVoices = o != null && o.MaxVoices > 0 ? o.MaxVoices : AudioService.DefaultMaxVoices(id),
                MinInterval = o != null ? o.MinInterval : 0f,
            });
        }
        catalog.Sounds = entries.ToArray();
        catalog.Music = Files(AudioDir, "music_*.wav").Select(AssetDatabase.LoadAssetAtPath<AudioClip>).FirstOrDefault();
        EditorUtility.SetDirty(catalog);
    }

    static float DefaultVolume(Sfx id) => id switch
    {
        Sfx.Hit => 0.45f,
        Sfx.Gem => 0.8f,
        Sfx.EnemyDie => 0.55f,
        Sfx.Shoot => 0.5f,
        _ => 0.8f
    };

    static string SnakeCase(string name) => Regex.Replace(name, "(?<!^)([A-Z])", "_$1").ToLowerInvariant();

    // Every picture of an animation in order. A companion without a frame 3 (the generator drops it when it equals frame 1)
    // gets frame 1 there.
    static Sprite[] Frames(string prefix)
    {
        var frames = Files(SpritesDir, prefix + "*.png").Select(AssetDatabase.LoadAssetAtPath<Sprite>).Where(s => s != null).ToList();
        if (prefix.StartsWith("companion_") && Single(prefix + "4") != null && Single(prefix + "3") == null && frames.Count > 3)
            frames.Insert(3, frames[1]);
        return frames.ToArray();
    }

    // Game sprites are in Assets/Art/Sprites (packed in the atlas); the few UI pictures the UI prefabs use directly are
    // in Assets/Art/UI (outside the atlas, see AddressablesDupeReport).
    static Sprite Single(string name) =>
        AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesDir}/{name}.png") ?? AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/UI/{name}.png");

    static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }
}
