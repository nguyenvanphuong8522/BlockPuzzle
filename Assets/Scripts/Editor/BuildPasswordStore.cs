using System;
using UnityEditor;

// Android keystore / key alias passwords, so Unity does not ask for them after every Editor restart (it never saves
// them in ProjectSettings). Kept in EditorPrefs (this machine's registry, NOT in the repo), keyed by the project's
// productGUID, and written back into PlayerSettings on every Editor start / script reload and before an Android build.
// CI or a machine without saved passwords can pass them as environment variables ANDROID_KEYSTORE_PASS /
// ANDROID_KEYALIAS_PASS. Edited in menu "Survivor/Android Signing" (AndroidSigningWindow). Taken from God Slayer.
[InitializeOnLoad]
public static class BuildPasswordStore
{
    const string KeystoreEnv = "ANDROID_KEYSTORE_PASS";
    const string KeyaliasEnv = "ANDROID_KEYALIAS_PASS";

    static string KeyPrefix => "PalRush.BuildTool." + PlayerSettings.productGUID + ".";
    static string KeystorePassKey => KeyPrefix + "KeystorePass";
    static string KeyaliasPassKey => KeyPrefix + "KeyaliasPass";

    static BuildPasswordStore()
    {
        EditorApplication.delayCall += ApplySaved;
    }

    public static bool HasSaved => EditorPrefs.HasKey(KeystorePassKey) || EditorPrefs.HasKey(KeyaliasPassKey);
    public static string SavedKeystorePass => EditorPrefs.GetString(KeystorePassKey, string.Empty);
    public static string SavedKeyaliasPass => EditorPrefs.GetString(KeyaliasPassKey, string.Empty);

    public static void Save(string keystorePass, string keyaliasPass)
    {
        EditorPrefs.SetString(KeystorePassKey, keystorePass ?? string.Empty);
        EditorPrefs.SetString(KeyaliasPassKey, keyaliasPass ?? string.Empty);
        ApplySaved();
    }

    public static void Clear()
    {
        EditorPrefs.DeleteKey(KeystorePassKey);
        EditorPrefs.DeleteKey(KeyaliasPassKey);
    }

    // Environment variables win (CI), else the saved passwords; nothing saved = PlayerSettings left as they are.
    public static void ApplySaved()
    {
        var keystore = Environment.GetEnvironmentVariable(KeystoreEnv);
        var keyalias = Environment.GetEnvironmentVariable(KeyaliasEnv);
        if (string.IsNullOrEmpty(keystore) && HasSaved) keystore = SavedKeystorePass;
        if (string.IsNullOrEmpty(keyalias) && HasSaved) keyalias = SavedKeyaliasPass;
        if (!string.IsNullOrEmpty(keystore)) PlayerSettings.Android.keystorePass = keystore;
        if (!string.IsNullOrEmpty(keyalias)) PlayerSettings.Android.keyaliasPass = keyalias;
    }

    // Null when an Android build can be signed, else why not.
    public static string MissingReason()
    {
        if (!PlayerSettings.Android.useCustomKeystore) return null;
        if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
            return "No keystore / key alias password. Enter them in Survivor > Android Signing and press Save.";
        return null;
    }
}
