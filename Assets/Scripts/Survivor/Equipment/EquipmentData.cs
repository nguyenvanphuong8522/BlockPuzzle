using System;
using UnityEngine;

namespace Survivor
{
    // The six gear slots of the hero (Home > Trang bị). Saved by number: only add at the end.
    public enum EquipSlot
    {
        [InspectorName("Vũ khí")] Weapon = 0,
        [InspectorName("Mũ")] Helmet = 1,
        [InspectorName("Áo")] Armor = 2,
        [InspectorName("Găng")] Gloves = 3,
        [InspectorName("Giày")] Boots = 4,
        [InspectorName("Dây chuyền")] Necklace = 5,
    }

    // Gear rarity, lowest first. Three equal pieces (same item, same rarity) merge into one of the next rarity.
    // Saved by number: only add at the end.
    public enum Rarity
    {
        [InspectorName("Thường (trắng)")] Common = 0,
        [InspectorName("Tốt (xanh lá)")] Uncommon = 1,
        [InspectorName("Hiếm (xanh dương)")] Rare = 2,
        [InspectorName("Sử thi (tím)")] Epic = 3,
        [InspectorName("Huyền thoại (vàng)")] Legendary = 4,
        [InspectorName("Thần thoại (đỏ)")] Mythic = 5,
    }

    public static class EquipSlots
    {
        public const int Count = 6;
        public static string NameKey(EquipSlot slot) => "equip.slot." + slot.ToString().ToLowerInvariant();
        public static string Name(EquipSlot slot) => Loc.Get(NameKey(slot));
    }

    // One stat a piece of gear gives, at Common rarity (EquipmentSettings scales it by rarity and slot level).
    [Serializable]
    public sealed class EquipStat
    {
        public HeroStat Stat = HeroStat.Atk;
        [Tooltip("At Common rarity, in the stat's unit: ATK / HP in points, percents as fractions (0.02 = 2%).")]
        public float Value = 10f;
    }

    // One piece of gear (Resources/Equipment/<name>.asset, listed in EquipmentSettings.Items). The asset name is its
    // id in the save and its localization key (equip.<name>.name): never rename a released one.
    [CreateAssetMenu(menuName = "Survivor/Equipment", fileName = "Equipment")]
    public sealed class EquipmentData : ScriptableObject
    {
        public EquipSlot Slot;
        public Sprite Icon;
        [Tooltip("Stats at Common rarity.")]
        public EquipStat[] Stats = { new EquipStat() };
        [Tooltip("How often it is picked when a random piece is given (rewards), compared to the others.")]
        [Min(0f)] public float Weight = 1f;

        public string Id => name;
        public string NameKey => "equip." + name + ".name";
        public string DisplayName => Loc.Get(NameKey, name);
    }
}
