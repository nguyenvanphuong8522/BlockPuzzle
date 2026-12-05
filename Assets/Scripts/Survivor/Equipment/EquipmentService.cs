using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    public enum EquipResult
    {
        Ok,
        NotFound,
        MaxRarity,      // merge: already the highest rarity
        NotEnough,      // merge: fewer than MergeCount equal pieces
        Equipped,       // salvage: take it off first
        EmptySlot,      // upgrade: nothing worn in that slot
        MaxLevel,       // upgrade: the worn piece's rarity caps the slot level
        NoGold,
        NoMaterials,
    }

    // Home > Trang bị: the gear the player owns (PlayerSaveData.Equipment), what is worn in each of the six slots,
    // slot levels and upgrade materials. Rules: EquipmentSettings.
    //   - wear one piece per slot; its stats (x rarity, x slot level) go on the Permanent layer every run (ApplyTo)
    //   - MergeCount equal pieces (same item, same rarity) -> one of the next rarity (the worn one is kept)
    //   - a slot is upgraded with gold + that slot's materials, up to the worn piece's rarity cap
    //   - salvage = a piece becomes materials of its slot
    public sealed class EquipmentService
    {
        readonly EquipmentSettings settings;
        readonly TalentService talents;
        readonly TalentSettings talentSettings;
        readonly PlayerTuning tuning;
        readonly GoldService gold;
        readonly SaveService save;
        readonly AnalyticsService analytics;

        public event Action Changed;

        public EquipmentService(EquipmentSettings settings, TalentService talents, TalentSettings talentSettings,
            PlayerTuning tuning, GoldService gold, SaveService save, AnalyticsService analytics)
        {
            this.analytics = analytics;
            this.settings = settings;
            this.talents = talents;
            this.talentSettings = talentSettings;
            this.tuning = tuning;
            this.gold = gold;
            this.save = save;
            save.Replaced += () => Changed?.Invoke();
            talents.Changed += () => Changed?.Invoke(); // hero totals include talents
            GiveStarter();
        }

        public EquipmentSettings Settings => settings;

        EquipmentSave State
        {
            get
            {
                var s = save.Data.Equipment;
                Fill(s.Equipped, 0);
                Fill(s.SlotLevels, 1);
                Fill(s.Materials, 0);
                return s;
            }
        }

        static void Fill(List<int> list, int value)
        {
            while (list.Count < EquipSlots.Count) list.Add(value);
        }

        void Commit()
        {
            save.Commit();
            Changed?.Invoke();
        }

        // ---- What is owned ----

        public IReadOnlyList<OwnedEquipment> Items => State.Items;

        public EquipmentData Data(OwnedEquipment item) => item != null ? settings.Find(item.Id) : null;
        public static Rarity RarityOf(OwnedEquipment item) => (Rarity)Mathf.Clamp(item.Rarity, 0, EquipmentSettings.RarityCount - 1);

        public OwnedEquipment Find(int uid)
        {
            if (uid == 0) return null;
            foreach (var item in State.Items)
                if (item.Uid == uid) return item;
            return null;
        }

        // Owned pieces that still exist in EquipmentSettings, sorted: worn first, then by slot, then highest rarity.
        public List<OwnedEquipment> Sorted()
        {
            var list = new List<OwnedEquipment>();
            foreach (var item in State.Items)
                if (Data(item) != null) list.Add(item);
            list.Sort((a, b) =>
            {
                var c = IsEquipped(b).CompareTo(IsEquipped(a));
                if (c != 0) return c;
                c = ((int)Data(a).Slot).CompareTo((int)Data(b).Slot);
                if (c != 0) return c;
                c = b.Rarity.CompareTo(a.Rarity);
                return c != 0 ? c : string.CompareOrdinal(a.Id, b.Id);
            });
            return list;
        }

        public OwnedEquipment Add(EquipmentData data, Rarity rarity = Rarity.Common)
        {
            if (data == null) return null;
            var s = State;
            var item = new OwnedEquipment { Uid = s.NextUid++, Id = data.name, Rarity = (int)rarity };
            s.Items.Add(item);
            Commit();
            return item;
        }

        // Rewards: `count` random pieces (by Weight) of this rarity.
        public void AddRandom(int count, Rarity rarity = Rarity.Common)
        {
            for (var i = 0; i < count; i++)
            {
                var data = PickRandom();
                if (data == null) return;
                Add(data, rarity);
            }
        }

        EquipmentData PickRandom()
        {
            var total = 0f;
            foreach (var d in settings.Items)
                if (d != null) total += d.Weight;
            if (total <= 0f) return null;
            var roll = UnityEngine.Random.value * total;
            EquipmentData last = null;
            foreach (var d in settings.Items)
            {
                if (d == null || d.Weight <= 0f) continue;
                last = d;
                roll -= d.Weight;
                if (roll <= 0f) return d;
            }
            return last;
        }

        void GiveStarter()
        {
            var s = State;
            if (s.StarterGiven) return;
            s.StarterGiven = true;
            foreach (var d in settings.StarterItems)
                if (d != null) s.Items.Add(new OwnedEquipment { Uid = s.NextUid++, Id = d.name, Rarity = 0 });
            // Wear them at once.
            foreach (var item in s.Items)
            {
                var data = Data(item);
                if (data != null && s.Equipped[(int)data.Slot] == 0) s.Equipped[(int)data.Slot] = item.Uid;
            }
            save.Commit();
        }

        // ---- Wearing ----

        public OwnedEquipment Equipped(EquipSlot slot) => Find(State.Equipped[(int)slot]);

        public bool IsEquipped(OwnedEquipment item)
        {
            var data = Data(item);
            return data != null && State.Equipped[(int)data.Slot] == item.Uid;
        }

        public void Equip(OwnedEquipment item)
        {
            var data = Data(item);
            if (data == null) return;
            State.Equipped[(int)data.Slot] = item.Uid;
            Commit();
        }

        public void Unequip(EquipSlot slot)
        {
            State.Equipped[(int)slot] = 0;
            Commit();
        }

        // ---- Merging ----

        // Equal pieces owned (same item and rarity), this one included.
        public int CountSame(OwnedEquipment item)
        {
            var n = 0;
            foreach (var other in State.Items)
                if (other.Id == item.Id && other.Rarity == item.Rarity) n++;
            return n;
        }

        public EquipResult CheckMerge(OwnedEquipment item)
        {
            if (item == null || Data(item) == null) return EquipResult.NotFound;
            if (item.Rarity >= EquipmentSettings.RarityCount - 1) return EquipResult.MaxRarity;
            return CountSame(item) >= settings.MergeCount ? EquipResult.Ok : EquipResult.NotEnough;
        }

        // MergeCount equal pieces -> one of the next rarity. Returns the merged piece (the worn one if one was worn).
        public OwnedEquipment Merge(OwnedEquipment item)
        {
            if (CheckMerge(item) != EquipResult.Ok) return null;
            var s = State;
            var keep = item;
            foreach (var other in s.Items)
                if (other.Id == item.Id && other.Rarity == item.Rarity && IsEquipped(other)) keep = other;
            var toRemove = settings.MergeCount - 1;
            for (var i = s.Items.Count - 1; i >= 0 && toRemove > 0; i--)
            {
                var other = s.Items[i];
                if (other == keep || other.Id != item.Id || other.Rarity != item.Rarity || IsEquipped(other)) continue;
                s.Items.RemoveAt(i);
                toRemove--;
            }
            keep.Rarity++;
            Commit();
            analytics?.Event("equip_merge").Add("item", keep.Id).Add("rarity", RarityOf(keep).ToString()).Send();
            return keep;
        }

        // Something can be merged (red dot on the gear tab).
        public bool AnyMergeable
        {
            get
            {
                foreach (var item in State.Items)
                    if (CheckMerge(item) == EquipResult.Ok) return true;
                return false;
            }
        }

        // ---- Salvage ----

        public int SalvageValue(OwnedEquipment item) => settings.Info(RarityOf(item)).SalvageMaterials;

        public EquipResult Salvage(OwnedEquipment item)
        {
            var data = Data(item);
            if (data == null) return EquipResult.NotFound;
            if (IsEquipped(item)) return EquipResult.Equipped;
            var s = State;
            s.Materials[(int)data.Slot] += SalvageValue(item);
            s.Items.Remove(item);
            Commit();
            analytics?.Event("equip_salvage").Add("item", item.Id).Add("rarity", RarityOf(item).ToString())
                .Add("materials", SalvageValue(item)).Send();
            return EquipResult.Ok;
        }

        // ---- Slot levels ----

        public int Materials(EquipSlot slot) => State.Materials[(int)slot];
        public int SlotLevel(EquipSlot slot) => Mathf.Max(1, State.SlotLevels[(int)slot]);

        // Highest level of the slot now: set by the rarity of the piece worn (0 = nothing worn).
        public int SlotMaxLevel(EquipSlot slot)
        {
            var worn = Equipped(slot);
            return worn == null || Data(worn) == null ? 0 : settings.Info(RarityOf(worn)).MaxSlotLevel;
        }

        public int UpgradeGold(EquipSlot slot)
        {
            var raw = settings.FirstGold * Mathf.Pow(settings.GoldGrowth, SlotLevel(slot) - 1);
            var step = Mathf.Max(1, settings.GoldRounding);
            return Mathf.Max(step, Mathf.RoundToInt(raw / step) * step);
        }

        public int UpgradeMaterials(EquipSlot slot) =>
            settings.FirstMaterials + Mathf.FloorToInt((SlotLevel(slot) - 1) * settings.MaterialsPerLevel);

        public EquipResult CheckUpgrade(EquipSlot slot)
        {
            var max = SlotMaxLevel(slot);
            if (max == 0) return EquipResult.EmptySlot;
            if (SlotLevel(slot) >= max) return EquipResult.MaxLevel;
            if (Materials(slot) < UpgradeMaterials(slot)) return EquipResult.NoMaterials;
            return gold.CanPay(UpgradeGold(slot)) ? EquipResult.Ok : EquipResult.NoGold;
        }

        public EquipResult TryUpgrade(EquipSlot slot)
        {
            var check = CheckUpgrade(slot);
            if (check != EquipResult.Ok) return check;
            var materials = UpgradeMaterials(slot);
            if (!gold.TrySpend(UpgradeGold(slot), "equip_slot")) return EquipResult.NoGold;
            var s = State;
            s.Materials[(int)slot] -= materials;
            s.SlotLevels[(int)slot] = SlotLevel(slot) + 1;
            Commit();
            analytics?.Event("equip_upgrade").Add("slot", slot.ToString()).Add("slot_level", SlotLevel(slot))
                .Add("materials", materials).Send();
            return EquipResult.Ok;
        }

        // ---- Stats ----

        // Stat k of a piece, at its rarity, worn in a slot of this level.
        public float StatValue(OwnedEquipment item, int k, int slotLevel)
        {
            var data = Data(item);
            if (data == null || k < 0 || k >= data.Stats.Length) return 0f;
            return data.Stats[k].Value * settings.Info(RarityOf(item)).StatMultiplier
                   * (1f + settings.LevelBonus * (Mathf.Max(1, slotLevel) - 1));
        }

        // Stat k of a piece as it counts now: worn = with its slot's level, otherwise as if worn in its slot.
        public float StatValue(OwnedEquipment item, int k)
        {
            var data = Data(item);
            return data == null ? 0f : StatValue(item, k, SlotLevel(data.Slot));
        }

        // Start of a run (and the Home hero): every worn piece goes on the Permanent layer.
        public void ApplyTo(PlayerStats stats)
        {
            for (var s = 0; s < EquipSlots.Count; s++)
            {
                var item = Equipped((EquipSlot)s);
                var data = Data(item);
                if (data == null) continue;
                for (var k = 0; k < data.Stats.Length; k++)
                {
                    var stat = data.Stats[k].Stat;
                    var value = StatValue(item, k);
                    // ATK is in points, like talents: Base Atk points = +100% damage.
                    stats.Add(stat, StatLayer.Permanent, stat == HeroStat.Atk ? value / Mathf.Max(1f, talentSettings.BaseAtk) : value);
                }
            }
        }

        // The hero outside a run (Home): PlayerTuning + talents + worn gear.
        public float Hero(HeroStat stat)
        {
            var stats = new PlayerStats(tuning);
            talents.ApplyTo(stats);
            ApplyTo(stats);
            var value = stats.Get(stat, StatLayer.Permanent);
            return stat == HeroStat.Atk ? value * talentSettings.BaseAtk : value; // shown in ATK points
        }

        public float HeroAtk => Hero(HeroStat.Atk);
        public float HeroMaxHp => Hero(HeroStat.Hp);

        // Debug / tests: forget all gear, levels and materials (the starter set is given again).
        public void ResetAll()
        {
            save.Data.Equipment = new EquipmentSave();
            GiveStarter();
            Changed?.Invoke();
        }
    }

    public static class Rarities
    {
        public static string NameKey(Rarity rarity) => "equip.rarity." + rarity.ToString().ToLowerInvariant();
        public static string Name(Rarity rarity) => Loc.Get(NameKey(rarity));
    }
}
