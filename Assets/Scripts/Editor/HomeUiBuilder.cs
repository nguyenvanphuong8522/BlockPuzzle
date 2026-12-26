using System.Linq;
using System.Collections.Generic;
using System.IO;
using Survivor;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.UI;
using static UiPrefabBuilder;

// Menu "Survivor/Build Home UI": the Home screen (energy, settings, chapter card, Play), the Settings popup (volumes,
// language) and the Yes / No popup, as Addressable prefabs added to PopupCatalog. Also creates HomeSettings.asset and
// three chapters (Resources/Chapters) when missing. Existing prefabs / assets are NOT overwritten (safe to run again);
// "Rebuild Home UI (overwrite)" remakes the three prefabs.
public static class HomeUiBuilder
{
    const string PrefabDir = "Assets/Prefabs/UI";
    const string CatalogPath = "Assets/Resources/PopupCatalog.asset";
    const string HomeSettingsPath = "Assets/Resources/HomeSettings.asset";
    const string ChapterDir = "Assets/Resources/Chapters";
    const string SpriteDir = "Assets/Art/Sprites";
    const string UiDir = "Assets/Art/UI";

    static readonly Color Gold = new Color(1f, 0.85f, 0.3f);
    static readonly Color PanelColor = new Color(0.13f, 0.16f, 0.22f, 0.97f);

    [MenuItem("Survivor/Build Home UI")]
    public static void Build() => Run(false);

    [MenuItem("Survivor/Rebuild Home UI (overwrite)")]
    public static void Rebuild()
    {
        if (Application.isBatchMode || EditorUtility.DisplayDialog("Rebuild Home UI",
                "This overwrites HomePopup, SettingsPopup and ConfirmPopup prefabs. Your edits to them will be lost.",
                "Overwrite", "Cancel"))
            Run(true);
    }

    static void Run(bool overwrite)
    {
        Directory.CreateDirectory(PrefabDir);
        CreateUiSprites();
        var home = Save("HomePopup", BuildHome, overwrite);
        var settings = Save("SettingsPopup", BuildSettings, overwrite);
        var confirm = Save("ConfirmPopup", BuildConfirm, overwrite);
        var rewards = Save("ChapterRewardPopup", BuildChapterRewards, overwrite);
        var patrol = Save("PatrolPopup", BuildPatrol, overwrite);
        var rename = Save("RenamePopup", BuildRename, overwrite);
        AddToCatalog(home, settings, confirm, rewards, patrol, rename);
        EnsureHomeSettings();
        AssetDatabase.SaveAssets();
        Debug.Log("Survivor: Home UI ready (HomePopup, SettingsPopup, ConfirmPopup, HomeSettings, chapters).");
    }

    static GameObject Save(string name, System.Func<GameObject> build, bool overwrite)
    {
        var path = $"{PrefabDir}/{name}.prefab";
        if (!overwrite && File.Exists(path)) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var go = build();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ---------------- Helpers ----------------

    // UI pictures live in Assets/Art/UI (UiSprites atlas); older ones may still be in Art/Sprites.
    internal static Sprite Icon(string name)
    {
        var path = $"{UiDir}/{name}.png";
        if (!File.Exists(path)) path = $"{SpriteDir}/{name}.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single))
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // Fixed label: its words come from Localization.csv (key).
    internal static TextMeshProUGUI Label(Transform parent, string name, string key, string text, float size, Color? color = null)
    {
        var t = Txt(parent, name, text, size, color);
        t.gameObject.AddComponent<LocalizedText>().Key = key;
        return t;
    }

    // Text written by code: only its font follows the language.
    internal static TextMeshProUGUI CodeText(Transform parent, string name, string text, float size, Color? color = null)
    {
        var t = Txt(parent, name, text, size, color);
        t.gameObject.AddComponent<LocalizedFont>();
        return t;
    }

    static TapButton RoundButton(Transform parent, string name, Vector2 anchor, Vector2 pos, float size, Sprite icon, float iconScale)
    {
        var bg = Img(parent, name, circle, new Color(0f, 0f, 0f, 0.55f));
        bg.rectTransform.Place(anchor, pos, new Vector2(size, size));
        var ic = Img(bg.transform, "Icon", icon, Color.white);
        ic.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * iconScale, size * iconScale));
        ic.preserveAspect = true;
        ic.raycastTarget = false;
        return bg.gameObject.AddComponent<TapButton>();
    }

    static void LabelButton(Transform parent, string name, string key, string text, Vector2 pos, Vector2 size, Color color,
        out TapButton button)
    {
        var bg = Img(parent, name, square, color);
        bg.rectTransform.Place(new Vector2(0.5f, 0.5f), pos, size);
        Label(bg.transform, "Label", key, text, 44).rectTransform.Stretch();
        button = bg.gameObject.AddComponent<TapButton>();
    }

    // ---------------- Home ----------------

    static GameObject BuildHome()
    {
        var (root, group) = PopupRoot<HomePopup>("HomePopup", 0f);
        var popup = root.GetComponent<HomePopup>();
        var gear = Icon("ui_gear");
        var bolt = Icon("ui_energy");
        var lockIcon = Icon("ui_lock");
        var arrow = Icon("ui_arrow");

        // Background (opaque: the game world is not drawn while Home is open) and the title.
        var bg = Img(group, "Background", square, new Color(0.06f, 0.15f, 0.26f, 1f));
        bg.rectTransform.Stretch();
        Label(group, "Title", "home.title", "PAL RUSH", 120, Gold).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0, -260), new Vector2(1000, 150));
        Label(group, "Subtitle", "home.subtitle", "SURVIVORS", 56, Color.white).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0, -355), new Vector2(1000, 70));

        // Energy pill, top left: bolt + "60/60", refill timer under it.
        var pill = Img(group, "Energy", square, new Color(0f, 0f, 0f, 0.55f));
        pill.rectTransform.Place(new Vector2(0f, 1f), new Vector2(200, -80), new Vector2(300, 84));
        var boltImage = Img(pill.transform, "Icon", bolt, Gold);
        boltImage.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(46, 0), new Vector2(70, 70));
        boltImage.preserveAspect = true;
        var energyText = CodeText(pill.transform, "Value", "60/60", 46);
        energyText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(30, 0), new Vector2(200, 70));
        var energyTimer = CodeText(group, "EnergyTimer", "Đầy", 30, new Color(1f, 1f, 1f, 0.85f));
        energyTimer.rectTransform.Place(new Vector2(0f, 1f), new Vector2(200, -150), new Vector2(300, 44));

        // Settings, top right.
        var settings = RoundButton(group, "SettingsButton", new Vector2(1f, 1f), new Vector2(-80, -80), 110, gear, 0.62f);

        // Chapter card.
        var card = Img(group, "ChapterCard", square, new Color(0.25f, 0.42f, 0.56f, 1f));
        card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(820, 960));
        var c = card.transform;
        var number = CodeText(c, "Number", "Chương 1", 44, new Color(1f, 1f, 1f, 0.8f));
        number.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(760, 60));
        var name = CodeText(c, "Name", "Bãi Cát Vàng", 64, Gold);
        name.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -135), new Vector2(760, 90));
        name.enableAutoSizing = true;
        name.fontSizeMin = 36;
        name.fontSizeMax = 64;
        var previewBack = Img(c, "PreviewBack", circle, new Color(0f, 0f, 0f, 0.25f));
        previewBack.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(560, 560));
        previewBack.raycastTarget = false;
        var preview = Img(c, "Preview", null, Color.white);
        preview.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(540, 540));
        preview.preserveAspect = true;
        preview.raycastTarget = false;
        var info = CodeText(c, "Info", "Kỷ lục: 00:00", 38);
        info.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 110), new Vector2(760, 120));
        info.textWrappingMode = TextWrappingModes.Normal;
        var page = CodeText(c, "Page", "1 / 3", 30, new Color(1f, 1f, 1f, 0.6f));
        page.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(300, 44));

        var lockOverlay = Img(c, "Locked", square, new Color(0f, 0f, 0f, 0.45f));
        lockOverlay.rectTransform.Stretch();
        lockOverlay.raycastTarget = false;
        var lockImage = Img(lockOverlay.transform, "Icon", lockIcon, new Color(1f, 1f, 1f, 0.9f));
        lockImage.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(200, 200));
        lockImage.preserveAspect = true;
        lockImage.raycastTarget = false;

        var swipe = card.gameObject.AddComponent<SwipeArea>();

        // Arrows beside the card.
        var previous = RoundButton(group, "PreviousButton", new Vector2(0.5f, 0.5f), new Vector2(-470, 80), 96, arrow, 0.55f);
        previous.transform.Find("Icon").localRotation = Quaternion.Euler(0, 0, 180);
        var next = RoundButton(group, "NextButton", new Vector2(0.5f, 0.5f), new Vector2(470, 80), 96, arrow, 0.55f);

        // Play button + energy cost, message line above it.
        var message = CodeText(group, "Message", "", 36, new Color(1f, 0.55f, 0.5f));
        message.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 450), new Vector2(1000, 60));
        var play = Img(group, "PlayButton", square, new Color(1f, 0.72f, 0.15f));
        play.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 300), new Vector2(600, 180));
        Label(play.transform, "Label", "home.play", "BẮT ĐẦU", 72, new Color(0.3f, 0.15f, 0.05f)).rectTransform
            .Place(new Vector2(0.5f, 0.5f), new Vector2(0, 18), new Vector2(560, 100));
        var costIcon = Img(play.transform, "CostIcon", bolt, new Color(0.3f, 0.15f, 0.05f));
        costIcon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-30, -50), new Vector2(40, 40));
        costIcon.preserveAspect = true;
        costIcon.raycastTarget = false;
        var cost = CodeText(play.transform, "Cost", "5", 36, new Color(0.3f, 0.15f, 0.05f));
        cost.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(20, -50), new Vector2(80, 44));
        cost.alignment = TextAlignmentOptions.Left;
        var playButton = play.gameObject.AddComponent<TapButton>();

        Wire(popup, "energyText", energyText);
        Wire(popup, "energyTimer", energyTimer);
        Wire(popup, "settingsButton", settings);
        Wire(popup, "card", card);
        Wire(popup, "chapterNumber", number);
        Wire(popup, "chapterName", name);
        Wire(popup, "preview", preview);
        Wire(popup, "chapterInfo", info);
        Wire(popup, "pageText", page);
        Wire(popup, "lockOverlay", lockOverlay.gameObject);
        Wire(popup, "previousButton", previous);
        Wire(popup, "nextButton", next);
        Wire(popup, "swipe", swipe);
        Wire(popup, "playButton", playButton);
        Wire(popup, "playBackground", play);
        Wire(popup, "playCost", cost);
        Wire(popup, "message", message);
        AddGemUi(popup, pill.rectTransform);
        AddGoldUi(popup, (RectTransform)group.Find("Gems"));
        AddRewardButton(popup, (RectTransform)group);
        AddPatrolButton(popup, (RectTransform)group);
        AddProfileUi(popup, (RectTransform)group);
        AddTabBar(popup, (RectTransform)group);
        AddHeroAndTalentPages(popup, (RectTransform)group);
        return root;
    }

    // ---------------- Bottom tab bar ----------------

    // What the chapter tab shows (moved into ChapterPage); the header (name, currencies, settings) stays on every tab.
    static readonly string[] ChapterPageParts =
        { "Title", "Subtitle", "ChapterCard", "PreviousButton", "NextButton", "PlayButton", "RewardButton", "PatrolButton" };

    // Five tabs at the bottom: shop, gear, chapter (open; shop / gear show a "coming soon" page for now) and two
    // locked ones. Play, the chest and the patrol button move up to make room.
    static void AddTabBar(HomePopup popup, RectTransform group)
    {
        Move(group, "PlayButton", 330);
        Move(group, "RewardButton", 510);
        Move(group, "PatrolButton", 520);
        Move(group, "Message", 205);

        var chapterPage = Page(group, "ChapterPage");
        var title = group.Find("Title");
        chapterPage.SetSiblingIndex(title != null ? title.GetSiblingIndex() : 1);
        foreach (var part in ChapterPageParts)
            if (group.Find(part) is RectTransform rt) rt.SetParent(chapterPage, false);
        var shopPage = ComingSoonPage(group, "ShopPage", "tab.shop", "Cửa hàng", "ui_tab_shop");
        var gearPage = ComingSoonPage(group, "GearPage", "tab.gear", "Trang bị", "ui_tab_gear");
        shopPage.SetSiblingIndex(chapterPage.GetSiblingIndex() + 1);
        gearPage.SetSiblingIndex(chapterPage.GetSiblingIndex() + 1);

        // The bar: full width, 170 high, on the bottom edge (drawn above the pages).
        var bar = Img(group, "TabBar", square, new Color(0.04f, 0.06f, 0.1f, 0.95f));
        var b = bar.rectTransform;
        b.anchorMin = new Vector2(0f, 0f);
        b.anchorMax = new Vector2(1f, 0f);
        b.pivot = new Vector2(0.5f, 0f);
        b.anchoredPosition = Vector2.zero;
        b.sizeDelta = new Vector2(0f, 170f);
        var tabBar = bar.gameObject.AddComponent<HomeTabBar>();

        var tabs = new[]
        {
            Tab(b, "ShopTab", "ui_tab_shop", "tab.shop", "Cửa hàng", shopPage.gameObject, false),
            Tab(b, "GearTab", "ui_tab_gear", "tab.gear", "Trang bị", gearPage.gameObject, false),
            Tab(b, "ChapterTab", "ui_tab_chapter", "tab.chapter", "Chương", chapterPage.gameObject, false),
            Tab(b, "LockedTab1", "ui_lock", null, null, null, true),
            Tab(b, "LockedTab2", "ui_lock", null, null, null, true),
        };
        var so = new SerializedObject(tabBar);
        var list = so.FindProperty("tabs");
        list.arraySize = tabs.Length;
        for (var i = 0; i < tabs.Length; i++)
        {
            var e = list.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("Button").objectReferenceValue = tabs[i].Button;
            e.FindPropertyRelative("Background").objectReferenceValue = tabs[i].Background;
            e.FindPropertyRelative("Icon").objectReferenceValue = tabs[i].Icon;
            e.FindPropertyRelative("Label").objectReferenceValue = tabs[i].Label;
            e.FindPropertyRelative("Page").objectReferenceValue = tabs[i].Page;
            e.FindPropertyRelative("Locked").boolValue = tabs[i].Locked;
        }
        so.FindProperty("startTab").intValue = 2;
        so.ApplyModifiedPropertiesWithoutUndo();
        shopPage.gameObject.SetActive(false);
        gearPage.gameObject.SetActive(false);
        Wire(popup, "tabBar", tabBar);
    }

    static RectTransform Page(RectTransform group, string name)
    {
        var page = Rect(group, name);
        page.Stretch();
        return page;
    }

    // Shop / gear for now: the tab's name, its big icon and "Sắp ra mắt".
    static RectTransform ComingSoonPage(RectTransform group, string name, string key, string text, string icon)
    {
        var page = Page(group, name);
        Label(page, "Title", key, text, 90, Gold).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0, -360), new Vector2(1000, 120));
        var image = Img(page, "Icon", Icon(icon), Color.white);
        image.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(360, 360));
        image.preserveAspect = true;
        image.raycastTarget = false;
        Label(page, "Body", "tab.coming_soon", "Sắp ra mắt", 56, new Color(1f, 1f, 1f, 0.75f)).rectTransform
            .Place(new Vector2(0.5f, 0.5f), new Vector2(0, -200), new Vector2(1000, 80));
        return page;
    }

    // One tab: background, icon (lower half when idle, pops up when picked), label under it (shown when picked).
    static HomeTabBar.Tab Tab(RectTransform bar, string name, string icon, string key, string text, GameObject page,
        bool locked)
    {
        var bg = Img(bar, name, square, new Color(0.24f, 0.29f, 0.37f));
        bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        bg.rectTransform.sizeDelta = new Vector2(200, 150);
        var ic = Img(bg.transform, "Icon", Icon(icon), locked ? new Color(0.68f, 0.72f, 0.79f) : Color.white);
        ic.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, locked ? 0 : 8), new Vector2(locked ? 70 : 100, locked ? 70 : 100));
        ic.preserveAspect = true;
        ic.raycastTarget = false;
        TextMeshProUGUI label = null;
        if (key != null)
        {
            label = Label(bg.transform, "Label", key, text, 34, Color.white);
            label.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 24), new Vector2(260, 44));
            label.alpha = 0f;
        }
        return new HomeTabBar.Tab
        {
            Button = bg.gameObject.AddComponent<TapButton>(),
            Background = bg,
            Icon = ic.rectTransform,
            Label = label,
            Page = page,
            Locked = locked,
        };
    }

    // Menu: the bottom tab bar on the existing HomePopup prefab (chapter content moves into ChapterPage, Play moves
    // up). Safe to run again: skips it when the prefab already has a TabBar.
    [MenuItem("Survivor/Add tab bar to Home UI")]
    public static void AddTabBarToHome()
    {
        CreateUiSprites();
        const string path = PrefabDir + "/HomePopup.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var popup = root.GetComponent<HomePopup>();
            var play = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "PlayButton");
            var group = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "AnimatedGroup");
            if (popup == null || play == null || group == null)
                Debug.LogError(path + ": HomePopup / PlayButton / AnimatedGroup not found.");
            else if (group.Find("TabBar") != null)
                Debug.Log(path + ": already has the tab bar.");
            else
            {
                AddTabBar(popup, group);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log(path + ": tab bar added.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
    }

    // ---------------- Hero page (Trang bị) + talent path (Cường hóa) ----------------

    const string TalentSettingsPath = "Assets/Resources/TalentSettings.asset";
    static readonly Color DarkPill = new Color(0f, 0f, 0f, 0.55f);

    // Menu: the gear tab becomes the hero page and the first locked tab (right of Chapter) becomes Cường hóa, on the
    // existing HomePopup prefab. Also creates TalentSettings.asset. Safe to run again: skips it when TalentPage is there.
    [MenuItem("Survivor/Add hero + talent pages to Home UI")]
    public static void AddHeroAndTalentsToHome()
    {
        CreateUiSprites();
        EnsureTalentSettings();
        const string path = PrefabDir + "/HomePopup.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var popup = root.GetComponent<HomePopup>();
            var group = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "AnimatedGroup");
            if (popup == null || group == null || group.Find("TabBar") == null)
                Debug.LogError(path + ": HomePopup / AnimatedGroup / TabBar not found (run \"Add tab bar to Home UI\" first).");
            else if (group.Find("TalentPage") != null)
                Debug.Log(path + ": already has the hero and talent pages.");
            else
            {
                AddHeroAndTalentPages(popup, group);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log(path + ": hero page + Cường hóa tab added.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
    }

    static void EnsureTalentSettings()
    {
        if (File.Exists(TalentSettingsPath)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(TalentSettingsPath));
        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<TalentSettings>(), TalentSettingsPath);
    }

    static void AddHeroAndTalentPages(HomePopup popup, RectTransform group)
    {
        EnsureTalentSettings();
        var tabBar = group.Find("TabBar").GetComponent<HomeTabBar>();

        // Gear page: its "coming soon" content is replaced by the hero.
        var gearPage = group.Find("GearPage") as RectTransform;
        if (gearPage == null)
        {
            gearPage = Page(group, "GearPage");
            gearPage.SetSiblingIndex(tabBar.transform.GetSiblingIndex());
        }
        for (var i = gearPage.childCount - 1; i >= 0; i--) Object.DestroyImmediate(gearPage.GetChild(i).gameObject);
        gearPage.gameObject.AddComponent<HeroPage>();
        BuildHeroPage(gearPage);

        var talentPage = Page(group, "TalentPage");
        talentPage.SetSiblingIndex(gearPage.GetSiblingIndex() + 1);
        BuildTalentPage(talentPage);

        // The first locked tab (right of Chapter) becomes Cường hóa.
        var so = new SerializedObject(tabBar);
        var list = so.FindProperty("tabs");
        for (var i = 0; i < list.arraySize; i++)
        {
            var e = list.GetArrayElementAtIndex(i);
            var button = e.FindPropertyRelative("Button").objectReferenceValue as TapButton;
            if (button != null && button.name == "GearTab") e.FindPropertyRelative("Page").objectReferenceValue = gearPage.gameObject;
            if (button == null || button.name != "LockedTab1") continue;
            button.name = "EnhanceTab";
            var icon = (RectTransform)e.FindPropertyRelative("Icon").objectReferenceValue;
            var image = icon.GetComponent<Image>();
            image.sprite = Icon("ui_tab_enhance");
            image.color = Color.white;
            icon.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(100, 100));
            var label = Label(button.transform, "Label", "tab.enhance", "Cường hóa", 34, Color.white);
            label.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 24), new Vector2(260, 44));
            label.alpha = 0f;
            var dot = RedDot(button.transform, 40);
            dot.SetActive(false);
            e.FindPropertyRelative("Label").objectReferenceValue = label;
            e.FindPropertyRelative("Page").objectReferenceValue = talentPage.gameObject;
            e.FindPropertyRelative("Locked").boolValue = false;
            Wire(popup, "talentDot", dot);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        gearPage.gameObject.SetActive(false);
        talentPage.gameObject.SetActive(false);
    }

    // ATK / HP pills at the top, the hero (breathing) on a shadow in the middle, an info button on the right,
    // and the detail panel (hidden).
    static void BuildHeroPage(RectTransform page)
    {
        var hero = page.GetComponent<HeroPage>();
        var atk = StatPill(page, "Atk", "ui_talent_atk", new Vector2(-200, -390));
        var hp = StatPill(page, "Hp", "ui_talent_hp", new Vector2(200, -390));

        var shadow = Img(page, "Shadow", circle, new Color(0f, 0f, 0f, 0.35f));
        shadow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(520, 130));
        shadow.raycastTarget = false;
        var frames = Enumerable.Range(0, 5).Select(i => Icon("ui_hero_idle_" + i)).Where(s => s != null).ToArray();
        var body = Img(page, "Hero", frames.FirstOrDefault(), Color.white);
        body.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(620, 620));
        body.preserveAspect = true;
        body.raycastTarget = false;
        var anim = body.gameObject.AddComponent<UiSpriteAnim>();
        WireArray(anim, "frames", frames);
        var name = CodeText(page, "HeroName", "Hải tặc nhí", 52, Gold);
        name.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -260), new Vector2(700, 80));

        // Info button: blue circle with an "i", right of the hero.
        var info = Img(page, "InfoButton", circle, new Color(0.33f, 0.54f, 0.8f));
        info.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(390, 300), new Vector2(110, 110));
        var ring = Img(info.transform, "Ring", circle, new Color(1f, 1f, 1f, 0.9f));
        ring.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90, 90));
        ring.raycastTarget = false;
        var inner = Img(info.transform, "Inner", circle, new Color(0.33f, 0.54f, 0.8f));
        inner.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78, 78));
        inner.raycastTarget = false;
        var letter = Txt(info.transform, "Letter", "i", 64, Color.white);
        letter.fontStyle = FontStyles.Bold;
        letter.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(80, 80));
        var infoButton = info.gameObject.AddComponent<TapButton>();

        // Detail panel: dark blocker (tap = close), panel with names (left) and values (right), X button.
        var detail = Rect(page, "Details");
        detail.Stretch();
        var blocker = Img(detail, "Blocker", square, new Color(0f, 0f, 0f, 0.6f));
        blocker.rectTransform.Stretch();
        var blockerButton = blocker.gameObject.AddComponent<TapButton>();
        Silent(blockerButton);
        var panel = Img(detail, "Panel", square, PanelColor);
        panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(820, 720));
        Highlight(panel.gameObject, 4).enabled = true;
        Label(panel.transform, "Title", "hero.details", "THÔNG TIN CHI TIẾT", 52, Gold).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(700, 80));
        var names = CodeText(panel.transform, "Names", "ATK\nMáu", 42, new Color(1f, 1f, 1f, 0.8f));
        names.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-150, -40), new Vector2(380, 500));
        names.alignment = TextAlignmentOptions.Left;
        names.lineSpacing = 30;
        var values = CodeText(panel.transform, "Values", "100\n100", 42, Color.white);
        values.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(200, -40), new Vector2(300, 500));
        values.alignment = TextAlignmentOptions.Right;
        values.lineSpacing = 30;
        var close = Img(panel.transform, "Close", circle, new Color(0.77f, 0.29f, 0.29f));
        close.rectTransform.Place(new Vector2(1f, 1f), new Vector2(-10, -10), new Vector2(84, 84));
        Txt(close.transform, "X", "X", 46, Color.white).rectTransform.Stretch();
        var closeButton = close.gameObject.AddComponent<TapButton>();
        detail.gameObject.SetActive(false);

        Wire(hero, "atkText", atk);
        Wire(hero, "hpText", hp);
        Wire(hero, "heroName", name);
        Wire(hero, "infoButton", infoButton);
        Wire(hero, "detailPanel", detail.gameObject);
        Wire(hero, "detailBlocker", blockerButton);
        Wire(hero, "detailClose", closeButton);
        Wire(hero, "detailNames", names);
        Wire(hero, "detailValues", values);
    }

    // A tap-to-close area: no click sound, no press animation.
    static void Silent(TapButton button)
    {
        var so = new SerializedObject(button);
        so.FindProperty("playSound").boolValue = false;
        so.FindProperty("pressScale").floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Dark pill with an icon on the left and a number; returns the number.
    static TextMeshProUGUI StatPill(Transform page, string name, string icon, Vector2 pos)
    {
        var pill = Img(page, name, square, DarkPill);
        pill.rectTransform.Place(new Vector2(0.5f, 1f), pos, new Vector2(340, 96));
        pill.raycastTarget = false;
        var image = Img(pill.transform, "Icon", Icon(icon), Color.white);
        image.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(56, 0), new Vector2(80, 80));
        image.preserveAspect = true;
        image.raycastTarget = false;
        var value = CodeText(pill.transform, "Value", "100", 52, Color.white);
        value.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(40, 0), new Vector2(230, 90));
        value.enableAutoSizing = true;
        value.fontSizeMin = 30;
        value.fontSizeMax = 52;
        return value;
    }

    // Title + totals at the top, the scrolling path (templates hidden, copied by TalentPage), the tooltip.
    static void BuildTalentPage(RectTransform page)
    {
        var talent = page.gameObject.AddComponent<TalentPage>();
        Label(page, "Title", "tab.enhance", "Cường hóa", 72, Gold).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0, -370), new Vector2(1000, 100));
        var totals = CodeText(page, "Totals", "ATK +0", 34, new Color(1f, 1f, 1f, 0.8f));
        totals.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -440), new Vector2(1040, 50));
        totals.enableAutoSizing = true;
        totals.fontSizeMin = 20;
        totals.fontSizeMax = 34;

        // Scroll area between the header and the tab bar.
        var area = Img(page, "Scroll", square, new Color(0f, 0f, 0f, 0.25f));
        var a = area.rectTransform;
        a.anchorMin = Vector2.zero;
        a.anchorMax = Vector2.one;
        a.offsetMin = new Vector2(0, 175);
        a.offsetMax = new Vector2(0, -480);
        area.gameObject.AddComponent<RectMask2D>();
        var content = Rect(a, "Content");
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(1f, 0f);
        content.pivot = new Vector2(0.5f, 0f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0, 2000);
        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.viewport = a;
        scroll.content = content;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;
        scroll.decelerationRate = 0.12f;

        var bottom = new Vector2(0.5f, 0f);
        var lineBack = Img(content, "LineBack", square, new Color(0.32f, 0.36f, 0.43f));
        lineBack.rectTransform.Place(bottom, Vector2.zero, new Vector2(26, 100));
        lineBack.rectTransform.pivot = new Vector2(0.5f, 0f);
        lineBack.raycastTarget = false;
        var lineFill = Img(content, "LineFill", square, new Color(0.46f, 0.76f, 0.43f));
        lineFill.rectTransform.Place(bottom, Vector2.zero, new Vector2(26, 0));
        lineFill.rectTransform.pivot = new Vector2(0.5f, 0f);
        lineFill.raycastTarget = false;

        var branch = Img(content, "BranchTemplate", square, new Color(0.43f, 0.47f, 0.57f));
        branch.rectTransform.Place(bottom, Vector2.zero, new Vector2(200, 14));
        branch.raycastTarget = false;

        var marker = Img(content, "MarkerTemplate", square, new Color(0.43f, 0.77f, 0.49f));
        marker.rectTransform.Place(bottom, Vector2.zero, new Vector2(72, 72));
        marker.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        marker.raycastTarget = false;
        Highlight(marker.gameObject, 4).enabled = true;
        marker.GetComponent<Outline>().effectColor = new Color(0.05f, 0.09f, 0.14f);
        var number = CodeText(marker.transform, "Level", "1", 40, Color.white);
        number.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80, 60));
        number.rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
        number.fontStyle = FontStyles.Bold;

        var node = TalentNode(content, "NodeTemplate", square, 140, 100);
        var milestone = TalentNode(content, "MilestoneTemplate", circle, 180, 120);

        // Tooltip: blocker (transparent, tap = close) then the panel.
        var blocker = Img(page, "TooltipBlocker", square, new Color(0f, 0f, 0f, 0f));
        blocker.rectTransform.Stretch();
        var blockerButton = blocker.gameObject.AddComponent<TapButton>();
        Silent(blockerButton);
        var tip = Img(page, "Tooltip", square, new Color(0.1f, 0.12f, 0.17f, 0.97f));
        tip.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 440));
        tip.rectTransform.pivot = new Vector2(0.5f, 0f);
        Highlight(tip.gameObject, 4).enabled = true;
        var header = Img(tip.transform, "Header", square, new Color(1f, 0.72f, 0.15f));
        header.rectTransform.anchorMin = new Vector2(0f, 1f);
        header.rectTransform.anchorMax = new Vector2(1f, 1f);
        header.rectTransform.pivot = new Vector2(0.5f, 1f);
        header.rectTransform.anchoredPosition = Vector2.zero;
        header.rectTransform.sizeDelta = new Vector2(0, 74);
        header.raycastTarget = false;
        var title = CodeText(header.transform, "Title", "Máu", 42, new Color(0.14f, 0.11f, 0.05f));
        title.rectTransform.Stretch();
        title.fontStyle = FontStyles.Bold;
        var value = CodeText(tip.transform, "Value", "Máu + 20", 64, Color.white);
        value.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(560, 80));
        value.fontStyle = FontStyles.Bold;
        var desc = CodeText(tip.transform, "Desc", "Tăng máu tối đa của hero", 32, new Color(1f, 1f, 1f, 0.75f));
        desc.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -215), new Vector2(540, 90));
        desc.textWrappingMode = TextWrappingModes.Normal;
        var status = CodeText(tip.transform, "Status", "Cần cấp 2", 38, new Color(1f, 0.6f, 0.4f));
        status.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(540, 70));

        var button = Img(tip.transform, "UnlockButton", square, new Color(1f, 0.72f, 0.15f));
        button.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(320, 110));
        Highlight(button.gameObject, 3).enabled = true;
        button.GetComponent<Outline>().effectColor = new Color(0.33f, 0.2f, 0.05f);
        Label(button.transform, "Label", "talent.unlock", "Mở khóa", 38, new Color(0.14f, 0.11f, 0.05f)).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(300, 50));
        var coin = Img(button.transform, "Gold", Icon("ui_gold"), Color.white);
        coin.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(-70, 30), new Vector2(42, 42));
        coin.preserveAspect = true;
        coin.raycastTarget = false;
        var cost = CodeText(button.transform, "Cost", "x 200", 34, Color.white);
        cost.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(30, 30), new Vector2(180, 44));
        cost.alignment = TextAlignmentOptions.Left;
        cost.outlineWidth = 0.2f;
        var unlock = button.gameObject.AddComponent<TapButton>();
        blocker.gameObject.SetActive(false);
        tip.gameObject.SetActive(false);

        Wire(talent, "scroll", scroll);
        Wire(talent, "content", content);
        Wire(talent, "nodeTemplate", node);
        Wire(talent, "milestoneTemplate", milestone);
        Wire(talent, "markerTemplate", marker.rectTransform);
        Wire(talent, "lineBack", lineBack.rectTransform);
        Wire(talent, "lineFill", lineFill.rectTransform);
        Wire(talent, "branchTemplate", branch);
        Wire(talent, "totalsText", totals);
        Wire(talent, "atkIcon", Icon("ui_talent_atk"));
        Wire(talent, "hpIcon", Icon("ui_talent_hp"));
        Wire(talent, "defenseIcon", Icon("ui_talent_def"));
        Wire(talent, "healIcon", Icon("ui_talent_regen"));
        Wire(talent, "critIcon", Icon("ui_talent_crit"));
        Wire(talent, "critDamageIcon", Icon("ui_talent_critdmg"));
        Wire(talent, "tooltip", tip.rectTransform);
        Wire(talent, "tooltipBlocker", blockerButton);
        Wire(talent, "tipTitle", title);
        Wire(talent, "tipValue", value);
        Wire(talent, "tipDesc", desc);
        Wire(talent, "tipStatus", status);
        Wire(talent, "tipButton", unlock);
        Wire(talent, "tipButtonBackground", button);
        Wire(talent, "tipCost", cost);
    }

    // Node / milestone template: dark frame, colored background, stat icon, small lock (bottom right).
    static TalentNodeView TalentNode(RectTransform content, string name, Sprite shape, float size, float iconSize)
    {
        var frame = Img(content, name, shape, new Color(0.05f, 0.09f, 0.14f));
        frame.rectTransform.Place(new Vector2(0.5f, 0f), Vector2.zero, new Vector2(size, size));
        var back = Img(frame.transform, "Background", shape, new Color(0.43f, 0.47f, 0.57f));
        back.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size - 14, size - 14));
        back.raycastTarget = false;
        var icon = Img(frame.transform, "Icon", Icon("ui_talent_hp"), Color.white);
        icon.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconSize, iconSize));
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var lockIcon = Img(frame.transform, "Lock", Icon("ui_lock"), new Color(1f, 1f, 1f, 0.9f));
        lockIcon.rectTransform.Place(new Vector2(1f, 0f), new Vector2(-18, 18), new Vector2(40, 40));
        lockIcon.preserveAspect = true;
        lockIcon.raycastTarget = false;
        var view = frame.gameObject.AddComponent<TalentNodeView>();
        view.Background = back;
        view.Icon = icon;
        view.Lock = lockIcon.gameObject;
        view.Button = frame.gameObject.AddComponent<TapButton>();
        return view;
    }

    // ---------------- Player profile (name, level, EXP) ----------------

    // Top left: level badge, the name (tap = rename, pencil on its right) and the EXP bar under it. The currency row
    // (energy, gems, gold) moves down one row to make room; title and chapter card move / shrink to fit.
    static void AddProfileUi(HomePopup popup, RectTransform group)
    {
        Move(group, "Energy", -215);
        Move(group, "EnergyTimer", -285);
        Move(group, "Gems", -215);
        Move(group, "Gold", -215);
        var title = group.Find("Title") as RectTransform;
        if (title != null)
        {
            title.Place(new Vector2(0.5f, 1f), new Vector2(0, -345), new Vector2(1000, 120));
            title.GetComponent<TextMeshProUGUI>().fontSize = 100;
        }
        var subtitle = group.Find("Subtitle") as RectTransform;
        if (subtitle != null)
        {
            subtitle.Place(new Vector2(0.5f, 1f), new Vector2(0, -425), new Vector2(1000, 60));
            subtitle.GetComponent<TextMeshProUGUI>().fontSize = 46;
        }
        var card = group.Find("ChapterCard") as RectTransform;
        if (card != null)
        {
            card.sizeDelta = new Vector2(card.sizeDelta.x, 840);
            if (card.Find("PreviewBack") is RectTransform back) back.sizeDelta = new Vector2(500, 500);
            if (card.Find("Preview") is RectTransform preview) preview.sizeDelta = new Vector2(480, 480);
        }

        // Name (button), pencil on the right.
        var nameBack = Img(group, "NameButton", square, new Color(0f, 0f, 0f, 0.55f));
        nameBack.rectTransform.Place(new Vector2(0f, 1f), new Vector2(330, -60), new Vector2(420, 64));
        var name = CodeText(nameBack.transform, "Name", "Người chơi 1234", 38);
        name.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-5, 0), new Vector2(330, 60));
        name.alignment = TextAlignmentOptions.Left;
        name.enableAutoSizing = true;
        name.fontSizeMin = 24;
        name.fontSizeMax = 38;
        var pencil = Img(nameBack.transform, "Edit", Icon("ui_edit"), new Color(1f, 1f, 1f, 0.8f));
        pencil.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(-30, 0), new Vector2(34, 34));
        pencil.preserveAspect = true;
        pencil.raycastTarget = false;
        var nameButton = nameBack.gameObject.AddComponent<TapButton>();

        // EXP bar: dark back, green fill (Filled, left to right), "120/300" on it.
        var bar = Img(group, "ExpBar", square, new Color(0f, 0f, 0f, 0.6f));
        bar.rectTransform.Place(new Vector2(0f, 1f), new Vector2(330, -118), new Vector2(420, 34));
        bar.raycastTarget = false;
        var fill = Img(bar.transform, "Fill", square, new Color(0.5f, 0.92f, 0.4f));
        fill.rectTransform.Stretch();
        fill.rectTransform.offsetMin = new Vector2(4, 4);
        fill.rectTransform.offsetMax = new Vector2(-4, -4);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0.4f;
        fill.raycastTarget = false;
        var expText = CodeText(bar.transform, "Value", "40/100", 24);
        expText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(20, 0), new Vector2(330, 34));

        // Level badge on the left ends of the name and the bar.
        var badge = Img(group, "LevelBadge", circle, Gold);
        badge.rectTransform.Place(new Vector2(0f, 1f), new Vector2(90, -88), new Vector2(130, 130));
        badge.raycastTarget = false;
        var inner = Img(badge.transform, "Inner", circle, new Color(0.15f, 0.23f, 0.34f));
        inner.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(112, 112));
        inner.raycastTarget = false;
        var level = CodeText(badge.transform, "Level", "1", 54, Color.white);
        level.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(110, 80));
        level.enableAutoSizing = true;
        level.fontSizeMin = 30;
        level.fontSizeMax = 54;

        Wire(popup, "nameText", name);
        Wire(popup, "nameButton", nameButton);
        Wire(popup, "levelText", level);
        Wire(popup, "expFill", fill);
        Wire(popup, "expText", expText);
    }

    static void Move(RectTransform group, string child, float y)
    {
        if (group.Find(child) is RectTransform rt) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
    }

    static GameObject BuildRename()
    {
        var (root, group) = PopupRoot<RenamePopup>("RenamePopup", 0.7f);
        var popup = root.GetComponent<RenamePopup>();
        var panel = Img(group, "Panel", square, PanelColor);
        panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 200), new Vector2(860, 560));
        var p = panel.transform;
        Label(p, "Title", "profile.rename_title", "ĐỔI TÊN", 60, Gold).rectTransform
            .Place(new Vector2(0.5f, 0.5f), new Vector2(0, 200), new Vector2(760, 84));

        // Name field: TMP_InputField on the box, Text Area (masked) > Placeholder + Text.
        var box = Img(p, "NameInput", square, new Color(1f, 1f, 1f, 0.12f));
        box.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(740, 110));
        var area = Rect(box.transform, "Text Area");
        area.Stretch();
        area.offsetMin = new Vector2(24, 8);
        area.offsetMax = new Vector2(-24, -8);
        area.gameObject.AddComponent<RectMask2D>();
        var placeholder = Label(area, "Placeholder", "profile.rename_hint", "Nhập tên...", 44, new Color(1f, 1f, 1f, 0.4f));
        placeholder.rectTransform.Stretch();
        placeholder.alignment = TextAlignmentOptions.Left;
        placeholder.fontStyle = FontStyles.Italic;
        var text = CodeText(area, "Text", "", 44);
        text.rectTransform.Stretch();
        text.alignment = TextAlignmentOptions.Left;
        var input = box.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = box;
        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.fontAsset = text.font;
        input.pointSize = 44;
        input.characterLimit = PlayerProfileService.MaxNameLength;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.caretWidth = 3;
        input.customCaretColor = true;
        input.caretColor = Gold;

        var message = CodeText(p, "Message", "", 30, new Color(1f, 0.55f, 0.5f));
        message.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(760, 50));
        LabelButton(p, "CancelButton", "common.no", "Hủy", new Vector2(-200, -175), new Vector2(340, 110),
            new Color(0.45f, 0.45f, 0.5f), out var cancel);
        LabelButton(p, "OkButton", "common.yes", "Đồng ý", new Vector2(200, -175), new Vector2(340, 110),
            new Color(0.42f, 0.75f, 0.46f), out var ok);

        Wire(popup, "input", input);
        Wire(popup, "message", message);
        Wire(popup, "okButton", ok);
        Wire(popup, "cancelButton", cancel);
        return root;
    }

    // Menu: the rename popup (built when missing, added to PopupCatalog), the gold pill and the profile block
    // (name, level, EXP bar) on the existing HomePopup prefab, and the EXP icon on every reward list. Safe to run
    // again: skips what is there.
    [MenuItem("Survivor/Add player profile to Home UI")]
    public static void AddProfileToHome()
    {
        CreateUiSprites();
        AddToCatalog(Save("RenamePopup", BuildRename, false));

        const string path = PrefabDir + "/HomePopup.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var popup = root.GetComponent<HomePopup>();
            var play = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "PlayButton");
            if (popup == null || play == null)
                Debug.LogError(path + ": HomePopup / PlayButton not found.");
            else
            {
                var group = (RectTransform)play.parent;
                var changed = false;
                if (group.Find("Gold") == null && group.Find("Gems") is RectTransform gems)
                {
                    AddGoldUi(popup, gems);
                    changed = true;
                }
                if (group.Find("NameButton") == null)
                {
                    AddProfileUi(popup, group);
                    changed = true;
                }
                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Debug.Log(path + ": gold pill / player profile added.");
                }
                else Debug.Log(path + ": already has the gold pill and the player profile.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        // Reward lists built before RewardKind.Exp: give them the EXP icon.
        foreach (var name in new[] { "ChapterRewardPopup", "ResultPopup", "PatrolPopup" })
        {
            var p = $"{PrefabDir}/{name}.prefab";
            if (!File.Exists(p)) continue;
            var prefab = PrefabUtility.LoadPrefabContents(p);
            try
            {
                var fixedAny = false;
                foreach (var view in prefab.GetComponentsInChildren<RewardListView>(true))
                {
                    var so = new SerializedObject(view);
                    var prop = so.FindProperty("expIcon");
                    if (prop.objectReferenceValue != null) continue;
                    prop.objectReferenceValue = Icon("ui_exp");
                    so.ApplyModifiedPropertiesWithoutUndo();
                    fixedAny = true;
                }
                if (fixedAny) PrefabUtility.SaveAsPrefabAsset(prefab, p);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
        }
        AssetDatabase.SaveAssets();
    }

    // ---------------- Patrol income (AFK) ----------------

    // Patrol button left of the chest (opens PatrolPopup), "Tuần tra" under it, red dot when it can be claimed.
    static void AddPatrolButton(HomePopup popup, RectTransform group)
    {
        var button = Img(group, "PatrolButton", Icon("ui_patrol"), Color.white);
        button.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(-410, 490), new Vector2(130, 130));
        button.preserveAspect = true;
        var back = Img(button.transform, "LabelBack", square, new Color(0f, 0f, 0f, 0.55f));
        back.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, -14), new Vector2(170, 40));
        back.raycastTarget = false;
        var label = Label(back.transform, "Label", "patrol.button", "Tuần tra", 30, Gold);
        label.rectTransform.Stretch();
        label.raycastTarget = false;
        var dot = RedDot(button.transform, 42);
        Wire(popup, "patrolButton", button.gameObject.AddComponent<TapButton>());
        Wire(popup, "patrolDot", dot);
    }

    // Patrol popup look (bright): blue title tab over a tan panel, framed beach banner with the hero walking, dividers,
    // the time patrolled in a pill, rate pills, a grid of reward cells tinted per kind, "Max 24h", Quick Patrol (green)
    // and Claim (orange) side by side, and the blue X under the panel (a tap outside closes it too).
    static readonly Color PatrolTan = new Color(0.97f, 0.86f, 0.68f);
    static readonly Color PatrolRim = new Color(0.71f, 0.51f, 0.34f);
    static readonly Color PatrolBox = new Color(0.88f, 0.7f, 0.49f);
    static readonly Color PatrolPill = new Color(0.9f, 0.74f, 0.54f);
    static readonly Color PatrolBrown = new Color(0.63f, 0.39f, 0.19f);
    static readonly Color PatrolGold = new Color(1f, 0.78f, 0.25f);

    static GameObject BuildPatrol()
    {
        var (root, group) = PopupRoot<PatrolPopup>("PatrolPopup", 0.7f);
        var popup = root.GetComponent<PatrolPopup>();
        var round = Icon("ui_round");
        SetSliceBorder("ui_round", 22);
        var blueOutline = OutlineMaterial("Blue", new Color(0.16f, 0.25f, 0.44f), 0.34f);
        var brownOutline = OutlineMaterial("Brown", new Color(0.42f, 0.26f, 0.11f), 0.34f);

        // Everything sits in one 970 x 1640 window; children are placed from its top edge.
        var window = Rect(group, "Window");
        window.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(970, 1640));
        var top = new Vector2(0.5f, 1f);

        Image Box(Transform parent, string name, Color color, Vector2 pos, Vector2 size, float corner = 1f)
        {
            var img = Img(parent, name, round, color);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = corner;
            img.rectTransform.Place(top, pos, size);
            return img;
        }

        // Panel: dark rim, tan inside.
        var rim = Box(window, "Panel", PatrolRim, new Vector2(0, -745), new Vector2(970, 1490), 0.7f);
        var inside = Img(rim.transform, "Inside", round, PatrolTan);
        inside.type = Image.Type.Sliced;
        inside.pixelsPerUnitMultiplier = 0.75f;
        inside.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(952, 1474));

        // Framed banner with the hero walking on the beach.
        var frame = Box(window, "BannerFrame", PatrolRim, new Vector2(0, -255), new Vector2(924, 344), 0.8f);
        var banner = Img(frame.transform, "Banner", Icon("ui_patrol_banner"), Color.white);
        banner.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(908, 328));
        var walk = Enumerable.Range(0, 4).Select(i => Icon("ui_hero_walk_" + i)).Where(s => s != null).ToArray();
        var hero = Img(banner.transform, "Hero", walk.FirstOrDefault(), Color.white);
        hero.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -42), new Vector2(200, 200));
        hero.preserveAspect = true;
        hero.raycastTarget = false;
        var anim = hero.gameObject.AddComponent<UiSpriteAnim>();
        var animSo = new SerializedObject(anim);
        var frames = animSo.FindProperty("frames");
        frames.arraySize = walk.Length;
        for (var i = 0; i < walk.Length; i++) frames.GetArrayElementAtIndex(i).objectReferenceValue = walk[i];
        animSo.FindProperty("fps").floatValue = 8f;
        animSo.FindProperty("lastFrameHold").floatValue = 0f; // a walk loop, no blink frame
        animSo.ApplyModifiedPropertiesWithoutUndo();

        // Title tab over the top edge.
        var tab = Img(window, "TitleTab", Icon("ui_title_tab"), Color.white);
        tab.rectTransform.Place(top, new Vector2(0, -40), new Vector2(620, 124));
        var title = Label(tab.transform, "Title", "patrol.title", "Tuần Tra", 60);
        title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 13), new Vector2(580, 84));
        title.fontStyle = FontStyles.Bold;
        title.fontSharedMaterial = blueOutline;

        Image Divider(string name, float y)
        {
            var d = Img(window, name, Icon("ui_divider"), PatrolRim);
            d.rectTransform.Place(top, new Vector2(0, y), new Vector2(860, 24));
            d.raycastTarget = false;
            return d;
        }
        Divider("Divider1", -458);

        var subtitle = Label(window, "Subtitle", "patrol.auto", "Tự động tích lũy phần thưởng", 38, PatrolBrown);
        subtitle.rectTransform.Place(top, new Vector2(0, -512), new Vector2(880, 54));
        subtitle.fontStyle = FontStyles.Bold;

        // Time patrolled: "Đã tuần tra" + stopwatch + "03:56:17" in a darker pill.
        // Fixed places (no layout group): the label ends left of the stopwatch, the time starts right of it.
        var timePill = Box(window, "TimePill", PatrolBox, new Vector2(0, -578), new Vector2(540, 64));
        var mid = new Vector2(0.5f, 0.5f);
        var hourLabel = Label(timePill.transform, "Label", "patrol.hour", "Đã tuần tra", 36, PatrolGold);
        hourLabel.rectTransform.Place(mid, new Vector2(-150, 2), new Vector2(220, 56));
        hourLabel.alignment = TextAlignmentOptions.Right;
        hourLabel.fontStyle = FontStyles.Bold;
        hourLabel.fontSharedMaterial = brownOutline;
        var clock = Img(timePill.transform, "Clock", Icon("ui_clock"), Color.white);
        clock.rectTransform.Place(mid, new Vector2(-6, 0), new Vector2(50, 50));
        clock.raycastTarget = false;
        var time = CodeText(timePill.transform, "Time", "03:56:17", 38);
        time.rectTransform.Place(mid, new Vector2(132, 2), new Vector2(210, 56));
        time.alignment = TextAlignmentOptions.Left;
        time.fontStyle = FontStyles.Bold;
        time.fontSharedMaterial = brownOutline;

        Divider("Divider2", -642);

        // Rates per hour: pills from the left, the icon over their left end.
        var ratesRect = Rect(window, "Rates");
        ratesRect.Place(top, new Vector2(0, -708), new Vector2(900, 80));
        var h = ratesRect.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleLeft;
        h.padding = new RectOffset(26, 0, 0, 0);
        h.spacing = 26; // room for three pills (gems, energy, gold)
        h.childControlWidth = h.childControlHeight = h.childForceExpandWidth = h.childForceExpandHeight = false;
        var pill = Img(ratesRect, "RateTemplate", round, PatrolBox);
        pill.type = Image.Type.Sliced;
        pill.rectTransform.sizeDelta = new Vector2(262, 60);
        var rateIcon = Img(pill.transform, "Icon", Icon("ui_gold"), Color.white);
        rateIcon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(14, 0), new Vector2(80, 80));
        rateIcon.preserveAspect = true;
        rateIcon.raycastTarget = false;
        var rateAmount = CodeText(pill.transform, "Amount", "800/h", 36);
        rateAmount.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(24, 2), new Vector2(200, 56));
        rateAmount.fontStyle = FontStyles.Bold;
        rateAmount.fontSharedMaterial = brownOutline;
        pill.gameObject.SetActive(false);
        var rates = RewardViewOn(ratesRect.gameObject, pill.gameObject);

        // What piled up: a grid of cells tinted per reward kind, "x5000" at the bottom.
        var box = Box(window, "Collected", PatrolBox, new Vector2(0, -1003), new Vector2(910, 460), 0.8f);
        var gridRect = Rect(box.transform, "Rewards");
        gridRect.Stretch();
        var grid = gridRect.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(152, 152);
        grid.spacing = new Vector2(24, 24);
        grid.padding = new RectOffset(28, 28, 28, 28);
        grid.childAlignment = TextAnchor.UpperLeft;
        var cell = Img(gridRect, "RewardTemplate", Icon("ui_reward_cell"), Color.white);
        var cellIcon = Img(cell.transform, "Icon", Icon("ui_gold"), Color.white);
        cellIcon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(100, 100));
        cellIcon.preserveAspect = true;
        cellIcon.raycastTarget = false;
        var cellAmount = CodeText(cell.transform, "Amount", "x5000", 36);
        cellAmount.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(148, 44));
        cellAmount.fontStyle = FontStyles.Bold;
        cellAmount.fontSharedMaterial = brownOutline;
        cell.gameObject.SetActive(false);
        var pending = RewardViewOn(gridRect.gameObject, cell.gameObject);
        var pendingSo = new SerializedObject(pending);
        pendingSo.FindProperty("tintByKind").boolValue = true;
        pendingSo.ApplyModifiedPropertiesWithoutUndo();
        var empty = Label(box.transform, "Empty", "patrol.empty", "Chưa có gì", 40, new Color(1f, 1f, 1f, 0.8f));
        empty.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800, 60));

        var max = CodeText(window, "Max", "Tối đa 24 giờ", 38, PatrolBrown);
        max.rectTransform.Place(top, new Vector2(0, -1272), new Vector2(880, 54));
        max.fontStyle = FontStyles.Bold;

        // Quick Patrol (green) and Claim (orange).
        TapButton Button(string name, string sprite, float x, out Image bg)
        {
            bg = Img(window, name, Icon(sprite), Color.white);
            bg.rectTransform.Place(top, new Vector2(x, -1385), new Vector2(360, 130));
            var b = bg.gameObject.AddComponent<TapButton>();
            var bso = new SerializedObject(b);
            bso.FindProperty("playSound").boolValue = false; // the popup plays the chest sound when it gives something
            bso.ApplyModifiedPropertiesWithoutUndo();
            return b;
        }
        var quick = Button("QuickButton", "ui_button_green", -205, out var quickBg);
        var quickLabel = Label(quickBg.transform, "Label", "patrol.quick", "Tuần Tra Nhanh", 40, new Color(0.22f, 0.45f, 0.18f));
        quickLabel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 18), new Vector2(340, 56));
        quickLabel.fontStyle = FontStyles.Bold;
        var costRow = Rect(quickBg.transform, "Cost");
        costRow.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -26), new Vector2(330, 40));
        var costLayout = costRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        costLayout.childAlignment = TextAnchor.MiddleCenter;
        costLayout.spacing = 4;
        costLayout.childControlWidth = costLayout.childControlHeight = costLayout.childForceExpandWidth = costLayout.childForceExpandHeight = false;
        var gem = Img(costRow, "Gem", Icon("ui_gem"), Color.white);
        gem.rectTransform.sizeDelta = new Vector2(34, 34);
        gem.preserveAspect = true;
        gem.raycastTarget = false;
        var cost = CodeText(costRow, "Text", "Miễn phí (1/3)", 28, new Color(0.22f, 0.45f, 0.18f));
        cost.rectTransform.sizeDelta = new Vector2(0, 40);
        cost.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        var claim = Button("ClaimButton", "ui_button_orange", 205, out var claimBg);
        var claimLabel = CodeText(claimBg.transform, "Label", "Nhận", 48, new Color(0.58f, 0.25f, 0.15f));
        claimLabel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(340, 100));
        claimLabel.fontStyle = FontStyles.Bold;
        var dot = RedDot(claimBg.transform, 58);

        // X under the panel; a tap outside the panel closes too.
        var closeImg = Img(window, "CloseButton", Icon("ui_close"), Color.white);
        closeImg.rectTransform.Place(top, new Vector2(0, -1580), new Vector2(116, 116));
        var close = closeImg.gameObject.AddComponent<TapButton>();
        var dim = root.transform.Find("Dim").gameObject.AddComponent<TapButton>();
        var dimSo = new SerializedObject(dim);
        dimSo.FindProperty("pressScale").floatValue = 1f; // the dim must not shrink
        dimSo.ApplyModifiedPropertiesWithoutUndo();

        Wire(popup, "timeText", time);
        Wire(popup, "rateTitle", null);
        Wire(popup, "rates", rates);
        Wire(popup, "pending", pending);
        Wire(popup, "emptyText", empty);
        Wire(popup, "maxText", max);
        Wire(popup, "claimButton", claim);
        Wire(popup, "claimBackground", claimBg);
        Wire(popup, "claimLabel", claimLabel);
        Wire(popup, "claimDot", dot);
        Wire(popup, "quickButton", quick);
        Wire(popup, "quickBackground", quickBg);
        Wire(popup, "quickCostText", cost);
        Wire(popup, "quickGemIcon", gem.gameObject);
        Wire(popup, "closeButton", close);
        Wire(popup, "closeArea", dim);
        var look = new SerializedObject(popup);
        look.FindProperty("claimColor").colorValue = Color.white;
        look.FindProperty("waitColor").colorValue = new Color(0.62f, 0.62f, 0.62f);
        look.FindProperty("timeColor").colorValue = Color.white;
        look.FindProperty("fullColor").colorValue = new Color(1f, 0.6f, 0.25f);
        look.FindProperty("pendingWithX").boolValue = true;
        look.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    // A RewardListView on `container` whose items are copies of `template` (children "Icon" and "Amount").
    static RewardListView RewardViewOn(GameObject container, GameObject template)
    {
        var view = container.AddComponent<RewardListView>();
        Wire(view, "template", template);
        Wire(view, "gemIcon", Icon("ui_gem"));
        Wire(view, "energyIcon", Icon("ui_energy"));
        Wire(view, "goldIcon", Icon("ui_gold"));
        Wire(view, "expIcon", Icon("ui_exp"));
        Wire(view, "equipmentIcon", Icon("ui_equip_weapon"));
        return view;
    }

    // 9-slice border (pixels on each side) of a UI picture, so a rounded box keeps its corners at any size.
    static void SetSliceBorder(string name, int border)
    {
        var importer = AssetImporter.GetAtPath($"{UiDir}/{name}.png") as TextureImporter;
        if (importer == null || importer.spriteBorder == new Vector4(border, border, border, border)) return;
        importer.spriteBorder = new Vector4(border, border, border, border);
        importer.SaveAndReimport();
    }

    // UI text material with a coloured outline: Assets/Art/Fonts/UiOutline<name>.mat, a copy of the UI font's material.
    // OUTLINE_ON is a real keyword on the asset, so builds keep the outline.
    static Material OutlineMaterial(string name, Color color, float width)
    {
        var path = $"Assets/Art/Fonts/UiOutline{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiFontPath);
            mat = new Material(font.material) { name = "UiOutline" + name };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.EnableKeyword("OUTLINE_ON");
        mat.SetColor("_OutlineColor", color);
        mat.SetFloat("_OutlineWidth", width);
        mat.SetFloat("_FaceDilate", width * 0.3f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    // Menu: rebuilds the patrol popup prefab with the current layout (keeps its asset id, so PopupCatalog still finds it).
    [MenuItem("Survivor/Rebuild patrol popup")]
    public static void RebuildPatrolPopup()
    {
        CreateUiSprites();
        AddToCatalog(Save("PatrolPopup", BuildPatrol, true));
        AssetDatabase.SaveAssets();
        Debug.Log("PatrolPopup rebuilt.");
    }

    // Menu: the patrol income popup (built when missing, added to PopupCatalog) and its button on the existing
    // HomePopup prefab. Safe to run again: skips what is there.
    [MenuItem("Survivor/Add patrol income to Home UI")]
    public static void AddPatrolToHome()
    {
        CreateUiSprites();
        AddToCatalog(Save("PatrolPopup", BuildPatrol, false));

        const string path = PrefabDir + "/HomePopup.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var popup = root.GetComponent<HomePopup>();
            var play = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "PlayButton");
            if (popup == null || play == null)
                Debug.LogError(path + ": HomePopup / PlayButton not found.");
            else if (play.parent.Find("PatrolButton") != null)
                Debug.Log(path + ": already has the patrol button.");
            else
            {
                AddPatrolButton(popup, (RectTransform)play.parent);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log(path + ": patrol button added.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
    }

    // Starting patrol rates per hour of the chapters made by EnsureHomeSettings: higher chapters give more.
    static RewardItem[] PatrolRatesFor(int chapter) => chapter switch
    {
        1 => new[] { new RewardItem(RewardKind.Gold, 60) },
        2 => new[] { new RewardItem(RewardKind.Gold, 120), new RewardItem(RewardKind.Gem, 1) },
        _ => new[] { new RewardItem(RewardKind.Gold, 60 + 70 * (chapter - 1)), new RewardItem(RewardKind.Gem, chapter - 1),
            new RewardItem(RewardKind.Energy, 1) },
    };

    // ---------------- Chapter rewards ----------------

    // Red dot ("something new") at the top right corner of a button: an instance of the RedDot prefab.
    static GameObject RedDot(Transform parent, float size) => RedDotPrefab.Add(parent, size, size * 0.3f);

    // Chest above Play (opens ChapterRewardPopup) with its red dot; the message line moves under Play to make room.
    static void AddRewardButton(HomePopup popup, RectTransform group)
    {
        var chest = Img(group, "RewardButton", Icon("ui_chest"), Color.white);
        chest.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 480), new Vector2(140, 140));
        chest.preserveAspect = true;
        var dot = RedDot(chest.transform, 46);
        var message = group.Find("Message") as RectTransform;
        if (message != null) message.anchoredPosition = new Vector2(0, 150);
        Wire(popup, "rewardButton", chest.gameObject.AddComponent<TapButton>());
        Wire(popup, "rewardDot", dot);
    }

    static GameObject BuildChapterRewards()
    {
        var (root, group) = PopupRoot<ChapterRewardPopup>("ChapterRewardPopup", 0.7f);
        var popup = root.GetComponent<ChapterRewardPopup>();
        var arrow = Icon("ui_arrow");

        var panel = Img(group, "Panel", square, PanelColor);
        panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940, 1300));
        var p = panel.transform;
        Label(p, "Title", "reward.title", "PHẦN THƯỞNG", 64, Gold).rectTransform
            .Place(new Vector2(0.5f, 0.5f), new Vector2(0, 570), new Vector2(800, 90));

        var chapter = CodeText(p, "Chapter", "Chương 1 - Bãi Cát Vàng", 40);
        chapter.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 475), new Vector2(660, 60));
        chapter.enableAutoSizing = true;
        chapter.fontSizeMin = 26;
        chapter.fontSizeMax = 40;
        var previous = RoundButton(p, "PreviousButton", new Vector2(0.5f, 0.5f), new Vector2(-400, 475), 84, arrow, 0.55f);
        previous.transform.Find("Icon").localRotation = Quaternion.Euler(0, 0, 180);
        var next = RoundButton(p, "NextButton", new Vector2(0.5f, 0.5f), new Vector2(400, 475), 84, arrow, 0.55f);
        var previousDot = RedDot(previous.transform, 32);
        var nextDot = RedDot(next.transform, 32);

        // Scroll view: Viewport (masked) > Content (rows stacked from the top).
        var scrollRt = Rect(p, "Scroll");
        scrollRt.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(880, 900));
        var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
        var viewport = Img(scrollRt, "Viewport", square, new Color(0f, 0f, 0f, 0.15f));
        viewport.rectTransform.Stretch();
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Rect(viewport.transform, "Content");
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 10, 10);
        layout.spacing = 16;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport.rectTransform;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30f;

        var row = BuildRewardRow(content);

        LabelButton(p, "CloseButton", "common.close", "Đóng", new Vector2(0, -570), new Vector2(420, 100),
            new Color(0.3f, 0.55f, 0.81f), out var close);

        Wire(popup, "chapterLabel", chapter);
        Wire(popup, "previousButton", previous);
        Wire(popup, "nextButton", next);
        Wire(popup, "previousDot", previousDot);
        Wire(popup, "nextDot", nextDot);
        Wire(popup, "rowContainer", content);
        Wire(popup, "rowTemplate", row);
        Wire(popup, "scroll", scroll);
        Wire(popup, "closeButton", close);
        return root;
    }

    // One milestone row (inactive template): goal + progress on the left, rewards in the middle, Claim on the right.
    static ChapterRewardRow BuildRewardRow(Transform content)
    {
        var bg = Img(content, "RowTemplate", square, new Color(1f, 1f, 1f, 0.07f));
        bg.rectTransform.sizeDelta = new Vector2(860, 170);
        var r = bg.transform;
        var row = bg.gameObject.AddComponent<ChapterRewardRow>();

        var goal = CodeText(r, "Goal", "Sống sót 3 phút", 38);
        goal.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(215, 32), new Vector2(380, 56));
        goal.alignment = TextAlignmentOptions.Left;
        goal.enableAutoSizing = true;
        goal.fontSizeMin = 24;
        goal.fontSizeMax = 38;
        var progress = CodeText(r, "Progress", "01:20 / 03:00", 30, new Color(1f, 1f, 1f, 0.65f));
        progress.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(215, -32), new Vector2(380, 44));
        progress.alignment = TextAlignmentOptions.Left;

        var rewards = RewardList(r, new Vector2(75, 0), new Vector2(250, 110), 120, 64, 30);

        var claim = Img(r, "ClaimButton", square, new Color(0.42f, 0.75f, 0.46f));
        claim.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(-115, 0), new Vector2(200, 96));
        var label = CodeText(claim.transform, "Label", "Nhận", 38);
        label.rectTransform.Stretch();
        var button = claim.gameObject.AddComponent<TapButton>();
        var so = new SerializedObject(button);
        so.FindProperty("playSound").boolValue = false; // the popup plays the chest sound when a claim succeeds
        so.ApplyModifiedPropertiesWithoutUndo();

        Wire(row, "Goal", goal);
        Wire(row, "Progress", progress);
        Wire(row, "Rewards", rewards);
        Wire(row, "ClaimButton", button);
        Wire(row, "ClaimBackground", claim);
        Wire(row, "ClaimLabel", label);
        bg.gameObject.SetActive(false);
        return row;
    }

    // A row of rewards (RewardListView): items of itemWidth with an icon above "x20", centered.
    internal static RewardListView RewardList(Transform parent, Vector2 pos, Vector2 size, float itemWidth, float iconSize,
        float textSize)
    {
        var rewards = Rect(parent, "Rewards");
        rewards.Place(new Vector2(0.5f, 0.5f), pos, size);
        var h = rewards.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 6;
        h.childControlWidth = false;
        h.childControlHeight = false;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        var item = Rect(rewards, "RewardTemplate");
        item.sizeDelta = new Vector2(itemWidth, iconSize + textSize + 10);
        var icon = Img(item, "Icon", Icon("ui_gem"), Color.white);
        icon.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -iconSize * 0.5f), new Vector2(iconSize, iconSize));
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var amount = CodeText(item, "Amount", "x20", textSize);
        amount.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, textSize * 0.6f), new Vector2(itemWidth, textSize * 1.3f));
        item.gameObject.SetActive(false);

        var view = rewards.gameObject.AddComponent<RewardListView>();
        Wire(view, "template", item.gameObject);
        Wire(view, "gemIcon", Icon("ui_gem"));
        Wire(view, "energyIcon", Icon("ui_energy"));
        Wire(view, "goldIcon", Icon("ui_gold"));
        Wire(view, "expIcon", Icon("ui_exp"));
        return view;
    }

    // End-of-run screen: "Phần thưởng" + the rewards under the stats; the Restart button moves down to make room.
    internal static void AddResultRewards(ResultPopup popup, RectTransform group)
    {
        var block = Rect(group, "RewardsBlock");
        block.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(900, 190));
        Label(block, "Title", "result.rewards", "Phần thưởng", 38, Gold).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0, -25), new Vector2(700, 50));
        var list = RewardList(block, new Vector2(0, -25), new Vector2(880, 130), 160, 80, 40);
        var restart = group.Find("RestartButton") as RectTransform;
        if (restart != null) restart.anchoredPosition += new Vector2(0, -180);
        Wire(popup, "rewardsBlock", block.gameObject);
        Wire(popup, "rewardList", list);
    }

    // Gold pill right of the gem pill (coin icon + amount). Wires HomePopup.goldText.
    static void AddGoldUi(HomePopup popup, RectTransform gemPill)
    {
        var pill = Img(gemPill.parent, "Gold", square, new Color(0f, 0f, 0f, 0.55f));
        pill.rectTransform.Place(new Vector2(0f, 1f),
            gemPill.anchoredPosition + new Vector2(gemPill.sizeDelta.x + 20, 0), gemPill.sizeDelta);
        var icon = Img(pill.transform, "Icon", Icon("ui_gold"), Color.white);
        icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(44, 0), new Vector2(64, 64));
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var value = CodeText(pill.transform, "Value", "0", 46);
        value.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(30, 0), new Vector2(160, 70));
        value.enableAutoSizing = true;
        value.fontSizeMin = 28;
        value.fontSizeMax = 46;
        Wire(popup, "goldText", value);
    }

    // Menu: everything added since the UI was first built (gems + buy energy, gold, chapter rewards chest + popup,
    // end-of-run rewards) on the existing HomePopup / ResultPopup prefabs. Safe to run again: skips what is there.
    [MenuItem("Survivor/Update UI (gems, gold, rewards)")]
    public static void UpdateCurrencyAndRewardUi()
    {
        AddGemsToHome();
        AddChapterRewardsToHome();
        AddPatrolToHome();
        AddProfileToHome();
        AddTabBarToHome();
        AddHeroAndTalentsToHome();

        const string homePath = PrefabDir + "/HomePopup.prefab";
        var home = PrefabUtility.LoadPrefabContents(homePath);
        try
        {
            var popup = home.GetComponent<HomePopup>();
            var gems = home.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "Gems");
            if (popup == null || gems == null) Debug.LogError(homePath + ": HomePopup / Gems pill not found.");
            else if (gems.parent.Find("Gold") != null) Debug.Log(homePath + ": already has the gold pill.");
            else
            {
                AddGoldUi(popup, gems);
                PrefabUtility.SaveAsPrefabAsset(home, homePath);
                Debug.Log(homePath + ": gold pill added.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(home);
        }

        const string resultPath = PrefabDir + "/ResultPopup.prefab";
        var result = PrefabUtility.LoadPrefabContents(resultPath);
        try
        {
            var popup = result.GetComponent<ResultPopup>();
            var group = result.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "AnimatedGroup");
            if (popup == null || group == null) Debug.LogError(resultPath + ": ResultPopup / AnimatedGroup not found.");
            else if (group.Find("RewardsBlock") != null) Debug.Log(resultPath + ": already has the rewards.");
            else
            {
                AddResultRewards(popup, group);
                PrefabUtility.SaveAsPrefabAsset(result, resultPath);
                Debug.Log(resultPath + ": end-of-run rewards added.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(result);
        }
        AssetDatabase.SaveAssets();
    }

    // Menu: the chapter rewards popup (built when missing, added to PopupCatalog) and the chest button on the existing
    // HomePopup prefab. Safe to run twice.
    [MenuItem("Survivor/Add chapter rewards to Home UI")]
    public static void AddChapterRewardsToHome()
    {
        CreateUiSprites();
        var popupPrefab = Save("ChapterRewardPopup", BuildChapterRewards, false);
        var oldRow = popupPrefab.GetComponentInChildren<ChapterRewardRow>(true);
        if (oldRow == null || oldRow.Rewards == null) // built by an older version (no RewardListView): rebuild it
            popupPrefab = Save("ChapterRewardPopup", BuildChapterRewards, true);
        AddToCatalog(popupPrefab);

        const string path = PrefabDir + "/HomePopup.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var popup = root.GetComponent<HomePopup>();
            var play = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "PlayButton");
            if (popup == null || play == null)
            {
                Debug.LogError(path + ": HomePopup / PlayButton not found.");
                return;
            }
            if (play.parent.Find("RewardButton") != null)
                Debug.Log(path + ": already has the chapter reward button.");
            else
            {
                AddRewardButton(popup, (RectTransform)play.parent);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log(path + ": chapter reward button added.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
    }

    // Gem pill right of the energy pill (gem icon + amount) and a round "+" on the energy pill's right end (buy an
    // energy pack with gems). Wires HomePopup.gemText / buyEnergyButton.
    static void AddGemUi(HomePopup popup, RectTransform energyPill)
    {
        var group = energyPill.parent;
        var gem = Icon("ui_gem");

        var plus = Img(energyPill, "BuyEnergyButton", circle, new Color(0.43f, 0.77f, 0.46f));
        plus.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(0, 0), new Vector2(64, 64));
        var plusText = Txt(plus.transform, "Plus", "+", 52, Color.white);
        plusText.rectTransform.Stretch();
        plusText.raycastTarget = false;
        var buy = plus.gameObject.AddComponent<TapButton>();

        var pill = Img(group, "Gems", square, new Color(0f, 0f, 0f, 0.55f));
        var energyPos = energyPill.anchoredPosition;
        var energyWidth = energyPill.sizeDelta.x;
        pill.rectTransform.Place(new Vector2(0f, 1f), new Vector2(energyPos.x + energyWidth * 0.5f + 60 + 120, energyPos.y),
            new Vector2(240, energyPill.sizeDelta.y));
        var icon = Img(pill.transform, "Icon", gem, Color.white);
        icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(44, 0), new Vector2(64, 64));
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var value = CodeText(pill.transform, "Value", "100", 46);
        value.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(30, 0), new Vector2(160, 70));

        Wire(popup, "buyEnergyButton", buy);
        Wire(popup, "gemText", value);
    }

    // Menu: adds the gem pill and the "+" (buy energy) button to the existing HomePopup prefab without rebuilding it.
    // Safe to run twice.
    [MenuItem("Survivor/Add gems to Home UI")]
    public static void AddGemsToHome()
    {
        const string path = PrefabDir + "/HomePopup.prefab";
        CreateUiSprites();
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var popup = root.GetComponent<HomePopup>();
            var pill = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "Energy");
            if (popup == null || pill == null)
            {
                Debug.LogError(path + ": HomePopup / Energy pill not found.");
                return;
            }
            if (pill.parent.Find("Gems") != null)
            {
                Debug.Log(path + ": already has the gem UI.");
                return;
            }
            AddGemUi(popup, pill);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log(path + ": gem UI added.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------------- Settings ----------------

    static GameObject BuildSettings()
    {
        var (root, group) = PopupRoot<SettingsPopup>("SettingsPopup", 0.7f);
        var popup = root.GetComponent<SettingsPopup>();
        var arrow = Icon("ui_arrow");

        var panel = Img(group, "Panel", square, PanelColor);
        panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 1080));
        var p = panel.transform;
        Label(p, "Title", "settings.title", "CÀI ĐẶT", 72, Gold).rectTransform
            .Place(new Vector2(0.5f, 0.5f), new Vector2(0, 440), new Vector2(700, 100));

        var (_, musicSlider, musicPercent) = SliderRow(p, "MusicRow", "Nhạc nền", 300);
        var (_, sfxSlider, sfxPercent) = SliderRow(p, "SfxRow", "Âm thanh hiệu ứng", 170);
        var (_, companionSlider, companionPercent) = SliderRow(p, "CompanionRow", "Độ rõ đệ tử", 40);
        Retag(p.Find("MusicRow/Label"), "pause.music");
        Retag(p.Find("SfxRow/Label"), "pause.sfx");
        Retag(p.Find("CompanionRow/Label"), "settings.companion_opacity");
        var fpsRow = FpsToggleRow(p, popup);
        fpsRow.anchoredPosition = new Vector2(0, -80);

        // Language row: "Ngôn ngữ" + < Tiếng Việt >
        var row = Img(p, "LanguageRow", square, new Color(1f, 1f, 1f, 0.04f));
        row.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -220), new Vector2(820, 130));
        Label(row.transform, "Label", "settings.language", "Ngôn ngữ", 34).rectTransform
            .Place(new Vector2(0.5f, 0.5f), new Vector2(0, 34), new Vector2(640, 46));
        var langButton = Img(row.transform, "LanguageButton", square, new Color(0.38f, 0.55f, 0.47f));
        langButton.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -24), new Vector2(420, 64));
        var langLabel = CodeText(langButton.transform, "Value", "Tiếng Việt", 36);
        langLabel.rectTransform.Stretch();
        var previous = RoundButton(row.transform, "Previous", new Vector2(0.5f, 0.5f), new Vector2(-280, -24), 70, arrow, 0.55f);
        previous.transform.Find("Icon").localRotation = Quaternion.Euler(0, 0, 180);
        var next = RoundButton(row.transform, "Next", new Vector2(0.5f, 0.5f), new Vector2(280, -24), 70, arrow, 0.55f);

        LabelButton(p, "CloseButton", "common.close", "Đóng", new Vector2(0, -430), new Vector2(420, 100),
            new Color(0.3f, 0.55f, 0.81f), out var close);

        Wire(popup, "musicSlider", musicSlider);
        Wire(popup, "musicPercent", musicPercent);
        Wire(popup, "sfxSlider", sfxSlider);
        Wire(popup, "sfxPercent", sfxPercent);
        Wire(popup, "companionSlider", companionSlider);
        Wire(popup, "companionPercent", companionPercent);
        Wire(popup, "languageButton", langButton.gameObject.AddComponent<TapButton>());
        Wire(popup, "languageLabel", langLabel);
        Wire(popup, "languagePrevious", previous);
        Wire(popup, "languageNext", next);
        Wire(popup, "closeButton", close);
        return root;
    }

    // Menu: adds the "Độ rõ đệ tử" slider row to the existing Settings (Home) and Pause (in a run) prefabs without
    // rebuilding them: a copy of the sound-effects row placed under it, the rows below move down and the panel
    // grows. Safe to run twice.
    [MenuItem("Survivor/Add companion opacity row (Settings + Pause)")]
    public static void AddCompanionOpacityRow()
    {
        AddCompanionRow<SettingsPopup>("Assets/Prefabs/UI/SettingsPopup.prefab", 130f);
        AddCompanionRow<PausePopup>("Assets/Prefabs/UI/PausePopup.prefab", 120f);
    }

    static void AddCompanionRow<T>(string path, float step) where T : Component
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var popup = root.GetComponent<T>();
            var panel = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "Panel");
            var sfx = panel != null ? panel.Find("SfxRow") as RectTransform : null;
            if (popup == null || sfx == null)
            {
                Debug.LogError(path + ": Panel/SfxRow not found.");
                return;
            }
            if (panel.Find("CompanionRow") != null)
            {
                Debug.Log(path + ": already has the companion opacity row.");
                return;
            }
            // Everything under the sound-effects row moves down half a row, the rest up half a row.
            var sfxY = sfx.anchoredPosition.y;
            foreach (RectTransform child in panel)
                child.anchoredPosition += new Vector2(0f, child.anchoredPosition.y < sfxY ? -step * 0.5f : step * 0.5f);
            panel.sizeDelta += new Vector2(0f, step);

            var row = (RectTransform)Object.Instantiate(sfx.gameObject, panel).transform;
            row.name = "CompanionRow";
            row.SetSiblingIndex(sfx.GetSiblingIndex() + 1);
            row.anchoredPosition = sfx.anchoredPosition - new Vector2(0f, step);
            var label = row.Find("Label");
            if (label != null)
            {
                var loc = label.GetComponent<LocalizedText>();
                if (loc == null) loc = label.gameObject.AddComponent<LocalizedText>();
                loc.Key = "settings.companion_opacity";
                label.GetComponent<TextMeshProUGUI>().text = "Độ rõ đệ tử";
            }

            Wire(popup, "companionSlider", row.GetComponentInChildren<Slider>(true));
            Wire(popup, "companionPercent", row.Find("Percent").GetComponent<TextMeshProUGUI>());

            // Pause: the gamepad row list gets the new row right after the sound-effects row.
            var so = new SerializedObject(popup);
            var rows = so.FindProperty("rows");
            var sfxOutline = sfx.GetComponent<Outline>();
            if (rows != null && sfxOutline != null)
            {
                for (var i = 0; i < rows.arraySize; i++)
                {
                    if (rows.GetArrayElementAtIndex(i).objectReferenceValue != sfxOutline) continue;
                    rows.InsertArrayElementAtIndex(i + 1);
                    rows.GetArrayElementAtIndex(i + 1).objectReferenceValue = row.GetComponent<Outline>();
                    break;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log(path + ": companion opacity row added.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // "Hiện FPS" row of the Settings popup: the label on the left, an On / Off switch on the right (green = on).
    // Wired to the popup; the caller places it.
    static RectTransform FpsToggleRow(Transform panel, SettingsPopup popup)
    {
        const float rowHeight = 100f;
        var row = Img(panel, "FpsRow", square, new Color(1f, 1f, 1f, 0.04f));
        row.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, rowHeight));
        var label = Label(row.transform, "Label", "settings.show_fps", "Hiện FPS", 34);
        label.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(-130, 0), new Vector2(500, 46));
        label.alignment = TextAlignmentOptions.Left;

        var bg = Img(row.transform, "Switch", square, new Color(0.38f, 0.71f, 0.46f));
        bg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(270, 0), new Vector2(200, 68));
        var value = CodeText(bg.transform, "Value", "BẬT", 34);
        value.rectTransform.Stretch();
        value.raycastTarget = false;

        Wire(popup, "fpsToggle", bg.gameObject.AddComponent<TapButton>());
        Wire(popup, "fpsToggleBackground", bg);
        Wire(popup, "fpsToggleLabel", value);
        return row.rectTransform;
    }

    // Menu: adds the "Hiện FPS" switch row to the existing Settings prefab without rebuilding it: placed under the
    // companion opacity row (or the sound-effects row), the rows below move down and the panel grows. Safe to run twice.
    [MenuItem("Survivor/Add FPS toggle row (Settings)")]
    public static void AddFpsToggleRow()
    {
        const string path = "Assets/Prefabs/UI/SettingsPopup.prefab";
        const float step = 120f;
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var popup = root.GetComponent<SettingsPopup>();
            var panel = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "Panel");
            var above = panel != null ? (panel.Find("CompanionRow") ?? panel.Find("SfxRow")) as RectTransform : null;
            if (popup == null || above == null)
            {
                Debug.LogError(path + ": Panel/CompanionRow not found.");
                return;
            }
            if (panel.Find("FpsRow") != null)
            {
                Debug.Log(path + ": already has the FPS row.");
                return;
            }
            var aboveY = above.anchoredPosition.y;
            foreach (RectTransform child in panel)
                child.anchoredPosition += new Vector2(0f, child.anchoredPosition.y < aboveY ? -step * 0.5f : step * 0.5f);
            panel.sizeDelta += new Vector2(0f, step);

            var row = FpsToggleRow(panel, popup);
            row.SetSiblingIndex(above.GetSiblingIndex() + 1);
            row.anchoredPosition = above.anchoredPosition - new Vector2(0f, step);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log(path + ": FPS row added.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void Retag(Transform label, string key)
    {
        if (label == null) return;
        label.gameObject.AddComponent<LocalizedText>().Key = key;
    }

    // ---------------- Confirm ----------------

    static GameObject BuildConfirm()
    {
        var (root, group) = PopupRoot<ConfirmPopup>("ConfirmPopup", 0.6f);
        var popup = root.GetComponent<ConfirmPopup>();
        var panel = Img(group, "Panel", square, PanelColor);
        panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 480));
        var p = panel.transform;
        var message = CodeText(p, "Message", "Về Home?", 44);
        message.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(780, 220));
        message.textWrappingMode = TextWrappingModes.Normal;
        LabelButton(p, "NoButton", "common.no", "Hủy", new Vector2(-200, -150), new Vector2(340, 110),
            new Color(0.45f, 0.45f, 0.5f), out var no);
        LabelButton(p, "YesButton", "common.yes", "Đồng ý", new Vector2(200, -150), new Vector2(340, 110),
            new Color(0.72f, 0.31f, 0.31f), out var yes);
        Wire(popup, "message", message);
        Wire(popup, "yesButton", yes);
        Wire(popup, "noButton", no);
        return root;
    }

    // ---------------- Revive ----------------

    // Menu: the revive popup (shown in the run when the hero dies), added to PopupCatalog. Safe to run again: an existing
    // prefab (maybe edited by hand) is kept.
    [MenuItem("Survivor/Add revive popup")]
    public static void AddRevivePopup()
    {
        CreateUiSprites();
        AddToCatalog(Save("RevivePopup", BuildRevive, false));
        AssetDatabase.SaveAssets();
        Debug.Log("Survivor: RevivePopup ready (Assets/Prefabs/UI/RevivePopup.prefab, in PopupCatalog).");
    }

    static GameObject BuildRevive()
    {
        var center = new Vector2(0.5f, 0.5f);
        var (root, group) = PopupRoot<RevivePopup>("RevivePopup", 0.75f);
        var popup = root.GetComponent<RevivePopup>();
        var panel = Img(group, "Panel", square, PanelColor);
        panel.rectTransform.Place(center, Vector2.zero, new Vector2(860, 900));
        var p = panel.transform;

        Label(p, "Title", "revive.title", "HỒI SINH?", 72, Gold).rectTransform.Place(center, new Vector2(0, 360), new Vector2(780, 110));
        var message = Label(p, "Message", "revive.message", "Hồi sinh ngay tại chỗ với đầy máu.", 40);
        message.rectTransform.Place(center, new Vector2(0, 250), new Vector2(780, 120));
        message.textWrappingMode = TextWrappingModes.Normal;

        // Gem button: "Revive" + gem icon + the cost (written by code, red when the player can't pay).
        var gemBg = Img(p, "GemButton", square, new Color(0.3f, 0.49f, 0.74f));
        gemBg.rectTransform.Place(center, new Vector2(0, 90), new Vector2(560, 130));
        Label(gemBg.transform, "Label", "revive.by_gem", "Hồi sinh", 46).rectTransform.Place(center, new Vector2(-90, 0), new Vector2(320, 110));
        var gemIcon = Img(gemBg.transform, "GemIcon", Icon("ui_gem"), Color.white);
        gemIcon.rectTransform.Place(center, new Vector2(110, 0), new Vector2(72, 72));
        gemIcon.preserveAspect = true;
        gemIcon.raycastTarget = false;
        var cost = CodeText(gemBg.transform, "Cost", "150", 50);
        cost.rectTransform.Place(center, new Vector2(205, 0), new Vector2(130, 110));
        var gemButton = gemBg.gameObject.AddComponent<TapButton>();

        LabelButton(p, "AdButton", "revive.by_ad", "Xem quảng cáo", new Vector2(0, -70), new Vector2(560, 130),
            new Color(0.37f, 0.66f, 0.42f), out var adButton);

        var balance = CodeText(p, "Balance", "Bạn có 0 gem", 34, new Color(0.8f, 0.8f, 0.85f));
        balance.rectTransform.Place(center, new Vector2(0, -180), new Vector2(780, 50));
        var status = CodeText(p, "Status", "", 34, new Color(0.88f, 0.47f, 0.43f));
        status.rectTransform.Place(center, new Vector2(0, -235), new Vector2(780, 50));

        LabelButton(p, "GiveUpButton", "revive.give_up", "Chấp nhận thua cuộc", new Vector2(0, -345), new Vector2(560, 100),
            new Color(0.45f, 0.45f, 0.5f), out var giveUp);

        Wire(popup, "gemButton", gemButton);
        Wire(popup, "gemCostText", cost);
        Wire(popup, "adButton", adButton);
        Wire(popup, "giveUpButton", giveUp);
        Wire(popup, "balanceText", balance);
        Wire(popup, "statusText", status);
        return root;
    }

    // ---------------- DPS table (Pause) ----------------

    // Menu: the DPS table popup (opened from a new "DPS" button in the Pause menu), added to PopupCatalog. An existing
    // DpsPopup prefab (maybe edited by hand) is kept; the Pause button is added only once.
    [MenuItem("Survivor/Add DPS popup (Pause)")]
    public static void AddDpsPopup()
    {
        CreateUiSprites();
        AddToCatalog(Save("DpsPopup", BuildDps, false));
        AddDpsButtonToPause();
        AssetDatabase.SaveAssets();
        Debug.Log("Survivor: DpsPopup ready (Assets/Prefabs/UI/DpsPopup.prefab, in PopupCatalog, button in PausePopup). " +
                  "Run Survivor > Localization > Setup to add the new keys.");
    }

    const float DpsRowWidth = 900f;
    const float DpsNameX = -215f, DpsValueX = 95f, DpsTotalX = 305f;

    static GameObject BuildDps()
    {
        var center = new Vector2(0.5f, 0.5f);
        var (root, group) = PopupRoot<DpsPopup>("DpsPopup", 0.75f);
        var popup = root.GetComponent<DpsPopup>();
        var panel = Img(group, "Panel", square, PanelColor);
        panel.rectTransform.Place(center, Vector2.zero, new Vector2(960, 1300));
        var p = panel.transform;

        Label(p, "Title", "dps.title", "SÁT THƯƠNG ĐỆ TỬ", 64, Gold).rectTransform.Place(center, new Vector2(0, 570), new Vector2(880, 100));

        // Column headers.
        var gray = new Color(0.75f, 0.75f, 0.8f);
        var hName = Label(p, "HeaderName", "dps.col_name", "Đệ tử", 30, gray);
        hName.rectTransform.Place(center, new Vector2(DpsNameX, 480), new Vector2(330, 44));
        hName.alignment = TextAlignmentOptions.Left;
        Label(p, "HeaderDps", "dps.col_dps", "DPS", 30, gray).rectTransform.Place(center, new Vector2(DpsValueX, 480), new Vector2(170, 44));
        Label(p, "HeaderTotal", "dps.col_total", "Tổng sát thương", 30, gray).rectTransform.Place(center, new Vector2(DpsTotalX, 480), new Vector2(230, 44));

        // The list: rows stack from the top; the template is copied once per companion.
        var list = Rect(p, "List");
        list.Place(center, new Vector2(0, 80), new Vector2(DpsRowWidth, 710));
        var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.spacing = 10;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var template = BuildDpsRow(list);

        var empty = Label(p, "Empty", "dps.empty", "Chưa có đệ tử nào.", 40, gray);
        empty.rectTransform.Place(center, new Vector2(0, 80), new Vector2(800, 80));
        var summary = CodeText(p, "Summary", "", 36, Gold);
        summary.rectTransform.Place(center, new Vector2(0, -330), new Vector2(880, 60));
        LabelButton(p, "CloseButton", "common.close", "Đóng", new Vector2(0, -490), new Vector2(460, 110),
            new Color(0.3f, 0.55f, 0.81f), out var close);

        Wire(popup, "listRoot", list);
        Wire(popup, "rowTemplate", template);
        Wire(popup, "emptyText", empty);
        Wire(popup, "summaryText", summary);
        Wire(popup, "closeButton", close);
        return root;
    }

    static DpsRow BuildDpsRow(Transform parent)
    {
        var center = new Vector2(0.5f, 0.5f);
        var bg = Img(parent, "RowTemplate", square, new Color(1f, 1f, 1f, 0.05f));
        bg.raycastTarget = false;
        var le = bg.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 100;

        var bar = Img(bg.transform, "Bar", square, new Color(1f, 1f, 1f, 0.3f));
        bar.rectTransform.Stretch();
        bar.type = Image.Type.Filled;
        bar.fillMethod = Image.FillMethod.Horizontal;
        bar.fillOrigin = (int)Image.OriginHorizontal.Left;
        bar.fillAmount = 1f;
        bar.raycastTarget = false;

        var icon = Img(bg.transform, "Icon", null, Color.white);
        icon.rectTransform.Place(center, new Vector2(-395, 0), new Vector2(84, 84));
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        var name = CodeText(bg.transform, "Name", "Đệ tử", 32);
        name.rectTransform.Place(center, new Vector2(DpsNameX + 10, 0), new Vector2(330, 60));
        name.alignment = TextAlignmentOptions.Left;
        var dps = CodeText(bg.transform, "Dps", "0", 38, Gold);
        dps.rectTransform.Place(center, new Vector2(DpsValueX, 0), new Vector2(170, 60));
        var total = CodeText(bg.transform, "Total", "0", 34);
        total.rectTransform.Place(center, new Vector2(DpsTotalX, 0), new Vector2(230, 60));

        var row = bg.gameObject.AddComponent<DpsRow>();
        Wire(row, "icon", icon);
        Wire(row, "nameText", name);
        Wire(row, "dpsText", dps);
        Wire(row, "totalText", total);
        Wire(row, "bar", bar);
        return row;
    }

    // A "DPS" button row under Restart in the Pause prefab (copy of the Restart row, gamepad row list updated).
    static void AddDpsButtonToPause()
    {
        const string path = "Assets/Prefabs/UI/PausePopup.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var popup = root.GetComponent<PausePopup>();
            var so = new SerializedObject(popup);
            if (so.FindProperty("dpsButton").objectReferenceValue != null)
            {
                Debug.Log(path + ": already has the DPS button.");
                return;
            }
            var restart = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "RestartButton");
            if (restart == null)
            {
                Debug.LogError(path + ": RestartButton not found.");
                return;
            }
            var panel = (RectTransform)restart.parent;
            // Make room: the DPS row goes right under Restart, everything lower (Quit) and the panel's bottom move down.
            const float step = 100f;
            var restartY = restart.anchoredPosition.y;
            foreach (RectTransform child in panel)
                if (child.anchoredPosition.y < restartY - 1f) child.anchoredPosition -= new Vector2(0f, step);
            panel.sizeDelta += new Vector2(0f, step);

            var row = Object.Instantiate(restart.gameObject, panel);
            row.name = "DpsButton";
            row.transform.SetSiblingIndex(restart.GetSiblingIndex() + 1);
            var rt = (RectTransform)row.transform;
            rt.anchoredPosition = restart.anchoredPosition - new Vector2(0f, step);
            row.GetComponent<Image>().color = new Color(0.43f, 0.6f, 0.47f);
            var label = row.GetComponentInChildren<TMP_Text>(true);
            var font = label.GetComponent<LocalizedFont>();
            if (font != null) Object.DestroyImmediate(font);
            var lt = label.GetComponent<LocalizedText>() ?? label.gameObject.AddComponent<LocalizedText>();
            lt.Key = "pause.dps";
            label.text = "DPS đệ tử";

            so.FindProperty("dpsButton").objectReferenceValue = row.GetComponent<TapButton>();
            var rows = so.FindProperty("rows");
            var restartOutline = restart.GetComponent<Outline>();
            for (var i = 0; i < rows.arraySize; i++)
            {
                if (rows.GetArrayElementAtIndex(i).objectReferenceValue != restartOutline) continue;
                rows.InsertArrayElementAtIndex(i + 1);
                rows.GetArrayElementAtIndex(i + 1).objectReferenceValue = row.GetComponent<Outline>();
                break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log(path + ": DPS button added.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------------- Catalog, settings, chapters ----------------

    static void AddToCatalog(params GameObject[] popups)
    {
        var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
        var catalog = AssetDatabase.LoadAssetAtPath<PopupCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<PopupCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        var entries = new List<PopupEntry>(catalog.Entries);
        foreach (var prefab in popups)
        {
            var guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
            var entry = settings.CreateOrMoveEntry(guid, settings.DefaultGroup);
            entry.address = "UI/" + prefab.name;
            var type = prefab.GetComponent<BasePopup>().GetType();
            entries.RemoveAll(e => e != null && e.TypeName == type.Name);
            entries.Add(new PopupEntry { TypeName = type.Name, Asset = new AssetReferenceGameObject(guid) });
        }
        catalog.Entries = entries.ToArray();
        EditorUtility.SetDirty(catalog);
        EditorUtility.SetDirty(settings);
    }

    static void EnsureHomeSettings()
    {
        var home = AssetDatabase.LoadAssetAtPath<HomeSettings>(HomeSettingsPath);
        if (home == null)
        {
            home = ScriptableObject.CreateInstance<HomeSettings>();
            AssetDatabase.CreateAsset(home, HomeSettingsPath);
        }
        if (home.Chapters != null && home.Chapters.Length > 0) return;

        Directory.CreateDirectory(ChapterDir);
        // Starting chapters (edit / add more: Create > Survivor > Chapter, then list them in HomeSettings > Chapters).
        home.Chapters = new[]
        {
            Chapter(1, new Color(0.26f, 0.45f, 0.57f), "enemy6_kingcrab_0", 1f, 1f, 1f, null),
            Chapter(2, new Color(0.53f, 0.31f, 0.5f), "enemy8_hammerhead_0", 1.6f, 1.3f, 1.15f,
                Schedule(2, (180f, "CaMapBua"), (360f, "VuaCua"), (600f, "TomTit"))),
            Chapter(3, new Color(0.18f, 0.23f, 0.35f), "enemy9_mantisshrimp_0", 2.4f, 1.6f, 1.3f,
                Schedule(3, (180f, "TomTit"), (360f, "CaMapBua"), (600f, "TomTit"))),
        };
        EditorUtility.SetDirty(home);
    }

    static ChapterData Chapter(int n, Color color, string preview, float hp, float damage, float spawn, BossSchedule bosses)
    {
        var path = $"{ChapterDir}/Chapter{n}.asset";
        var c = AssetDatabase.LoadAssetAtPath<ChapterData>(path);
        if (c != null) return c;
        c = ScriptableObject.CreateInstance<ChapterData>();
        c.NameKey = $"chapter.{n}.name";
        c.CardColor = color;
        c.Preview = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/{preview}.png");
        c.EnemyHpScale = hp;
        c.DamageTakenScale = damage;
        c.SpawnRateScale = spawn;
        c.Bosses = bosses;
        c.PatrolRates = PatrolRatesFor(n);
        AssetDatabase.CreateAsset(c, path);
        return c;
    }

    static BossSchedule Schedule(int n, params (float time, string id)[] bosses)
    {
        var path = $"{ChapterDir}/Chapter{n}_Bosses.asset";
        var s = AssetDatabase.LoadAssetAtPath<BossSchedule>(path);
        if (s != null) return s;
        s = ScriptableObject.CreateInstance<BossSchedule>();
        s.Bosses.Clear();
        foreach (var (time, id) in bosses) s.Bosses.Add(new BossSchedule.Entry { Time = time, BossId = id });
        AssetDatabase.CreateAsset(s, path);
        return s;
    }

    // ---------------- Shop (Cửa hàng) ----------------

    const string ShopSettingsPath = "Assets/Resources/ShopSettings.asset";
    static readonly Color ShopInk = new Color(0.14f, 0.09f, 0.05f);

    // Menu: the Shop tab's "coming soon" page becomes the real shop (gem packs + patrol gold offers) on the existing
    // HomePopup prefab, with a red dot on the tab. Also creates ShopSettings.asset. Run again to rebuild the page.
    [MenuItem("Survivor/Add shop page to Home UI")]
    public static void AddShopToHome()
    {
        CreateUiSprites();
        AssetDatabase.Refresh(); // new ui_shop_* pictures
        EnsureShopSettings();
        const string path = PrefabDir + "/HomePopup.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var popup = root.GetComponent<HomePopup>();
            var group = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "AnimatedGroup");
            var shopPage = group != null ? group.Find("ShopPage") as RectTransform : null;
            if (popup == null || shopPage == null || group.Find("TabBar") == null)
                Debug.LogError(path + ": HomePopup / AnimatedGroup / ShopPage / TabBar not found (run \"Add tab bar to Home UI\" first).");
            else
            {
                AddShopPage(popup, group, shopPage);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log(path + ": shop page added.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
    }

    static void EnsureShopSettings()
    {
        if (File.Exists(ShopSettingsPath)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(ShopSettingsPath));
        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ShopSettings>(), ShopSettingsPath);
    }

    static void AddShopPage(HomePopup popup, RectTransform group, RectTransform page)
    {
        var wasActive = page.gameObject.activeSelf;
        for (var i = page.childCount - 1; i >= 0; i--) Object.DestroyImmediate(page.GetChild(i).gameObject);
        var old = page.GetComponent<ShopPage>();
        if (old != null) Object.DestroyImmediate(old);
        var shop = page.gameObject.AddComponent<ShopPage>();

        // Scroll area between the header (name, currencies) and the tab bar.
        var area = Img(page, "Scroll", square, new Color(0f, 0f, 0f, 0.25f));
        var a = area.rectTransform;
        a.anchorMin = Vector2.zero;
        a.anchorMax = Vector2.one;
        a.offsetMin = new Vector2(0, 175);
        a.offsetMax = new Vector2(0, -330);
        area.gameObject.AddComponent<RectMask2D>();
        var content = Rect(a, "Content");
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0, 2000);
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, 24, 60);
        layout.spacing = 26;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.viewport = a;
        scroll.content = content;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;
        scroll.decelerationRate = 0.12f;

        ShopBanner(content, "GemHeader", "shop.gems_title", "Ngọc");
        var gemGrid = ShopGrid(content, "GemGrid");
        ShopBanner(content, "GoldHeader", "shop.gold_title", "Vàng");
        var goldGrid = ShopGrid(content, "GoldGrid");

        var gemCard = ShopCard(page, "GemCardTemplate", new Color(0.41f, 0.52f, 0.83f), new Color(0.27f, 0.33f, 0.66f), true);
        var goldCard = ShopCard(page, "GoldCardTemplate", new Color(0.98f, 0.68f, 0.21f), new Color(0.8f, 0.44f, 0.15f), false);
        gemCard.gameObject.SetActive(false);
        goldCard.gameObject.SetActive(false);

        var message = CodeText(page, "Message", "", 42, Color.white);
        message.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 230), new Vector2(1000, 70));

        Wire(shop, "scroll", scroll);
        Wire(shop, "gemGrid", gemGrid);
        Wire(shop, "goldGrid", goldGrid);
        Wire(shop, "gemTemplate", gemCard);
        Wire(shop, "goldTemplate", goldCard);
        Wire(shop, "message", message);
        WireArray(shop, "gemIcons", Enumerable.Range(1, 6).Select(n => (Object)Icon("ui_shop_gems_" + n)).ToArray());
        WireArray(shop, "goldIcons", Enumerable.Range(1, 3).Select(n => (Object)Icon("ui_shop_gold_" + n)).ToArray());

        // Red dot on the Shop tab (free gold ready).
        var tab = group.Find("TabBar/ShopTab");
        if (tab != null)
        {
            var oldDot = tab.Find("RedDot");
            if (oldDot != null) Object.DestroyImmediate(oldDot.gameObject);
            var dot = RedDot(tab, 40);
            dot.SetActive(false);
            Wire(popup, "shopDot", dot);
        }
        else Debug.LogWarning("HomePopup: TabBar/ShopTab not found, no red dot on the shop tab.");
        page.gameObject.SetActive(wasActive);
    }

    // Section title: a yellow ribbon with folded ends.
    static void ShopBanner(RectTransform content, string name, string key, string text)
    {
        var banner = Rect(content, name);
        banner.sizeDelta = new Vector2(1000, 120);
        banner.gameObject.AddComponent<LayoutElement>().preferredHeight = 120;
        foreach (var side in new[] { -1f, 1f })
        {
            var tail = Img(banner, side < 0 ? "TailLeft" : "TailRight", square, new Color(0.93f, 0.65f, 0.13f));
            tail.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(side * 410, -16), new Vector2(190, 78));
            tail.raycastTarget = false;
            Highlight(tail.gameObject, 4).enabled = true;
            tail.GetComponent<Outline>().effectColor = ShopInk;
        }
        var bar = Img(banner, "Bar", square, new Color(1f, 0.83f, 0.2f));
        bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(720, 98));
        bar.raycastTarget = false;
        Highlight(bar.gameObject, 5).enabled = true;
        bar.GetComponent<Outline>().effectColor = ShopInk;
        var shine = Img(bar.transform, "Shine", square, new Color(1f, 1f, 1f, 0.3f));
        shine.rectTransform.StretchTop(-12, 20);
        shine.rectTransform.sizeDelta = new Vector2(-24, 14);
        shine.raycastTarget = false;
        var label = Label(bar.transform, "Title", key, text, 62, new Color(0.38f, 0.23f, 0.09f));
        label.rectTransform.Stretch();
        label.fontStyle = FontStyles.Bold;
    }

    static RectTransform ShopGrid(RectTransform content, string name)
    {
        var grid = Rect(content, name);
        grid.sizeDelta = new Vector2(1008, 420);
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(320, 430);
        g.spacing = new Vector2(24, 28);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;
        g.childAlignment = TextAnchor.UpperCenter;
        return grid;
    }

    // Card template: body color (Background), darker top strip with the amount, first-buy badge (gem packs only),
    // picture, name, price row (gem icon + price) and red dot (gold offers).
    static ShopCardView ShopCard(RectTransform page, string name, Color body, Color strip, bool gemPack)
    {
        var card = Img(page, name, square, body);
        card.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320, 430));
        Highlight(card.gameObject, 6).enabled = true;
        card.GetComponent<Outline>().effectColor = ShopInk;
        var view = card.gameObject.AddComponent<ShopCardView>();
        view.Background = card;

        var light = Img(card.transform, "Light", square, new Color(1f, 1f, 1f, 0.18f));
        light.rectTransform.anchorMin = new Vector2(0f, 0f);
        light.rectTransform.anchorMax = new Vector2(1f, 1f);
        light.rectTransform.offsetMin = new Vector2(14, 14);
        light.rectTransform.offsetMax = new Vector2(-14, -96);
        light.raycastTarget = false;

        var top = Img(card.transform, "Top", square, strip);
        top.rectTransform.StretchTop(-42, 84);
        top.raycastTarget = false;
        view.Amount = CodeText(top.transform, "Amount", "80", 58, Color.white);
        view.Amount.rectTransform.Stretch();
        view.Amount.fontStyle = FontStyles.Bold;

        view.Icon = Img(card.transform, "Icon", Icon(gemPack ? "ui_shop_gems_1" : "ui_shop_gold_1"), Color.white);
        view.Icon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(230, 230));
        view.Icon.preserveAspect = true;
        view.Icon.raycastTarget = false;

        if (gemPack)
        {
            var badge = Img(card.transform, "Badge", square, new Color(0.87f, 0.42f, 0.16f));
            badge.rectTransform.Place(new Vector2(0f, 1f), new Vector2(-12, -96), new Vector2(232, 88));
            badge.rectTransform.pivot = new Vector2(0f, 1f);
            badge.rectTransform.localRotation = Quaternion.Euler(0, 0, 3f);
            badge.raycastTarget = false;
            Highlight(badge.gameObject, 3).enabled = true;
            badge.GetComponent<Outline>().effectColor = ShopInk;
            var title = Label(badge.transform, "Title", "shop.first_x2", "Giá trị mua x2", 26, Color.white);
            title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(220, 36));
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true;
            title.fontSizeMin = 16;
            title.fontSizeMax = 26;
            view.BadgeBonus = CodeText(badge.transform, "Bonus", "+80", 30, Color.white);
            view.BadgeBonus.rectTransform.Place(new Vector2(0f, 0f), new Vector2(84, 24), new Vector2(150, 40));
            view.BadgeBonus.alignment = TextAlignmentOptions.Right;
            view.BadgeBonus.fontStyle = FontStyles.Bold;
            var gem = Img(badge.transform, "Gem", Icon("ui_gem"), Color.white);
            gem.rectTransform.Place(new Vector2(0f, 0f), new Vector2(182, 24), new Vector2(38, 38));
            gem.preserveAspect = true;
            gem.raycastTarget = false;
            view.Badge = badge.gameObject;
        }

        view.Name = CodeText(card.transform, "Name", gemPack ? "Một ít ngọc" : "2 giờ Tuần Tra kiếm Vàng", 32, Color.white);
        view.Name.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, gemPack ? 112 : 118), new Vector2(296, gemPack ? 44 : 76));
        view.Name.textWrappingMode = TextWrappingModes.Normal;
        view.Name.enableAutoSizing = true;
        view.Name.fontSizeMin = 20;
        view.Name.fontSizeMax = 32;
        view.Name.fontStyle = FontStyles.Bold;

        var row = Rect(card.transform, "PriceRow");
        row.Place(new Vector2(0.5f, 0f), new Vector2(0, 48), new Vector2(296, 64));
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 8;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        view.PriceIcon = Img(row, "Gem", Icon("ui_gem"), Color.white);
        view.PriceIcon.preserveAspect = true;
        view.PriceIcon.raycastTarget = false;
        var iconSize = view.PriceIcon.gameObject.AddComponent<LayoutElement>();
        iconSize.preferredWidth = iconSize.minWidth = 52;
        iconSize.preferredHeight = 52;
        view.PriceIcon.gameObject.SetActive(!gemPack);
        view.Price = CodeText(row, "Price", gemPack ? "0.99 $" : "90", 50, Color.white);
        view.Price.fontStyle = FontStyles.Bold;

        if (!gemPack)
        {
            var dot = RedDot(card.transform, 54);
            dot.SetActive(false);
            view.Dot = dot;
        }
        view.Button = card.gameObject.AddComponent<TapButton>();
        return view;
    }
}
