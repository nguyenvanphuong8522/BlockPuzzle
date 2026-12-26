using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// Builds the UI font asset (Chakra Petch Bold, cut corners like the UI, full Vietnamese) and moves every prefab, scene and outline material
// from LiberationSans SDF to it. Safe to run again: the font asset is rebuilt and references are already swapped.
public static class UiFontSwap
{
    const string SourceFont = "Assets/Art/Fonts/ChakraPetch-Bold.ttf";
    const string FontAssetPath = "Assets/Art/Fonts/UiFont SDF.asset";
    const string OldFontPath = "Assets/TextMesh Pro/Fonts & Materials/LiberationSans SDF.asset";
    const string LocCsv = "Assets/Resources/Localization/Localization.csv";

    [MenuItem("Survivor/Fonts/Rebuild UI Font")]
    public static void Run()
    {
        var ttf = AssetDatabase.LoadAssetAtPath<Font>(SourceFont);
        if (ttf == null) { Debug.LogError("Missing " + SourceFont); return; }

        var font = CreateFontAsset(ttf);
        var oldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OldFontPath);

        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(oldFont, out string oldGuid, out long _);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(oldFont.material, out string _, out long oldMatId);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(oldFont.atlasTexture, out string _, out long oldTexId);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(font, out string newGuid, out long _);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(font.material, out string _, out long newMatId);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(font.atlasTexture, out string _, out long newTexId);

        // Text swap in YAML: the font asset (fileID 11400000), its default material and its atlas (outline presets).
        var pairs = new[]
        {
            ("{fileID: 11400000, guid: " + oldGuid, "{fileID: 11400000, guid: " + newGuid),
            ("{fileID: " + oldMatId + ", guid: " + oldGuid, "{fileID: " + newMatId + ", guid: " + newGuid),
            ("{fileID: " + oldTexId + ", guid: " + oldGuid, "{fileID: " + newTexId + ", guid: " + newGuid),
        };
        int changed = 0;
        var files = Directory.GetFiles("Assets", "*.*", SearchOption.AllDirectories)
            .Where(p => p.EndsWith(".prefab") || p.EndsWith(".unity") || p.EndsWith(".mat") || p.EndsWith(".asset"))
            .Where(p => !p.Replace('\\', '/').StartsWith("Assets/TextMesh Pro/"));
        foreach (var path in files)
        {
            string text = File.ReadAllText(path), updated = text;
            foreach (var (from, to) in pairs) updated = updated.Replace(from, to);
            if (updated == text) continue;
            File.WriteAllText(path, updated);
            changed++;
        }
        AssetDatabase.Refresh();

        // Outline presets keep their colours but need the new atlas size and padding.
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Art/Fonts" }))
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (mat == null || mat == font.material || mat.GetTexture(ShaderUtilities.ID_MainTex) != font.atlasTexture) continue;
            mat.SetFloat(ShaderUtilities.ID_TextureWidth, font.atlasWidth);
            mat.SetFloat(ShaderUtilities.ID_TextureHeight, font.atlasHeight);
            mat.SetFloat(ShaderUtilities.ID_GradientScale, font.atlasPadding + 1);
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[UiFontSwap] {FontAssetPath}: {font.characterTable.Count} characters, {changed} files switched.");
    }

    static TMP_FontAsset CreateFontAsset(Font ttf)
    {
        var font = TMP_FontAsset.CreateFontAsset(ttf, 72, 8, GlyphRenderMode.SDFAA, 2048, 2048,
            AtlasPopulationMode.Dynamic, false);
        font.name = Path.GetFileNameWithoutExtension(FontAssetPath);

        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (existing != null)
        {
            // Keep the GUID and sub-asset ids so references stay valid: rebuild in place, taking the source font file
            // and face metrics from the freshly made asset (the .ttf may have changed).
            var src = new SerializedObject(existing);
            src.FindProperty("m_SourceFontFile").objectReferenceValue = ttf;
            src.FindProperty("m_SourceFontFileGUID").stringValue = AssetDatabase.AssetPathToGUID(SourceFont);
            src.ApplyModifiedPropertiesWithoutUndo();
            existing.faceInfo = font.faceInfo;
            existing.name = font.name;
            existing.material.name = font.name + " Material";
            existing.atlasTexture.name = font.name + " Atlas";
            Object.DestroyImmediate(font.material);
            Object.DestroyImmediate(font.atlasTexture);
            Object.DestroyImmediate(font);
            font = existing;
            font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            font.ClearFontAssetData(true);
        }
        else
        {
            AssetDatabase.CreateAsset(font, FontAssetPath);
            font.atlasTextures[0].name = font.name + " Atlas";
            font.material.name = font.name + " Material";
            AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
            AssetDatabase.AddObjectToAsset(font.material, font);
        }

        // Bake ASCII, the whole Vietnamese alphabet and every character of the localization table. The asset is then
        // made Static: TMP wipes the data of a Dynamic asset when it is saved.
        var chars = new StringBuilder();
        for (char c = ' '; c <= '~'; c++) chars.Append(c);
        chars.Append(VietnameseLetters());
        chars.Append("–—‘’“”…•×÷°%+-");
        if (File.Exists(LocCsv)) chars.Append(File.ReadAllText(LocCsv));
        var unique = new string(chars.ToString().Where(c => !char.IsControl(c)).Distinct().ToArray());
        font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
        font.TryAddCharacters(unique, out string missing);
        if (!string.IsNullOrEmpty(missing))
            Debug.Log("[UiFontSwap] Not in the UI font (TMP falls back): " + new string(missing.Distinct().ToArray()));
        font.atlasPopulationMode = AtlasPopulationMode.Static;
        var so = new SerializedObject(font);
        so.FindProperty("m_ClearDynamicDataOnBuild").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(font.atlasTexture);
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
        return font;
    }

    // Every precomposed Vietnamese letter, lower and upper case.
    static string VietnameseLetters()
    {
        const string bases = "aăâeêioôơuưy";
        const string marks = "̣̀́̃̉"; // grave, acute, tilde, hook above, dot below
        var sb = new StringBuilder("đĐ");
        foreach (char b in bases)
        {
            sb.Append(b).Append(char.ToUpperInvariant(b));
            foreach (char m in marks)
            {
                string s = (b.ToString() + m).Normalize(NormalizationForm.FormC);
                sb.Append(s).Append(s.ToUpperInvariant());
            }
        }
        return sb.ToString();
    }
}
