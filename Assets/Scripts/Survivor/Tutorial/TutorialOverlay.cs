using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Survivor
{
    // Draws one tutorial step, built in code (no prefab): a dark mask that takes every touch, the target lifted above
    // the mask (its own sorted canvas, so only it can be tapped), a bobbing hand on it and a text box.
    // Draw order: mask (SortingOrder), target (+1), hand and text (+2). Real time: works while the game is paused.
    public sealed class TutorialOverlay : MonoBehaviour, IPointerClickHandler
    {
        enum Phase { Hidden, Waiting, Searching, Visible }

        TutorialService service;
        TutorialSettings settings;
        RectTransform root;
        CanvasGroup group;
        Image mask;
        RectTransform hand;
        RectTransform panel;
        TextMeshProUGUI text;

        TutorialStepData step;
        Phase phase;
        float timer;
        float fade;

        // The lifted target and what it had before.
        TutorialTarget target;
        Canvas liftedCanvas;
        bool addedCanvas, addedRaycaster, oldOverride;
        int oldOrder;
        GraphicRaycaster liftedRaycaster;

        public bool IsVisible => phase == Phase.Visible;
        public TutorialTarget Target => target;

        public static TutorialOverlay Create(TutorialService service, TutorialSettings settings)
        {
            var go = new GameObject("Tutorial", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(CanvasGroup));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = settings.SortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0f; // same as the game's UI
            var overlay = go.AddComponent<TutorialOverlay>();
            overlay.Build(service, settings);
            return overlay;
        }

        void Build(TutorialService owner, TutorialSettings look)
        {
            service = owner;
            settings = look;
            root = (RectTransform)transform;
            group = GetComponent<CanvasGroup>();

            mask = new GameObject("Mask", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            mask.transform.SetParent(root, false);
            Stretch(mask.rectTransform);
            mask.color = settings.MaskColor;

            // Hand and text: own canvas above the lifted target, never takes touches.
            var top = new GameObject("Top", typeof(RectTransform), typeof(Canvas));
            top.transform.SetParent(root, false);
            Stretch((RectTransform)top.transform);
            var topCanvas = top.GetComponent<Canvas>();
            topCanvas.overrideSorting = true;
            topCanvas.sortingOrder = settings.SortingOrder + 2;

            var panelImage = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            panelImage.transform.SetParent(top.transform, false);
            panelImage.sprite = settings.PanelSprite;
            panelImage.type = settings.PanelSprite != null && settings.PanelSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            panelImage.color = settings.PanelColor;
            panelImage.raycastTarget = false;
            panel = panelImage.rectTransform;

            text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(panel, false);
            Stretch(text.rectTransform, 36f);
            var font = settings.Font != null ? settings.Font : TMP_Settings.defaultFontAsset;
            if (font != null) text.font = font;
            text.fontSize = settings.FontSize;
            text.color = settings.TextColor;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.gameObject.AddComponent<LocalizedFont>(); // after the font is set: it remembers it as the original

            var handImage = new GameObject("Hand", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            handImage.transform.SetParent(top.transform, false);
            handImage.sprite = settings.HandSprite;
            handImage.raycastTarget = false;
            hand = handImage.rectTransform;
            hand.sizeDelta = settings.HandSize;
            hand.pivot = settings.HandTip;
            hand.anchorMin = hand.anchorMax = new Vector2(0.5f, 0.5f);

            Loc.Changed += RefreshText;
            SetHidden();
        }

        void OnDestroy()
        {
            Loc.Changed -= RefreshText;
            Unlift();
        }

        public void Show(TutorialStepData data)
        {
            Unlift();
            step = data;
            phase = Phase.Waiting;
            timer = 0f;
            SetHidden();
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            Unlift();
            step = null;
            phase = Phase.Hidden;
            SetHidden();
            gameObject.SetActive(false);
        }

        void SetHidden()
        {
            fade = 0f;
            group.alpha = 0f;
            group.blocksRaycasts = false;
        }

        void Update()
        {
            if (step == null) return;
            var dt = Time.unscaledDeltaTime;
            switch (phase)
            {
                case Phase.Waiting:
                    timer += dt;
                    if (timer < step.Delay) return;
                    phase = Phase.Searching;
                    timer = 0f;
                    goto case Phase.Searching;
                case Phase.Searching:
                    if (!string.IsNullOrEmpty(step.Target))
                    {
                        target = TutorialTarget.Find(step.Target);
                        if (target == null)
                        {
                            timer += dt;
                            if (timer >= settings.TargetTimeout) service.Abort();
                            return;
                        }
                        Lift(target);
                    }
                    Appear();
                    break;
                case Phase.Visible:
                    if (!string.IsNullOrEmpty(step.Target) && (target == null || !target.isActiveAndEnabled))
                    {
                        // The target went away (popup closed...): look for it again.
                        Unlift();
                        phase = Phase.Searching;
                        timer = 0f;
                        SetHidden();
                        return;
                    }
                    fade = Mathf.MoveTowards(fade, 1f, dt / 0.2f);
                    group.alpha = fade;
                    Place();
                    break;
            }
        }

        void Appear()
        {
            phase = Phase.Visible;
            mask.enabled = step.Block;
            mask.raycastTarget = step.Block;
            group.blocksRaycasts = step.Block; // not blocking: the game below takes the touches
            hand.gameObject.SetActive(step.Hand && target != null && settings.HandSprite != null);
            RefreshText();
            Place();
        }

        void RefreshText()
        {
            if (step == null) return;
            var show = !string.IsNullOrEmpty(step.TextKey);
            panel.gameObject.SetActive(show);
            if (!show) return;
            var words = Loc.Get(step.TextKey);
            if (step.CompleteOn == TutorialComplete.TapAnywhere)
                words += "\n<size=70%><color=#FFE08A>" + Loc.Get("tutorial.tap_continue") + "</color></size>";
            text.text = words;
            sizedForWidth = -1f; // Place sizes the box (the canvas may not be laid out yet on the first frame)
        }

        float sizedForWidth = -1f;

        void SizePanel()
        {
            var rootWidth = root.rect.width;
            if (Mathf.Approximately(rootWidth, sizedForWidth) || rootWidth <= 1f) return;
            sizedForWidth = rootWidth;
            var width = Mathf.Min(settings.PanelWidth, rootWidth - 60f);
            var height = text.GetPreferredValues(text.text, width - 72f, 0f).y + 72f;
            panel.sizeDelta = new Vector2(width, height);
        }

        // Hand on the target, text box above or below it.
        void Place()
        {
            var hasTarget = target != null && target.Rect != null;
            var center = Vector2.zero;
            var halfHeight = 0f;
            if (hasTarget)
            {
                var corners = new Vector3[4];
                target.Rect.GetWorldCorners(corners);
                var a = ToLocal(corners[0]);
                var b = ToLocal(corners[2]);
                center = (a + b) * 0.5f;
                halfHeight = Mathf.Abs(b.y - a.y) * 0.5f;
            }

            if (hand.gameObject.activeSelf)
            {
                // The hand sits on the side of the target facing the middle of the screen, so it never leaves the
                // screen: mirrored on the right half, upside down (pointing down) on the lower half.
                var flip = new Vector2(center.x > 0f ? -1f : 1f, center.y < 0f ? -1f : 1f);
                hand.localScale = new Vector3(flip.x, flip.y, 1f);
                var bob = (Mathf.Sin(Time.unscaledTime * 6f) * 0.5f + 0.5f) * settings.HandBob;
                hand.anchoredPosition = center + Vector2.Scale(new Vector2(18f + bob, -18f - bob), flip);
            }

            if (!panel.gameObject.activeSelf) return;
            SizePanel();
            var half = root.rect.height * 0.5f;
            var panelHalf = panel.sizeDelta.y * 0.5f;
            float y;
            switch (step.TextPlace)
            {
                case TutorialTextPlace.Top: y = half - 260f - panelHalf; break;
                case TutorialTextPlace.Bottom: y = -half + 320f + panelHalf; break;
                case TutorialTextPlace.Middle: y = 0f; break;
                default:
                    // Text on the screen-middle side of the target, past the hand (which sits on that side too).
                    var gap = halfHeight + 50f + panelHalf + (hand.gameObject.activeSelf ? settings.HandSize.y + settings.HandBob : 0f);
                    if (!hasTarget) y = 0f;
                    else if (center.y < 0f) y = center.y + gap; // target low: text above
                    else y = center.y - gap;
                    y = Mathf.Clamp(y, -half + panelHalf + 40f, half - panelHalf - 40f);
                    break;
            }
            panel.anchoredPosition = new Vector2(0f, y);
        }

        Vector2 ToLocal(Vector3 world)
        {
            // Both canvases are screen-space overlay: world position = screen pixels.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, world, null, out var local);
            return local;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (phase == Phase.Visible) service.TappedAnywhere();
        }

        void Lift(TutorialTarget t)
        {
            var go = t.gameObject;
            liftedCanvas = go.GetComponent<Canvas>();
            addedCanvas = liftedCanvas == null;
            if (addedCanvas) liftedCanvas = go.AddComponent<Canvas>();
            oldOverride = liftedCanvas.overrideSorting;
            oldOrder = liftedCanvas.sortingOrder;
            liftedCanvas.overrideSorting = true;
            liftedCanvas.sortingOrder = settings.SortingOrder + 1;
            liftedRaycaster = go.GetComponent<GraphicRaycaster>();
            addedRaycaster = liftedRaycaster == null;
            if (addedRaycaster) liftedRaycaster = go.AddComponent<GraphicRaycaster>();
        }

        void Unlift()
        {
            if (liftedCanvas != null)
            {
                // Immediate: the raycaster needs the canvas, so it must be gone before the canvas can be removed.
                if (addedRaycaster && liftedRaycaster != null) DestroyImmediate(liftedRaycaster);
                if (addedCanvas) DestroyImmediate(liftedCanvas);
                else
                {
                    liftedCanvas.overrideSorting = oldOverride;
                    liftedCanvas.sortingOrder = oldOrder;
                }
            }
            liftedCanvas = null;
            liftedRaycaster = null;
            target = null;
        }

        static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
