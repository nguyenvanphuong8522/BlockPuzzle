using System.Linq;
using Survivor;
using UnityEditor;
using UnityEngine;

// Menu: gives chapters 3-5 their map walls (ChapterData > Bản đồ) and creates chapters 4 and 5 (copies of chapter 3,
// same bosses / timeline / rewards for now) when they are missing, adding them to HomeSettings.Chapters.
// Safe to run twice: an existing chapter 4 / 5 keeps everything but its map shape.
public static class ChapterMapSetup
{
    const string Dir = "Assets/Resources/Chapters";

    [MenuItem("Survivor/Setup Chapter Maps (3-5)")]
    public static void Run()
    {
        var chapter3 = AssetDatabase.LoadAssetAtPath<ChapterData>($"{Dir}/Chapter3.asset");
        if (chapter3 == null)
        {
            Debug.LogError($"{Dir}/Chapter3.asset not found.");
            return;
        }
        SetMap(chapter3, MapLimit.Rectangle, 36f, 48f);

        var chapter4 = GetOrCopy(chapter3, 4, new Color(0.12f, 0.23f, 0.19f, 1f));
        SetMap(chapter4, MapLimit.LeftRight, 16f, 48f);   // narrow corridor, endless up and down

        var chapter5 = GetOrCopy(chapter3, 5, new Color(0.33f, 0.26f, 0.14f, 1f));
        SetMap(chapter5, MapLimit.TopBottom, 30f, 24f);   // low band, endless left and right

        var home = AssetDatabase.LoadAssetAtPath<HomeSettings>("Assets/Resources/HomeSettings.asset");
        if (home != null)
        {
            var list = home.Chapters.ToList();
            foreach (var c in new[] { chapter4, chapter5 })
                if (!list.Contains(c)) list.Add(c);
            if (list.Count != home.Chapters.Length)
            {
                home.Chapters = list.ToArray();
                EditorUtility.SetDirty(home);
            }
        }
        else Debug.LogError("Assets/Resources/HomeSettings.asset not found: add chapters 4 and 5 to its list by hand.");

        AssetDatabase.SaveAssets();
        Debug.Log("Chapter maps: 3 = Rectangle 36x48, 4 = Left Right 16 wide, 5 = Top Bottom 24 high.");
    }

    static ChapterData GetOrCopy(ChapterData source, int number, Color card)
    {
        var path = $"{Dir}/Chapter{number}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<ChapterData>(path);
        if (existing != null) return existing;
        AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), path);
        var copy = AssetDatabase.LoadAssetAtPath<ChapterData>(path);
        copy.NameKey = $"chapter.{number}.name";
        copy.CardColor = card;
        EditorUtility.SetDirty(copy);
        return copy;
    }

    static void SetMap(ChapterData chapter, MapLimit limit, float width, float height)
    {
        Undo.RecordObject(chapter, "Chapter map");
        chapter.Map.Limit = limit;
        chapter.Map.Width = width;
        chapter.Map.Height = height;
        chapter.Map.Center = Vector2.zero;
        EditorUtility.SetDirty(chapter);
    }
}
