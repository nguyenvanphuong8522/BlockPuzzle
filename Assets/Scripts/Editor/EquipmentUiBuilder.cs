using System.IO;
using System.Linq;
using Survivor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static UiPrefabBuilder;

// Menu "Survivor/Add equipment to hero page": the gear system on Home > Trang bị.
//   - creates EquipmentSettings.asset and the six pieces (Resources/Equipment) when missing
//   - on the HomePopup prefab: hero moved up, six slots around it, the inventory grid below, the piece panel,
//     a red dot on the Trang bị tab; reward lists get the gear icon
// Safe to run again: the gear part of the page is rebuilt, existing assets are kept.
public static class EquipmentUiBuilder
{
    const string HomePath = "Assets/Prefabs/UI/HomePopup.prefab";
    const string SettingsPath = "Assets/Resources/EquipmentSettings.asset";
    const string ItemDir = "Assets/Resources/Equipment";
    const string UiDir = "Assets/Art/UI";

    static readonly Color Gold = new Color(1f, 0.85f, 0.3f);
    static readonly Color PanelColor = new Color(0.1f, 0.11f, 0.16f, 0.97f);
    static readonly string[] SlotIcons = { "ui_equip_weapon", "ui_equip_helmet", "ui_equip_armor", "ui_equip_gloves", "ui_equip_boots", "ui_equip_necklace" };

    [MenuItem("Survivor/Add equipment to hero page")]
    public static void Run()
    {
        CreateUiSprites();
        var settings = EnsureAssets();
        var root = PrefabUtility.LoadPrefabContents(HomePath);
        try
        {
            var popup = root.GetComponent<HomePopup>();
            var hero = root.GetComponentInChildren<HeroPage>(true);
            if (popup == null || hero == null)
            {
                Debug.LogError(HomePath + ": HomePopup / HeroPage not found (run \"Add hero + talent pages to Home UI\" first).");
                return;
            }
            BuildGear(hero, (RectTransform)hero.transform);
            AddTabDot(popup, root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, HomePath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        SetRewardIcons();
        AssetDatabase.SaveAssets();
        Debug.Log($"Equipment: {settings.Items.Length} pieces, hero page updated.");
    }

    // ---------------- Assets ----------------

    static EquipmentSettings EnsureAssets()
    {
        Directory.CreateDirectory(ItemDir);
        var items = new[]
        {
            Piece("eq_cutlass", EquipSlot.Weapon, (HeroStat.Atk, 15f)),
            Piece("eq_bandana", EquipSlot.Helmet, (HeroStat.Hp, 40f)),
            Piece("eq_vest", EquipSlot.Armor, (HeroStat.Hp, 60f), (HeroStat.Defense, 0.01f)),
            Piece("eq_gloves", EquipSlot.Gloves, (HeroStat.Atk, 8f), (HeroStat.CritChance, 0.01f)),
            Piece("eq_boots", EquipSlot.Boots, (HeroStat.Hp, 30f), (HeroStat.MoveSpeed, 0.1f)),
            Piece("eq_necklace", EquipSlot.Necklace, (HeroStat.Atk, 6f), (HeroStat.CritDamage, 0.05f)),
        };
        var settings = AssetDatabase.LoadAssetAtPath<EquipmentSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<EquipmentSettings>();
            settings.Items = items;
            settings.StarterItems = new[] { items[0] };
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        else
        {
            var list = settings.Items.Where(i => i != null).ToList();
            foreach (var item in items)
                if (!list.Contains(item)) list.Add(item);
            settings.Items = list.ToArray();
            EditorUtility.SetDirty(settings);
        }
        return settings;
    }

    // Creates the piece when missing (an existing one keeps its stats); always refreshes its picture.
    static EquipmentData Piece(string id, EquipSlot slot, params (HeroStat stat, float value)[] stats)
    {
        var path = $"{ItemDir}/{id}.asset";
        var data = AssetDatabase.LoadAssetAtPath<EquipmentData>(path);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<EquipmentData>();
            data.Slot = slot;
            data.Stats = stats.Select(s => new EquipStat { Stat = s.stat, Value = s.value }).ToArray();
            AssetDatabase.CreateAsset(data, path);
        }
        data.Icon = Icon(SlotIcons[(int)slot]);
        EditorUtility.SetDirty(data);
        return data;
    }

    static Sprite Icon(string name)
    {
        var path = $"{UiDir}/{name}.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single))
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogWarning($"{path} not found: run Tools/AssetGen (equipment icons) first.");
        return sprite;
    }

    // ---------------- Hero page ----------------

    static void BuildGear(HeroPage hero, RectTransform page)
    {
        foreach (var old in new[] { "Gear", "ItemPanel" })
        {
            var t = page.Find(old);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        // Make room: the hero goes up and gets smaller, the info button moves next to the HP pill.
        Move(page, "Hero", new Vector2(0, 250), new Vector2(460, 460));
        Move(page, "Shadow", new Vector2(0, 50), new Vector2(380, 96));
        Move(page, "HeroName", new Vector2(0, -10), new Vector2(700, 70));
        Move(page, "InfoButton", new Vector2(455, 570), new Vector2(96, 96));
        var info = page.Find("InfoButton");
        if (info != null)
            foreach (Transform child in info)
                if (child.name is "Ring" or "Inner") ((RectTransform)child).sizeDelta *= 96f / 110f;

        var gear = Rect(page, "Gear");
        gear.Stretch();
        // The detail panel stays on top of everything.
        var details = page.Find("Details");
        gear.SetSiblingIndex(details != null ? details.GetSiblingIndex() : page.childCount - 1);

        // Six slots: weapon, helmet, armor on the left; gloves, boots, necklace on the right.
        var slots = new EquipItemView[EquipSlots.Count];
        var ys = new[] { 420f, 240f, 60f };
        for (var i = 0; i < slots.Length; i++)
        {
            var x = i < 3 ? -390f : 390f;
            slots[i] = ItemView(gear, "Slot" + (EquipSlot)i, new Vector2(x, ys[i % 3]), 170f, true);
        }

        // Inventory: title, then a scrolling grid down to the tab bar.
        var title = CodeText(gear, "InventoryTitle", "Kho đồ", 44, Gold);
        title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -85), new Vector2(1000, 64));
        var area = Img(gear, "Inventory", square, new Color(0f, 0f, 0f, 0.35f));
        var a = area.rectTransform;
        a.anchorMin = new Vector2(0.5f, 0f);
        a.anchorMax = new Vector2(0.5f, 0.5f);
        a.pivot = new Vector2(0.5f, 0.5f);
        a.offsetMin = new Vector2(-510, 185);
        a.offsetMax = new Vector2(510, -125);
        area.gameObject.AddComponent<RectMask2D>();
        var content = Rect(a, "Content");
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.padding = new RectOffset(16, 16, 16, 24);
        grid.cellSize = new Vector2(150, 150);
        grid.spacing = new Vector2(14, 14);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 6;
        grid.childAlignment = TextAnchor.UpperCenter;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.viewport = a;
        scroll.content = content;
        scroll.scrollSensitivity = 40f;
        scroll.decelerationRate = 0.12f;
        var template = ItemView(gear, "ItemTemplate", Vector2.zero, 150f, false);
        template.gameObject.SetActive(false);

        var message = CodeText(gear, "Message", "", 40, Color.white);
        message.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 130), new Vector2(1000, 64));
        message.raycastTarget = false;

        // Piece panel (hidden): dark blocker, panel, big picture, name, rarity / slot, stats, slot line, four buttons.
        var panelRoot = Rect(page, "ItemPanel");
        panelRoot.Stretch();
        var blocker = Img(panelRoot, "Blocker", square, new Color(0f, 0f, 0f, 0.6f));
        blocker.rectTransform.Stretch();
        var blockerButton = blocker.gameObject.AddComponent<TapButton>();
        Silent(blockerButton);
        var panel = Img(panelRoot, "Panel", square, PanelColor);
        panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(880, 1040));
        Highlight(panel.gameObject, 4).enabled = true;
        var big = ItemView(panel.transform, "Icon", new Vector2(0, 340), 210f, false);
        big.Button.enabled = false;
        var itemName = CodeText(panel.transform, "Name", "Kiếm", 56, Color.white);
        itemName.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Vector2(800, 76));
        itemName.fontStyle = FontStyles.Bold;
        var itemInfo = CodeText(panel.transform, "Info", "Thường · Vũ khí", 38, new Color(1f, 1f, 1f, 0.75f));
        itemInfo.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 128), new Vector2(800, 56));
        var stats = CodeText(panel.transform, "Stats", "ATK + 15", 42, Color.white);
        stats.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(780, 170));
        stats.lineSpacing = 12;
        var slotInfo = CodeText(panel.transform, "SlotInfo", "", 34, Gold);
        slotInfo.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(800, 110));
        var equip = PanelButton(panel.transform, "Equip", new Vector2(-205, -270), new Color(0.25f, 0.6f, 0.95f));
        var merge = PanelButton(panel.transform, "Merge", new Vector2(205, -270), new Color(0.72f, 0.4f, 0.98f));
        var salvage = PanelButton(panel.transform, "Salvage", new Vector2(-205, -400), new Color(0.55f, 0.4f, 0.3f));
        var upgrade = PanelButton(panel.transform, "Upgrade", new Vector2(205, -400), new Color(0.3f, 0.75f, 0.35f));
        var close = Img(panel.transform, "Close", circle, new Color(0.85f, 0.25f, 0.25f));
        close.rectTransform.Place(new Vector2(1f, 1f), new Vector2(-10, -10), new Vector2(84, 84));
        Txt(close.transform, "X", "X", 46, Color.white).rectTransform.Stretch();
        var closeButton = close.gameObject.AddComponent<TapButton>();
        panelRoot.gameObject.SetActive(false);
        // Stat details stay above the piece panel too.
        if (details != null) details.SetAsLastSibling();

        WireArray(hero, "slots", slots.Cast<Object>().ToArray());
        WireArray(hero, "slotIcons", SlotIcons.Select(n => (Object)Icon(n)).ToArray());
        Wire(hero, "inventory", content);
        Wire(hero, "itemTemplate", template);
        Wire(hero, "inventoryTitle", title);
        Wire(hero, "message", message);
        Wire(hero, "itemPanel", panelRoot.gameObject);
        Wire(hero, "itemBlocker", blockerButton);
        Wire(hero, "itemClose", closeButton);
        Wire(hero, "itemIcon", big);
        Wire(hero, "itemName", itemName);
        Wire(hero, "itemInfo", itemInfo);
        Wire(hero, "itemStats", stats);
        Wire(hero, "slotInfo", slotInfo);
        Wire(hero, "equipButton", equip.button);
        Wire(hero, "equipLabel", equip.label);
        Wire(hero, "mergeButton", merge.button);
        Wire(hero, "mergeLabel", merge.label);
        Wire(hero, "salvageButton", salvage.button);
        Wire(hero, "salvageLabel", salvage.label);
        Wire(hero, "upgradeButton", upgrade.button);
        Wire(hero, "upgradeLabel", upgrade.label);
    }

    static void Move(RectTransform page, string child, Vector2 pos, Vector2 size)
    {
        if (page.Find(child) is RectTransform rt) rt.Place(new Vector2(0.5f, 0.5f), pos, size);
    }

    // A gear square: rarity frame, dark inside, picture, label strip at the bottom, worn mark, merge dot.
    static EquipItemView ItemView(Transform parent, string name, Vector2 pos, float size, bool slot)
    {
        var frame = Img(parent, name, square, new Color(0.3f, 0.32f, 0.38f));
        frame.rectTransform.Place(new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        var view = frame.gameObject.AddComponent<EquipItemView>();
        view.Frame = frame;
        var inside = Img(frame.transform, "Inside", square, new Color(0.08f, 0.09f, 0.13f, 0.92f));
        inside.rectTransform.Stretch(new Vector2(-12, -12));
        inside.raycastTarget = false;
        var icon = Img(frame.transform, "Icon", null, Color.white);
        icon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, size * 0.06f), new Vector2(size * 0.72f, size * 0.72f));
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        view.Icon = icon;
        var strip = Img(frame.transform, "Strip", square, new Color(0f, 0f, 0f, 0.6f));
        strip.rectTransform.anchorMin = new Vector2(0f, 0f);
        strip.rectTransform.anchorMax = new Vector2(1f, 0f);
        strip.rectTransform.pivot = new Vector2(0.5f, 0f);
        strip.rectTransform.anchoredPosition = new Vector2(0, 6);
        strip.rectTransform.sizeDelta = new Vector2(-12, size * 0.24f);
        strip.raycastTarget = false;
        var label = CodeText(strip.transform, "Label", slot ? "Lv 1" : "", size * 0.17f, Color.white);
        label.rectTransform.Stretch();
        label.enableAutoSizing = true;
        label.fontSizeMin = 14;
        label.fontSizeMax = size * 0.17f;
        label.raycastTarget = false;
        view.Label = label;
        var worn = Img(frame.transform, "Worn", circle, new Color(0.3f, 0.85f, 0.35f));
        worn.rectTransform.Place(new Vector2(0f, 1f), new Vector2(size * 0.14f, -size * 0.14f), new Vector2(size * 0.2f, size * 0.2f));
        worn.raycastTarget = false;
        Txt(worn.transform, "E", "E", size * 0.13f, Color.white).rectTransform.Stretch();
        view.WornMark = worn.gameObject;
        view.MergeDot = RedDot(frame.transform, size * 0.2f);
        view.MergeDot.SetActive(false);
        worn.gameObject.SetActive(false);
        view.Button = frame.gameObject.AddComponent<TapButton>();
        return view;
    }

    static (TapButton button, TextMeshProUGUI label) PanelButton(Transform parent, string name, Vector2 pos, Color color)
    {
        var bg = Img(parent, name, square, color);
        bg.rectTransform.Place(new Vector2(0.5f, 0.5f), pos, new Vector2(380, 112));
        Highlight(bg.gameObject, 3).enabled = true;
        var label = CodeText(bg.transform, "Label", name, 38, Color.white);
        label.rectTransform.Stretch(new Vector2(-20, -8));
        label.enableAutoSizing = true;
        label.fontSizeMin = 22;
        label.fontSizeMax = 38;
        return (bg.gameObject.AddComponent<TapButton>(), label);
    }

    // ---------------- Tab dot, reward icons ----------------

    static void AddTabDot(HomePopup popup, Transform root)
    {
        var tab = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "GearTab");
        if (tab == null)
        {
            Debug.LogWarning("HomePopup: GearTab not found, no red dot on the Trang bị tab.");
            return;
        }
        var old = tab.Find("GearDot");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var dot = RedDot(tab, 40);
        dot.name = "GearDot";
        ((RectTransform)dot.transform).Place(new Vector2(1f, 1f), new Vector2(-40, -30), new Vector2(40, 40));
        dot.SetActive(false);
        Wire(popup, "gearDot", dot);
    }

    static void SetRewardIcons()
    {
        var icon = Icon("ui_equip_weapon");
        foreach (var name in new[] { "ChapterRewardPopup", "ResultPopup", "PatrolPopup" })
        {
            var path = $"Assets/Prefabs/UI/{name}.prefab";
            if (!File.Exists(path)) continue;
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var view in prefab.GetComponentsInChildren<RewardListView>(true)) Wire(view, "equipmentIcon", icon);
                PrefabUtility.SaveAsPrefabAsset(prefab, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
        }
    }

    // ---------------- Small helpers (same look as HomeUiBuilder) ----------------

    static TextMeshProUGUI CodeText(Transform parent, string name, string text, float size, Color color)
    {
        var t = Txt(parent, name, text, size, color);
        t.gameObject.AddComponent<LocalizedFont>();
        return t;
    }

    static GameObject RedDot(Transform parent, float size)
    {
        var dot = Img(parent, "RedDot", circle, new Color(0.95f, 0.2f, 0.2f));
        dot.rectTransform.Place(new Vector2(1f, 1f), new Vector2(-size * 0.35f, -size * 0.35f), new Vector2(size, size));
        dot.raycastTarget = false;
        var ring = dot.gameObject.AddComponent<Outline>();
        ring.effectColor = Color.white;
        ring.effectDistance = new Vector2(3, -3);
        return dot.gameObject;
    }

    static void Silent(TapButton button)
    {
        var so = new SerializedObject(button);
        so.FindProperty("playSound").boolValue = false;
        so.FindProperty("pressScale").floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
