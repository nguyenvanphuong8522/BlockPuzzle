using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Survivor
{
    // Loading screen shown when the game first opens (LoadingScreen): Assets/Resources/Loading/LoadingScreenSettings.asset.
    // It is read before Addressables are ready, so the background is a direct reference (Resources); only the font is
    // an Addressable (the UI font, in the Shared Assets bundle Home needs anyway), the texts appear once it is in.
    [CreateAssetMenu(menuName = "Survivor/Loading Screen Settings", fileName = "LoadingScreenSettings")]
    public sealed class LoadingScreenSettings : ScriptableObject
    {
        const string DefaultBackground = "Loading/loading_bg";

        [Header("Hình")]
        [Tooltip("Full-screen picture, scaled to cover the screen (centre crop). Made for 1440x2560: keep what matters in the middle 1152x1920.")]
        public Texture2D Background;
        [Tooltip("Font of the texts (Addressable). Empty = no texts, only the bar.")]
        public AssetReferenceT<TMP_FontAsset> Font;

        [Header("Thanh tiến độ")]
        [Tooltip("Bar size in reference pixels (the canvas is 1080x1920, expanded to fit).")]
        public Vector2 BarSize = new Vector2(780f, 46f);
        [Tooltip("Distance of the bar's centre from the bottom of the screen.")]
        public float BarBottom = 230f;
        public Color BarFrame = new Color(0.18f, 0.12f, 0.16f, 1f);
        public Color BarTrack = new Color(0.10f, 0.14f, 0.22f, 0.85f);
        public Color BarFillTop = new Color(1f, 0.88f, 0.36f, 1f);
        public Color BarFillBottom = new Color(1f, 0.58f, 0.18f, 1f);
        [Tooltip("Rounded panel behind the title, bar and tip (alpha 0 = none).")]
        public Color PanelColor = new Color(0.06f, 0.08f, 0.16f, 0.55f);

        [Header("Chữ")]
        [Tooltip("Localization keys of the tips, shown in turn under the bar.")]
        public string[] TipKeys = { "loading.tip.0", "loading.tip.1", "loading.tip.2", "loading.tip.3", "loading.tip.4" };
        [Min(1f)] public float TipSeconds = 3.5f;

        [Header("Thời gian")]
        [Tooltip("Shortest time on screen (so it does not just flash on a fast device).")]
        [Min(0f)] public float MinSeconds = 0.8f;
        [Tooltip("How fast the shown bar catches up with the real progress (fraction of the gap per second).")]
        [Min(0.1f)] public float CatchUp = 6f;
        [Tooltip("Fade-out time once everything is loaded.")]
        [Min(0f)] public float FadeOut = 0.35f;
        [Tooltip("Gives up waiting after this many seconds (a step that never reports) and closes anyway.")]
        [Min(1f)] public float Timeout = 30f;

        public Texture2D BackgroundOrDefault => Background != null ? Background : Resources.Load<Texture2D>(DefaultBackground);

        public static LoadingScreenSettings LoadOrDefault()
        {
            var settings = Resources.Load<LoadingScreenSettings>("Loading/LoadingScreenSettings");
            return settings != null ? settings : CreateInstance<LoadingScreenSettings>();
        }
    }
}
