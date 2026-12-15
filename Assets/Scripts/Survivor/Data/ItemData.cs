using UnityEngine;

namespace Survivor
{
    // One asset per item (Assets/Resources/Upgrades/Items). Duplicate one to make a new item with the same kind
    // of bonus (e.g. a stronger boot). Changes apply immediately, even in Play Mode.
    [CreateAssetMenu(menuName = "Survivor/Item", fileName = "Item")]
    public sealed class ItemData : ScriptableObject, IHasEditorPreview
    {
        [Header("Editor")]
        [Tooltip("Picture shown for this asset in the Game Config window and the Inspector. Editor only: the game never " +
                 "uses it and it is not packed into a build. Fill empty ones: Survivor/Editor Previews/Fill Empty.")]
        public EditorPreview PreviewImage;
        EditorPreview IHasEditorPreview.Preview { get => PreviewImage; set => PreviewImage = value; }

        [Header("Thẻ chọn")]
        [Tooltip("Off = never offered on the item cards.")]
        public bool Enabled = true;
        public string DisplayName = "Đồ";
        [Tooltip("Card text. {0} = the amount per pick (shown as a percent for % stats), {1} = the cap (Giảm sát thương only).")]
        [TextArea(2, 4)] public string Description = "";
        public Sprite Icon;
        public Color Tint = Color.white;
        [Tooltip("Order on the list (lower first). Only matters for debug tools; the cards are shuffled.")]
        public int SortOrder;

        [Header("Hiệu quả")]
        [Tooltip("The stat it raises. Tốc chạy, Tầm nhặt, Hồi chiêu, Phạm vi: + this % of the value. ATK: + damage " +
                 "multiplier (0.1 = +10%). Máu tối đa: also heals that much. Giảm sát thương: capped by Cap below.")]
        public HeroStat Stat;
        [Tooltip("Bonus per pick. % stats use fractions: 0.08 = +8%. Máu tối đa / Hồi máu use plain numbers.")]
        public float AmountPerPick = 0.1f;
        [Tooltip("How many times it can be picked.")]
        [Range(1, 20)] public int MaxPicks = 5;
        [Tooltip("Giảm sát thương only: the total reduction never goes above this (0.3 = at most -30%).")]
        [Range(0f, 0.95f)] public float Cap = 0.3f;

        // Stats an item raises by a percent of their value (the others get the plain amount).
        static bool RaisesByPercent(HeroStat stat) =>
            stat is HeroStat.MoveSpeed or HeroStat.Magnet or HeroStat.Haste or HeroStat.Area;

        public bool IsPercent => RaisesByPercent(Stat) || Stat == HeroStat.Atk || HeroStats.IsPercent(Stat);

        // Translated texts: Localization.csv "item.<asset name>.name / .desc"; the fields above when missing.
        public string LocalizedName => Loc.Get($"item.{name}.name", DisplayName);
        string LocalizedDescriptionPattern => Loc.Get($"item.{name}.desc", Description);

        public string FormatDescription()
        {
            var amount = IsPercent ? (AmountPerPick * 100f).ToString("0.#") : AmountPerPick.ToString("0.##");
            var cap = (Cap * 100f).ToString("0");
            var pattern = LocalizedDescriptionPattern;
            try { return string.Format(pattern ?? "", amount, cap); }
            catch (System.FormatException) { return pattern; }
        }

        // Gives the bonus to the hero.
        public void Apply(Player player)
        {
            var stats = player.Stats;
            if (Stat == HeroStat.Hp)
            {
                player.IncreaseMaxHp(AmountPerPick); // also heals that much
                return;
            }
            if (RaisesByPercent(Stat)) stats.Add(Stat, StatLayer.Run, 0f, AmountPerPick);
            else stats.Add(Stat, StatLayer.Run, AmountPerPick);
            if (Stat == HeroStat.DamageReduction) stats.DamageReductionCap = Mathf.Max(stats.DamageReductionCap, Cap);
        }
    }
}
