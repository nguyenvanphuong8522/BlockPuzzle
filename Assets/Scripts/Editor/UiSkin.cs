using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Menu "Survivor/Apply UI Skin": gives the flat squares (ui_square) of every UI prefab the game's look, keeping their
// layout and colors:
//   - solid boxes (buttons, cards, panels) -> ui_card, a glossy 9-slice with a dark outline, tinted by the Image color;
//   - see-through and very dark boxes, thin bars -> ui_round, a plain rounded 9-slice;
//   - full-width strips, screen dims, masks and Filled bars stay as they are.
// Home also gets its two page backgrounds. Safe to run again: what already has a skin is left alone.
public static class UiSkin
{
    const string UiDir = "Assets/Art/UI/";
    const string BackgroundDir = "Assets/Art/UIBackground/";
    const string PrefabDir = "Assets/Prefabs/UI";

    static readonly Vector2 Screen = new Vector2(1080f, 1920f);
    static readonly Color PanelColor = new Color(0.22f, 0.27f, 0.54f, 1f);
    static readonly Color BarColor = new Color(0.13f, 0.15f, 0.34f, 1f);

    [MenuItem("Survivor/Apply UI Skin")]
    public static void Run()
    {
        ImportPictures();
        var square = Load(UiDir + "ui_square.png");
        var card = Load(UiDir + "ui_card.png");
        var round = Load(UiDir + "ui_round.png");
        var changed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var count = 0;
                foreach (var image in root.GetComponentsInChildren<Image>(true))
                    if (!PrefabUtility.IsPartOfPrefabInstance(image) && Skin(image, square, card, round)) count++;
                if (root.name == "HomePopup") count += SkinHome(root);
                if (count == 0) continue;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                changed += count;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Survivor: UI skin applied to {changed} pictures.");
    }

    static bool Skin(Image image, Sprite square, Sprite card, Sprite round)
    {
        // Two boxes were made without a picture.
        var bare = image.sprite == null && (image.name == "FpsRow" || image.name == "Switch" || image.name == "Recipe");
        if (image.sprite != square && !bare) return false;
        if (image.type == Image.Type.Filled || image.color.a <= 0f || image.TryGetComponent<Mask>(out _)) return false;
        var size = SizeOf((RectTransform)image.transform);
        if (size.x >= 1060f) return false;
        if (image.name.StartsWith("Line") && size.y <= 12f) return false;

        var small = Mathf.Min(size.x, size.y);
        var c = image.color;
        var panel = (image.name == "Panel" || image.name == "Tooltip") && size.x > 300f && size.y > 300f;
        if (panel) image.color = c = PanelColor;
        var solid = panel || c.a > 0.94f && Mathf.Max(c.r, c.g, c.b) > 0.2f && small >= 40f;
        image.sprite = solid ? card : round;
        image.type = Image.Type.Sliced;
        var radius = Mathf.Clamp(small * 0.24f, 6f, solid ? 34f : 24f);
        // Border in units = border pixels / multiplier.
        image.pixelsPerUnitMultiplier = image.sprite.border.x / radius;
        return true;
    }

    static int SkinHome(GameObject root)
    {
        var count = 0;
        count += Background(root.transform.Find("Dim"), "ui_bg_page");
        count += Background(root.transform.Find("AnimatedGroup/ChapterPage/Background"), "ui_bg_chapter");
        foreach (var path in new[] { "AnimatedGroup/Top/bg", "AnimatedGroup/TabBar" })
            if (root.transform.Find(path) is { } bar && bar.TryGetComponent<Image>(out var image) && image.color != BarColor)
            {
                image.color = BarColor;
                count++;
            }
        foreach (var path in new[] { "AnimatedGroup/ChapterPage/PlayButton", "AnimatedGroup/SettingsButton" })
            if (root.transform.Find(path) is { } button && button.TryGetComponent<Image>(out var image) && image.type != Image.Type.Sliced)
            {
                image.type = Image.Type.Sliced;
                count++;
            }
        return count;
    }

    // Fills the page on any screen shape, cropping what sticks out.
    static int Background(Transform target, string picture)
    {
        if (target == null || !target.TryGetComponent<Image>(out var image)) return 0;
        var sprite = Load(BackgroundDir + picture + ".png");
        if (image.sprite == sprite) return 0;
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.color = Color.white;
        if (!target.TryGetComponent<AspectRatioFitter>(out var fitter)) fitter = target.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
        return 1;
    }

    // Size on the 1080 x 1920 reference screen (prefab contents have no canvas, so rects of stretched objects are 0).
    static Vector2 SizeOf(RectTransform rt)
    {
        if (!(rt.parent is RectTransform parent)) return rt.sizeDelta == Vector2.zero ? Screen : rt.sizeDelta;
        var span = rt.anchorMax - rt.anchorMin;
        return span == Vector2.zero ? rt.sizeDelta : Vector2.Scale(SizeOf(parent), span) + rt.sizeDelta;
    }

    static Sprite Load(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) throw new FileNotFoundException("UI picture missing: " + path);
        return sprite;
    }

    // 9-slice borders: left, bottom, right, top in pixels.
    static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
    {
        { "ui_card", new Vector4(36, 40, 36, 36) },
        { "UICommon_Button_Yellow", new Vector4(48, 60, 48, 70) },
        { "UICommon_Button_Gray2", new Vector4(38, 44, 38, 60) },
        { "UICommon_Button_Yellow3", new Vector4(38, 44, 38, 60) },
        { "UICommon_SideButton_BG2", new Vector4(42, 48, 42, 56) }
    };

    static void ImportPictures()
    {
        AssetDatabase.Refresh();
        foreach (var path in Directory.GetFiles(UiDir, "*.png").Concat(Directory.GetFiles(BackgroundDir, "*.png")).Select(p => p.Replace('\\', '/')))
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
            Borders.TryGetValue(Path.GetFileNameWithoutExtension(path), out var border);
            var wrong = importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single || importer.mipmapEnabled;
            if (!wrong && (border == Vector4.zero || importer.spriteBorder == border)) continue;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            if (border != Vector4.zero) importer.spriteBorder = border;
            importer.SaveAndReimport();
        }
    }
}
