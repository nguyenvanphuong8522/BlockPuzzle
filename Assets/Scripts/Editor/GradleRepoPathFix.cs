using System.IO;
using UnityEditor.Android;
using UnityEngine;

// The Firebase Android Resolver (EDM4U) writes its local Maven repo into settings.gradle as
// "file:///<project path>/Assets/GeneratedLocalRepo/...". The project path has a space ("Unity Documents"), and
// Gradle 9 then fails with "Cannot convert URI ... to a file". EDM4U rewrites that block of settingsTemplate.gradle
// on every resolve, so the fix is made here, on the generated Gradle project: spaces in that URI become %20.
public class GradleRepoPathFix : IPostGenerateGradleAndroidProject
{
    const string Marker = "def unityProjectPath";
    const string Before = ".replace(\"\\\\\", \"/\")";
    const string After = ".replace(\"\\\\\", \"/\").replace(\" \", \"%20\")";

    public int callbackOrder => 1000;

    public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
    {
        var settings = Path.Combine(Path.GetDirectoryName(unityLibraryPath) ?? unityLibraryPath, "settings.gradle");
        if (!File.Exists(settings)) return;
        var lines = File.ReadAllLines(settings);
        var changed = false;
        for (var i = 0; i < lines.Length; i++)
        {
            if (!lines[i].Contains(Marker) || lines[i].Contains("%20") || !lines[i].Contains(Before)) continue;
            lines[i] = lines[i].Replace(Before, After);
            changed = true;
        }
        if (!changed) return;
        File.WriteAllLines(settings, lines);
        Debug.Log("[Build] settings.gradle: spaces in the local Maven repo path encoded as %20.");
    }
}
