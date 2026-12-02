using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build.AnalyzeRules;
using UnityEngine;

// Runs the Addressables Analyze rules that find duplicated assets and writes the result to
// Logs/AddressablesDupeReport.txt (also usable from batch mode: -executeMethod AddressablesDupeReport.Run).
public static class AddressablesDupeReport
{
    [MenuItem("Survivor/Addressables/Duplicate Report")]
    public static void Run()
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        var sb = new StringBuilder();
        AnalyzeRule[] rules = { new CheckBundleDupeDependencies(), new CheckResourcesDupeDependencies(), new CheckSceneDupeDependencies() };
        foreach (var rule in rules)
        {
            var results = rule.RefreshAnalysis(settings);
            sb.AppendLine($"### {rule.ruleName} ({results.Count})");
            foreach (var r in results) sb.AppendLine(r.resultName);
            sb.AppendLine();
        }
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/AddressablesDupeReport.txt", sb.ToString());
        Debug.Log("Addressables duplicate report: Logs/AddressablesDupeReport.txt\n" + sb);
    }

    const string SharedGroup = "Shared Assets";

    // Moves every asset that two bundles both pull in (sprite atlas + sprites, TMP font / shader, UI art) into one
    // "Shared Assets" group, so the popup bundle and the Main scene bundle load it from there instead of each keeping
    // its own copy. Run it again after adding art (batch mode: -executeMethod AddressablesDupeReport.FixBundleDuplicates).
    [MenuItem("Survivor/Addressables/Fix Duplicates (Shared group)")]
    public static void FixBundleDuplicates()
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        // Start over each time: what is shared changes when art moves (e.g. the UI pictures left the atlas).
        var old = settings.FindGroup(SharedGroup);
        if (old != null)
            foreach (var entry in new System.Collections.Generic.List<UnityEditor.AddressableAssets.Settings.AddressableAssetEntry>(old.entries))
                settings.RemoveAssetEntry(entry.guid);
        var rule = new CheckBundleDupeDependencies();
        var before = rule.RefreshAnalysis(settings).Count;
        rule.FixIssues(settings); // puts them in a "Duplicate Asset Isolation" group
        var isolation = settings.FindGroup(g => g != null && g.Name.StartsWith("Duplicate Asset Isolation"));
        var shared = settings.FindGroup(SharedGroup);
        if (isolation != null)
        {
            if (shared == null) isolation.Name = SharedGroup;
            else
            {
                foreach (var entry in new System.Collections.Generic.List<UnityEditor.AddressableAssets.Settings.AddressableAssetEntry>(isolation.entries))
                    settings.MoveEntry(entry, shared);
                settings.RemoveGroup(isolation);
            }
        }
        shared = settings.FindGroup(SharedGroup);
        var after = new CheckBundleDupeDependencies().RefreshAnalysis(settings);
        var left = after.Count == 1 && after[0].resultName.Contains("No issues") ? 0 : after.Count;
        AssetDatabase.SaveAssets();
        Debug.Log($"Addressables: {before} duplicated bundle dependencies before, {left} after. " +
                  $"'{SharedGroup}' holds {(shared != null ? shared.entries.Count : 0)} assets.");
    }
}
