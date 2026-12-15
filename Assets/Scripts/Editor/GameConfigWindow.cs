using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Survivor;
using UnityEditor;
using UnityEngine;

// One window for every config ScriptableObject of the game (menu Survivor/Game Config).
// Left: every ScriptableObject found under Assets/Resources (scanned, not a fixed list), grouped by type / folder,
// with a search box that also matches field names ("zoom" finds the CrowdZoom fields of PlayerTuning).
// Right: every field of the selected asset with Unity's drawers (Undo, tooltips, Range...), or only the matching fields while searching.
// Multi-select (Ctrl / Shift+click, Ctrl+A) edits several assets of one type at once, the Unity way (mixed values
// show "—", one Undo step). Pins (★), Ping / Select / floating Inspector, duplicate (a whole <Id> folder for enemies and bosses), links to the
// assets it references and that reference it, and a shortcut to the Spawn Timeline Editor.
// Editing in Play mode writes straight into the asset, so those changes stay after Play.
public sealed class GameConfigWindow : EditorWindow
{
    const string PinsPref = "Survivor.GameConfig.Pins";
    const string CollapsedPref = "Survivor.GameConfig.Collapsed";
    const string SearchControl = "GameConfigSearch";
    const string PinnedGroup = "★ Ghim";
    const string OtherGroup = "Khác";
    const float RowH = 20f;

    // Group of an asset: the first rule whose type (or a base type) or first folder under Resources matches.
    // The assets themselves are scanned; this only says where a type goes. Unknown types fall back to their folder.
    static readonly (string Group, string[] Types, string[] Folders, Color Color)[] Rules =
    {
        ("Hero", new[] { "PlayerTuning" }, new string[0], new Color(0.35f, 0.8f, 0.45f)),
        ("Camera", new string[0], new string[0], new Color(0.45f, 0.75f, 0.95f)), // virtual: PlayerTuning's camera fields
        ("Enemies", new[] { "EnemyStats", "EnemySettings", "EnemyTypeStats", "EnemyTypeSettings" }, new[] { "Enemies" }, new Color(0.95f, 0.55f, 0.3f)),
        ("Bosses", new[] { "BossStats", "BossSettings", "BossSchedule" }, new[] { "Bosses" }, new Color(0.95f, 0.3f, 0.3f)),
        ("Spawn", new[] { "SpawnTimeline" }, new string[0], new Color(0.4f, 0.7f, 1f)),
        ("Chapters", new[] { "ChapterData" }, new[] { "Chapters" }, new Color(0.85f, 0.75f, 0.35f)),
        ("Challenges", new[] { "ChallengeData", "ChallengeSettings" }, new[] { "Challenges" }, new Color(0.8f, 0.5f, 0.9f)),
        ("Drops / Gems", new[] { "EnemyDropSettings", "GemPickupSettings", "BloodSettings" }, new string[0], new Color(0.4f, 0.9f, 0.85f)),
        ("Guns", new[] { "GunSettings" }, new string[0], new Color(0.75f, 0.75f, 0.75f)),
        ("Companions", new[] { "CompanionData" }, new[] { "Upgrades" }, new Color(0.55f, 0.85f, 0.4f)),
        ("Items", new[] { "ItemData" }, new string[0], new Color(0.95f, 0.8f, 0.35f)),
        ("Meta", new[] { "HomeSettings", "TalentSettings", "EquipmentSettings", "EquipmentData", "TutorialSettings", "ShopSettings", "LoadingScreenSettings", "AnalyticsSettings" },
            new[] { "Equipment", "Loading" }, new Color(0.65f, 0.6f, 1f)),
        ("Audio / Sprites / Localization", new[] { "AudioCatalog", "SpriteCatalog", "LocalizationSettings", "PopupCatalog" }, new string[0], new Color(0.9f, 0.6f, 0.75f)),
    };

    static readonly string[] CameraWords = { "camera", "zoom" };

    sealed class Field
    {
        public string Path;    // property path (of element 0 when inside a list)
        public string Root;    // top-level property path that holds it
        public bool InList;
        public string Display;
        public string Search;  // lower-case display + name
    }

    sealed class Entry
    {
        public ScriptableObject Asset;
        public string Guid, Key, Path, Folder, Group, Label, Tag, TypeName, AssetText;
        public string[] AnyOf;          // virtual entry: only fields containing one of these words
        public Color Dot, Accent;
        public List<Field> Fields = new List<Field>();
        public List<string> Refs = new List<string>(); // guids of other config assets it references
        public string IdFolder;         // Resources/<Group>/<Id>/<Id>_X: the Id, for duplicating the whole folder
    }

    struct Row
    {
        public bool Header;
        public string Group;
        public int Count;
        public Entry Entry;
        public List<Field> Matches;
    }

    [SerializeField] string selectedKey;               // the active entry (anchor of Shift+click)
    [SerializeField] List<string> selectedKeys = new List<string>(); // every selected entry, all of one kind
    [SerializeField] string search = "";
    [SerializeField] float listWidth = 320f;
    [SerializeField] bool showAllFields;

    List<Entry> entries;
    Dictionary<string, Entry> byGuid = new Dictionary<string, Entry>();
    Dictionary<string, List<Entry>> usedBy = new Dictionary<string, List<Entry>>();
    HashSet<string> pins, collapsed;
    bool indexDirty = true;

    List<Row> rowsCache;
    Entry detailEntry;
    List<Entry> detailTargets = new List<Entry>();
    List<Field> detailMatches;
    string selectNote;
    Vector2 listScroll, detailScroll;
    bool scrollToSelected;
    float listViewHeight;
    SerializedObject detailSo;

    // Inline duplicate form.
    bool dupOpen;
    string dupName = "";
    string dupMessage;

    GUIStyle rowLabel, tagStyle, matchStyle, headerStyle, titleStyle;
    GameConfig config;

    [MenuItem("Survivor/Game Config", priority = 0)]
    public static void Open()
    {
        var w = GetWindow<GameConfigWindow>("Game Config");
        w.minSize = new Vector2(640, 320);
        if (w.position.width < 900f) w.position = new Rect(w.position.x, w.position.y, 1000f, Mathf.Max(w.position.height, 720f));
        w.Show();
    }

    // Open the window on a given asset (used by the asset context menu).
    public static void OpenFor(ScriptableObject asset)
    {
        var w = GetWindow<GameConfigWindow>("Game Config");
        w.Show();
        w.EnsureIndex();
        var e = w.entries.FirstOrDefault(x => x.Asset == asset && x.AnyOf == null);
        if (e != null) w.Select(e);
    }

    [MenuItem("CONTEXT/ScriptableObject/Open in Game Config")]
    static void OpenFromContext(MenuCommand cmd) => OpenFor(cmd.context as ScriptableObject);

    void OnEnable()
    {
        pins = LoadSet(PinsPref);
        collapsed = LoadSet(CollapsedPref);
        indexDirty = true;
        rowsCache = null;
        EditorApplication.projectChanged += OnProjectChanged;
        Undo.undoRedoPerformed += Repaint;
    }

    void OnDisable()
    {
        EditorApplication.projectChanged -= OnProjectChanged;
        Undo.undoRedoPerformed -= Repaint;
    }

    void OnProjectChanged()
    {
        indexDirty = true;
        Repaint();
    }

    // ---------------------------------------------------------------- index

    void EnsureIndex()
    {
        if (!indexDirty && entries != null) return;
        indexDirty = false;
        BuildIndex();
        rowsCache = null;
    }

    void BuildIndex()
    {
        if (config == null) config = new GameConfig();
        entries = new List<Entry>();
        byGuid.Clear();
        usedBy.Clear();
        foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Resources" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) continue;
            var asset = AssetDatabase.LoadMainAssetAtPath(path) as ScriptableObject;
            if (asset == null) continue;
            var e = MakeEntry(asset, guid, path);
            entries.Add(e);
            byGuid[guid] = e;
        }
        // Fields and references once every entry is known.
        foreach (var e in entries) IndexAsset(e);
        foreach (var e in entries)
            foreach (var g in e.Refs)
            {
                if (!usedBy.TryGetValue(g, out var list)) usedBy[g] = list = new List<Entry>();
                list.Add(e);
            }
        // Camera: a view of PlayerTuning that shows only its camera fields.
        var hero = entries.FirstOrDefault(x => x.TypeName == "PlayerTuning");
        if (hero != null)
        {
            var cam = new Entry
            {
                Asset = hero.Asset, Guid = hero.Guid, Key = hero.Guid + "#camera", Path = hero.Path, Folder = hero.Folder,
                Group = "Camera", Label = "Camera", Tag = "PlayerTuning", TypeName = hero.TypeName, AnyOf = CameraWords,
                Fields = hero.Fields, Refs = hero.Refs, Accent = RuleColor("Camera"), Dot = RuleColor("Camera"),
            };
            cam.AssetText = ("camera " + hero.AssetText).ToLowerInvariant();
            entries.Add(cam);
        }
        var order = Rules.Select(r => r.Group).ToList();
        entries.Sort((a, b) =>
        {
            var ga = GroupOrder(order, a.Group).CompareTo(GroupOrder(order, b.Group));
            if (ga != 0) return ga;
            var sa = (a.IdFolder != null).CompareTo(b.IdFolder != null); // shared assets of a group first
            if (sa != 0) return sa;
            var la = string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase);
            return la != 0 ? la : string.Compare(a.Tag, b.Tag, StringComparison.OrdinalIgnoreCase);
        });
    }

    static int GroupOrder(List<string> order, string g)
    {
        var i = order.IndexOf(g);
        return i >= 0 ? i : order.Count;
    }

    Entry MakeEntry(ScriptableObject asset, string guid, string path)
    {
        var rel = path.Substring("Assets/Resources/".Length);
        var folder = Path.GetDirectoryName(rel)?.Replace('\\', '/') ?? "";
        var firstFolder = folder.Split('/')[0];
        var group = GroupOf(asset.GetType(), firstFolder);
        var e = new Entry
        {
            Asset = asset, Guid = guid, Key = guid, Path = path, Folder = folder, Group = group,
            TypeName = asset.GetType().Name, Label = asset.name, Tag = "",
        };
        // Resources/<X>/<Id>/<Id>_Stats: show "Id · Stats", colored like the enemy.
        var leaf = folder.Contains("/") ? folder.Substring(folder.LastIndexOf('/') + 1) : null;
        if (leaf != null && asset.name.StartsWith(leaf + "_", StringComparison.Ordinal))
        {
            e.IdFolder = leaf;
            e.Label = leaf;
            e.Tag = asset.name.Substring(leaf.Length + 1);
        }
        else e.Tag = TypeTag(e.TypeName, asset.name);
        e.Accent = RuleColor(group);
        e.Dot = EnemyColor(e.IdFolder) ?? e.Accent;
        e.AssetText = (asset.name + " " + e.TypeName + " " + group + " " + rel).ToLowerInvariant();
        return e;
    }

    static string TypeTag(string type, string name) => name.IndexOf(type, StringComparison.OrdinalIgnoreCase) >= 0 ? "" : type;

    static string GroupOf(Type t, string firstFolder)
    {
        for (var bt = t; bt != null && bt != typeof(ScriptableObject); bt = bt.BaseType)
            foreach (var r in Rules)
                if (Array.IndexOf(r.Types, bt.Name) >= 0) return r.Group;
        foreach (var r in Rules)
            if (Array.IndexOf(r.Folders, firstFolder) >= 0) return r.Group;
        return string.IsNullOrEmpty(firstFolder) ? OtherGroup : firstFolder;
    }

    static Color RuleColor(string group)
    {
        foreach (var r in Rules) if (r.Group == group) return r.Color;
        return new Color(0.6f, 0.6f, 0.6f);
    }

    Color? EnemyColor(string id)
    {
        if (id == null || config == null) return null;
        foreach (var d in config.Enemies) if (d != null && d.Id == id) return d.Color;
        return null;
    }

    // Field names (each list's element 0 stands for its elements) and references to other config assets.
    void IndexAsset(Entry e)
    {
        var so = new SerializedObject(e.Asset);
        var seen = new HashSet<string>();
        var it = so.GetIterator();
        var enter = true;
        while (it.NextVisible(enter))
        {
            enter = false;
            if (it.name == "m_Script") continue;
            IndexProperty(e, it.Copy(), it.propertyPath, false, seen, 0);
        }
        // References (all of them, list elements included).
        var refs = new HashSet<string>();
        var all = so.GetIterator();
        var guard = 0;
        while (all.Next(true) && guard++ < 60000)
        {
            if (all.propertyType != SerializedPropertyType.ObjectReference) continue;
            var o = all.objectReferenceValue as ScriptableObject;
            if (o == null || o == e.Asset) continue;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out var g, out long _) && g != e.Guid && byGuid.ContainsKey(g)) refs.Add(g);
        }
        e.Refs = refs.ToList();
        so.Dispose();
    }

    static void IndexProperty(Entry e, SerializedProperty p, string root, bool inList, HashSet<string> seen, int depth)
    {
        var key = Regex.Replace(p.propertyPath, @"\.Array\.data\[\d+\]", "[]");
        if (seen.Add(key))
            e.Fields.Add(new Field
            {
                Path = p.propertyPath, Root = root, InList = inList, Display = p.displayName,
                Search = (p.displayName + " " + p.name).ToLowerInvariant(),
            });
        if (depth >= 4) return;
        if (p.isArray && p.propertyType == SerializedPropertyType.Generic)
        {
            if (p.arraySize > 0)
            {
                var el = p.GetArrayElementAtIndex(0);
                if (el.hasVisibleChildren) IndexChildren(e, el, root, seen, depth + 1);
            }
        }
        else if (p.propertyType == SerializedPropertyType.Generic && p.hasVisibleChildren)
            IndexChildren(e, p, root, inList, seen, depth + 1);
    }

    static void IndexChildren(Entry e, SerializedProperty parent, string root, HashSet<string> seen, int depth) =>
        IndexChildren(e, parent, root, true, seen, depth);

    static void IndexChildren(Entry e, SerializedProperty parent, string root, bool inList, HashSet<string> seen, int depth)
    {
        var it = parent.Copy();
        var end = parent.GetEndProperty();
        var enter = true;
        while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
        {
            enter = false;
            IndexProperty(e, it.Copy(), root, inList, seen, depth);
        }
    }

    // ---------------------------------------------------------------- search

    string[] Tokens() => string.IsNullOrWhiteSpace(search)
        ? new string[0]
        : search.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

    // Fields of e to show: those matching the search (each word in the field or the asset's name), limited to the
    // entry's own words for a virtual entry. Null = no field filter (show the whole Inspector).
    static List<Field> MatchFields(Entry e, string[] tokens, out bool assetMatch)
    {
        assetMatch = tokens.All(t => e.AssetText.Contains(t));
        if (tokens.Length == 0 || assetMatch)
        {
            if (e.AnyOf == null) return null;
            return e.Fields.Where(f => !f.InList && e.AnyOf.Any(w => f.Search.Contains(w))).ToList();
        }
        var list = new List<Field>();
        foreach (var f in e.Fields)
        {
            if (e.AnyOf != null && !e.AnyOf.Any(w => f.Search.Contains(w))) continue;
            var inField = false;
            var ok = true;
            foreach (var t in tokens)
            {
                if (f.Search.Contains(t)) inField = true;
                else if (!e.AssetText.Contains(t)) { ok = false; break; }
            }
            if (ok && inField) list.Add(f);
        }
        return list;
    }

    List<Row> BuildRows()
    {
        var rows = new List<Row>();
        var tokens = Tokens();
        var searching = tokens.Length > 0;

        void Add(string group, IEnumerable<Entry> items, bool forceOpen)
        {
            var found = new List<Row>();
            foreach (var e in items)
            {
                var m = MatchFields(e, tokens, out var assetMatch);
                if (searching && !assetMatch && (m == null || m.Count == 0)) continue;
                found.Add(new Row { Entry = e, Group = group, Matches = searching && !assetMatch ? m : null });
            }
            if (found.Count == 0) return;
            rows.Add(new Row { Header = true, Group = group, Count = found.Count });
            if (!forceOpen && !searching && collapsed.Contains(group)) return;
            rows.AddRange(found);
        }

        var pinned = entries.Where(e => pins.Contains(e.Key)).ToList();
        if (pinned.Count > 0) Add(PinnedGroup, pinned, true);
        foreach (var g in entries.GroupBy(e => e.Group)) Add(g.Key, g, false);
        return rows;
    }

    // ---------------------------------------------------------------- GUI

    void OnGUI()
    {
        Styles();
        if (Event.current.type == EventType.Layout || entries == null) EnsureIndex();
        Keys();
        if (Event.current.type == EventType.Layout || rowsCache == null)
        {
            rowsCache = BuildRows();
            detailEntry = entries.FirstOrDefault(e => e.Key == selectedKey);
            if (detailEntry != null && detailEntry.Asset == null) detailEntry = null;
            detailMatches = detailEntry != null ? MatchFields(detailEntry, Tokens(), out _) : null;
            // The selection: the active entry first, then the others of the same kind that still exist.
            detailTargets = new List<Entry>();
            if (detailEntry != null)
            {
                detailTargets.Add(detailEntry);
                foreach (var k in selectedKeys)
                {
                    if (k == selectedKey) continue;
                    var x = entries.FirstOrDefault(e => e.Key == k);
                    if (x != null && x.Asset != null && Kind(x) == Kind(detailEntry)) detailTargets.Add(x);
                }
            }
            selectedKeys.Clear();
            selectedKeys.AddRange(detailTargets.Select(x => x.Key));
        }

        Toolbar();
        PlayNote();
        EditorGUILayout.BeginHorizontal();
        List();
        Splitter();
        Detail();
        EditorGUILayout.EndHorizontal();
    }

    void Toolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUI.SetNextControlName(SearchControl);
        EditorGUI.BeginChangeCheck();
        search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.Width(Mathf.Max(160, listWidth - 8)));
        if (EditorGUI.EndChangeCheck()) listScroll = Vector2.zero;
        if (!string.IsNullOrEmpty(search) && GUILayout.Button("✕", EditorStyles.toolbarButton, GUILayout.Width(22)))
        {
            search = "";
            GUI.FocusControl(null);
        }
        GUILayout.Label(new GUIContent($"{entries.Count(e => e.AnyOf == null)} asset",
            "Every ScriptableObject under Assets/Resources, scanned automatically."), EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button(new GUIContent("Spawn Timeline", "Open the Spawn Timeline Editor."), EditorStyles.toolbarButton))
        {
            if (detailEntry?.Asset is SpawnTimeline st) SpawnTimelineWindow.OpenFor(st);
            else if (detailEntry?.Asset is ChapterData ch && ch.Timeline != null) SpawnTimelineWindow.OpenFor(ch.Timeline);
            else SpawnTimelineWindow.Open();
        }
        if (GUILayout.Button(new GUIContent("Làm mới", "Scan Assets/Resources again."), EditorStyles.toolbarButton))
            indexDirty = true;
        using (new EditorGUI.DisabledScope(!entries.Any(e => e.Asset != null && EditorUtility.IsDirty(e.Asset))))
            if (GUILayout.Button(new GUIContent("Lưu hết", "Write every changed config asset to disk."), EditorStyles.toolbarButton))
                AssetDatabase.SaveAssets();
        EditorGUILayout.EndHorizontal();
    }

    void PlayNote()
    {
        if (Application.isPlaying)
            EditorGUILayout.HelpBox("Đang Play: mọi thay đổi ở đây ghi thẳng vào asset và ĐƯỢC GIỮ LẠI sau khi thoát Play " +
                                    "(không bị hoàn lại như component trong scene). Ctrl+Z để hoàn tác.", MessageType.Warning);
    }

    void List()
    {
        listScroll = EditorGUILayout.BeginScrollView(listScroll, GUILayout.Width(listWidth));
        if (rowsCache.Count == 0)
            EditorGUILayout.HelpBox(string.IsNullOrWhiteSpace(search) ? "Không có ScriptableObject nào trong Assets/Resources." : "Không có asset hay field nào khớp.", MessageType.None);
        var ev = Event.current;
        foreach (var row in rowsCache)
        {
            if (row.Header)
            {
                var hr = GUILayoutUtility.GetRect(10, 22, GUILayout.ExpandWidth(true));
                var open = row.Group == PinnedGroup || !string.IsNullOrWhiteSpace(search) || !collapsed.Contains(row.Group);
                if (ev.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(hr, new Color(0f, 0f, 0f, 0.22f));
                    EditorGUI.DrawRect(new Rect(hr.x, hr.yMax - 1, hr.width, 1), new Color(0, 0, 0, 0.35f));
                }
                GUI.Label(new Rect(hr.x + 4, hr.y + 3, 14, 16), open ? "▾" : "▸", EditorStyles.miniLabel);
                GUI.Label(new Rect(hr.x + 18, hr.y + 3, hr.width - 60, 16), row.Group, headerStyle);
                GUI.Label(new Rect(hr.xMax - 40, hr.y + 3, 36, 16), row.Count.ToString(), tagStyle);
                if (ev.type == EventType.MouseDown && ev.button == 1 && hr.Contains(ev.mousePosition))
                {
                    GroupMenu(row.Group);
                    ev.Use();
                }
                else if (ev.type == EventType.MouseDown && hr.Contains(ev.mousePosition) && row.Group != PinnedGroup && string.IsNullOrWhiteSpace(search))
                {
                    if (!collapsed.Remove(row.Group)) collapsed.Add(row.Group);
                    SaveSet(CollapsedPref, collapsed);
                    ev.Use();
                }
                continue;
            }
            var e = row.Entry;
            if (e.Asset == null) { GUILayoutUtility.GetRect(10, RowH); continue; }
            var h = row.Matches != null && row.Matches.Count > 0 ? RowH + 14 : RowH;
            var r = GUILayoutUtility.GetRect(10, h, GUILayout.ExpandWidth(true));
            var selected = e.Key == selectedKey;
            var inSelection = selected || selectedKeys.Contains(e.Key);
            var picture = EditorPreviewUtil.Of(e.Asset); // editor preview picture (companions, items, enemies, bosses)
            var labelX = picture != null ? 30f : 22f;
            if (ev.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, selected ? new Color(0.17f, 0.36f, 0.53f)
                    : inSelection ? new Color(0.17f, 0.36f, 0.53f, 0.6f) : new Color(1f, 1f, 1f, 0.02f));
                EditorGUI.DrawRect(new Rect(r.x + 2, r.y + 4, 3, RowH - 8), e.Accent);
                if (picture != null) EditorPreviewUtil.Draw(new Rect(r.x + 8, r.y + 1, RowH - 2, RowH - 2), picture);
                else EditorGUI.DrawRect(new Rect(r.x + 10, r.y + 6, 8, 8), e.Dot);
                if (selected && scrollToSelected && listViewHeight > 0f)
                {
                    scrollToSelected = false;
                    if (r.y < listScroll.y) listScroll.y = r.y;
                    else if (r.yMax > listScroll.y + listViewHeight) listScroll.y = r.yMax - listViewHeight;
                    Repaint();
                }
            }
            var tagW = string.IsNullOrEmpty(e.Tag) ? 0f : Mathf.Min(110f, tagStyle.CalcSize(new GUIContent(e.Tag)).x + 4);
            var starRect = new Rect(r.xMax - 20, r.y + 1, 18, RowH - 2);
            var dirty = EditorUtility.IsDirty(e.Asset);
            GUI.Label(new Rect(r.x + labelX, r.y + 2, r.width - labelX - 24 - tagW, RowH - 2),
                new GUIContent((dirty ? "● " : "") + e.Label, e.Path), rowLabel);
            if (tagW > 0) GUI.Label(new Rect(starRect.x - tagW - 2, r.y + 3, tagW, RowH - 4), e.Tag, tagStyle);
            var pinned = pins.Contains(e.Key);
            var oldColor = GUI.contentColor;
            GUI.contentColor = pinned ? new Color(1f, 0.85f, 0.25f) : new Color(1, 1, 1, 0.25f);
            GUI.Label(starRect, new GUIContent(pinned ? "★" : "☆", pinned ? "Bỏ ghim" : "Ghim lên đầu danh sách"), EditorStyles.label);
            GUI.contentColor = oldColor;
            if (row.Matches != null && row.Matches.Count > 0)
            {
                var names = string.Join(", ", row.Matches.Select(f => f.Display).Distinct().Take(8));
                if (row.Matches.Count > 8) names += ", …";
                GUI.Label(new Rect(r.x + 22, r.y + RowH - 2, r.width - 26, 14), "↳ " + names, matchStyle);
            }
            if (ev.type == EventType.MouseDown && r.Contains(ev.mousePosition))
            {
                if (starRect.Contains(ev.mousePosition) && ev.button == 0) TogglePin(e);
                else if (ev.button == 1)
                {
                    if (!inSelection) Select(e); // right-click inside the selection keeps it
                    RowMenu(e);
                }
                else if (ev.control || ev.command) ToggleInSelection(e);
                else if (ev.shift) SelectRange(e);
                else
                {
                    Select(e);
                    if (ev.clickCount == 2) EditorGUIUtility.PingObject(e.Asset);
                }
                ev.Use();
            }
        }
        GUILayout.Space(6);
        EditorGUILayout.EndScrollView();
        if (ev.type == EventType.Repaint) listViewHeight = GUILayoutUtility.GetLastRect().height;
    }

    void RowMenu(Entry e)
    {
        var m = new GenericMenu();
        var same = SameKindVisible(e);
        if (same.Count > 1)
            m.AddItem(new GUIContent($"Chọn tất cả cùng loại {e.TypeName} ({same.Count})   Ctrl+A"), false, () => SelectMany(same, e));
        if (selectedKeys.Count > 1)
        {
            m.AddItem(new GUIContent("Chỉ chọn dòng này"), false, () => Select(e, true));
            m.AddItem(new GUIContent("Chọn trong Project (tất cả)"), false, () => Selection.objects = detailTargets.Select(x => (UnityEngine.Object)x.Asset).ToArray());
            m.ShowAsContext();
            return;
        }
        if (same.Count > 1) m.AddSeparator("");
        m.AddItem(new GUIContent(pins.Contains(e.Key) ? "Bỏ ghim" : "Ghim"), false, () => TogglePin(e));
        m.AddItem(new GUIContent("Ping trong Project"), false, () => EditorGUIUtility.PingObject(e.Asset));
        m.AddItem(new GUIContent("Mở Inspector riêng"), false, () => EditorUtility.OpenPropertyEditor(e.Asset));
        m.AddItem(new GUIContent("Hiện trong Explorer"), false, () => EditorUtility.RevealInFinder(e.Path));
        m.AddSeparator("");
        m.AddItem(new GUIContent("Nhân bản…"), false, () => { Select(e); OpenDuplicate(e); });
        if (e.Asset is SpawnTimeline st) m.AddItem(new GUIContent("Mở Spawn Timeline Editor"), false, () => SpawnTimelineWindow.OpenFor(st));
        m.ShowAsContext();
    }

    // Right-click a group header: select every asset of one of its types.
    void GroupMenu(string group)
    {
        var inGroup = rowsCache.Where(r => !r.Header && r.Group == group && r.Entry.Asset != null).Select(r => r.Entry).ToList();
        if (inGroup.Count == 0) // collapsed: take the group's entries from the index
            inGroup = (group == PinnedGroup ? entries.Where(x => pins.Contains(x.Key)) : entries.Where(x => x.Group == group))
                .Where(x => x.Asset != null && MatchesSearch(x)).ToList();
        var m = new GenericMenu();
        foreach (var kind in inGroup.GroupBy(Kind))
        {
            var list = kind.ToList();
            if (list.Count < 2) continue;
            m.AddItem(new GUIContent($"Chọn tất cả {list[0].TypeName} ({list.Count})"), false, () => SelectMany(list, list[0]));
        }
        if (m.GetItemCount() == 0) m.AddDisabledItem(new GUIContent("Không có loại nào có từ 2 asset trở lên"));
        m.ShowAsContext();
    }

    void Splitter()
    {
        var r = GUILayoutUtility.GetRect(5, 5, GUILayout.ExpandHeight(true), GUILayout.Width(5));
        EditorGUI.DrawRect(new Rect(r.x + 2, r.y, 1, r.height), new Color(0, 0, 0, 0.4f));
        EditorGUIUtility.AddCursorRect(r, MouseCursor.ResizeHorizontal);
        var id = GUIUtility.GetControlID(FocusType.Passive);
        var ev = Event.current;
        if (ev.type == EventType.MouseDown && r.Contains(ev.mousePosition)) { GUIUtility.hotControl = id; ev.Use(); }
        else if (ev.type == EventType.MouseDrag && GUIUtility.hotControl == id)
        {
            listWidth = Mathf.Clamp(listWidth + ev.delta.x, 200f, position.width - 300f);
            ev.Use();
            Repaint();
        }
        else if (ev.type == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; ev.Use(); }
    }

    // ---------------------------------------------------------------- detail

    void Detail()
    {
        EditorGUILayout.BeginVertical();
        var e = detailEntry;
        if (e == null || e.Asset == null)
        {
            EditorGUILayout.HelpBox(
                "Chọn một asset bên trái để sửa ngay tại đây.\n" +
                "• Ô tìm kiếm khớp cả tên asset lẫn tên field: gõ \"zoom\" ra các field CrowdZoom của PlayerTuning, " +
                "\"cabay hp\" ra máu của CaBay. Khi tìm theo field, bên phải chỉ hiện các field khớp.\n" +
                "• ☆ để ghim lên đầu; chuột phải một dòng để có menu (Ping, Inspector riêng, nhân bản…); nhấp đúp để Ping.\n" +
                "• Chọn nhiều asset cùng loại để sửa một lượt: Ctrl+click thêm / bớt, Shift+click chọn một dải, Ctrl+A " +
                "(hoặc chuột phải một dòng / tiêu đề nhóm) chọn tất cả cùng loại. Field có giá trị khác nhau hiện \"—\".\n" +
                "• ↑ / ↓ chuyển asset, Ctrl+F về ô tìm kiếm, Esc xoá tìm kiếm, Ctrl+Z hoàn tác.\n" +
                "• Sửa được cả khi đang Play, và khi đó thay đổi vẫn được lưu lại vào asset.", MessageType.None);
            EditorGUILayout.EndVertical();
            return;
        }

        var multi = detailTargets.Count > 1;
        if (multi) MultiHeader(e);
        else
        {
            Header(e);
            Duplicate(e);
            Links(e);
        }
        if (!string.IsNullOrEmpty(selectNote)) EditorGUILayout.HelpBox(selectNote, MessageType.Info);

        var filtered = detailMatches != null && !showAllFields;
        detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
        var oldWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = Mathf.Clamp((position.width - listWidth) * 0.42f, 140f, 260f);
        var so = DetailObject();
        so.Update();
        if (filtered) FilteredFields(so, detailMatches);
        else AllFields(so);
        if (so.ApplyModifiedProperties()) Repaint();
        EditorGUIUtility.labelWidth = oldWidth;
        GUILayout.Space(10);
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    void Header(Entry e)
    {
        var picture = EditorPreviewUtil.Of(e.Asset);
        var r = GUILayoutUtility.GetRect(10, picture != null ? 56 : 40, GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.18f));
            EditorGUI.DrawRect(new Rect(r.x, r.y, 4, r.height), e.Accent);
        }
        var textX = r.x + 10;
        if (picture != null)
        {
            EditorPreviewUtil.Draw(new Rect(r.x + 8, r.y + 4, r.height - 8, r.height - 8), picture);
            textX = r.x + r.height + 6;
        }
        var title = e.AnyOf != null ? $"{e.Label}  ({e.Asset.name})" : e.Asset.name;
        if (EditorUtility.IsDirty(e.Asset)) title += "  ●";
        var textY = r.y + (r.height - 40) * 0.5f;
        GUI.Label(new Rect(textX, textY + 2, r.xMax - textX - 10, 20), title, titleStyle);
        GUI.Label(new Rect(textX, textY + 21, r.xMax - textX - 10, 16), $"{e.TypeName}  ·  {e.Path}", EditorStyles.miniLabel);

        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        var pinned = pins.Contains(e.Key);
        if (GUILayout.Button(new GUIContent(pinned ? "★ Bỏ ghim" : "☆ Ghim", "Pin it at the top of the list."), EditorStyles.toolbarButton)) TogglePin(e);
        if (GUILayout.Button(new GUIContent("Ping", "Show it in the Project window."), EditorStyles.toolbarButton)) EditorGUIUtility.PingObject(e.Asset);
        if (GUILayout.Button(new GUIContent("Chọn", "Select it (the normal Inspector shows it too)."), EditorStyles.toolbarButton)) Selection.activeObject = e.Asset;
        if (GUILayout.Button(new GUIContent("Mở file", "Open it in its own floating Inspector window."), EditorStyles.toolbarButton)) EditorUtility.OpenPropertyEditor(e.Asset);
        if (GUILayout.Button(new GUIContent("Nhân bản", e.IdFolder != null ? "Copy the whole folder under a new Id." : "Copy this asset."), EditorStyles.toolbarButton))
            OpenDuplicate(e);
        GUILayout.FlexibleSpace();
        using (new EditorGUI.DisabledScope(!EditorUtility.IsDirty(e.Asset)))
            if (GUILayout.Button("Lưu", EditorStyles.toolbarButton, GUILayout.Width(40))) AssetDatabase.SaveAssetIfDirty(e.Asset);
        EditorGUILayout.EndHorizontal();

        // Second row only when there is something for it.
        var timeline = e.Asset as SpawnTimeline ?? (e.Asset is ChapterData ch ? ch.Timeline : null);
        if (timeline == null && detailMatches == null) return;
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (timeline != null && GUILayout.Button(new GUIContent(e.Asset is ChapterData ? "Mở timeline của chương ▸" : "Mở Spawn Timeline Editor ▸",
                "Edit it on the time bar of the Spawn Timeline Editor."), EditorStyles.toolbarButton))
            SpawnTimelineWindow.OpenFor(timeline);
        GUILayout.FlexibleSpace();
        if (detailMatches != null)
        {
            var label = e.AnyOf != null && string.IsNullOrWhiteSpace(search) ? "Hiện tất cả field" : $"Hiện tất cả field ({detailMatches.Count} khớp)";
            showAllFields = GUILayout.Toggle(showAllFields, new GUIContent(label, "Show every field of the asset instead of only the matching ones."),
                EditorStyles.toolbarButton);
        }
        EditorGUILayout.EndHorizontal();
    }

    // The whole asset, drawn with Unity's own property drawers (Undo, tooltips, Range, Header...). Not through
    // Editor.CreateEditor: Odin replaces that editor, and an OdinEditor draws nothing inside another window. Only
    // SpawnTimeline uses Odin attributes, and it has its own window (the "Mở Spawn Timeline" button).
    // One SerializedObject over every selected asset: Unity shows differing values as "—", a change is written to all
    // of them, and it is one Undo step.
    SerializedObject DetailObject()
    {
        var targets = detailTargets.Select(x => (UnityEngine.Object)x.Asset).ToArray();
        if (detailSo == null || !detailSo.targetObjects.SequenceEqual(targets))
        {
            detailSo?.Dispose();
            detailSo = new SerializedObject(targets);
        }
        return detailSo;
    }

    static void AllFields(SerializedObject so)
    {
        var it = so.GetIterator();
        var enter = true;
        while (it.NextVisible(enter))
        {
            enter = false;
            if (it.name == "m_Script") continue;
            EditorGUILayout.PropertyField(it, true);
        }
    }

    // Only the matching fields; a match inside a list shows its whole list (its element 0 stood for all of them).
    static void FilteredFields(SerializedObject detailSo, List<Field> fields)
    {
        if (fields.Count == 0)
        {
            EditorGUILayout.HelpBox("Không có field nào khớp.", MessageType.None);
            return;
        }
        var drawn = new HashSet<string>();
        foreach (var f in fields)
        {
            var path = f.InList ? f.Root : f.Path;
            // Skip a field whose parent is already drawn.
            if (drawn.Any(d => path == d || path.StartsWith(d + ".", StringComparison.Ordinal))) continue;
            var p = detailSo.FindProperty(path);
            if (p == null) continue;
            drawn.Add(path);
            if (f.InList) EditorGUILayout.LabelField($"“{f.Display}” nằm trong danh sách:", EditorStyles.miniLabel);
            EditorGUILayout.PropertyField(p, true);
        }
    }

    void MultiHeader(Entry e)
    {
        var r = GUILayoutUtility.GetRect(10, 40, GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.18f));
            EditorGUI.DrawRect(new Rect(r.x, r.y, 4, r.height), e.Accent);
        }
        var dirty = detailTargets.Count(x => EditorUtility.IsDirty(x.Asset));
        GUI.Label(new Rect(r.x + 10, r.y + 2, r.width - 20, 20),
            $"{detailTargets.Count} asset đã chọn  ·  {e.TypeName}" + (dirty > 0 ? "  ●" : ""), titleStyle);
        var names = string.Join(", ", detailTargets.Select(x => x.Asset.name));
        GUI.Label(new Rect(r.x + 10, r.y + 21, r.width - 20, 16), new GUIContent(names, names), EditorStyles.miniLabel);

        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        var allPinned = detailTargets.All(x => pins.Contains(x.Key));
        if (GUILayout.Button(new GUIContent(allPinned ? "★ Bỏ ghim" : "☆ Ghim", "Pin / unpin every selected asset."), EditorStyles.toolbarButton))
        {
            foreach (var x in detailTargets) { if (allPinned) pins.Remove(x.Key); else pins.Add(x.Key); }
            SaveSet(PinsPref, pins);
            rowsCache = null;
        }
        if (GUILayout.Button(new GUIContent("Ping", "Show the active one in the Project window."), EditorStyles.toolbarButton)) EditorGUIUtility.PingObject(e.Asset);
        if (GUILayout.Button(new GUIContent("Chọn", "Select all of them (the normal Inspector multi-edits them too)."), EditorStyles.toolbarButton))
            Selection.objects = detailTargets.Select(x => (UnityEngine.Object)x.Asset).ToArray();
        if (GUILayout.Button(new GUIContent("Bỏ chọn nhiều", "Keep only the active asset selected."), EditorStyles.toolbarButton)) Select(e, true);
        GUILayout.FlexibleSpace();
        using (new EditorGUI.DisabledScope(dirty == 0))
            if (GUILayout.Button("Lưu", EditorStyles.toolbarButton, GUILayout.Width(40)))
                foreach (var x in detailTargets) AssetDatabase.SaveAssetIfDirty(x.Asset);
        EditorGUILayout.EndHorizontal();

        if (detailMatches == null) return;
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.FlexibleSpace();
        var label = e.AnyOf != null && string.IsNullOrWhiteSpace(search) ? "Hiện tất cả field" : $"Hiện tất cả field ({detailMatches.Count} khớp)";
        showAllFields = GUILayout.Toggle(showAllFields, new GUIContent(label, "Show every field instead of only the matching ones."), EditorStyles.toolbarButton);
        EditorGUILayout.EndHorizontal();
    }

    void Links(Entry e)
    {
        usedBy.TryGetValue(e.Guid, out var users);
        var refs = e.Refs.Where(byGuid.ContainsKey).Select(g => byGuid[g]).ToList();
        if (refs.Count == 0 && (users == null || users.Count == 0)) return;
        if (refs.Count > 0) LinkLine("Dùng:", refs);
        if (users != null && users.Count > 0) LinkLine("Được dùng bởi:", users);
    }

    void LinkLine(string label, List<Entry> list)
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(label, EditorStyles.miniLabel, GUILayout.Width(80));
        foreach (var x in list.Take(8))
            if (GUILayout.Button(new GUIContent(x.Asset.name, x.Path), EditorStyles.miniButton, GUILayout.ExpandWidth(false))) Select(x);
        if (list.Count > 8) GUILayout.Label($"+{list.Count - 8}", EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
    }

    // ---------------------------------------------------------------- duplicate

    void OpenDuplicate(Entry e)
    {
        dupOpen = true;
        dupMessage = null;
        if (e.IdFolder != null)
        {
            var parent = Path.GetDirectoryName(Path.GetDirectoryName(e.Path)).Replace('\\', '/');
            var n = 2;
            while (AssetDatabase.IsValidFolder($"{parent}/{e.IdFolder}{n}")) n++;
            dupName = e.IdFolder + n;
        }
        else dupName = Path.GetFileNameWithoutExtension(AssetDatabase.GenerateUniqueAssetPath(e.Path));
    }

    void Duplicate(Entry e)
    {
        if (!string.IsNullOrEmpty(dupMessage)) EditorGUILayout.HelpBox(dupMessage, MessageType.Info);
        if (!dupOpen) return;
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
        GUILayout.Label(e.IdFolder != null ? $"Id mới (chép cả thư mục {e.IdFolder}):" : "Tên asset mới:", GUILayout.ExpandWidth(false));
        dupName = EditorGUILayout.TextField(dupName);
        var valid = !string.IsNullOrWhiteSpace(dupName) && dupName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        using (new EditorGUI.DisabledScope(!valid))
            if (GUILayout.Button("Tạo", GUILayout.Width(50))) { DoDuplicate(e, dupName.Trim()); GUIUtility.ExitGUI(); }
        if (GUILayout.Button("Huỷ", GUILayout.Width(50))) dupOpen = false;
        EditorGUILayout.EndHorizontal();
    }

    void DoDuplicate(Entry e, string name)
    {
        dupOpen = false;
        string newPath;
        if (e.IdFolder != null)
        {
            var folder = Path.GetDirectoryName(e.Path).Replace('\\', '/');
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            if (AssetDatabase.IsValidFolder($"{parent}/{name}"))
            {
                dupMessage = $"Đã có thư mục {parent}/{name}.";
                return;
            }
            AssetDatabase.CreateFolder(parent, name);
            newPath = null;
            foreach (var guid in AssetDatabase.FindAssets("", new[] { folder }))
            {
                var src = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(src) || Path.GetDirectoryName(src).Replace('\\', '/') != folder) continue;
                var file = Path.GetFileName(src);
                if (file.StartsWith(e.IdFolder, StringComparison.Ordinal)) file = name + file.Substring(e.IdFolder.Length);
                var dst = $"{parent}/{name}/{file}";
                AssetDatabase.CopyAsset(src, dst);
                if (src == e.Path) newPath = dst;
            }
            dupMessage = $"Đã chép {e.IdFolder} → {name}. Game chỉ dùng loại mới khi nó có trong GameConfig.Enemies (code) với Id \"{name}\".";
        }
        else
        {
            newPath = AssetDatabase.GenerateUniqueAssetPath($"{Path.GetDirectoryName(e.Path).Replace('\\', '/')}/{name}.asset");
            AssetDatabase.CopyAsset(e.Path, newPath);
            dupMessage = $"Đã tạo {newPath}.";
        }
        var message = dupMessage;
        BuildIndex();
        rowsCache = null;
        var copy = newPath != null ? entries.FirstOrDefault(x => x.Path == newPath && x.AnyOf == null) : null;
        if (copy != null) Select(copy);
        dupMessage = message; // Select clears it
    }

    // ---------------------------------------------------------------- selection, pins, keys

    // Select only e.
    void Select(Entry e, bool keepScroll = false)
    {
        if (e == null) return;
        if (selectedKey != e.Key || selectedKeys.Count > 1)
        {
            if (!keepScroll) detailScroll = Vector2.zero;
            dupOpen = false;
            dupMessage = null;
            showAllFields = false;
            selectNote = null;
            GUIUtility.keyboardControl = GUIUtility.keyboardControl != 0 && GUI.GetNameOfFocusedControl() == SearchControl ? GUIUtility.keyboardControl : 0;
        }
        selectedKey = e.Key;
        selectedKeys.Clear();
        selectedKeys.Add(e.Key);
        scrollToSelected = true;
        Repaint();
    }

    // Only assets of one type are selected together (a virtual entry such as Camera stays on its own).
    static string Kind(Entry e) => e.Asset == null ? "" : e.Asset.GetType().FullName + (e.AnyOf != null ? "#" + e.Key : "");

    bool CanJoin(Entry e) => detailEntry == null || selectedKey == null || Kind(e) == Kind(detailEntry);

    void OtherKind(Entry e)
    {
        var from = detailEntry != null ? detailEntry.TypeName : "";
        Select(e);
        selectNote = $"Chỉ chọn nhiều được các asset cùng loại: {e.TypeName} khác {from}, nên đã bắt đầu chọn lại từ {e.Asset.name}.";
    }

    // Ctrl+click.
    void ToggleInSelection(Entry e)
    {
        if (!CanJoin(e)) { OtherKind(e); return; }
        selectNote = null;
        dupOpen = false;
        if (selectedKeys.Contains(e.Key))
        {
            if (selectedKeys.Count == 1) return;
            selectedKeys.Remove(e.Key);
            if (selectedKey == e.Key) selectedKey = selectedKeys[0];
        }
        else
        {
            if (selectedKey == null) { Select(e); return; }
            selectedKeys.Add(e.Key);
        }
        rowsCache = null;
        Repaint();
    }

    // Shift+click: every entry of the same type between the active one and e, as the list shows them.
    void SelectRange(Entry e)
    {
        if (!CanJoin(e)) { OtherKind(e); return; }
        var list = VisibleEntries();
        var a = list.FindIndex(x => x.Key == selectedKey);
        var b = list.FindIndex(x => x.Key == e.Key);
        if (a < 0 || b < 0) { Select(e); return; }
        var kind = Kind(e);
        var range = list.GetRange(Mathf.Min(a, b), Mathf.Abs(a - b) + 1).Where(x => Kind(x) == kind).Select(x => x.Key);
        foreach (var k in range) if (!selectedKeys.Contains(k)) selectedKeys.Add(k);
        selectNote = null;
        dupOpen = false;
        rowsCache = null;
        Repaint();
    }

    void SelectMany(List<Entry> list, Entry active)
    {
        if (list.Count == 0) return;
        if (active == null || !list.Contains(active)) active = list[0];
        Select(active, true);
        foreach (var x in list) if (Kind(x) == Kind(active) && !selectedKeys.Contains(x.Key)) selectedKeys.Add(x.Key);
        rowsCache = null;
        Repaint();
    }

    // Entries as the list shows them (search applied, collapsed groups skipped), each once.
    List<Entry> VisibleEntries()
    {
        var seen = new HashSet<string>();
        return (rowsCache ?? new List<Row>()).Where(r => !r.Header && r.Entry.Asset != null && seen.Add(r.Entry.Key)).Select(r => r.Entry).ToList();
    }

    bool MatchesSearch(Entry e)
    {
        var tokens = Tokens();
        if (tokens.Length == 0) return true;
        var m = MatchFields(e, tokens, out var assetMatch);
        return assetMatch || (m != null && m.Count > 0);
    }

    // Every asset of e's type that the search lets through (collapsed groups included).
    List<Entry> SameKindVisible(Entry e)
    {
        var kind = Kind(e);
        return entries.Where(x => x.Asset != null && Kind(x) == kind && MatchesSearch(x)).ToList();
    }

    void TogglePin(Entry e)
    {
        if (!pins.Remove(e.Key)) pins.Add(e.Key);
        SaveSet(PinsPref, pins);
        rowsCache = null;
        Repaint();
    }

    void Keys()
    {
        var ev = Event.current;
        if (ev.type != EventType.KeyDown) return;
        if ((ev.control || ev.command) && ev.keyCode == KeyCode.F)
        {
            EditorGUI.FocusTextInControl(SearchControl);
            ev.Use();
            return;
        }
        var inSearch = GUI.GetNameOfFocusedControl() == SearchControl;
        if (inSearch && ev.keyCode == KeyCode.Escape)
        {
            search = "";
            GUI.FocusControl(null);
            ev.Use();
            return;
        }
        if (!inSearch && GUIUtility.keyboardControl != 0) return; // a field is being edited
        if ((ev.control || ev.command) && ev.keyCode == KeyCode.A && !inSearch) // in the search box Ctrl+A selects its text
        {
            if (detailEntry != null) SelectMany(SameKindVisible(detailEntry), detailEntry);
            ev.Use();
            return;
        }
        if (ev.keyCode != KeyCode.UpArrow && ev.keyCode != KeyCode.DownArrow) return;
        if (rowsCache == null) return;
        var list = VisibleEntries();
        if (list.Count == 0) return;
        var i = list.FindIndex(x => x.Key == selectedKey);
        i = ev.keyCode == KeyCode.DownArrow ? Mathf.Min(list.Count - 1, i + 1) : Mathf.Max(0, i < 0 ? 0 : i - 1);
        // Shift+↑/↓ grows the selection with the next asset of the same type; plain ↑/↓ selects one.
        if (ev.shift && detailEntry != null)
        {
            var kind = Kind(detailEntry);
            var step = ev.keyCode == KeyCode.DownArrow ? 1 : -1;
            var j = list.FindIndex(x => x.Key == selectedKey) + step;
            while (j >= 0 && j < list.Count && Kind(list[j]) != kind) j += step;
            if (j >= 0 && j < list.Count)
            {
                if (!selectedKeys.Contains(list[j].Key)) selectedKeys.Add(list[j].Key);
                selectedKey = list[j].Key; // the active one moves with the cursor
                scrollToSelected = true;
                rowsCache = null;
                Repaint();
            }
        }
        else Select(list[i]);
        ev.Use();
    }

    static HashSet<string> LoadSet(string key) =>
        new HashSet<string>(EditorPrefs.GetString(key, "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));

    static void SaveSet(string key, HashSet<string> set) => EditorPrefs.SetString(key, string.Join(";", set));

    void Styles()
    {
        if (rowLabel != null) return;
        rowLabel = new GUIStyle(EditorStyles.label) { clipping = TextClipping.Clip };
        tagStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight, clipping = TextClipping.Clip };
        tagStyle.normal.textColor = new Color(0.65f, 0.65f, 0.65f);
        matchStyle = new GUIStyle(EditorStyles.miniLabel) { clipping = TextClipping.Clip };
        matchStyle.normal.textColor = new Color(0.55f, 0.8f, 1f);
        headerStyle = new GUIStyle(EditorStyles.miniBoldLabel);
        titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, clipping = TextClipping.Clip };
    }
}
