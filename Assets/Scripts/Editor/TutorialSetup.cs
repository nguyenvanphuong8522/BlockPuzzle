using Survivor;
using TMPro;
using UnityEditor;
using UnityEngine;

// Menu "Survivor/Tutorial/...": creates Resources/TutorialSettings.asset (the default tutorials, hand and text box
// pictures, the UI font) and resets the saved tutorial progress for testing.
public static class TutorialSetup
{
    const string AssetPath = "Assets/Resources/TutorialSettings.asset";
    const string UiDir = "Assets/Art/UI";

    [MenuItem("Survivor/Tutorial/Setup")]
    public static void Run()
    {
        var settings = AssetDatabase.LoadAssetAtPath<TutorialSettings>(AssetPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<TutorialSettings>();
            settings.Sequences = TutorialSettings.DefaultSequences();
            AssetDatabase.CreateAsset(settings, AssetPath);
        }
        else if (settings.Sequences == null || settings.Sequences.Length == 0)
        {
            settings.Sequences = TutorialSettings.DefaultSequences();
        }

        if (settings.HandSprite == null) settings.HandSprite = Sprite("ui_tutorial_hand", 0);
        if (settings.PanelSprite == null) settings.PanelSprite = Sprite("ui_tutorial_panel", 40);
        if (settings.Font == null)
        {
            // The font the Home screen uses (its text switches with the language through LocalizedFont).
            var home = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/HomePopup.prefab");
            var text = home != null ? home.GetComponentInChildren<TextMeshProUGUI>(true) : null;
            settings.Font = text != null ? text.font : TMP_Settings.defaultFontAsset;
        }
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Tutorial] {AssetPath}: {settings.Sequences.Length} sequences.");
    }

    [MenuItem("Survivor/Tutorial/Reset progress (show all again)")]
    public static void ResetProgress()
    {
        SaveService.Shared.Data.Tutorial.Done.Clear();
        SaveService.Shared.Commit();
        Debug.Log("[Tutorial] Every tutorial will show again.");
    }

    static Sprite Sprite(string name, int border)
    {
        var path = $"{UiDir}/{name}.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            var b = new Vector4(border, border, border, border);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                importer.spriteBorder != b)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.spriteBorder = b;
                importer.SaveAndReimport();
            }
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogWarning($"{path} not found: run Tools/AssetGen (ArtGen UiTutorial) first.");
        return sprite;
    }
}
