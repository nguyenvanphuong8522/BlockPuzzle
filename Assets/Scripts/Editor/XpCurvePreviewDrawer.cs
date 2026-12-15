using Survivor;
using UnityEditor;
using UnityEngine;

// The field, then a foldout listing level -> experience needed, the gap to the previous level and the running total.
// Reads PlayerTuning.XpRequired itself, so it always matches the game. Works in the Inspector and the Game Config window.
[CustomPropertyDrawer(typeof(XpCurvePreviewAttribute))]
public class XpCurvePreviewDrawer : PropertyDrawer
{
    static float Line => EditorGUIUtility.singleLineHeight;
    static float Step => EditorGUIUtility.singleLineHeight + 2f;

    int Levels => ((XpCurvePreviewAttribute)attribute).Levels;

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        var h = Line + Step;
        if (property.isExpanded && property.serializedObject.targetObject is PlayerTuning) h += Step * (Levels + 1) + 4f;
        return h;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        // The float itself, drawn by hand (calling PropertyField here would come back into this drawer), kept >= 0.01.
        var fieldH = Line;
        var fieldRect = new Rect(position.x, position.y, position.width, fieldH);
        label = EditorGUI.BeginProperty(fieldRect, label, property);
        EditorGUI.BeginChangeCheck();
        var value = EditorGUI.FloatField(fieldRect, label, property.floatValue);
        if (EditorGUI.EndChangeCheck()) property.floatValue = Mathf.Max(0.01f, value);
        EditorGUI.EndProperty();

        var y = position.y + fieldH + 2f;
        property.isExpanded = EditorGUI.Foldout(new Rect(position.x, y, position.width, Line), property.isExpanded,
            new GUIContent($"Xem EXP từng cấp (1 - {Levels})", "Experience needed for each level with the current values."), true);
        if (!property.isExpanded || !(property.serializedObject.targetObject is PlayerTuning tuning)) return;

        y += Step;
        var x = position.x + 15f;
        var w = (position.width - 15f) / 4f;
        var bold = EditorStyles.miniBoldLabel;
        GUI.Label(new Rect(x, y, w, Line), "Lên cấp", bold);
        GUI.Label(new Rect(x + w, y, w, Line), "EXP cần", bold);
        GUI.Label(new Rect(x + w * 2, y, w, Line), "Cộng thêm", bold);
        GUI.Label(new Rect(x + w * 3, y, w, Line), "Tổng tích lũy", bold);

        long total = 0;
        var prev = 0;
        for (var level = 1; level <= Levels; level++)
        {
            y += Step;
            var xp = tuning.XpRequired(level);
            total += xp;
            if (level % 2 == 0 && Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(x - 2f, y - 1f, position.width - 13f, Step), new Color(0f, 0f, 0f, 0.08f));
            GUI.Label(new Rect(x, y, w, Line), $"{level} → {level + 1}", EditorStyles.miniLabel);
            GUI.Label(new Rect(x + w, y, w, Line), xp.ToString("N0"), EditorStyles.miniLabel);
            GUI.Label(new Rect(x + w * 2, y, w, Line), level == 1 ? "-" : $"+{xp - prev:N0}", EditorStyles.miniLabel);
            GUI.Label(new Rect(x + w * 3, y, w, Line), total.ToString("N0"), EditorStyles.miniLabel);
            prev = xp;
        }
    }
}
