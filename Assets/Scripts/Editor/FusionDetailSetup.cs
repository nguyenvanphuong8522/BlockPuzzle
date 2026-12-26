using Survivor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Menu "Survivor/Setup Fusion Detail": puts the fusion window (FusionDetailView) on LevelUpPopup.prefab, over the cards.
// Only that window is made (again); the cards and trays are not touched.
public static class FusionDetailSetup
{
    const string PrefabPath = "Assets/Prefabs/UI/LevelUpPopup.prefab";
    static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
    static readonly Color WindowColor = new Color(0.19f, 0.12f, 0.24f, 1f), HeaderColor = new Color(0.42f, 0.24f, 0.55f);
    static readonly Color Gold = new Color(1f, 0.86f, 0.35f);

    [MenuItem("Survivor/Setup Fusion Detail")]
    public static void Run()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        var popup = new SerializedObject(root.GetComponent<LevelUpPopup>());
        var hint = (TextMeshProUGUI)popup.FindProperty("hint").objectReferenceValue;
        var card = (UpgradeCardView)popup.FindProperty("cards").GetArrayElementAtIndex(0).objectReferenceValue;
        var round = card.GetComponent<Image>();
        var parent = hint.transform.parent;
        var old = parent.Find("FusionDetail");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var all = LevelUpCardSetup.Rect("FusionDetail", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        all.SetAsLastSibling();
        var layout = all.gameObject.AddComponent<LayoutElement>(); // in case the parent lays out its children
        layout.ignoreLayout = true;
        var view = all.gameObject.AddComponent<FusionDetailView>();
        var so = new SerializedObject(view);

        // Larger than the screen: the parent stays inside the safe area.
        var back = LevelUpCardSetup.Rect("Backdrop", all, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(800f, 800f));
        back.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);
        so.FindProperty("backdrop").objectReferenceValue = Button(back.gameObject, 1f);

        var window = Box("Window", all, round, Vector2.zero, new Vector2(860f, 1130f), WindowColor, 1f);
        window.raycastTarget = true; // taps on the window do not close it
        var w = window.rectTransform;
        so.FindProperty("window").objectReferenceValue = w;
        Box("Header", w, round, new Vector2(0f, 510f), new Vector2(860f, 110f), HeaderColor, 1f);
        so.FindProperty("title").objectReferenceValue = Text("Title", w, hint, new Vector2(0f, 510f), new Vector2(640f, 100f), 34f, 58f, Color.white);

        var tag = Box("Tag", w, round, new Vector2(-300f, 415f), new Vector2(210f, 58f), new Color(0.78f, 0.43f, 0.08f), 1f);
        so.FindProperty("tagText").objectReferenceValue = Text("Text", tag.rectTransform, hint, Vector2.zero, new Vector2(196f, 54f), 22f, 34f, Color.white);

        var picture = LevelUpCardSetup.ImageAt("Picture", w, new Vector2(0f, 285f), new Vector2(330f, 330f), null);
        so.FindProperty("picture").objectReferenceValue = picture;
        so.FindProperty("attack").objectReferenceValue = Text("Attack", w, hint, new Vector2(0f, 85f), new Vector2(780f, 66f), 34f, 50f, Gold);

        var panel = Box("DescriptionPanel", w, round, new Vector2(0f, -40f), new Vector2(790f, 160f), new Color(0f, 0f, 0f, 0.42f), 1.4f);
        var description = Text("Description", panel.rectTransform, hint, Vector2.zero, new Vector2(750f, 146f), 28f, 42f, Color.white);
        description.textWrappingMode = TextWrappingModes.Normal;
        description.lineSpacing = -22f; // the font has very tall lines
        so.FindProperty("description").objectReferenceValue = description;

        // Two ingredients side by side
        var pictures = Sized(so, "partPictures");
        var names = Sized(so, "partNames");
        var levels = Sized(so, "partLevels");
        var checks = Sized(so, "partChecks");
        var check = HomeUiBuilder.Icon("ui_check");
        for (var i = 0; i < 2; i++)
        {
            var x = i == 0 ? -205f : 205f;
            var box = Box("Part" + (i + 1), w, round, new Vector2(x, -285f), new Vector2(360f, 290f), new Color(0f, 0f, 0f, 0.3f), 1.2f).rectTransform;
            Set(pictures, i, LevelUpCardSetup.ImageAt("Picture", box, new Vector2(0f, 48f), new Vector2(170f, 170f), null));
            Set(checks, i, LevelUpCardSetup.ImageAt("Check", box, new Vector2(72f, -8f), new Vector2(64f, 64f), check));
            Set(names, i, Text("Name", box, hint, new Vector2(0f, -66f), new Vector2(336f, 48f), 22f, 34f, Color.white));
            Set(levels, i, Text("Level", box, hint, new Vector2(0f, -112f), new Vector2(336f, 48f), 22f, 34f, Gold));
        }
        Text("Plus", w, hint, new Vector2(0f, -285f), new Vector2(60f, 120f), 60f, 60f, Color.white).text = "+";
        so.FindProperty("need").objectReferenceValue = Text("Need", w, hint, new Vector2(0f, -490f), new Vector2(790f, 84f), 26f, 40f, Color.white);

        var close = LevelUpCardSetup.ImageAt("CloseButton", w, new Vector2(400f, 535f), new Vector2(104f, 104f), HomeUiBuilder.Icon("ui_close"));
        so.FindProperty("closeButton").objectReferenceValue = Button(close.gameObject, 0.9f);
        so.FindProperty("closeHint").objectReferenceValue = Text("CloseHint", w, hint, new Vector2(0f, -620f), new Vector2(790f, 60f), 28f, 36f, new Color(1f, 1f, 1f, 0.8f));
        so.ApplyModifiedPropertiesWithoutUndo();
        all.gameObject.SetActive(false);

        popup.FindProperty("fusionDetail").objectReferenceValue = view;
        popup.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("Survivor: fusion detail window added to the level-up popup.");
    }

    static Image Box(string name, Transform parent, Image like, Vector2 pos, Vector2 size, Color color, float sharper)
    {
        var image = LevelUpCardSetup.Rect(name, parent, Middle, Middle, pos, size).gameObject.AddComponent<Image>();
        LevelUpCardSetup.Rounded(image, like, color, sharper);
        return image;
    }

    // A copy of the hint text keeps its font, material and LocalizedFont.
    static TextMeshProUGUI Text(string name, Transform parent, TextMeshProUGUI like, Vector2 pos, Vector2 size, float min, float max, Color color)
    {
        var text = Object.Instantiate(like, parent);
        text.name = name;
        foreach (var label in text.GetComponents<LocalizedText>()) Object.DestroyImmediate(label);
        var rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = Middle;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one;
        LevelUpCardSetup.FitText(text, min, max);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
        text.text = name;
        return text;
    }

    static TapButton Button(GameObject go, float pressScale)
    {
        go.GetComponent<Image>().raycastTarget = true;
        var button = go.AddComponent<TapButton>();
        var so = new SerializedObject(button);
        so.FindProperty("pressScale").floatValue = pressScale;
        so.ApplyModifiedPropertiesWithoutUndo();
        return button;
    }

    static SerializedProperty Sized(SerializedObject so, string name)
    {
        var list = so.FindProperty(name);
        list.arraySize = 2;
        return list;
    }

    static void Set(SerializedProperty list, int i, Object value) => list.GetArrayElementAtIndex(i).objectReferenceValue = value;
}
