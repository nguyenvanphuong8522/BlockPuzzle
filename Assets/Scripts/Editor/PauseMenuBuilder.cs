using System.Collections.Generic;
using System.Linq;
using Survivor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Menu "Survivor/Build Pause Menu": lays out PausePopup.prefab. The menu (counters, the two boards of what was picked,
// the buttons) is made again each time, so moves made by hand in "Menu" are lost; the options panel ("Panel": sliders)
// is kept and only gets its title, size and back arrow.
public static class PauseMenuBuilder
{
    const string Path = "Assets/Prefabs/UI/PausePopup.prefab";
    static readonly Color CompanionColor = new Color(0.16f, 0.32f, 0.54f); // same as the level-up trays
    static readonly Color ItemColor = new Color(0.61f, 0.37f, 0.11f);
    static readonly Color SideColor = new Color(0.4f, 0.42f, 0.53f);
    static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);

    static Sprite card, round, star;

    [MenuItem("Survivor/Build Pause Menu")]
    public static void Build()
    {
        UiPrefabBuilder.CreateUiSprites();
        card = HomeUiBuilder.Icon("ui_card");
        round = HomeUiBuilder.Icon("ui_round");
        star = HomeUiBuilder.Icon("ui_star");
        var root = PrefabUtility.LoadPrefabContents(Path);
        try
        {
            var popup = root.GetComponent<PausePopup>();
            var group = (RectTransform)root.transform.Find("AnimatedGroup");
            root.transform.Find("Dim").GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
            var old = group.Find("Menu");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var menu = UiPrefabBuilder.Rect(group, "Menu");
            menu.Stretch();
            UiPrefabBuilder.Wire(popup, "menu", menu.gameObject);

            UiPrefabBuilder.Wire(popup, "hpText", Counter(menu, "Hp", "ui_talent_hp", "100/100", -340f));
            UiPrefabBuilder.Wire(popup, "killsText", Counter(menu, "Kills", "ui_skull", "0", 0f));
            UiPrefabBuilder.Wire(popup, "timeText", Counter(menu, "Time", "ui_clock", "00:00", 340f));
            UiPrefabBuilder.Wire(popup, "companionBoard",
                Board(menu, "CompanionBoard", "pause.companions", "Đệ tử", -262f, CompanionColor, CompanionSystem.MaxSlots));
            UiPrefabBuilder.Wire(popup, "itemBoard", Board(menu, "ItemBoard", "pause.items", "Đồ", 262f, ItemColor, 6));

            // Buttons at the bottom of the screen, where the thumb is.
            var go = UiPrefabBuilder.Img(menu, "ContinueButton", card, new Color(0.87f, 0.61f, 0.16f));
            Slice(go, 34f);
            go.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0f, 330f), new Vector2(430f, 140f));
            HomeUiBuilder.Label(go.transform, "Label", "pause.resume", "Tiếp tục", 58f).rectTransform.Stretch();
            var rows = new List<Object> { UiPrefabBuilder.Highlight(go.gameObject, 5f) };
            UiPrefabBuilder.Wire(popup, "continueButton", go.gameObject.AddComponent<TapButton>());
            UiPrefabBuilder.Wire(popup, "soundButton", Side(menu, "SoundButton", "ui_sound", 1f, 150f, rows));
            UiPrefabBuilder.Wire(popup, "quitButton", Side(menu, "HomeButton", "ui_home", 0f, 150f, rows));
            UiPrefabBuilder.Wire(popup, "dpsButton", Side(menu, "DpsButton", "ui_chart", 0f, 330f, rows));
            UiPrefabBuilder.WireArray(popup, "menuRows", rows.ToArray());

            Options(popup, (RectTransform)group.Find("Panel"));
            PrefabUtility.SaveAsPrefabAsset(root, Path);
            Debug.Log(Path + ": pause menu built.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static TextMeshProUGUI Counter(Transform parent, string name, string icon, string text, float x)
    {
        var back = UiPrefabBuilder.Img(parent, name, round, new Color(0f, 0f, 0f, 0.6f));
        Slice(back, 30f);
        back.raycastTarget = false;
        back.rectTransform.Place(Middle, new Vector2(x, 590f), new Vector2(290f, 72f));
        Picture(back.transform, "Icon", HomeUiBuilder.Icon(icon), new Vector2(-108f, 0f), 78f);
        var label = HomeUiBuilder.CodeText(back.transform, "Value", text, 40f);
        label.rectTransform.Place(Middle, new Vector2(34f, 0f), new Vector2(200f, 60f));
        label.enableAutoSizing = true;
        label.fontSizeMin = 24f;
        label.fontSizeMax = 40f;
        return label;
    }

    // Name bar + 2 columns x 3 rows of slots: picture and stars (yellow = levels it has).
    static OwnedTrayView Board(Transform parent, string name, string key, string text, float x, Color color, int count)
    {
        const float width = 484f, header = 84f, cellWidth = 222f, cellHeight = 232f, gap = 12f;
        var lines = (count + 1) / 2;
        var height = header + lines * (cellHeight + gap) + gap;
        var board = UiPrefabBuilder.Img(parent, name, round, new Color(0.15f, 0.17f, 0.28f, 0.97f));
        Slice(board, 30f);
        board.raycastTarget = false;
        board.rectTransform.Place(Middle, new Vector2(x, 500f - height * 0.5f), new Vector2(width, height));
        var bar = UiPrefabBuilder.Img(board.transform, "Header", round, color);
        Slice(bar, 30f);
        bar.raycastTarget = false;
        bar.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, -header * 0.5f), new Vector2(width, header));
        HomeUiBuilder.Label(bar.transform, "Label", key, text, 46f).rectTransform.Stretch();

        var view = board.gameObject.AddComponent<OwnedTrayView>();
        var so = new SerializedObject(view);
        var slots = so.FindProperty("slots");
        slots.arraySize = count;
        for (var i = 0; i < count; i++)
        {
            var at = new Vector2((i % 2 - 0.5f) * (cellWidth + gap), -header - gap - cellHeight * 0.5f - i / 2 * (cellHeight + gap));
            var cell = UiPrefabBuilder.Img(board.transform, "Slot" + (i + 1), round, Color.white);
            Slice(cell, 22f);
            cell.raycastTarget = false;
            cell.rectTransform.Place(new Vector2(0.5f, 1f), at, new Vector2(cellWidth, cellHeight));
            var icon = Picture(cell.transform, "Icon", null, new Vector2(0f, 22f), 160f);
            var strip = UiPrefabBuilder.Img(cell.transform, "Stars", round, new Color(0f, 0f, 0f, 0.6f));
            Slice(strip, 18f);
            strip.raycastTarget = false;
            strip.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0f, 27f), new Vector2(cellWidth - 12f, 42f));
            var slot = slots.GetArrayElementAtIndex(i);
            slot.FindPropertyRelative("Cell").objectReferenceValue = cell;
            slot.FindPropertyRelative("Icon").objectReferenceValue = icon;
            slot.FindPropertyRelative("LevelRoot").objectReferenceValue = strip.gameObject;
            var stars = slot.FindPropertyRelative("Stars");
            stars.arraySize = 5;
            for (var s = 0; s < 5; s++)
                stars.GetArrayElementAtIndex(s).objectReferenceValue =
                    Picture(strip.transform, "Star" + (s + 1), star, new Vector2((s - 2) * 38f, 0f), 34f);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }

    // Icon button on the left (0) or right (1) edge, `y` above the bottom of the screen.
    static TapButton Side(Transform parent, string name, string icon, float side, float y, List<Object> rows)
    {
        var back = UiPrefabBuilder.Img(parent, name, card, SideColor);
        Slice(back, 30f);
        back.rectTransform.Place(new Vector2(side, 0f), new Vector2(side > 0.5f ? -120f : 120f, y), new Vector2(190f, 140f));
        Picture(back.transform, "Icon", HomeUiBuilder.Icon(icon), new Vector2(0f, 5f), 100f);
        rows.Add(UiPrefabBuilder.Highlight(back.gameObject, 5f));
        return back.gameObject.AddComponent<TapButton>();
    }

    // Volumes and companion visibility, opened by the sound button.
    static void Options(PausePopup popup, RectTransform panel)
    {
        foreach (var name in new[] { "ResumeButton", "RestartButton", "DpsButton", "QuitButton", "BackButton" })
        {
            var button = panel.Find(name);
            if (button != null) Object.DestroyImmediate(button.gameObject);
        }
        panel.sizeDelta = new Vector2(900f, 780f);
        var title = (RectTransform)panel.Find("Title");
        title.anchoredPosition = new Vector2(0f, 300f);
        var text = title.GetComponent<LocalizedText>();
        if (text == null) text = title.gameObject.AddComponent<LocalizedText>();
        text.Key = "settings.title";
        title.GetComponent<TextMeshProUGUI>().text = "CÀI ĐẶT";
        var y = 165f;
        var rows = new List<Object>();
        foreach (var name in new[] { "MusicRow", "SfxRow", "CompanionRow" })
        {
            var row = (RectTransform)panel.Find(name);
            if (row == null) continue;
            row.anchoredPosition = new Vector2(0f, y);
            rows.Add(row.GetComponent<Outline>());
            y -= 125f;
        }

        // Round back arrow in the bottom left corner.
        var back = UiPrefabBuilder.Img(panel, "BackButton", UiPrefabBuilder.circle, new Color(0.23f, 0.43f, 0.68f));
        back.rectTransform.Place(Vector2.zero, new Vector2(100f, 105f), new Vector2(116f, 116f));
        var arrow = Picture(back.transform, "Icon", HomeUiBuilder.Icon("ui_arrow"), Vector2.zero, 70f);
        arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f); // the picture points right
        rows.Add(UiPrefabBuilder.Highlight(back.gameObject, 4f));
        UiPrefabBuilder.Wire(popup, "backButton", back.gameObject.AddComponent<TapButton>());
        UiPrefabBuilder.Wire(popup, "options", panel.gameObject);
        UiPrefabBuilder.WireArray(popup, "rows", rows.Where(r => r != null).ToArray());
        panel.SetAsLastSibling();
        panel.gameObject.SetActive(false);
    }

    static Image Picture(Transform parent, string name, Sprite sprite, Vector2 at, float size)
    {
        var image = UiPrefabBuilder.Img(parent, name, sprite, Color.white);
        image.rectTransform.Place(Middle, at, new Vector2(size, size));
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    static void Slice(Image image, float radius)
    {
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = image.sprite.border.x / radius;
    }
}
