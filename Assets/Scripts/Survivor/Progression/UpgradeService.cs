using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survivor
{
    public sealed class UpgradeOption
    {
        public string Id;          // analytics: "item:<asset>", "companion:<asset>", "fusion:<asset>", "heal"...
        public string Title;
        public string Badge;       // "MỚI!" or "Cấp 3"
        public string Description;
        public Color Tint;
        public Sprite Icon;        // picture on the card (companion model / item icon), may be null
        public Action Apply;

        // Companion cards: damage per second after this pick, and now (0 = not owned yet). Attack 0 = no such line.
        public float Attack;
        public float AttackNow;

        // Level stars under the picture: Stars filled out of MaxStars (0 = no stars). StarIsNew = the last filled
        // star is the one this pick gives (it blinks).
        public int Stars;
        public int MaxStars;
        public bool StarIsNew;
        public bool IsFusion;
        // "A (5 stars) + B (5 stars) = C" strip at the bottom of the card, null = none.
        public FusionRecipe[] Recipes; // one strip per fusion this companion is part of; null = none
    }

    public sealed class FusionRecipe
    {
        public Sprite[] Parts;     // ingredient pictures
        public int[] PartStars;    // their level (filled stars) counting this pick
        public int PartMaxStars;   // stars needed on each
        public bool[] PartReady;   // owned at max level right now: this ingredient is done (green check)
        public Sprite Result;      // picture of the fusion
        // For the detail window (FusionDetailView)
        public string Title;
        public string Description;
        public float Attack;       // damage per second
        public string[] PartNames;
        public int[] PartLevels;   // level owned right now, 0 = not owned
    }

    // Builds the choices shown on level-up (and when opening a chest).
    // Companions: one asset each in Assets/Resources/Upgrades/Companions (text, icon, every number).
    // Items: one asset each in Assets/Resources/Upgrades/Items. Every Nth level-up shows items (PlayerTuning).
    public sealed class UpgradeService
    {
        public const string CompanionFolder = "Upgrades/Companions";
        public const string ItemFolder = "Upgrades/Items";

        // Still used by debug tools; the player's own gun is the only weapon in normal play.
        static readonly Func<Weapon>[] WeaponFactories =
        {
            () => new MagicBoltWeapon(),
            () => new OrbitBladesWeapon(),
            () => new NovaPulseWeapon(),
            () => new LightningWeapon(),
        };

        readonly WeaponSystem weapons;
        readonly CompanionSystem companions;
        readonly Player player;
        readonly PlayerTuning tuning;
        readonly SpriteCatalog sprites;
        readonly List<UpgradeOption> candidates = new List<UpgradeOption>();
        readonly List<float> weights = new List<float>();   // draw weight of each candidate (partner cards weigh more)
        readonly GemSystem gems;                             // magnet fallback card
        readonly CompanionData[] companionData;
        readonly ItemData[] itemData;
        readonly Dictionary<ItemData, int> itemPicks = new Dictionary<ItemData, int>();

        public IReadOnlyList<CompanionData> AllCompanions => companionData;
        public IReadOnlyList<ItemData> AllItems => itemData;

        public UpgradeService(WeaponSystem weapons, CompanionSystem companions, Player player, PlayerTuning tuning,
            SpriteCatalog sprites, GemSystem gems)
        {
            this.gems = gems;
            this.weapons = weapons;
            this.companions = companions;
            this.player = player;
            this.tuning = tuning;
            this.sprites = sprites;
            companionData = Resources.LoadAll<CompanionData>(CompanionFolder)
                .OrderBy(d => d.SortOrder).ThenBy(d => d.name).ToArray();
            itemData = Resources.LoadAll<ItemData>(ItemFolder)
                .OrderBy(d => d.SortOrder).ThenBy(d => d.name).ToArray();
            if (companionData.Length == 0) Debug.LogWarning($"No companion assets in Resources/{CompanionFolder}.");
            if (itemData.Length == 0) Debug.LogWarning($"No item assets in Resources/{ItemFolder}.");
        }

        // The hero's gun.
        public void GiveStartingWeapon() => weapons.Add(new MagicBoltWeapon());

        Companion Owned(CompanionData data)
        {
            foreach (var c in companions.Companions)
                if (c.Data == data) return c;
            return null;
        }

        CompanionData DataFor(CompanionKind kind)
        {
            foreach (var d in companionData)
                if (d.Kind == kind) return d;
            return null;
        }

        // Companions the hero starts every run with: the "Đệ tử khởi đầu" list in PlayerTuning.
        // A kind listed twice is recruited once (the higher level wins).
        public void GiveStartingCompanions()
        {
            var list = tuning.StartingCompanions;
            if (list == null) return;
            foreach (var entry in list)
            {
                var data = DataFor(entry.Kind);
                if (data == null) continue;
                var companion = Owned(data);
                if (companion == null)
                {
                    if (!companions.HasFreeSlot) break;
                    companion = data.Create();
                    companions.Add(companion);
                }
                while (companion.Level < entry.Level && !companion.IsMaxLevel) companion.LevelUp();
            }
        }

        // Debug: every weapon at max level.
        public void GiveAllWeaponsMaxed()
        {
            foreach (var factory in WeaponFactories)
            {
                var sample = factory();
                var weapon = weapons.Find(sample.GetType());
                if (weapon == null)
                {
                    weapon = sample;
                    weapons.Add(weapon);
                }
                while (!weapon.IsMaxLevel) weapon.LevelUp();
            }
        }

        // Debug: recruit every companion type and max it.
        public void GiveAllCompanionsMaxed()
        {
            foreach (var data in companionData)
            {
                if (data.IsFusion) continue; // fusions come from the level-up screen once their parts are maxed
                var companion = Owned(data);
                if (companion == null)
                {
                    if (!companions.HasFreeSlot) continue;
                    companion = data.Create();
                    companions.Add(companion);
                }
                while (!companion.IsMaxLevel) companion.LevelUp();
            }
        }

        // Debug: recruit one companion, or +1 level if the hero already has it. A fusion (Wukong, Cowboy...) is
        // added as a new one each time, like fusing again. Returns what happened, for the debug panel.
        public string DebugGiveCompanion(CompanionData data)
        {
            if (data == null) return "";
            if (!data.IsFusion)
            {
                var owned = Owned(data);
                if (owned != null)
                {
                    if (owned.IsMaxLevel) return "đã cấp tối đa";
                    owned.LevelUp();
                    return $"lên cấp {owned.Level}";
                }
            }
            if (!companions.HasFreeSlot) return $"hết chỗ (tối đa {CompanionSystem.MaxSlots})";
            companions.Add(data.Create());
            return "đã thêm";
        }

        // Debug: the most recently added companion leaves (frees a slot).
        public void DebugRemoveLastCompanion()
        {
            var list = companions.Companions;
            if (list.Count > 0) companions.Remove(list[list.Count - 1]);
        }

        // Level of the owned companion of this type, 0 if none.
        public int DebugOwnedLevel(CompanionData data)
        {
            var owned = data != null ? Owned(data) : null;
            return owned != null ? owned.Level : 0;
        }

        // ---- Level-up screen: companions most of the time, items every Nth level-up (PlayerTuning) ----

        // levelUpNumber = 1 for the first level-up of the run, 2 for the second...
        public bool IsItemLevelUp(int levelUpNumber)
        {
            var every = tuning.ItemChoiceEvery;
            if (AnyFusionReady()) return false; // a fusion is waiting: this screen is sure to offer it
            return every > 0 && levelUpNumber % every == 0 && HasItemToOffer();
        }

        public List<UpgradeOption> RollLevelUp(int levelUpNumber, int count) =>
            IsItemLevelUp(levelUpNumber) ? RollItems(count) : Roll(count);

        int Picks(ItemData item) => itemPicks.TryGetValue(item, out var n) ? n : 0;

        bool HasItemToOffer()
        {
            foreach (var item in itemData)
                if (item.Enabled && Picks(item) < item.MaxPicks) return true;
            return false;
        }

        // Items: permanent stat boosts, each up to its Max Picks.
        public List<UpgradeOption> RollItems(int count)
        {
            CollectItemCandidates();
            Shuffle(candidates);
            var result = candidates.GetRange(0, Mathf.Min(count, candidates.Count));
            if (result.Count == 0) return Roll(count); // every item maxed: companions instead
            return result;
        }

        // ---- What was picked so far (tray above the level-up cards) ----

        public List<OwnedPick> OwnedCompanions()
        {
            var list = new List<OwnedPick>();
            foreach (var c in companions.Companions)
                list.Add(new OwnedPick { Icon = IconFor(c.Data, c.Level), Level = c.Level, MaxLevel = c.Data.MaxLevel, IsFusion = c.Data.IsFusion });
            return list;
        }

        public List<OwnedPick> OwnedItems()
        {
            var list = new List<OwnedPick>();
            foreach (var pair in itemPicks)
                if (pair.Value > 0) list.Add(new OwnedPick { Icon = pair.Key.Icon, Level = pair.Value, MaxLevel = pair.Key.MaxPicks });
            return list;
        }

        // ---- Run resume (RunSaveService) ----

        public void Capture(RunSave r)
        {
            r.Companions.Clear();
            foreach (var c in companions.Companions)
                r.Companions.Add(new RunCompanionSave { Id = c.Data.name, Level = c.Level });
            r.Items.Clear();
            foreach (var pair in itemPicks)
                if (pair.Value > 0) r.Items.Add(new RunItemSave { Id = pair.Key.name, Picks = pair.Value });
        }

        // Companions in their slots at their level, and how many times each item was picked. Item bonuses are NOT
        // applied again: the Run stat layer is restored as a whole (it also holds cards and companion buffs).
        public void Restore(RunSave r)
        {
            foreach (var saved in r.Companions)
            {
                var data = Array.Find(companionData, d => d.name == saved.Id);
                if (data == null || !companions.HasFreeSlot) continue;
                var c = data.Create();
                companions.Add(c);
                while (c.Level < saved.Level && !c.IsMaxLevel) c.LevelUp();
            }
            itemPicks.Clear();
            foreach (var saved in r.Items)
            {
                var item = Array.Find(itemData, d => d.name == saved.Id);
                if (item != null) itemPicks[item] = saved.Picks;
            }
        }

        // The cards of a level-up / chest screen that was open when the run was saved, rebuilt from their ids (same
        // order). Null when one of them is no longer possible: the caller rolls new cards instead.
        public List<UpgradeOption> Rebuild(IList<string> ids)
        {
            if (ids == null || ids.Count == 0) return null;
            var pool = new List<UpgradeOption>();
            foreach (var data in companionData)
                if (FusionReady(data)) pool.Add(FusionOption(data));
            CollectCompanionCandidates();
            pool.AddRange(candidates);
            CollectItemCandidates();
            pool.AddRange(candidates);
            candidates.Clear();
            weights.Clear();
            AddFallbacks(pool, pool.Count + 3);
            var result = new List<UpgradeOption>(ids.Count);
            foreach (var id in ids)
            {
                var o = pool.Find(p => p.Id == id && !result.Contains(p));
                if (o == null) return null;
                result.Add(o);
            }
            return result;
        }

        void CollectItemCandidates()
        {
            candidates.Clear();
            foreach (var item in itemData)
            {
                if (!item.Enabled || Picks(item) >= item.MaxPicks) continue;
                var next = Picks(item) + 1;
                var picked = item;
                candidates.Add(new UpgradeOption
                {
                    Id = "item:" + item.name,
                    Title = item.LocalizedName, Badge = next == 1 ? Loc.Get("card.new") : "", Tint = item.Tint, Icon = item.Icon,
                    Description = item.FormatDescription(),
                    Stars = next, MaxStars = item.MaxPicks <= 10 ? item.MaxPicks : 0, StarIsNew = true,
                    Apply = () => { itemPicks[picked] = Picks(picked) + 1; picked.Apply(player); }
                });
            }
        }

        static void Shuffle(List<UpgradeOption> list)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        // Card picture: the asset's Icon, or the companion's own model (first idle frame).
        Sprite IconFor(CompanionData data, int level = 1) => sprites.CompanionIcon(data, level);

        // With the hero's damage bonus, like the numbers seen in the fight.
        float AttackOf(CompanionData data, int level) => data.AttackPerSecond(level) * player.Stats.Might;

        // ---- Fusion: a companion whose asset lists "Fusion Of" (e.g. monkey king = monkey + otter) ----

        // Every ingredient owned at max level and room for it. You may own the fusion already: rebuy and max the
        // ingredients again to fuse another one.
        bool FusionReady(CompanionData fusion)
        {
            if (!fusion.IsFusion || !fusion.Enabled) return false;
            foreach (var part in fusion.FusionOf)
            {
                var owned = part != null ? Owned(part) : null;
                if (owned == null || !owned.IsMaxLevel) return false;
            }
            return fusion.ConsumeIngredients || companions.HasFreeSlot;
        }

        public bool AnyFusionReady()
        {
            foreach (var d in companionData)
                if (FusionReady(d)) return true;
            return false;
        }

        // Every fusion this companion is an ingredient of, one recipe strip each on its card (Chi Pheo: Rocketeer and
        // Flame Bear). The one whose other ingredients you own the most of comes first, then list order. Null = none.
        FusionRecipe[] RecipesFor(CompanionData data, int pickedLevel)
        {
            var found = new List<(CompanionData fusion, int owned, int order)>();
            for (var k = 0; k < companionData.Length; k++)
            {
                var d = companionData[k];
                if (!d.IsFusion || !d.Enabled || Array.IndexOf(d.FusionOf, data) < 0) continue;
                var owned = 0;
                foreach (var part in d.FusionOf)
                    if (part != null && part != data && Owned(part) != null) owned++;
                found.Add((d, owned, k));
            }
            if (found.Count == 0) return null;
            found.Sort((a, b) => a.owned != b.owned ? b.owned.CompareTo(a.owned) : a.order.CompareTo(b.order));
            var recipes = new FusionRecipe[found.Count];
            for (var i = 0; i < found.Count; i++) recipes[i] = RecipeFor(found[i].fusion, data, pickedLevel);
            return recipes;
        }

        // "A + B = fusion" strip. `picked` = the companion of the card (null on the fusion card itself, where every part is
        // ready), `pickedLevel` = its level after this pick.
        FusionRecipe RecipeFor(CompanionData fusion, CompanionData picked, int pickedLevel)
        {
            var n = fusion.FusionOf.Length;
            var recipe = new FusionRecipe
            {
                Parts = new Sprite[n], PartStars = new int[n], PartReady = new bool[n], PartMaxStars = Companion.MaxLevel, Result = IconFor(fusion),
                Title = fusion.LocalizedName, Description = fusion.LocalizedDescription, Attack = AttackOf(fusion, 1),
                PartNames = new string[n], PartLevels = new int[n]
            };
            for (var i = 0; i < n; i++)
            {
                var part = fusion.FusionOf[i];
                if (part == null) continue;
                // Stars it has now (the picked one counting this pick); a fusion card: all maxed.
                var have = part == picked ? pickedLevel : Owned(part)?.Level ?? 0;
                recipe.PartStars[i] = picked == null ? part.MaxLevel : have;
                recipe.Parts[i] = IconFor(part, part.MaxLevel); // the look it must reach to fuse, whatever its level now
                recipe.PartNames[i] = part.LocalizedName;
                recipe.PartLevels[i] = Owned(part)?.Level ?? 0;
                recipe.PartReady[i] = Owned(part) is { IsMaxLevel: true };
            }
            return recipe;
        }

        UpgradeOption FusionOption(CompanionData fusion) => new UpgradeOption
        {
            Id = "fusion:" + fusion.name,
            Title = fusion.LocalizedName, Badge = Loc.Get("card.fusion"), Description = fusion.LocalizedDescription, Tint = fusion.Tint,
            Icon = IconFor(fusion), Stars = 1, MaxStars = fusion.MaxLevel, StarIsNew = true, IsFusion = true,
            Attack = AttackOf(fusion, 1),
            Recipes = new[] { RecipeFor(fusion, null, 0) },
            Apply = () => Fuse(fusion)
        };

        // The fusion takes the first ingredient's place; the other ingredients leave (unless Consume is off).
        void Fuse(CompanionData fusion)
        {
            var made = fusion.Create();
            if (!fusion.ConsumeIngredients)
            {
                companions.Add(made);
                return;
            }
            Companion first = null;
            foreach (var part in fusion.FusionOf)
            {
                var owned = part != null ? Owned(part) : null;
                if (owned == null) continue;
                if (first == null) first = owned;
                else companions.Remove(owned);
            }
            if (first != null) companions.Replace(first, made);
            else companions.Add(made);
        }

        // Companion choices (also used by chests). A ready fusion is always on the screen.
        public List<UpgradeOption> Roll(int count)
        {
            candidates.Clear();
            var result = new List<UpgradeOption>(count);
            foreach (var data in companionData)
                if (result.Count < count && FusionReady(data)) result.Add(FusionOption(data));

            CollectCompanionCandidates();
            DrawCandidates(result, count);
            // Not enough to recruit or level up: fill the rest with fallback cards (heal, team damage, magnet).
            AddFallbacks(result, count);
            return result;
        }

        // Every companion card that could be drawn now (recruit or level up), with its draw weight.
        void CollectCompanionCandidates()
        {
            candidates.Clear();
            weights.Clear();
            var freeSlots = CompanionSystem.MaxSlots - companions.Companions.Count;
            foreach (var data in companionData)
            {
                var owned = Owned(data);
                if (owned == null && data.Enabled && !data.IsFusion && companions.HasFreeSlot)
                {
                    var d = data;
                    // Few slots left: favour the partner of a companion you own; the very last slot only goes to one.
                    var partner = CompletesPair(d);
                    if (freeSlots == 1 && tuning.LastSlotPartnersOnly && !partner) continue;
                    weights.Add(partner && freeSlots <= tuning.PartnerBoostFreeSlots ? tuning.PartnerWeight : 1f);
                    candidates.Add(new UpgradeOption
                    {
                        Id = "companion:" + d.name,
                        Title = d.LocalizedName, Badge = Loc.Get("card.new"), Description = d.LocalizedDescription, Tint = d.Tint, Icon = IconFor(d),
                        Stars = 1, MaxStars = d.MaxLevel, StarIsNew = true,
                        Attack = AttackOf(d, 1),
                        Recipes = RecipesFor(d, 1),
                        Apply = () => companions.Add(d.Create())
                    });
                }
                else if (owned != null && !owned.IsMaxLevel)
                {
                    weights.Add(1f);
                    candidates.Add(new UpgradeOption
                    {
                        Id = "companion:" + data.name,
                        Title = owned.Name, Badge = "", Description = owned.NextLevelDescription,
                        Tint = owned.Tint, Icon = IconFor(data, owned.Level + 1), Apply = owned.LevelUp,
                        Stars = owned.Level + 1, MaxStars = data.MaxLevel, StarIsNew = true,
                        Attack = AttackOf(data, owned.Level + 1), AttackNow = AttackOf(data, owned.Level),
                        Recipes = RecipesFor(data, owned.Level + 1)
                    });
                }
            }
        }

        void DrawCandidates(List<UpgradeOption> result, int count)
        {
            // Weighted draw without putting back (partner cards can weigh more).
            while (result.Count < count && candidates.Count > 0)
            {
                var total = 0f;
                foreach (var w in weights) total += w;
                var roll = UnityEngine.Random.Range(0f, total);
                var pick = candidates.Count - 1;
                for (var i = 0; i < weights.Count; i++)
                {
                    roll -= weights[i];
                    if (roll > 0f) continue;
                    pick = i;
                    break;
                }
                result.Add(candidates[pick]);
                candidates.RemoveAt(pick);
                weights.RemoveAt(pick);
            }
        }

        // True when `data` would complete a fusion with companions you already own (every other ingredient is owned).
        bool CompletesPair(CompanionData data)
        {
            foreach (var fusion in companionData)
            {
                if (!fusion.IsFusion || !fusion.Enabled || Array.IndexOf(fusion.FusionOf, data) < 0) continue;
                var allOthers = true;
                foreach (var part in fusion.FusionOf)
                    if (part != null && part != data && Owned(part) == null) { allOthers = false; break; }
                if (allOthers) return true;
            }
            return false;
        }

        void AddFallbacks(List<UpgradeOption> result, int count)
        {
            if (result.Count < count && tuning.FallbackHeal > 0f)
            {
                var heal = tuning.FallbackHeal;
                result.Add(new UpgradeOption
                {
                    Id = "heal", Title = Loc.Get("card.heal.title"), Badge = "",
                    Description = Loc.Format("card.heal.amount", Mathf.RoundToInt(heal)),
                    Tint = new Color(1f, 0.4f, 0.4f), Icon = sprites.ItemHeart,
                    Apply = () => player.Heal(heal)
                });
            }
            if (result.Count < count && tuning.FallbackMightPercent > 0f)
            {
                var percent = tuning.FallbackMightPercent;
                result.Add(new UpgradeOption
                {
                    Id = "might", Title = Loc.Get("card.might.title"), Badge = "",
                    Description = Loc.Format("card.might.desc", Mathf.RoundToInt(percent)),
                    Tint = new Color(1f, 0.6f, 0.25f), Icon = sprites.ItemSword,
                    Apply = () => player.Stats.Add(HeroStat.Atk, StatLayer.Run, percent / 100f)
                });
            }
            if (result.Count < count && tuning.FallbackMagnet && gems != null)
            {
                result.Add(new UpgradeOption
                {
                    Id = "magnet", Title = Loc.Get("card.magnet.title"), Badge = "", Description = Loc.Get("card.magnet.desc"),
                    Tint = new Color(0.4f, 0.7f, 1f), Icon = sprites.ItemMagnet,
                    Apply = () => { var d = EnemyDropSettings.LoadOrDefault(); gems.AttractMagnet(d.MagnetMaxLevels, d.MagnetScreens); } // same rules as the magnet drop
                });
            }
            // Everything turned off: still never leave the screen empty.
            if (result.Count == 0)
                result.Add(new UpgradeOption
                {
                    Id = "heal", Title = Loc.Get("card.heal.title"), Badge = "", Description = Loc.Format("card.heal.amount", 30),
                    Tint = new Color(1f, 0.4f, 0.4f), Icon = sprites.ItemHeart, Apply = () => player.Heal(30f)
                });
        }
    }
}
