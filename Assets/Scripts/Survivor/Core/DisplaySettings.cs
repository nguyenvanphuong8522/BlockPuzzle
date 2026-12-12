using UnityEngine;

namespace Survivor
{
    // Player display options from the Settings popup, saved in PlayerPrefs.
    public static class DisplaySettings
    {
        const string CompanionOpacityKey = "display.companionOpacity";
        public const float MinCompanionOpacity = 0.2f; // never fully invisible

        static float companionOpacity = -1f;

        // How solid the companions are drawn: 1 = normal, lower = see-through so the fight behind them shows.
        public static float CompanionOpacity
        {
            get
            {
                if (companionOpacity < 0f)
                    companionOpacity = Mathf.Clamp(PlayerPrefs.GetFloat(CompanionOpacityKey, 1f), MinCompanionOpacity, 1f);
                return companionOpacity;
            }
            set
            {
                companionOpacity = Mathf.Clamp(value, MinCompanionOpacity, 1f);
                PlayerPrefs.SetFloat(CompanionOpacityKey, companionOpacity);
            }
        }

        const string ShowFpsKey = "display.showFps";
        static int showFps = -1; // -1 = not read yet

        // The FPS counter in the top corner of a run (on by default).
        public static bool ShowFps
        {
            get
            {
                if (showFps < 0) showFps = PlayerPrefs.GetInt(ShowFpsKey, 1) != 0 ? 1 : 0;
                return showFps == 1;
            }
            set
            {
                showFps = value ? 1 : 0;
                PlayerPrefs.SetInt(ShowFpsKey, showFps);
            }
        }
    }
}
