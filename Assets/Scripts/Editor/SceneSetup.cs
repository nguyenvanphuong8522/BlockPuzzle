using Survivor;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.SceneManagement;

// Two scenes (see SceneFlow):
//   Assets/Scenes/Home.unity - start scene, the only one in Build Settings (Home screen, HomeLifetimeScope).
//   Assets/Scenes/Main.unity - the run, an Addressable ("Scenes/Main") loaded on Play through HomeSettings > Game Scene.
// Menu "Survivor/Setup Scenes" makes all that (safe to run again).
// "Survivor/Play From Home" (on by default): pressing Play in the Editor always starts from Home.unity, whatever
// scene is open, like the real game.
[InitializeOnLoad]
public static class SceneSetup
{
    const string HomePath = "Assets/Scenes/Home.unity";
    const string MainPath = "Assets/Scenes/Main.unity";
    const string MainAddress = "Scenes/Main";
    const string HomeSettingsPath = "Assets/Resources/HomeSettings.asset";
    const string PlayFromHomeKey = "Survivor.PlayFromHome";
    const string PlayFromHomeMenu = "Survivor/Play From Home";

    static SceneSetup() => EditorApplication.delayCall += ApplyPlayModeStartScene;

    static bool PlayFromHome
    {
        get => EditorPrefs.GetBool(PlayFromHomeKey, true);
        set => EditorPrefs.SetBool(PlayFromHomeKey, value);
    }

    [MenuItem(PlayFromHomeMenu)]
    static void TogglePlayFromHome()
    {
        PlayFromHome = !PlayFromHome;
        ApplyPlayModeStartScene();
    }

    [MenuItem(PlayFromHomeMenu, true)]
    static bool TogglePlayFromHomeValidate()
    {
        Menu.SetChecked(PlayFromHomeMenu, PlayFromHome);
        return true;
    }

    static void ApplyPlayModeStartScene()
    {
        EditorSceneManager.playModeStartScene = PlayFromHome ? AssetDatabase.LoadAssetAtPath<SceneAsset>(HomePath) : null;
    }

    [MenuItem("Survivor/Setup Scenes")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            Debug.LogError("Setup Scenes: leave Play mode first.");
            return;
        }
        CreateHomeScene();

        // Build Settings: Home only (the run scene comes through Addressables).
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(HomePath, true) };

        // Main.unity as an Addressable, referenced by HomeSettings > Game Scene.
        var settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
        var guid = AssetDatabase.AssetPathToGUID(MainPath);
        var entry = settings.CreateOrMoveEntry(guid, settings.DefaultGroup);
        entry.address = MainAddress;
        EditorUtility.SetDirty(settings);

        var home = AssetDatabase.LoadAssetAtPath<HomeSettings>(HomeSettingsPath);
        if (home != null)
        {
            home.GameScene = new AssetReference(guid);
            home.HomeScene = "Home";
            EditorUtility.SetDirty(home);
        }
        AssetDatabase.SaveAssets();
        ApplyPlayModeStartScene();
        Debug.Log("Scenes ready: Home.unity (start, Build Settings) -> Main.unity (Addressable \"" + MainAddress + "\").");
    }

    static void CreateHomeScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(HomePath) != null) return;
        // Made as an extra scene next to the open one, saved, then closed: the open scene is left untouched.
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

        var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cam.tag = "MainCamera";
        var camera = cam.GetComponent<Camera>();
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.04f, 0.1f, 0.18f);
        cam.transform.position = new Vector3(0f, 0f, -10f);

        var scope = new GameObject("HomeLifetimeScope", typeof(HomeLifetimeScope));
        SceneManager.MoveGameObjectToScene(cam, scene);
        SceneManager.MoveGameObjectToScene(scope, scene);

        EditorSceneManager.SaveScene(scene, HomePath);
        EditorSceneManager.CloseScene(scene, true);
    }
}
