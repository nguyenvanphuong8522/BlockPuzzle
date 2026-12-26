using System.Collections.Generic;
using Survivor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Menu "Survivor/Setup Level-Up Card Stars": adds to every card of LevelUpPopup.prefab
//  - a row of 5 level stars under the picture,
//  - the fusion recipe strip at the bottom (picture + 5 stars) + (picture + 5 stars) = fusion picture,
// and makes the description fill the space between them. Cards that already have them are left alone,
// so after moving things around in the prefab it is safe to run again.
public static class LevelUpCardSetup
{
    const string PrefabPath = "Assets/Prefabs/UI/LevelUpPopup.prefab";
    const int StarCount = 5;

    [MenuItem("Survivor/Setup Level-Up Card Stars")]
    public static void Run()
    {
        var sprites = Resources.Load<SpriteCatalog>("SpriteCatalog");
        var star = sprites ? sprites.Star : null;
        var ring = sprites ? sprites.IconRing : null;
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        var done = 0;
        foreach (var card in root.GetComponentsInChildren<UpgradeCardView>(true))
            if (Setup(card, star, ring)) done++;
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log($"Level-up cards: added stars / recipe to {done} card(s).");
    }

    // ---------- Card layout: big text, "ATK/s" line ----------

    const string CardPath = "Assets/Prefabs/UI/Card2.prefab";
    static readonly Vector2 CardSize = new Vector2(340f, 740f);
    const float HeaderHeight = 76f;
    // The whole screen sits low so the thumb reaches the cards; two recipes still fit under them.
    const float TitleY = 545f, HintY = 450f, TrayY = 352f;
    const float RowY = -130f; // middle of the cards
    const float RowWidth = 1062f; // three cards side by side on the 1080 screen

    // Top to bottom: name in the header bar (NEW! tag on its right corner), picture, description on a dark backdrop,
    // "ATK/s", stars; the fusion recipes hang under the card.
    // Sets the sizes below on Card2.prefab and its copies in LevelUpPopup.prefab, and adds the "ATK/s" line if missing.
    // Running it again puts back these sizes (moves made by hand on these texts are lost).
    [MenuItem("Survivor/Apply Level-Up Card Layout")]
    public static void ApplyLayout()
    {
        var root = PrefabUtility.LoadPrefabContents(CardPath);
        var card = root.GetComponent<UpgradeCardView>();
        var so = new SerializedObject(card);
        var title = (TextMeshProUGUI)so.FindProperty("title").objectReferenceValue;
        var badge = (TextMeshProUGUI)so.FindProperty("badge").objectReferenceValue;
        var description = (TextMeshProUGUI)so.FindProperty("description").objectReferenceValue;
        var attackProp = so.FindProperty("attack");

        ((RectTransform)root.transform).sizeDelta = CardSize;
        // Header bar: same rounded corners as the card, the name inside.
        var stripe = (Image)so.FindProperty("stripe").objectReferenceValue;
        var bar = stripe.rectTransform;
        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = Vector2.one;
        bar.pivot = new Vector2(0.5f, 0.5f);
        bar.anchoredPosition = new Vector2(0f, -HeaderHeight * 0.5f);
        bar.sizeDelta = new Vector2(0f, HeaderHeight);
        stripe.pixelsPerUnitMultiplier = root.GetComponent<Image>().pixelsPerUnitMultiplier;
        Place(title.rectTransform, -HeaderHeight * 0.5f, new Vector2(316f, HeaderHeight));
        FitText(title, 25f, 38f);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.color = Color.white;

        // NEW! / FUSION! tag: sticks out of the top right corner, the card sets its width and color.
        var tagProp = so.FindProperty("badgeTag");
        var tag = (Image)tagProp.objectReferenceValue;
        if (tag == null)
        {
            tag = Object.Instantiate(stripe, root.transform);
            tag.name = "BadgeTag";
            tagProp.objectReferenceValue = tag;
        }
        tag.transform.SetAsLastSibling();
        var tagRect = tag.rectTransform;
        tagRect.anchorMin = tagRect.anchorMax = Vector2.one;
        tagRect.pivot = new Vector2(1f, 0.5f);
        tagRect.anchoredPosition = new Vector2(8f, 12f);
        tagRect.sizeDelta = new Vector2(136f, 50f);
        tagRect.localRotation = Quaternion.Euler(0f, 0f, -5f);
        var text = badge.rectTransform;
        text.SetParent(tagRect, false);
        text.anchorMin = Vector2.zero;
        text.anchorMax = Vector2.one;
        text.pivot = new Vector2(0.5f, 0.5f);
        text.offsetMin = text.offsetMax = Vector2.zero;
        badge.enableAutoSizing = false;
        badge.fontSize = 32f;
        badge.color = Color.white;
        badge.alignment = TextAlignmentOptions.Center;
        badge.textWrappingMode = TextWrappingModes.NoWrap;

        var outline = root.GetComponent<Outline>(); // the selected card is only bigger, no yellow border
        if (outline != null) Object.DestroyImmediate(outline);
        var ring = root.transform.Find("IconRing"); // no circle around the picture anymore
        if (ring != null) Object.DestroyImmediate(ring.gameObject);
        var icon = (RectTransform)root.transform.Find("Icon");
        icon.anchoredPosition = new Vector2(0f, -196f);
        icon.sizeDelta = new Vector2(187f, 187f);
        ((RectTransform)root.transform.Find("Stars")).anchoredPosition = new Vector2(0f, -CardSize.y + 38f);
        root.transform.Find("Stars").localScale = Vector3.one * 1.12f;

        var attack = (TextMeshProUGUI)attackProp.objectReferenceValue;
        if (attack == null)
        {
            // A copy of the title keeps its font, material and LocalizedFont.
            attack = Object.Instantiate(title, title.transform.parent);
            attack.name = "Attack";
            attack.transform.SetSiblingIndex(description.transform.GetSiblingIndex());
            attackProp.objectReferenceValue = attack;
        }
        Place(attack.rectTransform, -CardSize.y + 94f, new Vector2(324f, 56f));
        FitText(attack, 25f, 38f);
        attack.textWrappingMode = TextWrappingModes.NoWrap;
        attack.richText = true;
        attack.color = new Color(1f, 0.86f, 0.35f);
        attack.text = "ATK/s 270 > 350";

        var panelProp = so.FindProperty("descriptionPanel");
        var panel = (RectTransform)panelProp.objectReferenceValue;
        if (panel == null)
        {
            panel = Rect("DescriptionPanel", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            panel.gameObject.AddComponent<Image>();
            panel.SetSiblingIndex(description.transform.GetSiblingIndex());
            panelProp.objectReferenceValue = panel;
        }
        Rounded(panel.GetComponent<Image>(), stripe, new Color(0f, 0f, 0f, 0.42f), 1.4f);
        panel.offsetMin = new Vector2(12f, 130f); // above the attack line
        panel.offsetMax = new Vector2(-12f, -314f);
        var d = description.rectTransform;
        d.SetParent(panel, false);
        d.anchorMin = Vector2.zero;
        d.anchorMax = Vector2.one;
        d.offsetMin = new Vector2(8f, 6f);
        d.offsetMax = new Vector2(-8f, -6f);
        FitText(description, 28f, 40f);
        description.lineSpacing = -22f; // the font has very tall lines

        var recipe = (RectTransform)root.transform.Find("Recipe");
        recipe.anchorMin = recipe.anchorMax = new Vector2(0.5f, 0f);
        recipe.pivot = new Vector2(0.5f, 1f);
        recipe.anchoredPosition = new Vector2(0f, -16f);
        recipe.sizeDelta = new Vector2(262f, 88f);
        recipe.localScale = Vector3.one * 1.24f;
        // Everything on one line: the small stars under the ingredients are hidden (scale 0 in the prefab).
        foreach (var name in new[] { "Part1", "Part2", "Plus", "Equals", "ResultRing" })
        {
            var part = (RectTransform)recipe.Find(name);
            part.anchoredPosition = new Vector2(part.anchoredPosition.x, 0f);
        }
        // The fusion itself: no circle around it, a little bigger than its ingredients.
        recipe.Find("ResultRing").GetComponent<Image>().enabled = false;
        var result = ((Image)so.FindProperty("recipeResult").objectReferenceValue).rectTransform;
        result.anchorMin = result.anchorMax = result.pivot = new Vector2(0.5f, 0.5f);
        result.anchoredPosition = Vector2.zero;
        result.sizeDelta = new Vector2(80f, 80f);
        // Green check in the corner of an ingredient you own at max level.
        var checkSprite = HomeUiBuilder.Icon("ui_check");
        var checks = so.FindProperty("recipeChecks");
        checks.arraySize = 2;
        for (var i = 0; i < 2; i++)
        {
            var part = recipe.Find("Part" + (i + 1));
            var old = part.Find("Check");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            checks.GetArrayElementAtIndex(i).objectReferenceValue =
                ImageAt("Check", part, new Vector2(14f, -19f), new Vector2(38f, 38f), checkSprite);
        }
        so.FindProperty("highlightScale").floatValue = 1.04f; // any bigger and the outer cards leave the screen
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(root, CardPath);
        PrefabUtility.UnloadPrefabContents(root);

        root = PrefabUtility.LoadPrefabContents(PrefabPath);
        foreach (var c in root.GetComponentsInChildren<UpgradeCardView>(true))
        {
            var rt = (RectTransform)c.transform;
            rt.sizeDelta = CardSize;
            var row = (RectTransform)rt.parent;
            if (row.GetComponent<HorizontalLayoutGroup>() == null) continue;
            row.sizeDelta = new Vector2(RowWidth, row.sizeDelta.y);
            row.anchoredPosition = new Vector2(row.anchoredPosition.x, RowY);
        }
        var popup = root.GetComponent<LevelUpPopup>();
        var popupSo = new SerializedObject(popup);
        ((TextMeshProUGUI)popupSo.FindProperty("title").objectReferenceValue).rectTransform.anchoredPosition = new Vector2(0f, TitleY);
        ((TextMeshProUGUI)popupSo.FindProperty("hint").objectReferenceValue).rectTransform.anchoredPosition = new Vector2(0f, HintY);
        AddTrays(popup);
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("Survivor: level-up card layout applied.");
    }

    // The two trays of what was picked so far (companions left, items right), made again each time.
    static void AddTrays(LevelUpPopup popup)
    {
        var so = new SerializedObject(popup);
        var hint = (TextMeshProUGUI)so.FindProperty("hint").objectReferenceValue;
        var cards = so.FindProperty("cards");
        var round = ((UpgradeCardView)cards.GetArrayElementAtIndex(0).objectReferenceValue).GetComponent<Image>();
        var sprites = Resources.Load<SpriteCatalog>("SpriteCatalog");
        var star = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/ui_star.png");
        if (star == null) star = sprites.Star;
        so.FindProperty("companionTray").objectReferenceValue =
            Tray("CompanionTray", hint, round, star, -264f, CompanionSystem.MaxSlots, new Color(0.19f, 0.37f, 0.61f));
        so.FindProperty("itemTray").objectReferenceValue =
            Tray("ItemTray", hint, round, star, 264f, 6, new Color(0.68f, 0.42f, 0.14f));
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static OwnedTrayView Tray(string name, TextMeshProUGUI hint, Image round, Sprite star, float x, int count, Color color)
    {
        const float width = 516f, height = 96f, cell = 78f, gap = 5f;
        var parent = hint.transform.parent;
        var old = parent.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var middle = new Vector2(0.5f, 0.5f);
        var tray = Rect(name, parent, middle, middle, new Vector2(x, TrayY), new Vector2(width, height));
        tray.SetSiblingIndex(hint.transform.GetSiblingIndex() + 1); // under the cards and their tags
        Rounded(tray.gameObject.AddComponent<Image>(), round, color, 1f);
        var view = tray.gameObject.AddComponent<OwnedTrayView>();
        var so = new SerializedObject(view);
        var slots = so.FindProperty("slots");
        slots.arraySize = count;
        for (var i = 0; i < count; i++)
        {
            var at = new Vector2((i - (count - 1) * 0.5f) * (cell + gap), 0f);
            var box = Rect("Slot" + (i + 1), tray, middle, middle, at, new Vector2(cell, cell));
            var back = box.gameObject.AddComponent<Image>();
            Rounded(back, round, Color.white, 1.5f);
            var icon = ImageAt("Icon", box, new Vector2(0f, 4f), new Vector2(66f, 66f), null);
            icon.preserveAspect = true;
            var level = Rect("Level", box, middle, middle, new Vector2(18f, -27f), new Vector2(42f, 26f));
            Rounded(level.gameObject.AddComponent<Image>(), round, new Color(0f, 0f, 0f, 0.72f), 3f);
            ImageAt("Star", level, new Vector2(-9f, 0f), new Vector2(20f, 20f), star).color = new Color(1f, 0.82f, 0.2f);
            var number = Object.Instantiate(hint, level); // keeps the font, material and LocalizedFont
            number.name = "Number";
            foreach (var label in number.GetComponents<LocalizedText>()) Object.DestroyImmediate(label);
            var rt = number.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = middle;
            rt.anchoredPosition = new Vector2(9f, 0f);
            rt.sizeDelta = new Vector2(22f, 30f);
            number.enableAutoSizing = false;
            number.fontSize = 24f;
            number.textWrappingMode = TextWrappingModes.NoWrap;
            number.alignment = TextAlignmentOptions.Center;
            number.text = "5";
            var slot = slots.GetArrayElementAtIndex(i);
            slot.FindPropertyRelative("Cell").objectReferenceValue = back;
            slot.FindPropertyRelative("Icon").objectReferenceValue = icon;
            slot.FindPropertyRelative("LevelRoot").objectReferenceValue = level.gameObject;
            slot.FindPropertyRelative("Level").objectReferenceValue = number;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }

    internal static void Rounded(Image image, Image like, Color color, float sharper)
    {
        image.sprite = like.sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = like.pixelsPerUnitMultiplier * sharper;
        image.color = color;
        image.raycastTarget = false;
    }

    // Centered, `y` below the card's top edge.
    static void Place(RectTransform rt, float y, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = size;
    }

    internal static void FitText(TextMeshProUGUI text, float min, float max)
    {
        text.enableAutoSizing = true;
        text.fontSizeMin = min;
        text.fontSizeMax = max;
        text.fontSize = max;
    }

    static bool Setup(UpgradeCardView card, Sprite star, Sprite ring)
    {
        var t = card.transform;
        if (t.Find("Stars") != null) return false;
        var so = new SerializedObject(card);
        var title = (TextMeshProUGUI)so.FindProperty("title").objectReferenceValue;
        var description = (TextMeshProUGUI)so.FindProperty("description").objectReferenceValue;

        // ---- Level stars under the picture ----
        var row = Rect("Stars", t, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -345f), new Vector2(200f, 34f));
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 3f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var starImages = new List<Image>();
        for (var i = 0; i < StarCount; i++)
            starImages.Add(ImageAt("Star" + (i + 1), row, Vector2.zero, new Vector2(34f, 34f), star));
        SetArray(so.FindProperty("stars"), starImages);

        // ---- Description: stretch between the stars and the bottom (the card moves its bottom edge) ----
        if (description != null)
        {
            var d = description.rectTransform;
            d.anchorMin = new Vector2(0f, 0f);
            d.anchorMax = new Vector2(1f, 1f);
            d.pivot = new Vector2(0.5f, 0.5f);
            d.offsetMax = new Vector2(-15f, -368f);
            d.offsetMin = new Vector2(15f, 10f);
            description.verticalAlignment = VerticalAlignmentOptions.Middle;
        }

        // ---- Fusion recipe strip at the bottom ----
        var recipe = Rect("Recipe", t, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(262f, 96f));
        recipe.pivot = new Vector2(0.5f, 0f);
        recipe.anchoredPosition = new Vector2(0f, 10f);
        var bg = recipe.gameObject.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.28f);
        bg.raycastTarget = false;

        var parts = new List<Image>();
        var smallStars = new List<Image>();
        float[] partX = { -92f, -2f };
        for (var p = 0; p < 2; p++)
        {
            parts.Add(ImageAt("Part" + (p + 1), recipe, new Vector2(partX[p], 14f), new Vector2(58f, 58f), null));
            for (var s = 0; s < StarCount; s++)
                smallStars.Add(ImageAt($"Part{p + 1}Star{s + 1}", recipe,
                    new Vector2(partX[p] + (s - 2) * 13f, -31f), new Vector2(13f, 13f), star));
        }
        Label("Plus", recipe, new Vector2(-47f, 8f), "+", title);
        Label("Equals", recipe, new Vector2(42f, 8f), "=", title);
        var glow = ImageAt("ResultRing", recipe, new Vector2(92f, 0f), new Vector2(84f, 84f), ring);
        glow.color = new Color(1f, 0.78f, 0.25f);
        var result = ImageAt("Result", recipe, new Vector2(92f, 0f), new Vector2(72f, 72f), null);

        so.FindProperty("recipeRoot").objectReferenceValue = recipe.gameObject;
        SetArray(so.FindProperty("recipeParts"), parts);
        SetArray(so.FindProperty("recipeStars"), smallStars);
        so.FindProperty("recipeResult").objectReferenceValue = result;
        so.ApplyModifiedPropertiesWithoutUndo();
        recipe.gameObject.SetActive(false);
        return true;
    }

    internal static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    internal static Image ImageAt(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sprite)
    {
        var rt = Rect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        var image = rt.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    static void Label(string name, Transform parent, Vector2 pos, string text, TextMeshProUGUI styleFrom)
    {
        var rt = Rect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(30f, 40f));
        var label = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (styleFrom != null)
        {
            label.font = styleFrom.font;
            label.fontSharedMaterial = styleFrom.fontSharedMaterial;
        }
        label.text = text;
        label.fontSize = 34f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;
    }

    static void SetArray<T>(SerializedProperty prop, List<T> items) where T : Object
    {
        prop.arraySize = items.Count;
        for (var i = 0; i < items.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }
}
