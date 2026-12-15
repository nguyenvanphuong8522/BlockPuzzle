using System.Collections.Generic;
using System.IO;
using System.Linq;
using Survivor;
using UnityEditor;
using UnityEngine;

// Editor side of EditorPreview (the picture of a config asset, editor only):
//   - EditorPreviewUtil: GUID <-> object, and drawing a thumbnail (used by the Game Config window);
//   - EditorPreviewDrawer: the field in the Inspector / Game Config = an object field plus a thumbnail;
//   - menus "Survivor/Editor Previews/...": fill the pictures from the game's art.
public static class EditorPreviewUtil
{
    static readonly Dictionary<string, Object> cache = new Dictionary<string, Object>();

    public static Object Load(EditorPreview p)
    {
        if (!p.IsSet) return null;
        var key = p.Guid + ":" + p.FileId;
        if (cache.TryGetValue(key, out var hit) && hit != null) return hit;
        var path = AssetDatabase.GUIDToAssetPath(p.Guid);
        Object found = null;
        if (!string.IsNullOrEmpty(path))
        {
            if (p.FileId == 0) found = AssetDatabase.LoadMainAssetAtPath(path);
            else
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (o != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out _, out long id) && id == p.FileId)
                    {
                        found = o;
                        break;
                    }
        }
        cache[key] = found;
        return found;
    }

    public static EditorPreview From(Object o)
    {
        if (o == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string guid, out long id)) return default;
        return new EditorPreview { Guid = guid, FileId = AssetDatabase.IsMainAsset(o) ? 0 : id };
    }

    // The picture of a config asset, or null when it has none.
    public static Object Of(Object asset) => asset is IHasEditorPreview h ? Load(h.Preview) : null;

    // Draws the picture fitted inside r (keeps its aspect). Returns false when there is nothing to draw.
    public static bool Draw(Rect r, Object o)
    {
        if (o == null || Event.current.type != EventType.Repaint) return o != null;
        if (o is Sprite s && s.texture != null)
        {
            try
            {
                var tr = s.textureRect;
                var uv = new Rect(tr.x / s.texture.width, tr.y / s.texture.height, tr.width / s.texture.width, tr.height / s.texture.height);
                GUI.DrawTextureWithTexCoords(Fit(r, tr.width / tr.height), s.texture, uv, true);
                return true;
            }
            catch (System.Exception)
            {
                // Tight-packed sprite: no rectangle, use Unity's preview below.
            }
        }
        if (o is Texture t)
        {
            GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true);
            return true;
        }
        var preview = AssetPreview.GetAssetPreview(o) ?? AssetPreview.GetMiniThumbnail(o);
        if (preview != null) GUI.DrawTexture(r, preview, ScaleMode.ScaleToFit, true);
        return preview != null;
    }

    static Rect Fit(Rect r, float aspect)
    {
        if (aspect <= 0f) return r;
        if (r.width / r.height > aspect)
        {
            var w = r.height * aspect;
            return new Rect(r.x + (r.width - w) * 0.5f, r.y, w, r.height);
        }
        var h = r.width / aspect;
        return new Rect(r.x, r.y + (r.height - h) * 0.5f, r.width, h);
    }

    // ---- Filling from the game's art ----

    [MenuItem("Survivor/Editor Previews/Fill Empty")]
    static void FillEmpty() => Fill(false);

    [MenuItem("Survivor/Editor Previews/Refill All (overwrite)")]
    static void FillAll()
    {
        if (EditorUtility.DisplayDialog("Editor previews", "Replace the picture of every companion, item, enemy and boss " +
                "asset with the one from the game's art (also the ones you picked by hand)?", "Replace", "Cancel"))
            Fill(true);
    }

    // Companions: their card picture; items: their Icon; enemies and bosses: Icon (bosses) or the first frame of their
    // art (SpriteCatalog.Enemies, same order as GameConfig.Enemies), found by the <Id> folder they sit in.
    static void Fill(bool overwrite)
    {
        var catalog = SpriteCatalog.LoadOrEmpty();
        var config = new GameConfig();
        int set = 0, missing = 0;
        var notFound = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Resources" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetDatabase.LoadAssetAtPath<ScriptableObject>(path) is IHasEditorPreview target)) continue;
            if (target.Preview.IsSet && !overwrite) continue;

            Sprite picture = null;
            switch (target)
            {
                case CompanionData c: picture = catalog.CompanionIcon(c); break;
                case ItemData i: picture = i.Icon; break;
                case BossSettings b when b.Icon != null: picture = b.Icon; break;
                default:
                    var id = Path.GetFileName(Path.GetDirectoryName(path));
                    var type = config.TypeOf(id);
                    var anim = type >= 0 ? catalog.Enemy(type) : null;
                    if (anim != null && anim.Frames.Length > 0) picture = anim.Frames[0];
                    break;
            }
            if (picture == null)
            {
                missing++;
                notFound.Add(path);
                continue;
            }
            var asset = (ScriptableObject)target;
            Undo.RecordObject(asset, "Fill editor preview");
            target.Preview = From(picture);
            EditorUtility.SetDirty(asset);
            set++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Editor previews: {set} filled, {missing} without art" +
                  (notFound.Count > 0 ? ":\n" + string.Join("\n", notFound) : "."));
    }
}

[CustomPropertyDrawer(typeof(EditorPreview))]
public sealed class EditorPreviewDrawer : PropertyDrawer
{
    const float Thumb = 52f;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => Thumb + 4f;

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var guidProp = property.FindPropertyRelative(nameof(EditorPreview.Guid));
        var idProp = property.FindPropertyRelative(nameof(EditorPreview.FileId));
        var current = EditorPreviewUtil.Load(new EditorPreview { Guid = guidProp.stringValue, FileId = idProp.longValue });

        EditorGUI.BeginProperty(position, label, property);
        var thumbRect = new Rect(position.xMax - Thumb, position.y + 2f, Thumb, Thumb);
        var fieldRect = new Rect(position.x, position.y + 2f, position.width - Thumb - 6f, EditorGUIUtility.singleLineHeight);

        EditorGUI.showMixedValue = guidProp.hasMultipleDifferentValues || idProp.hasMultipleDifferentValues;
        EditorGUI.BeginChangeCheck();
        var picked = EditorGUI.ObjectField(fieldRect, label, current, typeof(Object), false);
        if (EditorGUI.EndChangeCheck())
        {
            var p = EditorPreviewUtil.From(picked);
            guidProp.stringValue = p.Guid ?? "";
            idProp.longValue = p.FileId;
        }
        EditorGUI.showMixedValue = false;

        EditorGUI.DrawRect(thumbRect, new Color(0f, 0f, 0f, 0.2f));
        if (!guidProp.hasMultipleDifferentValues) EditorPreviewUtil.Draw(thumbRect, current);
        var hint = new Rect(fieldRect.x + EditorGUIUtility.labelWidth, fieldRect.yMax + 2f, fieldRect.width - EditorGUIUtility.labelWidth, 16f);
        GUI.Label(hint, "Chỉ để xem trong Editor (không vào build)", EditorStyles.miniLabel);
        EditorGUI.EndProperty();
    }
}
