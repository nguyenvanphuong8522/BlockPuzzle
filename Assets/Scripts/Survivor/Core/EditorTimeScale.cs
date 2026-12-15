namespace Survivor
{
    // Editor test speed: the "Time Scale" slider next to the Play button (Editor/TimeScaleToolbar.cs) sets Multiplier, and
    // the game multiplies its own speed by it (GameController sets Time.timeScale every frame from the game speed, so
    // setting Time.timeScale alone would be undone). Always 1 in a build.
    public static class EditorTimeScale
    {
#if UNITY_EDITOR
        public static float Multiplier = 1f;
#else
        public const float Multiplier = 1f;
#endif
    }
}
