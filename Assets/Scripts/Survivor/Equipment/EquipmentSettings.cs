using System;
using UnityEngine;

namespace Survivor
{
    // Rules of the gear system (Resources/EquipmentSettings.asset, live-tunable): every piece, rarities, merging,
    // slot upgrades, salvage, starting gear.
    [CreateAssetMenu(menuName = "Survivor/Equipment Settings", fileName = "EquipmentSettings")]
    public sealed class EquipmentSettings : ScriptableObject
    {
        [Tooltip("Every piece of gear in the game. Pieces in the save that are not here are ignored.")]
        public EquipmentData[] Items = new EquipmentData[0];

        [Header("Độ hiếm")]
        [Tooltip("One row per Rarity, in order (Common first).")]
        public RarityInfo[] Rarities =
        {
            new RarityInfo { Color = new Color(0.82f, 0.84f, 0.88f), StatMultiplier = 1f, MaxSlotLevel = 10, SalvageMaterials = 1 },
            new RarityInfo { Color = new Color(0.36f, 0.82f, 0.36f), StatMultiplier = 1.6f, MaxSlotLevel = 20, SalvageMaterials = 3 },
            new RarityInfo { Color = new Color(0.31f, 0.48f, 0.72f), StatMultiplier = 2.5f, MaxSlotLevel = 30, SalvageMaterials = 9 },
            new RarityInfo { Color = new Color(0.57f, 0.38f, 0.73f), StatMultiplier = 4f, MaxSlotLevel = 40, SalvageMaterials = 27 },
            new RarityInfo { Color = new Color(1f, 0.78f, 0.2f), StatMultiplier = 6.5f, MaxSlotLevel = 50, SalvageMaterials = 81 },
            new RarityInfo { Color = new Color(0.75f, 0.28f, 0.26f), StatMultiplier = 10f, MaxSlotLevel = 60, SalvageMaterials = 243 },
        };

        [Header("Ghép")]
        [Tooltip("Equal pieces (same item, same rarity) merged into one of the next rarity.")]
        [Min(2)] public int MergeCount = 3;

        [Header("Nâng cấp ô")]
        [Tooltip("Each slot level above 1 adds this to the stats of the piece worn there (0.05 = +5% per level). " +
                 "The level belongs to the slot: it stays when the piece is changed.")]
        [Min(0f)] public float LevelBonus = 0.05f;
        [Tooltip("Gold for level 1 -> 2.")]
        [Min(0)] public int FirstGold = 100;
        [Tooltip("Gold cost x this per level.")]
        [Min(1f)] public float GoldGrowth = 1.12f;
        [Tooltip("Gold costs are rounded to this.")]
        [Min(1)] public int GoldRounding = 10;
        [Tooltip("Materials of that slot for level 1 -> 2.")]
        [Min(0)] public int FirstMaterials = 1;
        [Tooltip("Extra materials per level (0.5 = one more every two levels).")]
        [Min(0f)] public float MaterialsPerLevel = 0.5f;

        [Header("Khởi đầu")]
        [Tooltip("Given once to every player (Common), the first time the gear system starts.")]
        public EquipmentData[] StarterItems = new EquipmentData[0];

        public RarityInfo Info(Rarity rarity) =>
            Rarities.Length == 0 ? new RarityInfo() : Rarities[Mathf.Clamp((int)rarity, 0, Rarities.Length - 1)];

        public static int RarityCount => Enum.GetValues(typeof(Rarity)).Length;

        public EquipmentData Find(string id)
        {
            foreach (var item in Items)
                if (item != null && item.name == id) return item;
            return null;
        }

        public static EquipmentSettings LoadOrDefault()
        {
            var settings = Resources.Load<EquipmentSettings>("EquipmentSettings");
            return settings != null ? settings : CreateInstance<EquipmentSettings>();
        }
    }

    [Serializable]
    public sealed class RarityInfo
    {
        [Tooltip("Frame color in the UI.")]
        public Color Color = Color.white;
        [Tooltip("The piece's stats x this.")]
        [Min(0f)] public float StatMultiplier = 1f;
        [Tooltip("A slot wearing a piece of this rarity can be upgraded up to this level.")]
        [Min(1)] public int MaxSlotLevel = 10;
        [Tooltip("Materials (of its slot) given when a piece of this rarity is salvaged.")]
        [Min(0)] public int SalvageMaterials = 1;
    }
}
