using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Survivor
{
    // First-launch loading screen: covers the screen from before Home.unity is ready until Home is shown, with a
    // progress bar driven by the real work (steps), then fades out. Made in code (no prefab, so it can show before
    // Addressables are up); settings and background in Resources/Loading (LoadingScreenSettings).
    //   Steps from the start: Addressables init, the UI font, the language's fonts (LocFonts), "home" (filled in by
    //   HomeController with the Home popup load). More can be added with Track(id, task) while it is up.
    // Only on the first scene of the app (Home); later scene changes use ScreenFader. Sits above it (sorting 6000).
    public sealed class LoadingScreen : MonoBehaviour
    {
        public const string HomeStep = "home";
        const int SortingOrder = 6000; // above ScreenFader (5000)
        static readonly Vector2 ReferenceSize = new Vector2(1080f, 1920f);
        const float BackgroundAspect = 1440f / 2560f;

        sealed class Step
        {
            public string Id;
            public float Weight;
            public Func<float> Progress; // null until someone tracks it
            public bool Done;

            public float Value => Done ? 1f : Progress != null ? Mathf.Clamp01(Progress()) : 0f;
        }

        static LoadingScreen instance;

        readonly List<Step> steps = new List<Step>();
        LoadingScreenSettings settings;
        CanvasGroup group;
        RectTransform barFill;
        float barInnerWidth;
        TMP_Text title, percent, tip;
        AsyncOperationHandle<TMP_FontAsset> fontHandle;
        float shown, age, fade = -1f, tipTimer;
        int tipIndex;
        bool firstFrame = true;
        static Sprite rounded;

        // Home -> run (and Restart): the hero runs on the bar's moving end.
        bool forRun;
        SpriteAnim runFrames;
        Image runner;
        const float RunnerSize = 120f;

        public const string RunStep = "run"; // GameController: the run is set up and on screen

        // True while the first-launch screen is up.
        public static bool Active => instance != null;

        // True while it still hides the screen (not yet fading out): the run waits under it.
        public static bool Covering => instance != null && instance.fade < 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        // Before the first scene loads: put the screen up at once (the first frame already shows it).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Application.isBatchMode) return;
            var go = new GameObject("LoadingScreen", typeof(RectTransform));
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LoadingScreen>();
            instance.Build(LoadingScreenSettings.LoadOrDefault());
        }

        // Only the app's start on Home gets it (in the Editor a run scene may be opened directly).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CheckScene()
        {
            if (instance == null) return;
            if (SceneManager.GetActiveScene().name == HomeSettings.LoadOrDefault().HomeScene) return;
            Destroy(instance.gameObject);
            instance = null;
        }

        // Home -> run / Restart: the same screen, put up over the scene-change curtain while the run scene loads
        // (`sceneProgress`, 0..1), with the hero running on the bar. GameController finishes it (Complete(RunStep)).
        public static void ShowForRun(Func<float> sceneProgress) => ShowForScene(sceneProgress, RunStep, 1f);

        // Run -> Home: the same screen while Home.unity loads; HomeController fills in HomeStep (the Home popup load).
        public static void ShowForHome(Func<float> sceneProgress) => ShowForScene(sceneProgress, HomeStep, 3f);

        static void ShowForScene(Func<float> sceneProgress, string waitStep, float waitWeight)
        {
            if (Application.isBatchMode || instance != null) return;
            var go = new GameObject("LoadingScreen", typeof(RectTransform));
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LoadingScreen>();
            instance.forRun = true;
            instance.Build(LoadingScreenSettings.LoadOrDefault());
            Track("scene", sceneProgress, 3f);
            instance.GetStep(waitStep, waitWeight); // declared now, so the screen waits for it
        }

        // Marks a declared step done (nothing happens without the screen).
        public static void Complete(string id)
        {
            if (instance != null) instance.GetStep(id, 1f).Done = true;
        }

        // Adds (or fills in a declared) step that is done when `task` ends. Without the screen the task just runs.
        public static void Track(string id, UniTask task, float weight = 1f)
        {
            if (instance == null)
            {
                task.Forget();
                return;
            }
            var step = instance.GetStep(id, weight);
            step.Progress = () => 0f;
            Watch(step, task).Forget();
        }

        // Adds (or fills in) a step whose progress is read every frame (0..1, done at 1).
        public static void Track(string id, Func<float> progress, float weight = 1f)
        {
            if (instance == null) return;
            instance.GetStep(id, weight).Progress = progress;
        }

        static async UniTaskVoid Watch(Step step, UniTask task)
        {
            try
            {
                await task;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                step.Done = true;
            }
        }

        Step GetStep(string id, float weight)
        {
            foreach (var s in steps)
                if (s.Id == id) return s;
            var step = new Step { Id = id, Weight = Mathf.Max(0.01f, weight) };
            steps.Add(step);
            return step;
        }

        void Build(LoadingScreenSettings s)
        {
            settings = s;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // the whole 1080x1920 layout always fits
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();

            // Background: covers the screen, centre crop.
            var bg = NewChild<RawImage>("Background", transform);
            Stretch(bg.rectTransform);
            bg.texture = s.BackgroundOrDefault;
            bg.color = bg.texture != null ? Color.white : new Color(0.16f, 0.42f, 0.78f, 1f);
            var fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = bg.texture != null ? (float)bg.texture.width / bg.texture.height : BackgroundAspect;

            // Bar: ink frame, dark track, orange fill with a light top half.
            var bottom = new GameObject("Bottom", typeof(RectTransform)).GetComponent<RectTransform>();
            bottom.SetParent(transform, false);
            bottom.anchorMin = new Vector2(0.5f, 0f);
            bottom.anchorMax = new Vector2(0.5f, 0f);
            bottom.anchoredPosition = new Vector2(0f, s.BarBottom);
            bottom.sizeDelta = s.BarSize;

            // Soft dark panel behind the title, bar and tip so they read on any part of the picture.
            var panel = NewChild<Image>("Panel", bottom);
            Rounded(panel, s.PanelColor);
            var prt = panel.rectTransform;
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = new Vector2(-70f, -150f);
            prt.offsetMax = new Vector2(70f, 90f);

            const float frame = 7f;
            var frameImg = NewChild<Image>("Frame", bottom);
            Rounded(frameImg, s.BarFrame);
            Stretch(frameImg.rectTransform, -frame);
            var track = NewChild<Image>("Track", bottom);
            Rounded(track, s.BarTrack);
            Stretch(track.rectTransform);
            barInnerWidth = s.BarSize.x - 8f;
            var fill = NewChild<Image>("Fill", track.rectTransform);
            Rounded(fill, s.BarFillBottom);
            barFill = fill.rectTransform;
            barFill.anchorMin = new Vector2(0f, 0f);
            barFill.anchorMax = new Vector2(0f, 1f);
            barFill.pivot = new Vector2(0f, 0.5f);
            barFill.anchoredPosition = new Vector2(4f, 0f);
            barFill.sizeDelta = new Vector2(0f, -8f);
            var shine = NewChild<Image>("Shine", barFill);
            Rounded(shine, s.BarFillTop);
            var srt = shine.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.45f);
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(3f, 0f);
            srt.offsetMax = new Vector2(-3f, -3f);
            if (forRun)
            {
                // The hero runs on top of the bar's end; the panel grows upward to hold him and the title above him.
                runFrames = SpriteCatalog.LoadOrEmpty().Player;
                if (!runFrames.IsEmpty)
                {
                    runner = NewChild<Image>("Runner", bottom);
                    runner.sprite = runFrames.Frames[0];
                    runner.preserveAspect = true;
                    runner.raycastTarget = false;
                    var rr = runner.rectTransform;
                    rr.anchorMin = rr.anchorMax = new Vector2(0f, 1f);
                    rr.pivot = new Vector2(0.5f, 0f);
                    rr.sizeDelta = new Vector2(RunnerSize, RunnerSize);
                    prt.offsetMax = new Vector2(70f, 90f + RunnerSize);
                }
            }
            SetBar(0f);
            if (forRun) tipIndex = UnityEngine.Random.Range(0, Mathf.Max(1, s.TipKeys.Length));

            // Steps known from the start.
            if (forRun)
            {
                if (s.Font != null && s.Font.RuntimeKeyIsValid())
                {
                    fontHandle = Addressables.LoadAssetAsync<TMP_FontAsset>(s.Font.RuntimeKey);
                    fontHandle.Completed += h =>
                    {
                        if (this != null && h.Status == AsyncOperationStatus.Succeeded) BuildTexts(h.Result, bottom);
                    };
                    Track("font", () => !fontHandle.IsValid() || fontHandle.IsDone ? 1f : fontHandle.PercentComplete);
                }
                else GetStep("font", 1f).Done = true;
                return;
            }
            var init = Addressables.InitializeAsync(); // auto-released when done
            Track("addressables", () => !init.IsValid() || init.IsDone ? 1f : init.PercentComplete);
            if (s.Font != null && s.Font.RuntimeKeyIsValid())
            {
                fontHandle = Addressables.LoadAssetAsync<TMP_FontAsset>(s.Font.RuntimeKey);
                fontHandle.Completed += h =>
                {
                    if (this != null && h.Status == AsyncOperationStatus.Succeeded) BuildTexts(h.Result, bottom);
                };
                Track("font", () => !fontHandle.IsValid() || fontHandle.IsDone ? 1f : fontHandle.PercentComplete);
            }
            _ = Loc.CurrentLanguage; // starts loading the language's fonts
            Track("language", () => LocFonts.Progress);
            GetStep(HomeStep, 3f); // HomeController fills it in with the Home popup load
            tipIndex = UnityEngine.Random.Range(0, Mathf.Max(1, s.TipKeys.Length));
        }

        void BuildTexts(TMP_FontAsset font, RectTransform bottom)
        {
            title = NewText("Title", bottom, font, 42f, TextAlignmentOptions.BottomLeft);
            var lift = runner != null ? RunnerSize : 0f; // above the running hero
            title.rectTransform.anchoredPosition = new Vector2(6f, 16f + lift);
            percent = NewText("Percent", bottom, font, 42f, TextAlignmentOptions.BottomRight);
            percent.rectTransform.anchoredPosition = new Vector2(-6f, 16f + lift);
            tip = NewText("Tip", bottom, font, 32f, TextAlignmentOptions.Top);
            var trt = tip.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -bottom.sizeDelta.y - 26f);
            trt.sizeDelta = new Vector2(bottom.sizeDelta.x + 90f, 110f); // inside the panel
            tip.color = new Color(1f, 0.96f, 0.86f, 1f);
            Loc.Changed += RefreshTexts;
            RefreshTexts();
        }

        TMP_Text NewText(string name, RectTransform parent, TMP_FontAsset font, float size, TextAlignmentOptions align)
        {
            var text = NewChild<TextMeshProUGUI>(name, parent);
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(0f, 60f);
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.alignment = align;
            text.color = Color.white;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.gameObject.AddComponent<LocalizedFont>(); // after the font is set: it is the text's original font
            return text;
        }

        void RefreshTexts()
        {
            if (title != null) title.text = Loc.Get("loading.title");
            if (percent != null) percent.text = Loc.Format("loading.percent", Mathf.FloorToInt(shown * 100f));
            var keys = settings.TipKeys;
            if (tip != null) tip.text = keys != null && keys.Length > 0 ? Loc.Get(keys[tipIndex % keys.Length]) : "";
        }

        void Update()
        {
            // The first frame's delta holds the scene load (nothing was on screen yet): count from here.
            var dt = firstFrame ? 0f : Time.unscaledDeltaTime;
            firstFrame = false;
            age += dt;

            float sum = 0f, total = 0f;
            var allDone = true;
            foreach (var s in steps)
            {
                var v = s.Value;
                sum += v * s.Weight;
                total += s.Weight;
                if (v < 1f) allDone = false;
            }
            var real = total > 0f ? sum / total : 1f;
            var next = shown + (real - shown) * (1f - Mathf.Exp(-settings.CatchUp * dt));
            if (real - next < 0.003f) next = real;
            var before = Mathf.FloorToInt(shown * 100f);
            shown = Mathf.Max(shown, next); // never goes back (a step added late lowers `real` a little)
            SetBar(shown);
            if (runner != null) runner.sprite = runFrames.Frame(age);
            if (percent != null && Mathf.FloorToInt(shown * 100f) != before) RefreshTexts();

            var keys = settings.TipKeys;
            if (tip != null && keys != null && keys.Length > 1 && (tipTimer += dt) >= settings.TipSeconds)
            {
                tipTimer = 0f;
                tipIndex = (tipIndex + 1) % keys.Length;
                RefreshTexts();
            }

            if (fade < 0f)
            {
                var finished = allDone && shown >= 0.999f && age >= settings.MinSeconds;
                if (!finished && age >= settings.Timeout)
                {
                    finished = true;
                    foreach (var s in steps)
                        if (s.Value < 1f) Debug.LogWarning($"LoadingScreen: step \"{s.Id}\" did not finish in {settings.Timeout}s.");
                }
                if (finished) fade = 0f;
                return;
            }

            fade += dt;
            group.alpha = settings.FadeOut > 0f ? 1f - Mathf.Clamp01(fade / settings.FadeOut) : 0f;
            group.blocksRaycasts = false;
            if (group.alpha <= 0f) Destroy(gameObject);
        }

        void SetBar(float p)
        {
            var h = settings.BarSize.y - 8f;
            barFill.gameObject.SetActive(p > 0.005f);
            var width = Mathf.Lerp(h, barInnerWidth, p);
            barFill.sizeDelta = new Vector2(width, barFill.sizeDelta.y);
            // The running hero keeps to the bar's end, his feet on the bar.
            if (runner != null) runner.rectTransform.anchoredPosition = new Vector2(4f + width - h * 0.5f, -6f);
        }

        void OnDestroy()
        {
            Loc.Changed -= RefreshTexts;
            if (fontHandle.IsValid()) Addressables.Release(fontHandle);
            if (instance == this) instance = null;
        }

        static T NewChild<T>(string name, Transform parent) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(T));
            go.transform.SetParent(parent, false);
            return go.GetComponent<T>();
        }

        static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        static void Rounded(Image image, Color color)
        {
            image.sprite = RoundedSprite();
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
        }

        // A white 9-sliced pill made in code (no atlas or Addressables needed this early).
        static Sprite RoundedSprite()
        {
            if (rounded != null) return rounded;
            const int size = 64, r = 26;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var cx = Mathf.Clamp(x + 0.5f, r, size - r);
                var cy = Mathf.Clamp(y + 0.5f, r, size - r);
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d + 0.5f) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            rounded.hideFlags = HideFlags.DontSave;
            return rounded;
        }
    }
}
