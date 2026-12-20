using UnityEditor;
using UnityEngine;

// Menu "Survivor/Android Signing": the Android keystore and its passwords in one place. The passwords are saved on this
// machine only (BuildPasswordStore, EditorPrefs) and filled into Player Settings at every Editor start.
public class AndroidSigningWindow : EditorWindow
{
    bool useCustomKeystore;
    string keystoreName;
    string keyaliasName;
    string keystorePass;
    string keyaliasPass;

    [MenuItem("Survivor/Android Signing")]
    static void Open()
    {
        var window = GetWindow<AndroidSigningWindow>("Android Signing");
        window.minSize = new Vector2(420f, 190f);
        window.Show();
    }

    void OnEnable() => Load();
    void OnFocus() => Load();

    void Load()
    {
        useCustomKeystore = PlayerSettings.Android.useCustomKeystore;
        keystoreName = PlayerSettings.Android.keystoreName;
        keyaliasName = PlayerSettings.Android.keyaliasName;
        keystorePass = BuildPasswordStore.HasSaved ? BuildPasswordStore.SavedKeystorePass : PlayerSettings.Android.keystorePass;
        keyaliasPass = BuildPasswordStore.HasSaved ? BuildPasswordStore.SavedKeyaliasPass : PlayerSettings.Android.keyaliasPass;
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Keystore", EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        useCustomKeystore = EditorGUILayout.Toggle("Use Custom Keystore", useCustomKeystore);
        using (new EditorGUI.DisabledScope(!useCustomKeystore))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                keystoreName = EditorGUILayout.TextField("Keystore", keystoreName);
                if (GUILayout.Button("...", GUILayout.Width(28f)))
                {
                    var path = EditorUtility.OpenFilePanel("Select Keystore", Application.dataPath + "/..", "keystore");
                    if (!string.IsNullOrEmpty(path)) keystoreName = path;
                }
            }
            keyaliasName = EditorGUILayout.TextField("Key Alias Name", keyaliasName);
        }
        if (EditorGUI.EndChangeCheck())
        {
            PlayerSettings.Android.useCustomKeystore = useCustomKeystore;
            PlayerSettings.Android.keystoreName = keystoreName;
            PlayerSettings.Android.keyaliasName = keyaliasName;
        }

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!useCustomKeystore))
        {
            keystorePass = EditorGUILayout.PasswordField("Keystore Password", keystorePass);
            keyaliasPass = EditorGUILayout.PasswordField("Key Alias Password", keyaliasPass);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(keyaliasName)))
                {
                    if (GUILayout.Button(new GUIContent("Alias → Password", "Use the key alias name as both passwords.")))
                    {
                        keystorePass = keyaliasName;
                        keyaliasPass = keyaliasName;
                        BuildPasswordStore.Save(keystorePass, keyaliasPass);
                        GUI.FocusControl(null);
                        ShowNotification(new GUIContent("Alias used as password"));
                    }
                }

                if (GUILayout.Button("Save Password"))
                {
                    BuildPasswordStore.Save(keystorePass, keyaliasPass);
                    ShowNotification(new GUIContent("Password saved"));
                }

                using (new EditorGUI.DisabledScope(!BuildPasswordStore.HasSaved))
                {
                    if (GUILayout.Button("Clear Saved"))
                    {
                        BuildPasswordStore.Clear();
                        ShowNotification(new GUIContent("Saved password cleared"));
                    }
                }
            }
        }

        EditorGUILayout.LabelField(BuildPasswordStore.HasSaved
            ? "Saved on this machine: filled in at every Editor start and before each Android build."
            : "No password saved yet.", EditorStyles.miniLabel);
    }
}
