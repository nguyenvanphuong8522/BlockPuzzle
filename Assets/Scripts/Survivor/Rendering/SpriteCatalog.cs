using System;
using UnityEngine;

namespace Survivor
{
    // A looping frame animation. One frame = a still sprite.
    [Serializable]
    public sealed class SpriteAnim
    {
        public Sprite[] Frames = new Sprite[0];
        public float Fps = 6f;

        public bool IsEmpty => Frames == null || Frames.Length == 0 || Frames[0] == null;

        // offset desyncs units of the same type so a crowd doesn't move in lockstep.
        public Sprite Frame(float time, int offset = 0)
        {
            var i = (int)(time * Fps) + offset;
            return Frames[(i % Frames.Length + Frames.Length) % Frames.Length];
        }
    }

    // What a companion looks like from one of its levels on (levels 2-5; level 1 is the companion's own slot).
    [Serializable]
    public sealed class CompanionLook
    {
        public CompanionKind Kind;
        public int Level = 2;
        [Tooltip("Same frames as the companion's own animation")]
        public SpriteAnim Anim = new SpriteAnim();
        [Tooltip("The weapon drawn separately in its hands. Empty = the level 1 one")]
        public Sprite Weapon;
    }

    // Where the art is plugged in. Edit Assets/Resources/SpriteCatalog.asset in the Inspector,
    // or run the menu "Survivor/Setup Art & Audio" to fill it from Assets/Art by file name.
    // Any empty slot falls back to the built-in colored shape.
    [CreateAssetMenu(menuName = "Survivor/Sprite Catalog", fileName = "SpriteCatalog")]
    public sealed class SpriteCatalog : ScriptableObject
    {
        [Header("Characters")]
        public SpriteAnim Player = new SpriteAnim();
        [Tooltip("Blue upside-down triangle floating over the hero, so you can tell them apart from companions")]
        public Sprite HeroMarker;
        [Tooltip("Standing still: frames 0-3 loop (breathing), last frame = blink")]
        public SpriteAnim PlayerIdle = new SpriteAnim();
        [Tooltip("Same order as GameConfig.Enemies")]
        public SpriteAnim[] Enemies = new SpriteAnim[0];

        [Header("Weapons")]
        public Sprite Gun;
        public SpriteAnim MuzzleFlash = new SpriteAnim();
        public Sprite MagicBolt;
        public Sprite OrbitBlade;

        [Header("Companions")]
        public SpriteAnim Monkey = new SpriteAnim();
        public Sprite Banana;
        [Tooltip("Frames 0-3 idle, 4 dash, 5 slash, 6 blink")]
        public SpriteAnim Otter = new SpriteAnim();
        public SpriteAnim Pig = new SpriteAnim();
        [Tooltip("Monkey king: 0-3 idle, 4 throw, 5 blink, 6 waiting for the staff")]
        public SpriteAnim Wukong = new SpriteAnim();
        [Tooltip("Pheasant plume on the monkey king's crown (base at the left edge), swayed by the game")]
        public Sprite Plume;
        public Sprite Staff;
        [Tooltip("Level stars on the upgrade cards (white, tinted by the UI)")]
        public Sprite Star;
        [Tooltip("Bear hunter: 0-3 idle, 4 blink, 5 reloading (the rifle is drawn separately)")]
        public SpriteAnim Bear = new SpriteAnim();
        public Sprite Rifle;
        [Tooltip("Cowboy: 0-3 idle, 4 blink (the gatling is drawn separately)")]
        public SpriteAnim Cowboy = new SpriteAnim();
        [Tooltip("Six-barrel gatling, frames cycled to spin the barrels")]
        public SpriteAnim Gatling = new SpriteAnim();
        [Tooltip("Monk: 0 chanting, 1 mouth closed, 2 striking the wooden fish")]
        public SpriteAnim Monk = new SpriteAnim();
        [Tooltip("Drunkard: 0-3 drunken wobble, 4 throw, 5 hiccup")]
        public SpriteAnim Drunk = new SpriteAnim();
        public Sprite FireBottle;
        [Tooltip("Archer in a conical straw hat: 0-3 idle, 4 shooting (string drawn), 5 blink")]
        public SpriteAnim Archer = new SpriteAnim();
        [Tooltip("Lightning orb: 0-3 crackling idle, 4 bright flash when it strikes")]
        public SpriteAnim LightningOrb = new SpriteAnim();
        [Tooltip("Laser soldier: 0-3 idle, 4 blink. Its rifle is Laser Rifle (points right).")]
        public SpriteAnim LaserSoldier = new SpriteAnim();
        public Sprite LaserRifle;
        [Tooltip("Red mech (fusion): 0-3 hovering, 4 firing (chest core blazing)")]
        public SpriteAnim RedMech = new SpriteAnim();
        [Tooltip("Kangaroo boxer: 0-3 bouncing idle, 4 punching, 5 blink")]
        public SpriteAnim Kangaroo = new SpriteAnim();
        [Tooltip("Red boxing-glove fist the kangaroo punches out (points right)")]
        public Sprite BoxingGlove;
        [Tooltip("Storm owl: 0-3 hovering, 4 calling the storm, 5 blink")]
        public SpriteAnim StormOwl = new SpriteAnim();
        [Tooltip("Bolt kangaroo (fusion of kangaroo + owl): 0-3 idle, 4 running, 5 punching, 6 blink")]
        public SpriteAnim BoltKangaroo = new SpriteAnim();
        [Tooltip("Robin Hood (fusion of frog + archer): 0-3 idle, 4 shooting, 5 blink, 6 ultimate (bow raised, glowing)")]
        public SpriteAnim FrogArcher = new SpriteAnim();
        [Tooltip("Drunken flame bear (fusion of bear + Chi Pheo): 0-3 idle, 4 blink, 5 firing")]
        public SpriteAnim FlameBear = new SpriteAnim();
        [Tooltip("Flamethrower (nozzle to the right)")]
        public Sprite Flamethrower;
        [Tooltip("Rocketeer (fusion of turtle + Chi Pheo): 0-3 idle, 4 firing, 5 blink")]
        public SpriteAnim Rocketeer = new SpriteAnim();
        [Tooltip("Rocket (points right)")]
        public Sprite Rocket;
        [Tooltip("Fiery explosion: flash, fireball, smoke, fading")]
        public SpriteAnim Boom = new SpriteAnim();
        [Tooltip("Buddha (fusion of pig + monk): 0-1 chanting, 2 tap, 3 raising the palm")]
        public SpriteAnim Buddha = new SpriteAnim();
        [Tooltip("Giant golden palm of the Ngu Chi Son ultimate (fingers up, wrist at the bottom)")]
        public Sprite BuddhaPalm;
        [Tooltip("Arrow (points right)")]
        public Sprite Arrow;
        [Tooltip("Flame (base at the bottom), frames cycled to flicker")]
        public SpriteAnim Fire = new SpriteAnim();
        [Tooltip("Ink blob spat by the squid (ranged enemy)")]
        public Sprite InkBlob;
        [Tooltip("King crab boss claw for the claw swipe (pincer pointing right): 0 open, 1 shut")]
        public SpriteAnim BossClaw = new SpriteAnim();
        [Tooltip("120-degree slash arc pointing right: swing start, full arc, fading")]
        public SpriteAnim Slash = new SpriteAnim();
        [Tooltip("Frames 0-3 idle, 4 cast, 5 blink")]
        public SpriteAnim Turtle = new SpriteAnim();
        public SpriteAnim MagicOrb = new SpriteAnim();
        [Tooltip("Magic explosion: flash, burst, puffs, fading ring")]
        public SpriteAnim Blast = new SpriteAnim();
        [Tooltip("Frames 0-3 idle, 4 blink (the gun is drawn separately)")]
        public SpriteAnim Gunner = new SpriteAnim();
        public Sprite Smg;
        [Tooltip("Frames 0-3 idle, 4 shot, 5 blink")]
        public SpriteAnim Frog = new SpriteAnim();
        public Sprite Pellet;
        [Tooltip("Flames burning around every fusion companion (white, tinted with the companion's color)")]
        public SpriteAnim FusionAura = new SpriteAnim();
        [Tooltip("Look of each companion at levels 2-5 (outfit and weapon). A level without an entry looks like level 1")]
        public CompanionLook[] LevelLooks = new CompanionLook[0];
        [Tooltip("Boss arena wall: one barbed-wire fence segment (post on the left), repeated along each side")]
        public Sprite BarbedFence;
        [Tooltip("Heal effect: plus sign that floats up around the hero")]
        public Sprite HealPlus;
        // Level-up card icons (items) and the round backdrop behind every card icon.
        public Sprite ItemShoes, ItemMagnet, ItemHeart, ItemSword, ItemRegen, ItemArmor, IconRing;

        [Header("Pickups")]
        public Sprite Gem;
        public Sprite Chest;
        public Sprite UiArrow; // white arrow pointing right (boss chest edge pointer)
        public Sprite Heal;
        public Sprite Magnet;

        [Header("World")]
        public Texture2D GroundTile;
        public float GroundTileSize = 14f;
        public Sprite[] Decorations = new Sprite[0];
        [Tooltip("World height of each decoration, same order as Decorations")]
        public float[] DecorationHeights = new float[0];
        [Tooltip("Chance (0-1) that a 5 x 5 m patch of ground has a decoration. Used by the chapters without their own list")]
        [Range(0f, 1f)] public float DecorationDensity = 0.07f;

        [Header("Size")]
        [Tooltip("Sprite height relative to the unit's collision diameter.")]
        public float SpriteScale = 1.5f;

        public SpriteAnim Enemy(int type) =>
            Enemies != null && type < Enemies.Length && Enemies[type] != null && !Enemies[type].IsEmpty ? Enemies[type] : null;

        CompanionLook LevelLook(CompanionKind kind, int level)
        {
            if (level > 1 && LevelLooks != null)
                foreach (var look in LevelLooks)
                    if (look.Kind == kind && look.Level == level) return look;
            return null;
        }

        public SpriteAnim Look(CompanionKind kind, int level, SpriteAnim first)
        {
            var look = LevelLook(kind, level);
            return look != null && look.Anim != null && !look.Anim.IsEmpty ? look.Anim : first;
        }

        public Sprite LookWeapon(CompanionKind kind, int level, Sprite first)
        {
            var look = LevelLook(kind, level);
            return look != null && look.Weapon != null ? look.Weapon : first;
        }

        // Picture of a companion at a level (upgrade cards, trays, DPS list, fusion diagram): the asset's Icon, or its own
        // model (first idle frame).
        public Sprite CompanionIcon(CompanionData data, int level = 1)
        {
            if (data == null) return null;
            if (data.Icon != null) return data.Icon;
            var anim = data.Kind switch
            {
                CompanionKind.Monkey => Monkey,
                CompanionKind.SwordOtter => Otter,
                CompanionKind.TurtleMage => Turtle,
                CompanionKind.Gunner => Gunner,
                CompanionKind.SlingFrog => Frog,
                CompanionKind.PigMace => Pig,
                CompanionKind.Wukong => Wukong,
                CompanionKind.BearRifle => Bear,
                CompanionKind.Cowboy => Cowboy,
                CompanionKind.Monk => Monk,
                CompanionKind.ChiPheo => Drunk,
                CompanionKind.Archer => Archer,
                CompanionKind.FrogArcher => FrogArcher,
                CompanionKind.Rocketeer => Rocketeer,
                CompanionKind.Buddha => Buddha,
                CompanionKind.LightningOrb => LightningOrb,
                CompanionKind.LaserSoldier => LaserSoldier,
                CompanionKind.RedMech => RedMech,
                CompanionKind.KangarooBoxer => Kangaroo,
                CompanionKind.StormOwl => StormOwl,
                CompanionKind.BoltKangaroo => BoltKangaroo,
                CompanionKind.FlameBear => FlameBear,
                _ => null
            };
            anim = Look(data.Kind, level, anim);
            return anim != null && anim.Frames != null && anim.Frames.Length > 0 ? anim.Frames[0] : null;
        }

        public static SpriteCatalog LoadOrEmpty()
        {
            var catalog = Resources.Load<SpriteCatalog>("SpriteCatalog");
            return catalog != null ? catalog : CreateInstance<SpriteCatalog>();
        }
    }
}
