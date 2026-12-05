using System.IO;
using Survivor;
using UnityEditor;
using UnityEngine;

// The player save is encrypted on disk: these menus read it, show where it is, or remove it (Editor only).
public static class SaveMenu
{
    [MenuItem("Survivor/Save/Log Save JSON")]
    static void LogJson()
    {
        var data = Application.isPlaying ? SaveService.Shared.Data : SaveService.CreateLocalStore().Load();
        Debug.Log(data == null ? "[Save] No save on this machine." : "[Save] " + data.ToJson());
    }

    [MenuItem("Survivor/Save/Open Save Folder")]
    static void OpenFolder()
    {
        if (SaveService.CreateLocalStore() is FileSaveStore file && Directory.Exists(file.Folder))
            EditorUtility.RevealInFinder(file.FilePath);
        else Debug.Log("[Save] No save folder yet: " + Application.persistentDataPath);
    }

    [MenuItem("Survivor/Save/Delete Save (this machine)")]
    static void Delete()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[Save] Leave Play mode first.");
            return;
        }
        if (!EditorUtility.DisplayDialog("Delete save",
                "Delete the player save on this machine (gems, gold, chapters, talents...)? This cannot be undone.\n" +
                "The next Play starts as a new player.", "Delete", "Cancel")) return;
        SaveService.CreateLocalStore().Delete();
        Debug.Log("[Save] Deleted.");
    }
}
