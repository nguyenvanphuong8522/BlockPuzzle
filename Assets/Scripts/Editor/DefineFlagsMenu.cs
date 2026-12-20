using System.Linq;
using UnityEditor;
using UnityEditor.Build;

// Menu "Survivor/Flags": tick a scripting define on / off for the mobile builds (Android + iOS together), instead of
// typing it in Player Settings > Scripting Define Symbols. A tick reflects Android. Every switch recompiles once.
// A new flag: one const + its two menu methods below (MenuItem needs one static method per entry).
public static class DefineFlagsMenu
{
    const string Root = "Survivor/Flags/";
    const string FirebaseAnalytics = "FIREBASE_ANALYTICS";   // Analytics/AnalyticsProviders.cs: FirebaseAnalyticsProvider
    const string FirebaseCrashlytics = "FIREBASE_CRASHLYTICS"; // needs the Crashlytics SDK (not installed yet)

    static readonly NamedBuildTarget[] Targets = { NamedBuildTarget.Android, NamedBuildTarget.iOS };

    [MenuItem(Root + FirebaseAnalytics)]
    static void ToggleFirebaseAnalytics() => Toggle(FirebaseAnalytics);

    [MenuItem(Root + FirebaseAnalytics, true)]
    static bool CheckFirebaseAnalytics() => Check(FirebaseAnalytics);

    [MenuItem(Root + FirebaseCrashlytics)]
    static void ToggleFirebaseCrashlytics() => Toggle(FirebaseCrashlytics);

    [MenuItem(Root + FirebaseCrashlytics, true)]
    static bool CheckFirebaseCrashlytics() => Check(FirebaseCrashlytics);

    static bool IsOn(NamedBuildTarget target, string flag)
    {
        PlayerSettings.GetScriptingDefineSymbols(target, out var defines);
        return defines.Contains(flag);
    }

    static void Toggle(string flag)
    {
        var on = !IsOn(NamedBuildTarget.Android, flag);
        foreach (var target in Targets)
        {
            PlayerSettings.GetScriptingDefineSymbols(target, out var defines);
            var list = defines.Where(d => d != flag).ToList();
            if (on) list.Add(flag);
            PlayerSettings.SetScriptingDefineSymbols(target, list.ToArray());
        }
        UnityEngine.Debug.Log($"[Flags] {flag} {(on ? "ON" : "OFF")} for Android + iOS (recompiling).");
    }

    // Validate function: also draws the tick.
    static bool Check(string flag)
    {
        Menu.SetChecked(Root + flag, IsOn(NamedBuildTarget.Android, flag));
        return !EditorApplication.isPlaying && !EditorApplication.isCompiling;
    }
}
