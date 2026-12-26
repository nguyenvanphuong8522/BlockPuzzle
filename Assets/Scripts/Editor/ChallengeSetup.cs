using System.IO;
using System.Linq;
using Survivor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static UiPrefabBuilder;

// Menu "Survivor/Add challenge page to Home UI" (ChallengeSetup): Home > Thử thách (Boss Rush).
//   - creates Resources/Challenges: ChallengeSettings + three Boss Rush challenges, each with its own run chapter
//     (scenery copied from chapter N) and boss order, when missing (existing assets are kept)
//   - on the HomePopup prefab: the ChallengePage (a scrolling list of cards) and the challenge tab, made from the
//     locked tab and moved right of Chương
// Safe to run again: the page is rebuilt, the tab is kept.
public static class ChallengeSetup
{
    const string HomePath = "Assets/Prefabs/UI/HomePopup.prefab";
    const string Dir = "Assets/Resources/Challenges";
    const string SettingsPath = Dir + "/ChallengeSettings.asset";
    const string HomeSettingsPath = "Assets/Resources/HomeSettings.asset";
    const string SpriteDir = "Assets/Art/Sprites";
    const string UiDir = "Assets/Art/UI";

    static readonly Color Gold = new Color(1f, 0.85f, 0.3f);

    [MenuItem("Survivor/Add challenge page to Home UI")]
    public static void Run()
    {
        CreateUiSprites();
        var settings = EnsureAssets();
        var root = PrefabUtility.LoadPrefabContents(HomePath);
        try
        {
            var popup = root.GetComponent<HomePopup>();
            var group = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "AnimatedGroup");
            if (popup == null || group == null || group.Find("TabBar") == null)
            {
                Debug.LogError(HomePath + ": HomePopup / AnimatedGroup / TabBar not found (run \"Add tab bar to Home UI\" first).");
                return;
            }
            var page = group.Find("ChallengePage") as RectTransform;
            if (page == null)
            {
                page = Rect(group, "ChallengePage");
                page.Stretch();
                page.SetSiblingIndex(group.Find("TabBar").GetSiblingIndex());
            }
            BuildPage(page);
            if (!SetupTab(group.Find("TabBar").GetComponent<HomeTabBar>(), page.gameObject)) return;
            page.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, HomePath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Challenges: {settings.Challenges.Length} Boss Rush, Home > Thử thách page built.");
    }

    // ---------------- Assets ----------------

    static ChallengeSettings EnsureAssets()
    {
        Directory.CreateDirectory(Dir);
        var list = new[]
        {
            Challenge(1, -1, new Color(0.43f, 0.22f, 0.19f), "enemy6_kingcrab_0", 1.2f, 1.1f, 2,
                "VuaCua", "CaMapBua", "TomTit"),
            Challenge(2, 1, new Color(0.29f, 0.21f, 0.39f), "enemy13_flytrapqueen_0", 1.9f, 1.4f, 2,
                "CayAnThitChua", "NamChuaDoc", "VuaCua", "CaMapBua"),
            Challenge(3, 2, new Color(0.16f, 0.18f, 0.32f), "enemy14_mushroomking_0", 2.8f, 1.8f, 3,
                "TomTit", "CaMapBua", "CayAnThitChua", "NamChuaDoc", "VuaCua"),
        };
        var settings = AssetDatabase.LoadAssetAtPath<ChallengeSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<ChallengeSettings>();
            settings.Challenges = list;
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        else
        {
            var all = settings.Challenges.Where(c => c != null).ToList();
            foreach (var c in list)
                if (!all.Contains(c)) all.Add(c);
            settings.Challenges = all.ToArray();
            EditorUtility.SetDirty(settings);
        }
        return settings;
    }

    // Boss Rush n: bosses `gap` seconds of play time apart (the clock stops during fights), the run won when the last
    // one is beaten (Survive Seconds = its time). unlockAfter = chapter index to clear first (-1 = open).
    static ChallengeData Challenge(int n, int unlockAfter, Color color, string preview, float hp, float damage,
        int startLevelUps, params string[] bosses)
    {
        var path = $"{Dir}/BossRush{n}.asset";
        var c = AssetDatabase.LoadAssetAtPath<ChallengeData>(path);
        if (c != null) return c;

        const float first = 20f, gap = 25f;
        var schedule = ScriptableObject.CreateInstance<BossSchedule>();
        schedule.Bosses.Clear();
        for (var i = 0; i < bosses.Length; i++)
            schedule.Bosses.Add(new BossSchedule.Entry { Time = first + gap * i, BossId = bosses[i] });
        AssetDatabase.CreateAsset(schedule, $"{Dir}/BossRush{n}_Bosses.asset");

        var run = ScriptableObject.CreateInstance<ChapterData>();
        var home = AssetDatabase.LoadAssetAtPath<HomeSettings>(HomeSettingsPath);
        var look = home != null && home.Chapters != null && home.Chapters.Length >= n ? home.Chapters[n - 1] : null;
        if (look != null) EditorUtility.CopySerialized(look, run); // scenery, map, enemy timeline of chapter n
        run.NameKey = $"challenge.rush{n}.name";
        run.Bosses = schedule;
        run.SurviveSeconds = first + gap * (bosses.Length - 1);
        run.EnemyHpScale = hp;
        run.DamageTakenScale = damage;
        run.SpawnRateScale = 1f;
        run.EnergyCost = 0;
        run.Milestones = new ChapterMilestone[0];
        run.RunRewards = new RunRewardTier[0];
        run.WinRewards = new RewardItem[0];
        run.PatrolRates = new RewardItem[0];
        AssetDatabase.CreateAsset(run, $"{Dir}/BossRush{n}_Run.asset");

        c = ScriptableObject.CreateInstance<ChallengeData>();
        c.NameKey = $"challenge.rush{n}.name";
        c.DescKey = "challenge.desc";
        c.Preview = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/{preview}.png");
        c.CardColor = color;
        c.Run = run;
        c.UnlockAfterChapter = unlockAfter;
        c.DailyAttempts = 3;
        c.StartLevelUps = 4 + 2 * n;
        c.PerBossRewards = new[] { new RewardItem(RewardKind.Gold, 30 + 20 * n) };
        c.ClearRewards = new[] { new RewardItem(RewardKind.Gold, 100 * n), new RewardItem(RewardKind.Gem, 5 * n) };
        c.FirstClearRewards = new[] { new RewardItem(RewardKind.Gem, 30 + 20 * n), new RewardItem(RewardKind.Equipment, n) };
        AssetDatabase.CreateAsset(c, path);
        return c;
    }

    // ---------------- Page ----------------

    static void BuildPage(RectTransform page)
    {
        for (var i = page.childCount - 1; i >= 0; i--) Object.DestroyImmediate(page.GetChild(i).gameObject);
        var old = page.GetComponent<ChallengePage>();
        if (old != null) Object.DestroyImmediate(old);
        var view = page.gameObject.AddComponent<ChallengePage>();

        var title = Label(page, "Title", "challenge.title", "BOSS RUSH", 76, Gold);
        title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -330), new Vector2(1000, 100));
        var sub = Label(page, "Subtitle", "challenge.subtitle", "Đánh bại các boss liên tiếp", 38, new Color(1f, 1f, 1f, 0.8f));
        sub.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -400), new Vector2(1000, 50));

        // Scroll area between the header and the tab bar.
        var area = Img(page, "Scroll", square, new Color(0f, 0f, 0f, 0.25f));
        var a = area.rectTransform;
        a.anchorMin = Vector2.zero;
        a.anchorMax = Vector2.one;
        a.offsetMin = new Vector2(0, 250);
        a.offsetMax = new Vector2(0, -440);
        area.gameObject.AddComponent<RectMask2D>();
        var content = Rect(a, "Content");
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0, 1200);
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, 24, 40);
        layout.spacing = 24;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = a;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;

        var card = BuildCard(content);
        var message = CodeText(page, "Message", "", 40, Gold);
        message.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 215), new Vector2(1000, 60));

        Wire(view, "list", content);
        Wire(view, "template", card);
        Wire(view, "message", message);
    }

    static ChallengeCardView BuildCard(RectTransform content)
    {
        var bg = Img(content, "CardTemplate", square, new Color(0.43f, 0.22f, 0.19f));
        bg.rectTransform.sizeDelta = new Vector2(980, 380);
        bg.raycastTarget = true;
        var card = bg.gameObject.AddComponent<ChallengeCardView>();
        card.Background = bg;

        var frame = Img(bg.transform, "PreviewFrame", circle, new Color(0f, 0f, 0f, 0.35f));
        frame.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(160, 30), new Vector2(250, 250));
        frame.raycastTarget = false;
        card.Preview = Img(frame.transform, "Preview", null, Color.white);
        card.Preview.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220, 220));
        card.Preview.preserveAspect = true;
        card.Preview.raycastTarget = false;

        card.Name = Left(CodeText(bg.transform, "Name", "Boss Rush I", 52, Gold));
        card.Name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(620, -50), new Vector2(620, 64));
        card.Name.textWrappingMode = TextWrappingModes.NoWrap; // long names shrink to one line
        card.Name.enableAutoSizing = true;
        card.Name.fontSizeMin = 28;
        card.Name.fontSizeMax = 52;
        card.Desc = Left(CodeText(bg.transform, "Desc", "3 boss liên tiếp", 34, Color.white));
        card.Desc.rectTransform.Place(new Vector2(0f, 1f), new Vector2(620, -105), new Vector2(620, 46));
        card.Info = Left(CodeText(bg.transform, "Info", "Kỷ lục: --", 32, new Color(1f, 1f, 1f, 0.8f)));
        card.Info.rectTransform.Place(new Vector2(0f, 1f), new Vector2(620, -175), new Vector2(620, 90));

        var rewardLabel = Label(bg.transform, "RewardLabel", "challenge.rewards", "Thưởng", 30, Gold);
        rewardLabel.rectTransform.Place(new Vector2(0f, 0f), new Vector2(160, 60), new Vector2(250, 40));
        card.Rewards = HomeUiBuilderRewardList(bg.transform);

        // Play: label + energy cost.
        var play = Img(bg.transform, "PlayButton", square, new Color(1f, 0.72f, 0.15f));
        play.rectTransform.Place(new Vector2(1f, 0f), new Vector2(-150, 80), new Vector2(250, 120));
        card.PlayBackground = play;
        card.PlayButton = play.gameObject.AddComponent<TapButton>();
        var playLabel = Label(play.transform, "Label", "home.play", "BẮT ĐẦU", 40, new Color(0.17f, 0.09f, 0.02f));
        playLabel.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -38), new Vector2(240, 56));
        var energyIcon = Img(play.transform, "EnergyIcon", Icon("ui_energy"), Color.white);
        energyIcon.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(-30, 30), new Vector2(40, 40));
        energyIcon.preserveAspect = true;
        energyIcon.raycastTarget = false;
        card.PlayCost = CodeText(play.transform, "Cost", "5", 36, new Color(0.17f, 0.09f, 0.02f));
        card.PlayCost.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(25, 30), new Vector2(80, 44));

        // Lock cover (blocks the Play button).
        var lockCover = Img(bg.transform, "Lock", square, new Color(0f, 0f, 0f, 0.62f));
        lockCover.rectTransform.Stretch();
        lockCover.raycastTarget = true;
        var lockIcon = Img(lockCover.transform, "Icon", Icon("ui_lock"), Color.white);
        lockIcon.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 50), new Vector2(110, 110));
        lockIcon.preserveAspect = true;
        lockIcon.raycastTarget = false;
        card.Lock = lockCover.gameObject;
        card.LockText = CodeText(lockCover.transform, "Text", "Vượt qua chương 1 để mở", 38, Color.white);
        card.LockText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(900, 60));
        EditorUtility.SetDirty(card);
        return card;
    }

    static RewardListView HomeUiBuilderRewardList(Transform card)
    {
        var view = HomeUiBuilder.RewardList(card, Vector2.zero, new Vector2(460, 100), 110, 56, 28);
        var rt = (RectTransform)view.transform;
        rt.Place(new Vector2(0f, 0f), new Vector2(560, 70), new Vector2(460, 100));
        Wire(view, "equipmentIcon", Icon("ui_equip_weapon"));
        return view;
    }

    // ---------------- Tab ----------------

    // The locked tab (or the challenge tab of an earlier run) becomes Thử thách, right of the Chapter tab.
    static bool SetupTab(HomeTabBar tabBar, GameObject page)
    {
        var so = new SerializedObject(tabBar);
        var list = so.FindProperty("tabs");
        int chapter = -1, target = -1;
        for (var i = 0; i < list.arraySize; i++)
        {
            var button = list.GetArrayElementAtIndex(i).FindPropertyRelative("Button").objectReferenceValue as TapButton;
            if (button == null) continue;
            if (button.name == "ChapterTab") chapter = i;
            if (button.name == "ChallengeTab") target = i;
        }
        if (target < 0)
            for (var i = 0; i < list.arraySize && target < 0; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("Locked").boolValue) target = i;
            }
        if (chapter < 0 || target < 0)
        {
            Debug.LogError("HomeTabBar: no ChapterTab or no locked tab left for the challenge tab.");
            return false;
        }

        var el = list.GetArrayElementAtIndex(target);
        var tab = (TapButton)el.FindPropertyRelative("Button").objectReferenceValue;
        tab.name = "ChallengeTab";
        var icon = (RectTransform)el.FindPropertyRelative("Icon").objectReferenceValue;
        var image = icon.GetComponent<Image>();
        image.sprite = Icon("ui_tab_challenge");
        image.color = Color.white;
        icon.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(100, 100));
        var label = el.FindPropertyRelative("Label").objectReferenceValue as TextMeshProUGUI;
        if (label == null)
        {
            label = Label(tab.transform, "Label", "tab.challenge", "Thử thách", 34, Color.white);
            label.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 24), new Vector2(260, 44));
            label.alpha = 0f;
        }
        el.FindPropertyRelative("Label").objectReferenceValue = label;
        el.FindPropertyRelative("Page").objectReferenceValue = page;
        el.FindPropertyRelative("Locked").boolValue = false;

        // Right of Chương: the tabs are laid out in array order.
        var dest = chapter + 1;
        if (target != dest)
        {
            list.MoveArrayElement(target, dest);
            tab.transform.SetSiblingIndex(((TapButton)list.GetArrayElementAtIndex(chapter).FindPropertyRelative("Button")
                .objectReferenceValue).transform.GetSiblingIndex() + 1);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    // ---------------- Helpers ----------------

    static TextMeshProUGUI Left(TextMeshProUGUI t)
    {
        t.alignment = TextAlignmentOptions.Left;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    static TextMeshProUGUI Label(Transform parent, string name, string key, string text, float size, Color color)
    {
        var t = Txt(parent, name, text, size, color);
        t.gameObject.AddComponent<LocalizedText>().Key = key;
        return t;
    }

    static TextMeshProUGUI CodeText(Transform parent, string name, string text, float size, Color color)
    {
        var t = Txt(parent, name, text, size, color);
        t.gameObject.AddComponent<LocalizedFont>();
        return t;
    }

    static Sprite Icon(string name)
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
}

