using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The red "something new" dot is one prefab (Assets/Prefabs/UI/Common/RedDot.prefab), nested wherever it is used:
// edit the prefab once to restyle every dot. Instances only differ in position and scale (never size or colour, or
// edits to the prefab stop reaching them). Builders place it with Add(); "Replace" turns old loose dots into instances.
public static class RedDotPrefab
{
    public const string Path = "Assets/Prefabs/UI/Common/RedDot.prefab";
    const string CircleSprite = "Assets/Art/UI/ui_circle.png";
    const string UiPrefabDir = "Assets/Prefabs/UI";
    const string DotName = "RedDot";
    public const float BaseSize = 40f; // size of the prefab; instances scale from it

    // Loads the prefab, creating it the first time (white ring around a red dot).
    public static GameObject Load()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
        if (prefab != null) return prefab;

        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
        var circle = AssetDatabase.LoadAssetAtPath<Sprite>(CircleSprite);
        var root = new GameObject(DotName, typeof(RectTransform), typeof(Image));
        var ring = root.GetComponent<Image>();
        ring.sprite = circle;
        ring.color = Color.white;
        ring.raycastTarget = false;
        ((RectTransform)root.transform).sizeDelta = new Vector2(BaseSize, BaseSize);

        var inner = new GameObject("Dot", typeof(RectTransform), typeof(Image));
        inner.transform.SetParent(root.transform, false);
        var dot = inner.GetComponent<Image>();
        dot.sprite = circle;
        dot.color = new Color(0.92f, 0.16f, 0.18f);
        dot.raycastTarget = false;
        var rt = (RectTransform)inner.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(BaseSize * 0.8f, BaseSize * 0.8f);

        prefab = PrefabUtility.SaveAsPrefabAsset(root, Path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // An instance at the top right corner of parent, drawn size pixels wide (by scale), inset toward the centre.
    public static GameObject Add(Transform parent, float size, float inset)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Load(), parent);
        go.name = DotName;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-inset, -inset);
        rt.localScale = Vector3.one * (size / BaseSize);
        return go;
    }

    [MenuItem("Survivor/UI/Replace Red Dots With Prefab")]
    public static void ReplaceAll()
    {
        var prefab = Load();
        int total = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { UiPrefabDir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (path == Path) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            int count = ReplaceIn(root, prefab);
            if (count > 0)
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log($"[RedDot] {path}: {count} dot(s) replaced.");
                total += count;
            }
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log($"[RedDot] {total} dot(s) replaced in all.");
    }

    static int ReplaceIn(GameObject root, GameObject prefab)
    {
        var old = new List<RectTransform>();
        foreach (var t in root.GetComponentsInChildren<RectTransform>(true))
            if ((t.name == DotName || t.name == "GearDot") && !PrefabUtility.IsPartOfPrefabInstance(t)) old.Add(t);
        if (old.Count == 0) return 0;

        var map = new Dictionary<Object, Object>();
        foreach (var o in old)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, o.parent);
            go.name = o.name; // keeps lookups like tab.Find("GearDot") working
            var rt = (RectTransform)go.transform;
            rt.SetSiblingIndex(o.GetSiblingIndex());
            rt.anchorMin = o.anchorMin;
            rt.anchorMax = o.anchorMax;
            rt.pivot = o.pivot;
            rt.anchoredPosition = o.anchoredPosition;
            // Old dots were sized directly; keep their drawn size with a scale.
            var size = Mathf.Max(o.rect.width, o.rect.height);
            rt.localScale = o.localScale * (size > 0f ? size / BaseSize : 1f);
            go.SetActive(o.gameObject.activeSelf);

            map[o.gameObject] = go;
            map[o] = rt;
            var img = o.GetComponent<Image>();
            if (img != null) map[img] = go.GetComponent<Image>();
        }

        // Point every script field that holds an old dot (GameObject, RectTransform or its Image) at the new instance.
        // Only MonoBehaviours: Transform / GameObject internals (m_Children, m_Father...) must never be rewritten.
        foreach (var c in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (c == null || c is Graphic) continue;
            var so = new SerializedObject(c);
            var it = so.GetIterator();
            bool changed = false;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                if (it.name == "m_Script" || it.name == "m_GameObject") continue;
                if (map.TryGetValue(it.objectReferenceValue, out var repl))
                {
                    it.objectReferenceValue = repl;
                    changed = true;
                }
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }

        foreach (var o in old) Object.DestroyImmediate(o.gameObject);
        return old.Count;
    }
}
