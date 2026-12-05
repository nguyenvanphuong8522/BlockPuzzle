using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Survivor
{
    // Home > Trang bị: the hero in the middle, ATK and HP above it, the six gear slots around it (EquipSlot order:
    // weapon, helmet, armor on the left; gloves, boots, necklace on the right), the inventory below and an info button
    // that opens the stat detail panel. Tapping a slot or a piece opens the piece panel: wear / take off, merge,
    // salvage, and upgrade its slot. Stats = PlayerTuning + talents + worn gear (EquipmentService.Hero).
    public sealed class HeroPage : MonoBehaviour
    {
        [SerializeField] TextMeshProUGUI atkText;
        [SerializeField] TextMeshProUGUI hpText;
        [SerializeField] TextMeshProUGUI heroName;
        [SerializeField] TapButton infoButton;

        [Header("Chi tiết")]
        [SerializeField] GameObject detailPanel;
        [Tooltip("Full-screen dark area behind the panel: tap = close.")]
        [SerializeField] TapButton detailBlocker;
        [SerializeField] TapButton detailClose;
        [Tooltip("Stat names, one per line.")]
        [SerializeField] TextMeshProUGUI detailNames;
        [Tooltip("Stat values, one per line (same order as the names).")]
        [SerializeField] TextMeshProUGUI detailValues;

        [Header("Trang bị")]
        [Tooltip("One per EquipSlot, in its order.")]
        [SerializeField] EquipItemView[] slots = new EquipItemView[0];
        [Tooltip("Faint picture of an empty slot, one per EquipSlot.")]
        [SerializeField] Sprite[] slotIcons = new Sprite[0];
        [Tooltip("Grid the inventory pieces are added to.")]
        [SerializeField] RectTransform inventory;
        [Tooltip("Inactive piece copied once per owned piece.")]
        [SerializeField] EquipItemView itemTemplate;
        [SerializeField] TextMeshProUGUI inventoryTitle;
        [SerializeField] TextMeshProUGUI message;

        [Header("Bảng món đồ")]
        [SerializeField] GameObject itemPanel;
        [SerializeField] TapButton itemBlocker;
        [SerializeField] TapButton itemClose;
        [SerializeField] EquipItemView itemIcon;
        [SerializeField] TextMeshProUGUI itemName;
        [Tooltip("Rarity and slot.")]
        [SerializeField] TextMeshProUGUI itemInfo;
        [SerializeField] TextMeshProUGUI itemStats;
        [Tooltip("Slot level, materials.")]
        [SerializeField] TextMeshProUGUI slotInfo;
        [SerializeField] TapButton equipButton;
        [SerializeField] TextMeshProUGUI equipLabel;
        [SerializeField] TapButton mergeButton;
        [SerializeField] TextMeshProUGUI mergeLabel;
        [SerializeField] TapButton salvageButton;
        [SerializeField] TextMeshProUGUI salvageLabel;
        [SerializeField] TapButton upgradeButton;
        [SerializeField] TextMeshProUGUI upgradeLabel;

        EquipmentService equipment;
        readonly List<EquipItemView> pieces = new List<EquipItemView>();
        readonly System.Text.StringBuilder names = new System.Text.StringBuilder(), values = new System.Text.StringBuilder();
        int openUid;         // piece shown in the piece panel, 0 = closed
        float messageUntil;

        [Inject]
        public void Construct(EquipmentService equipmentService)
        {
            equipment = equipmentService;
            equipment.Changed += Refresh;
            Loc.Changed += Refresh;
            if (infoButton != null) infoButton.OnPressed = () => ShowDetails(!detailPanel.activeSelf);
            if (detailBlocker != null) detailBlocker.OnPressed = () => ShowDetails(false);
            if (detailClose != null) detailClose.OnPressed = () => ShowDetails(false);
            if (itemBlocker != null) itemBlocker.OnPressed = CloseItem;
            if (itemClose != null) itemClose.OnPressed = CloseItem;
            if (equipButton != null) equipButton.OnPressed = ToggleWear;
            if (mergeButton != null) mergeButton.OnPressed = MergeOpen;
            if (salvageButton != null) salvageButton.OnPressed = SalvageOpen;
            if (upgradeButton != null) upgradeButton.OnPressed = UpgradeOpen;
            for (var i = 0; i < slots.Length; i++)
            {
                var slot = (EquipSlot)i;
                if (slots[i] != null) slots[i].Button.OnPressed = () => TapSlot(slot);
            }
            if (itemTemplate != null) itemTemplate.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (detailPanel != null) detailPanel.SetActive(false);
            CloseItem();
            Refresh();
        }

        void OnDestroy()
        {
            if (equipment != null) equipment.Changed -= Refresh;
            Loc.Changed -= Refresh;
        }

        void Update()
        {
            if (message != null && messageUntil > 0f && Time.unscaledTime > messageUntil)
            {
                messageUntil = 0f;
                message.text = "";
            }
        }

        void Say(string key, params object[] args)
        {
            if (message == null) return;
            message.text = args.Length > 0 ? Loc.Format(key, args) : Loc.Get(key);
            messageUntil = Time.unscaledTime + 2.5f;
        }

        void ShowDetails(bool show)
        {
            if (detailPanel == null) return;
            detailPanel.SetActive(show);
            if (show) Refresh();
        }

        void Refresh()
        {
            if (equipment == null) return;
            atkText.text = Mathf.RoundToInt(equipment.HeroAtk).ToString();
            hpText.text = Mathf.RoundToInt(equipment.HeroMaxHp).ToString();
            if (heroName != null) heroName.text = Loc.Get("hero.name");
            RefreshSlots();
            RefreshInventory();
            RefreshItemPanel();
            RefreshDetails();
        }

        void RefreshDetails()
        {
            if (detailNames == null || detailValues == null || detailPanel == null || !detailPanel.activeSelf) return;
            // Rows in HeroStats.DetailOrder; names and formats come from HeroStats.
            names.Clear();
            values.Clear();
            foreach (var stat in HeroStats.DetailOrder)
            {
                if (names.Length > 0)
                {
                    names.Append('\n');
                    values.Append('\n');
                }
                names.Append(HeroStats.Name(stat));
                values.Append(HeroStats.Format(stat, equipment.Hero(stat)));
            }
            detailNames.text = names.ToString();
            detailValues.text = values.ToString();
        }

        // ---- Slots and inventory ----

        Color FrameOf(OwnedEquipment item) =>
            item == null ? new Color(0.3f, 0.32f, 0.38f) : equipment.Settings.Info(EquipmentService.RarityOf(item)).Color;

        void RefreshSlots()
        {
            for (var i = 0; i < slots.Length && i < EquipSlots.Count; i++)
            {
                if (slots[i] == null) continue;
                var slot = (EquipSlot)i;
                var worn = equipment.Equipped(slot);
                var data = equipment.Data(worn);
                var level = Loc.Format("equip.level_short", equipment.SlotLevel(slot));
                if (data != null) slots[i].Show(data.Icon, FrameOf(worn), level, false, equipment.CheckMerge(worn) == EquipResult.Ok);
                else slots[i].Show(i < slotIcons.Length ? slotIcons[i] : null, FrameOf(null), level, false, false, true);
            }
        }

        void RefreshInventory()
        {
            if (inventory == null || itemTemplate == null) return;
            var list = equipment.Sorted();
            while (pieces.Count < list.Count)
            {
                var view = Instantiate(itemTemplate, inventory);
                pieces.Add(view);
            }
            for (var i = 0; i < pieces.Count; i++)
            {
                var view = pieces[i];
                var show = i < list.Count;
                view.gameObject.SetActive(show);
                if (!show) continue;
                var item = list[i];
                var uid = item.Uid;
                view.Button.OnPressed = () => OpenItem(uid);
                view.Show(equipment.Data(item).Icon, FrameOf(item), Rarities.Name(EquipmentService.RarityOf(item)),
                    equipment.IsEquipped(item), equipment.CheckMerge(item) == EquipResult.Ok);
            }
            if (inventoryTitle != null)
                inventoryTitle.text = list.Count == 0 ? Loc.Get("equip.inventory_empty") : Loc.Format("equip.inventory", list.Count);
        }

        void TapSlot(EquipSlot slot)
        {
            var worn = equipment.Equipped(slot);
            if (worn != null) OpenItem(worn.Uid);
            else Say("equip.slot_empty", EquipSlots.Name(slot));
        }

        // ---- Piece panel ----

        void OpenItem(int uid)
        {
            openUid = uid;
            if (itemPanel != null) itemPanel.SetActive(true);
            RefreshItemPanel();
        }

        void CloseItem()
        {
            openUid = 0;
            if (itemPanel != null) itemPanel.SetActive(false);
        }

        void RefreshItemPanel()
        {
            if (openUid == 0 || itemPanel == null) return;
            var item = equipment.Find(openUid);
            var data = equipment.Data(item);
            if (data == null)
            {
                CloseItem();
                return;
            }
            var rarity = EquipmentService.RarityOf(item);
            var worn = equipment.IsEquipped(item);
            var color = equipment.Settings.Info(rarity).Color;
            itemIcon.Show(data.Icon, color, null, worn, false);
            itemName.text = data.DisplayName;
            itemName.color = color;
            itemInfo.text = Loc.Format("equip.info", Rarities.Name(rarity), EquipSlots.Name(data.Slot));

            var stats = new System.Text.StringBuilder();
            for (var k = 0; k < data.Stats.Length; k++)
            {
                if (k > 0) stats.Append('\n');
                stats.Append(HeroStats.FormatBonus(data.Stats[k].Stat, equipment.StatValue(item, k)));
            }
            itemStats.text = stats.ToString();

            var slot = data.Slot;
            var level = equipment.SlotLevel(slot);
            var max = worn ? equipment.SlotMaxLevel(slot) : equipment.Settings.Info(rarity).MaxSlotLevel;
            slotInfo.text = Loc.Format("equip.slot_info", EquipSlots.Name(slot), level, max,
                Mathf.RoundToInt(equipment.Settings.LevelBonus * (level - 1) * 100f), equipment.Materials(slot));

            equipLabel.text = Loc.Get(worn ? "equip.unequip" : "equip.equip");

            var merge = equipment.CheckMerge(item);
            mergeButton.Interactable = merge == EquipResult.Ok;
            mergeLabel.text = merge == EquipResult.MaxRarity
                ? Loc.Get("equip.merge_max")
                : Loc.Format("equip.merge", equipment.CountSame(item), equipment.Settings.MergeCount);

            salvageButton.Interactable = !worn;
            salvageLabel.text = Loc.Format("equip.salvage", equipment.SalvageValue(item));

            upgradeButton.gameObject.SetActive(worn);
            if (worn)
            {
                var check = equipment.CheckUpgrade(slot);
                // Missing gold / materials: still tappable, so the player is told what is missing.
                upgradeButton.Interactable = check is EquipResult.Ok or EquipResult.NoGold or EquipResult.NoMaterials;
                upgradeLabel.text = check == EquipResult.MaxLevel
                    ? Loc.Get("equip.upgrade_max")
                    : Loc.Format("equip.upgrade", equipment.UpgradeGold(slot), equipment.UpgradeMaterials(slot));
            }
        }

        void ToggleWear()
        {
            var item = equipment.Find(openUid);
            var data = equipment.Data(item);
            if (data == null) return;
            if (equipment.IsEquipped(item)) equipment.Unequip(data.Slot);
            else equipment.Equip(item);
        }

        void MergeOpen()
        {
            var item = equipment.Find(openUid);
            var merged = equipment.Merge(item);
            if (merged == null) return;
            openUid = merged.Uid;
            Say("equip.merged", Rarities.Name(EquipmentService.RarityOf(merged)));
            RefreshItemPanel();
        }

        void SalvageOpen()
        {
            var item = equipment.Find(openUid);
            var data = equipment.Data(item);
            if (data == null) return;
            var gain = equipment.SalvageValue(item);
            if (equipment.Salvage(item) != EquipResult.Ok) return;
            Say("equip.salvaged", gain, EquipSlots.Name(data.Slot));
            CloseItem();
        }

        void UpgradeOpen()
        {
            var data = equipment.Data(equipment.Find(openUid));
            if (data == null) return;
            switch (equipment.TryUpgrade(data.Slot))
            {
                case EquipResult.NoGold: Say("equip.no_gold"); break;
                case EquipResult.NoMaterials: Say("equip.no_materials"); break;
            }
        }
    }
}
