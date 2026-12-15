using Survivor;
using UnityEditor;
using UnityEditor.Toolbars;
using UnityEngine;

// "Time Scale" slider and a "x1" reset button on the Editor's main toolbar, right of the Play / Pause / Step buttons.
// It sets EditorTimeScale.Multiplier: the game multiplies its own speed (x2 button, debug panel, gamepad hold) by it.
// Kept for the Editor session (SessionState) so it survives Play mode and script reloads. Not in builds.
// If the slider is not shown: right-click the main toolbar and tick "Survivor/Time Scale".
[InitializeOnLoad]
public static class TimeScaleToolbar
{
    const string SliderPath = "Survivor/Time Scale";
    const string ResetPath = "Survivor/Time Scale Reset";
    const string Key = "Survivor.EditorTimeScale";
    const float Min = 0f, Max = 5f;

    static TimeScaleToolbar()
    {
        EditorTimeScale.Multiplier = SessionState.GetFloat(Key, 1f);
    }

    [MainToolbarElement(SliderPath, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 10)]
    public static MainToolbarElement Slider() =>
        new MainToolbarSlider(new MainToolbarContent("Time", "Game speed in the Editor (x the game's own speed). 0 = frozen."),
            EditorTimeScale.Multiplier, Min, Max, Set);

    [MainToolbarElement(ResetPath, defaultDockPosition = MainToolbarDockPosition.Middle, defaultDockIndex = 11)]
    public static MainToolbarElement Reset() =>
        new MainToolbarButton(new MainToolbarContent("x1", "Back to normal speed."), () =>
        {
            Set(1f);
            MainToolbar.Refresh(SliderPath);
        });

    static void Set(float value)
    {
        value = Mathf.Clamp(Mathf.Round(value * 20f) / 20f, Min, Max); // steps of 0.05
        EditorTimeScale.Multiplier = value;
        SessionState.SetFloat(Key, value);
        // Outside a run (Home) nothing sets the time scale every frame: apply it now. In a run GameController
        // recomputes it next frame with the game speed.
        if (Application.isPlaying) Time.timeScale = value;
    }
}
