using System;
using System.Collections.Generic;
using System.Reflection;
using Survivor;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

// Compact editor for a SpawnTimeline (menu Survivor/Spawn Timeline Editor, or double-click a timeline asset).
// Top: a time bar with the phases (bars, colored by their enemy types and weights), the events (markers, repeats as
// faint ticks, warning lead-in as a thin line) and the chapter's bosses. Drag a phase to move it, its edges to
// resize it, an event to change its time. Below: every phase and event as one short line sorted by time; the
// selected one is edited right beside it. Ctrl / Shift+click (list or bar) and Ctrl+A select several items of one kind:
// the panel then edits them together ("—" = values differ) and dragging moves them together. Everything goes through
// Undo and works in Play mode (the asset is live).
public sealed class SpawnTimelineWindow : EditorWindow
{
    enum Kind { None, Phase, Event }
    enum Drag { None, Move, ResizeFrom, ResizeTo, MoveEvent }

    struct Row
    {
        public Kind Kind;
        public int Index;
        public float Time;
    }

    [SerializeField] SpawnTimeline timeline;
    [SerializeField] bool locked;
    [SerializeField] int snapIndex = 1;
    [SerializeField] float listWidth = 380f;

    // Selection: several items of one kind (phases or events). selIndex = the one clicked last (the "primary": the
    // detail panel shows its values, where the others differ the field shows "—").
    Kind selKind;
    int selIndex = -1;
    readonly List<int> sel = new List<int>();
    int anchor = -1; // Shift+click selects from here
    SerializedObject so;
    ChapterData chapter;
    SpawnTimeline chapterFor;
    GameConfig config;
    Vector2 listScroll, detailScroll;
    bool showProblems = true;
    List<Row> rowsCache;
    Kind detailKind;
    int detailIndex = -1;
    readonly List<int> detailSel = new List<int>();
    List<string> problemsCache = new List<string>();
    bool sortedCache = true;

    // Dragging on the time bar: every selected item moves by the same amount (resizing: only the grabbed phase).
    Drag drag;
    float dragT0;
    bool dragMoved;
    int collapseTo = -1; // plain click on an item of a multi-selection: select only it if the mouse did not move
    readonly Dictionary<int, Vector2> dragStart = new Dictionary<int, Vector2>(); // index -> (From / Time, To)
    Rect barRect;

    // Play mode: the running game's clock.
    UnityEngine.Object statsScope;
    object statsObject;
    PropertyInfo elapsedProperty;

    static readonly float[] Snaps = { 1f, 5f, 10f, 15f, 30f };
    static readonly string[] SnapLabels = { "Bước 1s", "Bước 5s", "Bước 10s", "Bước 15s", "Bước 30s" };
    static readonly string[] PatternShort = { "Rải rác", "Vòng vây", "Bức tường", "Cụm", "Đàn bay" };

    const float RulerH = 16f, BossH = 14f, PhaseH = 34f, EventH = 40f, LanePad = 3f;

    GUIStyle barLabel, timeStyle;

    [MenuItem("Survivor/Spawn Timeline Editor")]
    public static void Open() => GetWindow<SpawnTimelineWindow>("Spawn Timeline").Show();

    [MenuItem("CONTEXT/SpawnTimeline/Open in Spawn Timeline Editor")]
    static void OpenFromContext(MenuCommand cmd) => OpenFor(cmd.context as SpawnTimeline);

    // Double-clicking a SpawnTimeline asset opens it here.
    [OnOpenAsset]
    static bool OnOpenAsset(int instanceId, int line)
    {
#pragma warning disable CS0618 // InstanceIDToObject: [OnOpenAsset] still hands us an instance id
        var t = EditorUtility.InstanceIDToObject(instanceId) as SpawnTimeline;
#pragma warning restore CS0618
        if (t == null) return false;
        OpenFor(t);
        return true;
    }

    public static void OpenFor(SpawnTimeline t)
    {
        var w = GetWindow<SpawnTimelineWindow>("Spawn Timeline");
        w.SetTimeline(t);
        w.Show();
    }

    void OnEnable()
    {
        wantsMouseMove = false;
        chapterFor = null; // look the chapter up again (also after a script reload)
        rowsCache = null;
        Undo.undoRedoPerformed += OnUndoRedo;
        if (timeline == null) SetTimeline(FromSelection() ?? DefaultTimeline());
    }

    void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

    void OnUndoRedo()
    {
        so?.Update();
        ClampSelection();
        Repaint();
    }

    void OnSelectionChange()
    {
        if (locked) return;
        var t = FromSelection();
        if (t != null && t != timeline)
        {
            SetTimeline(t);
            Repaint();
        }
    }

    // Keep the play-head moving.
    void Update()
    {
        if (Application.isPlaying && timeline != null) Repaint();
    }

    static SpawnTimeline FromSelection()
    {
        var o = Selection.activeObject;
        if (o is SpawnTimeline t) return t;
        if (o is ChapterData c && c.Timeline != null) return c.Timeline;
        return null;
    }

    static SpawnTimeline DefaultTimeline()
    {
        var home = HomeSettings.LoadOrDefault();
        if (home.Chapters != null)
            foreach (var c in home.Chapters)
                if (c != null && c.Timeline != null) return c.Timeline;
        return Resources.Load<SpawnTimeline>("SpawnTimeline");
    }

    void SetTimeline(SpawnTimeline t)
    {
        timeline = t;
        so = t != null ? new SerializedObject(t) : null;
        selKind = Kind.None;
        selIndex = -1;
        sel.Clear();
        anchor = -1;
        chapterFor = null;
    }

    // ---------------------------------------------------------------- GUI

    void OnGUI()
    {
        if (config == null) config = new GameConfig();
        Styles();
        if (timeline != null) FindChapter();
        Toolbar();
        if (timeline == null)
        {
            EditorGUILayout.HelpBox("Chọn một SpawnTimeline (ô ở trên, hoặc chọn asset / ChapterData trong Project).", MessageType.Info);
            return;
        }
        if (so == null || so.targetObject != timeline) so = new SerializedObject(timeline);
        so.Update();
        ClampSelection();
        // What decides the layout (rows, the edited item, the warnings) is taken on Layout only, so a click or drag
        // that changes it mid-event does not break IMGUI's Layout / Repaint pairing; the next frame shows the change.
        if (Event.current.type == EventType.Layout || rowsCache == null)
        {
            rowsCache = Rows();
            detailKind = selKind;
            detailIndex = selIndex;
            detailSel.Clear();
            detailSel.AddRange(sel);
            problemsCache = timeline.Problems(chapter != null ? chapter.SurviveSeconds : 600f, withRests: true);
            sortedCache = IsSorted();
        }

        TimeBar();
        Buttons();
        Problems();

        EditorGUILayout.BeginHorizontal();
        List();
        Splitter();
        Detail();
        EditorGUILayout.EndHorizontal();

        Keys();
    }

    void Toolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        EditorGUI.BeginChangeCheck();
        var t = (SpawnTimeline)EditorGUILayout.ObjectField(timeline, typeof(SpawnTimeline), false, GUILayout.Width(220));
        if (EditorGUI.EndChangeCheck()) SetTimeline(t);
        if (chapter != null) GUILayout.Label($"{chapter.name} · {Fmt(chapter.SurviveSeconds)}", EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        if (Application.isPlaying) GUILayout.Label(PlayTime() is float pt ? $"▶ {Fmt(pt)}" : "▶", EditorStyles.miniBoldLabel);
        snapIndex = EditorGUILayout.Popup(snapIndex, SnapLabels, EditorStyles.toolbarPopup, GUILayout.Width(80));
        locked = GUILayout.Toggle(locked, new GUIContent("Khoá", "Locked: keep this timeline when the selection changes."),
            EditorStyles.toolbarButton, GUILayout.Width(44));
        using (new EditorGUI.DisabledScope(timeline == null || !EditorUtility.IsDirty(timeline)))
            if (GUILayout.Button("Lưu", EditorStyles.toolbarButton, GUILayout.Width(40))) AssetDatabase.SaveAssetIfDirty(timeline);
        EditorGUILayout.EndHorizontal();
    }

    // ---------------------------------------------------------------- time bar

    float Duration()
    {
        var d = chapter != null ? chapter.SurviveSeconds : 600f;
        foreach (var p in timeline.Phases) if (p != null) d = Mathf.Max(d, p.Endless ? p.From + 60f : p.To);
        foreach (var e in timeline.Events) if (e != null) d = Mathf.Max(d, e.Time);
        return Mathf.Ceil((d + 20f) / 30f) * 30f;
    }

    float X(float t) => barRect.x + t / Duration() * barRect.width;
    float T(float x) => (x - barRect.x) / barRect.width * Duration();
    float Snap(float t) => Mathf.Max(0f, Mathf.Round(t / Snaps[snapIndex]) * Snaps[snapIndex]);

    void TimeBar()
    {
        var total = RulerH + BossH + PhaseH + EventH + LanePad * 3;
        var outer = GUILayoutUtility.GetRect(10, total + 6, GUILayout.ExpandWidth(true));
        outer = new Rect(outer.x + 6, outer.y + 3, outer.width - 12, outer.height - 6);
        barRect = outer;
        EditorGUI.DrawRect(outer, new Color(0.14f, 0.14f, 0.14f));

        var ruler = new Rect(outer.x, outer.y, outer.width, RulerH);
        var bossLane = new Rect(outer.x, ruler.yMax + LanePad, outer.width, BossH);
        var phaseLane = new Rect(outer.x, bossLane.yMax + LanePad, outer.width, PhaseH);
        var eventLane = new Rect(outer.x, phaseLane.yMax + LanePad, outer.width, EventH);

        Ruler(ruler, outer);
        EditorGUI.DrawRect(phaseLane, new Color(0.19f, 0.19f, 0.19f));
        EditorGUI.DrawRect(eventLane, new Color(0.17f, 0.17f, 0.17f));
        var survive = chapter != null ? chapter.SurviveSeconds : 0f;
        if (survive > 0f) EditorGUI.DrawRect(new Rect(X(survive), outer.y, 2, outer.height), new Color(0.3f, 0.9f, 0.4f, 0.8f));

        Bosses(bossLane, outer);
        var phaseRects = PhaseBars(phaseLane);
        var eventRects = EventMarkers(eventLane);

        if (PlayTime() is float now)
            EditorGUI.DrawRect(new Rect(X(now) - 1, outer.y, 2, outer.height), Color.white);

        BarMouse(outer, phaseLane, eventLane, phaseRects, eventRects);
    }

    void Ruler(Rect ruler, Rect outer)
    {
        var dur = Duration();
        var pxPerSec = outer.width / dur;
        var step = pxPerSec * 30f >= 40f ? 30f : pxPerSec * 60f >= 40f ? 60f : 120f;
        for (var t = 0f; t <= dur + 0.01f; t += step)
        {
            var x = X(t);
            var major = Mathf.Approximately(t % 60f, 0f);
            EditorGUI.DrawRect(new Rect(x, ruler.y, 1, outer.height), new Color(1, 1, 1, major ? 0.12f : 0.05f));
            if (major || step < 60f) GUI.Label(new Rect(x + 2, ruler.y, 40, RulerH), Fmt(t), EditorStyles.miniLabel);
        }
    }

    void Bosses(Rect lane, Rect outer)
    {
        var schedule = chapter != null && chapter.Bosses != null ? chapter.Bosses : null;
        if (schedule == null || schedule.Bosses == null) return;
        foreach (var b in schedule.Bosses)
        {
            var x = X(b.Time);
            EditorGUI.DrawRect(new Rect(x - 1, lane.y, 3, outer.yMax - lane.y), new Color(1f, 0.25f, 0.25f, 0.85f));
            var c = new GUIContent($"BOSS {b.BossId} {Fmt(b.Time)}", "From the chapter's Boss Schedule (edit it there).");
            var w = EditorStyles.miniBoldLabel.CalcSize(c).x;
            GUI.Label(new Rect(Mathf.Min(x + 3, outer.xMax - w), lane.y - 1, w, BossH), c, EditorStyles.miniBoldLabel);
        }
    }

    Dictionary<int, Rect> PhaseBars(Rect lane)
    {
        var rects = new Dictionary<int, Rect>();
        for (var i = 0; i < timeline.Phases.Count; i++)
        {
            var p = timeline.Phases[i];
            if (p == null) continue;
            var end = p.Endless ? Duration() : Mathf.Max(p.To, p.From + 0.5f);
            var r = new Rect(X(p.From), lane.y + 2, Mathf.Max(3f, X(end) - X(p.From)), lane.height - 4);
            rects[i] = r;

            // Vertical stripes: one per enemy type, as tall as its weight share.
            var total = 0f;
            foreach (var e in p.Enemies) if (e != null && e.Weight > 0f) total += e.Weight;
            if (total <= 0f) EditorGUI.DrawRect(r, new Color(0.35f, 0.1f, 0.1f));
            else
            {
                var y = r.y;
                foreach (var e in p.Enemies)
                {
                    if (e == null || e.Weight <= 0f) continue;
                    var h = r.height * e.Weight / total;
                    EditorGUI.DrawRect(new Rect(r.x, y, r.width, h), Dim(EnemyColor(e.Enemy), 0.75f));
                    y += h;
                }
            }
            EditorGUI.DrawRect(new Rect(r.x, r.y, 1, r.height), new Color(0, 0, 0, 0.8f));
            if (IsSelected(Kind.Phase, i)) Outline(r, i == selIndex ? Color.white : new Color(0.75f, 0.85f, 1f), 2);
            else EditorGUIUtility.AddCursorRect(r, MouseCursor.Pan);
            EditorGUIUtility.AddCursorRect(new Rect(r.x - 3, r.y, 6, r.height), MouseCursor.ResizeHorizontal);
            if (!p.Endless) EditorGUIUtility.AddCursorRect(new Rect(r.xMax - 3, r.y, 6, r.height), MouseCursor.ResizeHorizontal);
            if (r.width > 24f)
                GUI.Label(new Rect(r.x + 3, r.y, r.width - 4, r.height),
                    new GUIContent(string.IsNullOrEmpty(p.Note) ? RateText(p) : p.Note + "\n" + RateText(p), PhaseTooltip(p)), barLabel);
            else GUI.Label(r, new GUIContent("", PhaseTooltip(p)));
        }
        return rects;
    }

    Dictionary<int, Rect> EventMarkers(Rect lane)
    {
        var rects = new Dictionary<int, Rect>();
        var order = new List<int>();
        for (var i = 0; i < timeline.Events.Count; i++) if (timeline.Events[i] != null) order.Add(i);
        order.Sort((a, b) => timeline.Events[a].Time.CompareTo(timeline.Events[b].Time));
        const int rowsMax = 3;
        var rowH = (lane.height - 4) / rowsMax;
        var rowEnd = new float[rowsMax];
        for (var k = 0; k < rowsMax; k++) rowEnd[k] = float.NegativeInfinity;
        var dur = Duration();

        foreach (var i in order)
        {
            var e = timeline.Events[i];
            var x = X(e.Time);
            var row = 0;
            for (var k = 0; k < rowsMax; k++) if (rowEnd[k] < x - 2f) { row = k; break; } else if (k == rowsMax - 1) row = i % rowsMax;
            var size = e.Elite ? 12f : 10f;
            var r = new Rect(x - size / 2, lane.y + 2 + row * rowH + (rowH - size) / 2, size, size);
            rowEnd[row] = r.xMax;
            rects[i] = r;

            var c = EnemyColor(e.Enemy == TimelineEnemy.Auto ? TimelineEnemy.CuaCon : e.Enemy);
            // Repeats: faint ticks.
            if (e.RepeatEvery > 0f)
            {
                var times = e.RepeatTimes > 0 ? e.RepeatTimes : int.MaxValue;
                var t = e.Time + e.RepeatEvery;
                for (var n = 0; n < times && t <= dur; n++, t += e.RepeatEvery)
                    EditorGUI.DrawRect(new Rect(X(t) - 1, r.y + 1, 2, r.height - 2), Dim(c, 0.55f));
            }
            // Warning lead-in.
            if (e.WarningTime > 0f && e.ShowWarningUI && timeline.ShowWarnings)
                EditorGUI.DrawRect(new Rect(X(e.Time - e.WarningTime), r.center.y - 1, x - X(e.Time - e.WarningTime), 2),
                    new Color(1f, 0.6f, 0.2f, 0.9f));
            EditorGUI.DrawRect(r, c);
            if (e.Elite) Outline(r, new Color(1f, 0.85f, 0.2f), 2);
            if (IsSelected(Kind.Event, i)) Outline(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Color.white, 2);
            GUI.Label(r, new GUIContent("", EventTooltip(e)));
            EditorGUIUtility.AddCursorRect(r, MouseCursor.ResizeHorizontal);
        }
        return rects;
    }

    void BarMouse(Rect outer, Rect phaseLane, Rect eventLane, Dictionary<int, Rect> phaseRects, Dictionary<int, Rect> eventRects)
    {
        var id = GUIUtility.GetControlID(FocusType.Passive);
        var ev = Event.current;
        switch (ev.GetTypeForControl(id))
        {
            case EventType.MouseDown:
                if (!outer.Contains(ev.mousePosition)) break;
                var m = ev.mousePosition;
                var toggle = ev.control || ev.command;
                // Events first (small, drawn on top of their lane).
                foreach (var kv in eventRects)
                    if (Grow(kv.Value, 3).Contains(m))
                    {
                        if (ItemMouseDown(Kind.Event, kv.Key, ev, toggle)) { ev.Use(); return; }
                        BeginDrag(Drag.MoveEvent, m, id);
                        ev.Use();
                        return;
                    }
                if (phaseLane.Contains(m))
                {
                    // Pick the phase under the mouse; edges within 4 px resize.
                    var hit = -1;
                    var mode = Drag.None;
                    foreach (var kv in phaseRects)
                    {
                        var r = kv.Value;
                        var p = timeline.Phases[kv.Key];
                        if (Mathf.Abs(m.x - r.x) <= 4f) { hit = kv.Key; mode = Drag.ResizeFrom; }
                        else if (!p.Endless && Mathf.Abs(m.x - r.xMax) <= 4f) { hit = kv.Key; mode = Drag.ResizeTo; }
                        else if (r.Contains(m) && mode == Drag.None) { hit = kv.Key; mode = Drag.Move; }
                    }
                    if (hit >= 0)
                    {
                        if (ItemMouseDown(Kind.Phase, hit, ev, toggle)) { ev.Use(); return; }
                        BeginDrag(mode, m, id);
                        ev.Use();
                        return;
                    }
                    if (ev.button == 1 || ev.clickCount == 2) { EmptyMenu(Snap(T(m.x)), ev.button == 1 ? Kind.None : Kind.Phase); ev.Use(); }
                    return;
                }
                if (eventLane.Contains(m) && (ev.button == 1 || ev.clickCount == 2))
                {
                    EmptyMenu(Snap(T(m.x)), ev.button == 1 ? Kind.None : Kind.Event);
                    ev.Use();
                }
                break;

            case EventType.MouseDrag:
                if (GUIUtility.hotControl != id || drag == Drag.None) break;
                var t = T(ev.mousePosition.x);
                dragMoved = true;
                if (drag == Drag.MoveEvent || drag == Drag.Move)
                {
                    // The grabbed item snaps; the others keep their distance to it. Nothing goes below 0 s.
                    if (!dragStart.TryGetValue(selIndex, out var grabbed)) break;
                    var delta = Snap(grabbed.x + t - dragT0) - grabbed.x;
                    var min = float.MaxValue;
                    foreach (var kv in dragStart) min = Mathf.Min(min, kv.Value.x);
                    delta = Mathf.Max(delta, -min);
                    foreach (var kv in dragStart)
                    {
                        if (drag == Drag.MoveEvent)
                        {
                            if (Valid(Kind.Event, kv.Key)) timeline.Events[kv.Key].Time = kv.Value.x + delta;
                        }
                        else if (Valid(Kind.Phase, kv.Key))
                        {
                            var p = timeline.Phases[kv.Key];
                            p.From = kv.Value.x + delta;
                            if (!p.Endless) p.To = kv.Value.y + delta;
                        }
                    }
                }
                else if (Valid(Kind.Phase, selIndex))
                {
                    var p = timeline.Phases[selIndex];
                    if (drag == Drag.ResizeFrom) p.From = Mathf.Min(Snap(t), p.Endless ? float.MaxValue : p.To - Snaps[snapIndex]);
                    else if (drag == Drag.ResizeTo) p.To = Mathf.Max(Snap(t), p.From + Snaps[snapIndex]);
                }
                EditorUtility.SetDirty(timeline);
                so.Update();
                ev.Use();
                break;

            case EventType.MouseUp:
                if (GUIUtility.hotControl != id) break;
                GUIUtility.hotControl = 0;
                if (!dragMoved && collapseTo >= 0) Select(selKind, collapseTo);
                collapseTo = -1;
                drag = Drag.None;
                dragStart.Clear();
                ev.Use();
                break;
        }
    }

    // Mouse down on an item of the time bar. True = handled here (menu, Ctrl / Shift selection, double-click): no drag.
    bool ItemMouseDown(Kind kind, int index, Event ev, bool toggle)
    {
        if (ev.button == 1)
        {
            if (!IsSelected(kind, index)) Select(kind, index);
            ItemMenu();
            return true;
        }
        if (toggle || ev.shift)
        {
            Click(kind, index, toggle, ev.shift);
            return true;
        }
        if (ev.clickCount == 2) return true;
        collapseTo = -1;
        if (IsSelected(kind, index) && sel.Count > 1)
        {
            selIndex = index; // keep the group so it can be dragged together
            collapseTo = index;
        }
        else Select(kind, index);
        return false;
    }

    void BeginDrag(Drag mode, Vector2 mouse, int id)
    {
        drag = mode;
        dragT0 = T(mouse.x);
        dragMoved = false;
        dragStart.Clear();
        foreach (var i in sel)
        {
            if (selKind == Kind.Event && Valid(Kind.Event, i)) dragStart[i] = new Vector2(timeline.Events[i].Time, 0f);
            else if (selKind == Kind.Phase && Valid(Kind.Phase, i)) dragStart[i] = new Vector2(timeline.Phases[i].From, timeline.Phases[i].To);
        }
        Undo.RecordObject(timeline, sel.Count > 1 ? "Move timeline items" : "Move timeline item");
        GUIUtility.hotControl = id;
    }

    // ---------------------------------------------------------------- buttons, problems

    void Buttons()
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(6);
        if (GUILayout.Button(new GUIContent("+ Giai đoạn", "Add a phase after the last one (double-click the phase lane to add one at a time)."), GUILayout.Width(90)))
            AddPhase(NextPhaseStart());
        if (GUILayout.Button(new GUIContent("+ Sự kiện", "Add an event (double-click the event lane to add one at a time)."), GUILayout.Width(80)))
            AddEvent(NewEventTime());
        using (new EditorGUI.DisabledScope(selKind == Kind.None))
        {
            if (GUILayout.Button(new GUIContent("Nhân bản", "Duplicate the selection (Ctrl+D)."), GUILayout.Width(70))) Duplicate();
            if (GUILayout.Button(new GUIContent("Xoá", "Delete the selection (Delete)."), GUILayout.Width(44))) Delete();
        }
        GUILayout.Space(10);
        var enabled = so.FindProperty("Enabled");
        var warnings = so.FindProperty("ShowWarnings");
        var hordes = so.FindProperty("ReplaceAutoHordes");
        enabled.boolValue = EditorGUILayout.ToggleLeft(new GUIContent("Bật sự kiện", enabled.tooltip), enabled.boolValue, GUILayout.Width(95));
        warnings.boolValue = EditorGUILayout.ToggleLeft(new GUIContent("Hiện cảnh báo", warnings.tooltip), warnings.boolValue, GUILayout.Width(105));
        hordes.boolValue = EditorGUILayout.ToggleLeft(new GUIContent("Tắt horde tự động", hordes.tooltip), hordes.boolValue, GUILayout.Width(130));
        if (so.ApplyModifiedProperties()) Repaint();
        GUILayout.FlexibleSpace();
        if (!sortedCache && GUILayout.Button(new GUIContent("Sắp xếp list", "Reorder the stored lists by time (the view below is always sorted). For overlapping phases the first one in the list wins."), GUILayout.Width(90)))
            SortStored();
        GUILayout.Space(6);
        EditorGUILayout.EndHorizontal();
    }

    void Problems()
    {
        var list = problemsCache;
        if (list.Count == 0) return;
        showProblems = EditorGUILayout.Foldout(showProblems, $"Cảnh báo ({list.Count})", true);
        if (showProblems) EditorGUILayout.HelpBox(string.Join("\n", list), MessageType.Warning);
    }

    // ---------------------------------------------------------------- list

    List<Row> Rows()
    {
        var rows = new List<Row>();
        for (var i = 0; i < timeline.Phases.Count; i++)
            if (timeline.Phases[i] != null) rows.Add(new Row { Kind = Kind.Phase, Index = i, Time = timeline.Phases[i].From });
        for (var i = 0; i < timeline.Events.Count; i++)
            if (timeline.Events[i] != null) rows.Add(new Row { Kind = Kind.Event, Index = i, Time = timeline.Events[i].Time });
        rows.Sort((a, b) => a.Time != b.Time ? a.Time.CompareTo(b.Time) : a.Kind != b.Kind ? (a.Kind == Kind.Phase ? -1 : 1) : a.Index.CompareTo(b.Index));
        return rows;
    }

    void List()
    {
        listScroll = EditorGUILayout.BeginScrollView(listScroll, GUILayout.Width(listWidth));
        foreach (var row in rowsCache)
        {
            if (!Valid(row.Kind, row.Index)) { GUILayoutUtility.GetRect(10, 20); continue; }
            var selected = IsSelected(row.Kind, row.Index);
            var r = GUILayoutUtility.GetRect(10, 20, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, selected ? new Color(0.17f, 0.36f, 0.53f) : new Color(1f, 1f, 1f, row.Index % 2 == 0 ? 0.03f : 0f));
                EditorGUI.DrawRect(new Rect(r.x + 2, r.y + 4, 4, r.height - 8),
                    row.Kind == Kind.Phase ? new Color(0.4f, 0.7f, 1f) : new Color(1f, 0.65f, 0.25f));
            }
            string time, text;
            Color dot;
            if (row.Kind == Kind.Phase)
            {
                var p = timeline.Phases[row.Index];
                time = Fmt(p.From) + "–" + (p.Endless ? "∞" : Fmt(p.To));
                text = Join(p.Note, EnemyList(p) + " · " + RateText(p));
                dot = p.Enemies.Count > 0 && p.Enemies[0] != null ? EnemyColor(p.Enemies[0].Enemy) : Color.gray;
            }
            else
            {
                var e = timeline.Events[row.Index];
                time = Fmt(e.Time);
                text = Join(e.Note, EventSummary(e));
                dot = EnemyColor(e.Enemy == TimelineEnemy.Auto ? TimelineEnemy.CuaCon : e.Enemy);
            }
            GUI.Label(new Rect(r.x + 10, r.y + 2, 74, r.height), time, timeStyle);
            EditorGUI.DrawRect(new Rect(r.x + 86, r.y + 6, 8, 8), dot);
            GUI.Label(new Rect(r.x + 98, r.y + 2, r.width - 100, r.height), new GUIContent(text, text), EditorStyles.label);
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && r.Contains(ev.mousePosition))
            {
                if (ev.button == 1)
                {
                    if (!IsSelected(row.Kind, row.Index)) Select(row.Kind, row.Index);
                    ItemMenu();
                }
                else Click(row.Kind, row.Index, ev.control || ev.command, ev.shift);
                ev.Use();
            }
        }
        GUILayout.Space(6);
        EditorGUILayout.EndScrollView();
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
            listWidth = Mathf.Clamp(listWidth + ev.delta.x, 200f, position.width - 260f);
            ev.Use();
        }
        else if (ev.type == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; ev.Use(); }
    }

    // ---------------------------------------------------------------- detail

    void Detail()
    {
        detailScroll = EditorGUILayout.BeginScrollView(detailScroll);
        var list = detailKind == Kind.None ? null : so.FindProperty(detailKind == Kind.Phase ? "Phases" : "Events");
        var targets = new List<int>();
        if (list != null)
            foreach (var i in detailSel)
                if (Valid(detailKind, i) && i < list.arraySize) targets.Add(i);
        if (targets.Count == 0)
        {
            EditorGUILayout.HelpBox(
                "Chọn một dòng (hoặc một thanh / điểm trên thanh thời gian) để sửa.\n" +
                "• Ctrl+click chọn thêm / bỏ chọn, Shift+click chọn một dải, Ctrl+A chọn tất cả cùng loại. " +
                "Chỉ chọn nhiều được các mục cùng loại (toàn giai đoạn hoặc toàn sự kiện).\n" +
                "• Kéo thanh giai đoạn để dời, kéo mép để đổi đầu / cuối; kéo điểm sự kiện để đổi giây. Kéo một mục đang chọn = dời cả nhóm.\n" +
                "• Nhấp đúp vào làn trống để thêm ở đúng giây đó; chuột phải để có menu.\n" +
                "• Ctrl+D nhân bản, Delete xoá, Ctrl+Z hoàn tác. Sửa được cả khi đang Play.", MessageType.None);
            EditorGUILayout.EndScrollView();
            return;
        }
        var primary = targets.Contains(detailIndex) ? detailIndex : targets[targets.Count - 1];
        var multi = targets.Count > 1;
        var prop = list.GetArrayElementAtIndex(primary);
        var title = detailKind == Kind.Phase ? "Giai đoạn (quái thường)" : "Sự kiện";
        EditorGUILayout.LabelField(multi ? $"{title} — {targets.Count} mục đã chọn" : title, EditorStyles.boldLabel);
        if (multi)
            EditorGUILayout.HelpBox("Ô hiện “—” = các mục khác nhau. Sửa một ô sẽ ghi giá trị đó cho tất cả mục đã chọn (một lần Undo).",
                MessageType.None);

        var pattern = detailKind == Kind.Event ? timeline.Events[primary].Pattern : TimelinePattern.Scatter;
        if (multi && detailKind == Kind.Event)
            foreach (var i in targets)
                if (timeline.Events[i].Pattern != pattern)
                {
                    EditorGUILayout.HelpBox("Các sự kiện có kiểu (Pattern) khác nhau: chỉ hiện các ô của kiểu " +
                        PatternShort[(int)pattern] + " (mục bấm sau cùng).", MessageType.Info);
                    break;
                }

        var oldWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 130f;
        var endless = detailKind == Kind.Phase && timeline.Phases[primary].Endless;
        var before = detailKind == Kind.Phase ? JsonUtility.ToJson(timeline.Phases[primary]) : JsonUtility.ToJson(timeline.Events[primary]);
        var changed = new List<string>();
        var it = prop.Copy();
        var end = prop.GetEndProperty();
        var enter = true;
        while (it.NextVisible(enter) && !SerializedProperty.EqualContents(it, end))
        {
            enter = false;
            if (!Shown(it.name, pattern, it, prop, endless)) continue;
            var mixed = false;
            if (multi)
                foreach (var i in targets)
                    if (i != primary && !SerializedProperty.DataEquals(it, list.GetArrayElementAtIndex(i).FindPropertyRelative(it.name)))
                    {
                        mixed = true;
                        break;
                    }
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            if (it.name == "From" || it.name == "To" || it.name == "Time") TimeField(it);
            else EditorGUILayout.PropertyField(it, true);
            if (EditorGUI.EndChangeCheck()) changed.Add(it.name);
            EditorGUI.showMixedValue = false;
            if (mixed && it.isArray && it.propertyType == SerializedPropertyType.Generic)
                EditorGUILayout.HelpBox("Danh sách này khác nhau giữa các mục: đang hiện của mục bấm sau cùng; sửa nó sẽ ghi đè cho tất cả.",
                    MessageType.None);
        }
        EditorGUIUtility.labelWidth = oldWidth;

        if (multi && changed.Count > 0)
        {
            var group = Undo.GetCurrentGroup();
            so.ApplyModifiedProperties();
            Undo.RecordObject(timeline, "Edit timeline items");
            if (detailKind == Kind.Phase) CopyFields(timeline.Phases, primary, targets, changed, before);
            else CopyFields(timeline.Events, primary, targets, changed, before);
            Undo.CollapseUndoOperations(group);
            EditorUtility.SetDirty(timeline);
            so.Update();
            Repaint();
        }
        else if (so.ApplyModifiedProperties()) Repaint();
        EditorGUILayout.EndScrollView();
    }

    // Writes the fields just edited on `primary` to every other selected item. A field counts only if its value really
    // changed (opening a list's foldout also reports a change, and must not overwrite the others' lists).
    static void CopyFields<TItem>(List<TItem> items, int primary, List<int> targets, List<string> fields, string beforeJson)
    {
        var src = items[primary];
        foreach (var name in fields)
        {
            var f = typeof(TItem).GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f == null) continue;
            var probe = JsonUtility.FromJson<TItem>(beforeJson);
            f.SetValue(probe, f.GetValue(Clone(src)));
            if (JsonUtility.ToJson(probe) == beforeJson) continue;
            foreach (var i in targets)
                if (i != primary) f.SetValue(items[i], f.GetValue(Clone(src))); // a fresh copy each: lists are not shared
        }
    }

    // Mirrors the Odin ShowIf / HideIf on TimelineEvent / SpawnPhase: only the fields the pattern uses.
    static bool Shown(string field, TimelinePattern pattern, SerializedProperty it, SerializedProperty parent, bool endless)
    {
        var wall = pattern == TimelinePattern.Wall;
        var wallOrCluster = wall || pattern == TimelinePattern.Cluster;
        switch (field)
        {
            case "Side": return pattern != TimelinePattern.Encircle && pattern != TimelinePattern.Scatter;
            case "Distance": return pattern != TimelinePattern.Swarm;
            case "Spacing":
            case "March": return wallOrCluster;
            case "Rows": return wall;
            case "MarchSpeed": return wallOrCluster && parent.FindPropertyRelative("March").boolValue;
            case "RateEnd": return !endless;
            case "Area": return pattern != TimelinePattern.Swarm && !(wallOrCluster && parent.FindPropertyRelative("March").boolValue);
            default: return true;
        }
    }

    // Seconds, typed as "150" or "2:30".
    static void TimeField(SerializedProperty p)
    {
        var label = new GUIContent(ObjectNames.NicifyVariableName(p.name) + (p.name == "To" ? " (0 = ∞)" : ""), p.tooltip);
        EditorGUI.BeginChangeCheck();
        var text = EditorGUILayout.DelayedTextField(label, Fmt(p.floatValue) + "  (" + p.floatValue.ToString("0.##") + "s)");
        if (EditorGUI.EndChangeCheck() && TryParseTime(text, out var v)) p.floatValue = Mathf.Max(0f, v);
    }

    static bool TryParseTime(string s, out float v)
    {
        v = 0f;
        s = s.Trim();
        var paren = s.IndexOf('(');
        if (paren > 0) s = s.Substring(0, paren).Trim();
        s = s.TrimEnd('s', 'S').Trim();
        var colon = s.IndexOf(':');
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var style = System.Globalization.NumberStyles.Float;
        if (colon < 0) return float.TryParse(s, style, inv, out v);
        if (!int.TryParse(s.Substring(0, colon), out var min)) return false;
        if (!float.TryParse(s.Substring(colon + 1), style, inv, out var sec)) return false;
        v = min * 60f + sec;
        return true;
    }

    // ---------------------------------------------------------------- editing

    float NextPhaseStart()
    {
        var t = 0f;
        foreach (var p in timeline.Phases) if (p != null) t = Mathf.Max(t, p.Endless ? p.From + 60f : p.To);
        return t;
    }

    float NewEventTime()
    {
        if (PlayTime() is float now) return Snap(now + 10f);
        if (Valid(Kind.Event, selIndex) && selKind == Kind.Event) return timeline.Events[selIndex].Time + 30f;
        var t = 0f;
        foreach (var e in timeline.Events) if (e != null) t = Mathf.Max(t, e.Time);
        return t + 30f;
    }

    void AddPhase(float from)
    {
        Undo.RecordObject(timeline, "Add timeline phase");
        // Copy the enemy types / rates of the phase just before it, so a new phase starts as a sensible continuation.
        SpawnPhase before = null;
        foreach (var p in timeline.Phases) if (p != null && p.From <= from && (before == null || p.From >= before.From)) before = p;
        var phase = before != null ? Clone(before) : new SpawnPhase();
        phase.Note = "";
        phase.From = from;
        phase.To = from + 60f;
        if (before != null) phase.RateStart = before.Endless ? before.RateStart : before.RateEnd;
        timeline.Phases.Add(phase);
        Changed(Kind.Phase, timeline.Phases.Count - 1);
    }

    void AddEvent(float time)
    {
        Undo.RecordObject(timeline, "Add timeline event");
        var e = new TimelineEvent { Note = "", Time = time, ShowWarningUI = false, WarningSound = false, WarningTime = 0f };
        timeline.Events.Add(e);
        Changed(Kind.Event, timeline.Events.Count - 1);
    }

    // The selected indices that still exist, in time order.
    List<int> SelectedInOrder()
    {
        var list = new List<int>();
        foreach (var i in sel) if (Valid(selKind, i)) list.Add(i);
        if (selKind == Kind.Phase) list.Sort((a, b) => timeline.Phases[a].From.CompareTo(timeline.Phases[b].From));
        else list.Sort((a, b) => timeline.Events[a].Time.CompareTo(timeline.Events[b].Time));
        return list;
    }

    // Copies the whole selection right after itself (a block of phases follows the block; events shift past the last
    // one) and selects the copies.
    void Duplicate()
    {
        var items = SelectedInOrder();
        if (items.Count == 0) return;
        Undo.RecordObject(timeline, items.Count > 1 ? "Duplicate timeline items" : "Duplicate timeline item");
        var added = new List<int>();
        if (selKind == Kind.Phase)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (var i in items)
            {
                var p = timeline.Phases[i];
                min = Mathf.Min(min, p.From);
                max = Mathf.Max(max, p.Endless ? p.From + 60f : p.To);
            }
            var shift = Mathf.Max(max - min, Snaps[snapIndex]);
            foreach (var i in items)
            {
                var copy = Clone(timeline.Phases[i]);
                copy.From += shift;
                if (!copy.Endless) copy.To += shift;
                timeline.Phases.Add(copy);
                added.Add(timeline.Phases.Count - 1);
            }
        }
        else
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (var i in items)
            {
                min = Mathf.Min(min, timeline.Events[i].Time);
                max = Mathf.Max(max, timeline.Events[i].Time);
            }
            var shift = max - min + Mathf.Max(Snaps[snapIndex], 10f);
            foreach (var i in items)
            {
                var copy = Clone(timeline.Events[i]);
                copy.Time += shift;
                timeline.Events.Add(copy);
                added.Add(timeline.Events.Count - 1);
            }
        }
        Changed(selKind, added);
    }

    void Delete()
    {
        var items = SelectedInOrder();
        if (items.Count == 0) return;
        Undo.RecordObject(timeline, items.Count > 1 ? "Delete timeline items" : "Delete timeline item");
        items.Sort((a, b) => b.CompareTo(a)); // from the end, so the other indices stay right
        foreach (var i in items)
        {
            if (selKind == Kind.Phase) timeline.Phases.RemoveAt(i);
            else timeline.Events.RemoveAt(i);
        }
        Changed(Kind.None, new List<int>());
    }

    void SortStored()
    {
        Undo.RecordObject(timeline, "Sort timeline");
        var keep = new List<object>();
        object keepPrimary = null;
        foreach (var i in sel)
        {
            if (!Valid(selKind, i)) continue;
            var o = selKind == Kind.Phase ? (object)timeline.Phases[i] : timeline.Events[i];
            keep.Add(o);
            if (i == selIndex) keepPrimary = o;
        }
        StableSort(timeline.Phases, (a, b) => a.From.CompareTo(b.From));
        StableSort(timeline.Events, (a, b) => a.Time.CompareTo(b.Time));
        int IndexOf(object o) => selKind == Kind.Phase ? timeline.Phases.IndexOf((SpawnPhase)o) : timeline.Events.IndexOf((TimelineEvent)o);
        var now = new List<int>();
        foreach (var o in keep) now.Add(IndexOf(o));
        var primary = keepPrimary != null ? IndexOf(keepPrimary) : -1;
        Changed(selKind, now);
        if (primary >= 0) selIndex = primary;
    }

    bool IsSorted()
    {
        for (var i = 1; i < timeline.Phases.Count; i++)
            if (timeline.Phases[i] != null && timeline.Phases[i - 1] != null && timeline.Phases[i].From < timeline.Phases[i - 1].From) return false;
        for (var i = 1; i < timeline.Events.Count; i++)
            if (timeline.Events[i] != null && timeline.Events[i - 1] != null && timeline.Events[i].Time < timeline.Events[i - 1].Time) return false;
        return true;
    }

    static void StableSort<TItem>(List<TItem> list, Comparison<TItem> cmp) where TItem : class
    {
        var indexed = new List<KeyValuePair<int, TItem>>();
        for (var i = 0; i < list.Count; i++) indexed.Add(new KeyValuePair<int, TItem>(i, list[i]));
        indexed.Sort((a, b) =>
        {
            if (a.Value == null || b.Value == null) return a.Key.CompareTo(b.Key);
            var c = cmp(a.Value, b.Value);
            return c != 0 ? c : a.Key.CompareTo(b.Key);
        });
        for (var i = 0; i < list.Count; i++) list[i] = indexed[i].Value;
    }

    void Changed(Kind kind, int index) => Changed(kind, new List<int> { index });

    void Changed(Kind kind, List<int> indices)
    {
        EditorUtility.SetDirty(timeline);
        so.Update();
        SelectMany(kind, indices);
        Repaint();
    }

    static TItem Clone<TItem>(TItem src) => JsonUtility.FromJson<TItem>(JsonUtility.ToJson(src));

    void ItemMenu()
    {
        var menu = new GenericMenu();
        var n = sel.Count > 1 ? $" {sel.Count} mục" : "";
        menu.AddItem(new GUIContent($"Nhân bản{n}  (Ctrl+D)"), false, Duplicate);
        menu.AddItem(new GUIContent($"Xoá{n}  (Delete)"), false, Delete);
        menu.AddSeparator("");
        menu.AddItem(new GUIContent(selKind == Kind.Phase ? "Chọn mọi giai đoạn  (Ctrl+A)" : "Chọn mọi sự kiện  (Ctrl+A)"), false,
            () => SelectAll(selKind));
        menu.ShowAsContext();
    }

    // Right-click (kind None: both choices) or double-click (that kind directly) on an empty lane.
    void EmptyMenu(float time, Kind kind)
    {
        if (kind == Kind.Phase) { AddPhase(time); return; }
        if (kind == Kind.Event) { AddEvent(time); return; }
        var menu = new GenericMenu();
        menu.AddItem(new GUIContent($"Thêm sự kiện lúc {Fmt(time)}"), false, () => AddEvent(time));
        menu.AddItem(new GUIContent($"Thêm giai đoạn từ {Fmt(time)}"), false, () => AddPhase(time));
        menu.ShowAsContext();
    }

    void Keys()
    {
        var ev = Event.current;
        if (ev.type != EventType.KeyDown || EditorGUIUtility.editingTextField) return;
        var ctrl = ev.control || ev.command;
        if (ev.keyCode == KeyCode.A && ctrl) { SelectAll(selKind == Kind.None ? Kind.Phase : selKind); ev.Use(); return; }
        if (selKind == Kind.None) return;
        if (ev.keyCode == KeyCode.Delete || ev.keyCode == KeyCode.Backspace && ev.command) { Delete(); ev.Use(); }
        else if (ev.keyCode == KeyCode.D && ctrl) { Duplicate(); ev.Use(); }
        else if (ev.keyCode == KeyCode.Escape) { Select(Kind.None, -1); ev.Use(); }
    }

    bool IsSelected(Kind kind, int index) => selKind == kind && sel.Contains(index);

    // Select only this item (index -1 = nothing).
    void Select(Kind kind, int index)
    {
        if (selKind != kind || selIndex != index || sel.Count != 1) GUI.FocusControl(null);
        sel.Clear();
        selKind = index >= 0 ? kind : Kind.None;
        selIndex = index;
        if (index >= 0) sel.Add(index);
        anchor = index;
        Repaint();
    }

    void SelectMany(Kind kind, List<int> indices)
    {
        GUI.FocusControl(null);
        sel.Clear();
        foreach (var i in indices) if (i >= 0 && !sel.Contains(i)) sel.Add(i);
        selKind = sel.Count > 0 ? kind : Kind.None;
        selIndex = sel.Count > 0 ? sel[sel.Count - 1] : -1;
        anchor = selIndex;
        Repaint();
    }

    void SelectAll(Kind kind)
    {
        var all = new List<int>();
        var count = kind == Kind.Phase ? timeline.Phases.Count : kind == Kind.Event ? timeline.Events.Count : 0;
        for (var i = 0; i < count; i++) if (Valid(kind, i)) all.Add(i);
        var keep = IsSelected(kind, selIndex) ? selIndex : -1;
        SelectMany(kind, all);
        if (keep >= 0) selIndex = keep;
    }

    // A click on an item: plain = only it; Ctrl = add / remove it; Shift = everything between the last click and it
    // (in time order). Items of the other kind start a new selection: only one kind can be edited together.
    void Click(Kind kind, int index, bool toggle, bool range)
    {
        if (kind != selKind || sel.Count == 0)
        {
            Select(kind, index);
            return;
        }
        if (range && anchor >= 0)
        {
            var order = new List<int>();
            foreach (var r in Rows()) if (r.Kind == kind) order.Add(r.Index);
            int a = order.IndexOf(anchor), b = order.IndexOf(index);
            if (a < 0 || b < 0) { Select(kind, index); return; }
            var keepAnchor = anchor;
            var picked = new List<int>();
            for (var k = Mathf.Min(a, b); k <= Mathf.Max(a, b); k++) picked.Add(order[k]);
            if (toggle) foreach (var i in sel) if (!picked.Contains(i)) picked.Add(i); // Ctrl+Shift: add the range
            SelectMany(kind, picked);
            selIndex = index;
            anchor = keepAnchor;
            return;
        }
        if (toggle)
        {
            GUI.FocusControl(null);
            if (sel.Contains(index))
            {
                sel.Remove(index);
                if (sel.Count == 0) { Select(Kind.None, -1); return; }
                if (selIndex == index) selIndex = sel[sel.Count - 1];
            }
            else
            {
                sel.Add(index);
                selIndex = index;
            }
            anchor = index;
            Repaint();
            return;
        }
        Select(kind, index);
    }

    bool Valid(Kind kind, int index) =>
        kind == Kind.Phase ? index >= 0 && index < timeline.Phases.Count && timeline.Phases[index] != null :
        kind == Kind.Event && index >= 0 && index < timeline.Events.Count && timeline.Events[index] != null;

    void ClampSelection()
    {
        if (timeline == null) return;
        sel.RemoveAll(i => !Valid(selKind, i));
        if (sel.Count == 0) { selKind = Kind.None; selIndex = -1; return; }
        if (!sel.Contains(selIndex)) selIndex = sel[sel.Count - 1];
    }

    // ---------------------------------------------------------------- helpers

    void FindChapter()
    {
        if (chapterFor == timeline) return;
        chapterFor = timeline;
        chapter = null;
        // Prefer a real chapter of the Home list (challenge modes may reuse the same timeline with another length).
        var home = HomeSettings.LoadOrDefault();
        if (home.Chapters != null)
            foreach (var c in home.Chapters)
                if (c != null && c.Timeline == timeline) { chapter = c; return; }
        foreach (var guid in AssetDatabase.FindAssets("t:ChapterData"))
        {
            var c = AssetDatabase.LoadAssetAtPath<ChapterData>(AssetDatabase.GUIDToAssetPath(guid));
            if (c != null && c.Timeline == timeline) { chapter = c; break; }
        }
    }

    // The running game's play time (GameStats.Elapsed), or null outside a run.
    float? PlayTime()
    {
        if (!Application.isPlaying) return null;
        try
        {
            if (statsScope == null)
            {
                statsObject = null;
                statsScope = FindFirstObjectByType<GameLifetimeScope>();
                if (statsScope == null) return null;
            }
            if (statsObject == null)
            {
                var container = statsScope.GetType().GetProperty("Container")?.GetValue(statsScope);
                if (container == null) return null;
                MethodInfo resolve = null;
                foreach (var itf in container.GetType().GetInterfaces())
                    foreach (var mi in itf.GetMethods())
                        if (mi.Name == "Resolve" && !mi.IsGenericMethod && mi.GetParameters().Length >= 1 &&
                            mi.GetParameters()[0].ParameterType == typeof(Type)) resolve = mi;
                if (resolve == null) return null;
                var args = new object[resolve.GetParameters().Length];
                args[0] = typeof(GameStats);
                for (var i = 1; i < args.Length; i++) args[i] = resolve.GetParameters()[i].HasDefaultValue ? resolve.GetParameters()[i].DefaultValue : null;
                statsObject = resolve.Invoke(container, args);
                elapsedProperty = typeof(GameStats).GetProperty("Elapsed");
            }
            return statsObject != null ? (float)elapsedProperty.GetValue(statsObject) : (float?)null;
        }
        catch
        {
            statsObject = null;
            return null;
        }
    }

    Color EnemyColor(TimelineEnemy e)
    {
        var i = (int)e;
        return i >= 0 && i < config.Enemies.Length ? config.Enemies[i].Color : Color.gray;
    }

    string EnemyName(TimelineEnemy e)
    {
        if (e == TimelineEnemy.Auto) return "Auto";
        var i = (int)e;
        return i >= 0 && i < config.Enemies.Length ? config.Enemies[i].Name : e.ToString();
    }

    string EnemyList(SpawnPhase p)
    {
        var parts = new List<string>();
        foreach (var e in p.Enemies) if (e != null && e.Weight > 0f) parts.Add(p.Enemies.Count > 1 ? $"{EnemyName(e.Enemy)} {e.Weight:0.#}" : EnemyName(e.Enemy));
        return parts.Count > 0 ? string.Join(", ", parts) : "(không có quái)";
    }

    static string RateText(SpawnPhase p) =>
        (p.Endless ? $"{p.RateStart:0.#}/s" : $"{p.RateStart:0.#}→{p.RateEnd:0.#}/s") + (p.MaxAlive > 0 ? $" ≤{p.MaxAlive}" : "") + (p.Area == SpawnArea.OnScreen ? " · trong MH" : "");

    string EventSummary(TimelineEvent e)
    {
        var s = $"{PatternShort[Mathf.Clamp((int)e.Pattern, 0, PatternShort.Length - 1)]} · {EnemyName(e.Enemy)} ×{e.Count}";
        if (e.Elite) s += " · tinh anh";
        if (e.SpawnsOnScreen) s += " · trong MH";
        if (e.RepeatEvery > 0f) s += e.RepeatTimes > 0 ? $" · lặp {e.RepeatTimes}× mỗi {e.RepeatEvery:0.#}s" : $" · lặp mỗi {e.RepeatEvery:0.#}s";
        if (e.ShowWarningUI && e.WarningTime > 0f) s += " · ⚠";
        return s;
    }

    string PhaseTooltip(SpawnPhase p) => $"{p.Note}\n{Fmt(p.From)} – {(p.Endless ? "∞" : Fmt(p.To))}\n{EnemyList(p)}\n{RateText(p)}";
    string EventTooltip(TimelineEvent e) => $"{Fmt(e.Time)}  {e.Note}\n{EventSummary(e)}";

    static string Join(string note, string summary) => string.IsNullOrEmpty(note) ? summary : note + "  —  " + summary;

    static string Fmt(float s)
    {
        var total = Mathf.RoundToInt(s);
        return $"{total / 60}:{total % 60:00}";
    }

    static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
    static Rect Grow(Rect r, float d) => new Rect(r.x - d, r.y - d, r.width + 2 * d, r.height + 2 * d);

    static void Outline(Rect r, Color c, float w)
    {
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, w), c);
        EditorGUI.DrawRect(new Rect(r.x, r.yMax - w, r.width, w), c);
        EditorGUI.DrawRect(new Rect(r.x, r.y, w, r.height), c);
        EditorGUI.DrawRect(new Rect(r.xMax - w, r.y, w, r.height), c);
    }

    void Styles()
    {
        if (barLabel != null) return;
        barLabel = new GUIStyle(EditorStyles.miniLabel) { wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.UpperLeft };
        barLabel.normal.textColor = Color.white;
        timeStyle = new GUIStyle(EditorStyles.boldLabel);
    }
}
