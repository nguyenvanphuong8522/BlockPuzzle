using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // Bottom tab bar of the Home screen (shop, gear, chapter + locked ones). The picked tab grows wider and pushes its
    // neighbours aside (widths are weights, tweened with a small overshoot), its icon pops up and its label shows; its
    // page is shown and the others hidden. A locked tab only shakes its icon and raises LockedTapped.
    // Tabs are placed by this script (no LayoutGroup): anchors at the left middle of the bar.
    public sealed class HomeTabBar : MonoBehaviour
    {
        [Serializable]
        public sealed class Tab
        {
            public TapButton Button;
            public Image Background;
            public RectTransform Icon;
            public TextMeshProUGUI Label;
            [Tooltip("Shown while this tab is picked (null = nothing).")]
            public GameObject Page;
            [Tooltip("Locked = can not be picked (coming soon).")]
            public bool Locked;
        }

        [SerializeField] Tab[] tabs = new Tab[0];
        [Tooltip("Tab picked when the screen opens.")]
        [SerializeField] int startTab = 2;

        [Header("Look")]
        [Tooltip("Width of the picked tab compared to the others (1 = all the same).")]
        [SerializeField, Min(1f)] float selectedWidth = 1.7f;
        [Tooltip("Gap between two tabs.")]
        [SerializeField, Min(0f)] float gap = 6f;
        [Tooltip("Seconds of the grow / shrink animation.")]
        [SerializeField, Min(0.01f)] float duration = 0.35f;
        [Tooltip("How far the picked tab itself rises (it sticks out above the bar).")]
        [SerializeField] float tabRaise = 30f;
        [Tooltip("How far the picked icon moves up (inside the tab, on top of Tab Raise).")]
        [SerializeField] float iconRaise = 26f;
        [Tooltip("Scale of the picked icon.")]
        [SerializeField, Min(0.1f)] float iconScale = 1.35f;
        [Tooltip("Background picture of a tab that is not picked (null = tint the current picture with Normal Color).")]
        [SerializeField] Sprite normalSprite;
        [Tooltip("Background picture of the picked tab (null = tint with Selected Color).")]
        [SerializeField] Sprite selectedSprite;
        [Tooltip("Tint of a locked tab when the pictures are set (it uses Normal Sprite).")]
        [SerializeField] Color lockedTint = new Color(0.55f, 0.55f, 0.6f);
        [SerializeField] Color normalColor = new Color(0.24f, 0.29f, 0.37f);
        [SerializeField] Color selectedColor = new Color(1f, 0.72f, 0.15f);
        [SerializeField] Color lockedColor = new Color(0.15f, 0.17f, 0.25f);

        bool UsesSprites => normalSprite != null && selectedSprite != null;

        public event Action<int> Selected;
        public event Action LockedTapped;

        float[] weights;    // width weights (1 = normal)
        float[] picked;     // 0 = normal, 1 = picked (icon raise / scale, label alpha, color)
        Vector3[] iconRest;
        float[] tabHeight;  // height of each tab when not picked
        Tween[] tweens;
        bool dirty;
        int current = -1;

        public int Current => current;
        public int Count => tabs.Length;
        public bool IsLocked(int index) => index >= 0 && index < tabs.Length && tabs[index].Locked;

        // Tab buttons become tutorial targets "home.tab.<index>".
        public void MarkTutorialTargets()
        {
            for (var i = 0; i < tabs.Length; i++)
                if (tabs[i].Button != null) TutorialTarget.Mark(tabs[i].Button.gameObject, TutorialTargets.HomeTab(i));
        }

        void Awake()
        {
            weights = new float[tabs.Length];
            picked = new float[tabs.Length];
            iconRest = new Vector3[tabs.Length];
            tabHeight = new float[tabs.Length];
            tweens = new Tween[tabs.Length * 2];
            for (var i = 0; i < tabs.Length; i++)
            {
                var index = i;
                weights[i] = 1f;
                if (tabs[i].Icon != null) iconRest[i] = tabs[i].Icon.anchoredPosition;
                if (tabs[i].Button != null) tabHeight[i] = ((RectTransform)tabs[i].Button.transform).sizeDelta.y;
                if (tabs[i].Button != null) tabs[i].Button.OnPressed = () => Press(index);
            }
            Select(Mathf.Clamp(startTab, 0, Mathf.Max(0, tabs.Length - 1)), false);
        }

        void Press(int index)
        {
            if (tabs[index].Locked)
            {
                var icon = tabs[index].Icon;
                if (icon != null)
                {
                    icon.DOKill(true);
                    icon.DOShakeRotation(0.4f, new Vector3(0f, 0f, 25f), 14).SetUpdate(true).SetLink(icon.gameObject);
                }
                LockedTapped?.Invoke();
                return;
            }
            Select(index, true);
        }

        // Picks a tab (ignored when locked). animate = false snaps (screen opening).
        public void Select(int index, bool animate)
        {
            if (index < 0 || index >= tabs.Length || tabs[index].Locked || index == current) return;
            current = index;
            for (var i = 0; i < tabs.Length; i++)
            {
                var on = i == index;
                var page = tabs[i].Page;
                if (page != null)
                {
                    page.SetActive(on);
                    if (on && animate) ShowPage(page);
                }
                Animate(i, on ? selectedWidth : 1f, on ? 1f : 0f, animate);
            }
            dirty = true;
            Selected?.Invoke(index);
        }

        void Animate(int i, float weight, float pick, bool animate)
        {
            tweens[i * 2]?.Kill();
            tweens[i * 2 + 1]?.Kill();
            if (!animate)
            {
                weights[i] = weight;
                picked[i] = pick;
                return;
            }
            tweens[i * 2] = DOTween.To(() => weights[i], v => { weights[i] = v; dirty = true; }, weight, duration)
                .SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            tweens[i * 2 + 1] = DOTween.To(() => picked[i], v => { picked[i] = v; dirty = true; }, pick, duration)
                .SetEase(pick > 0.5f ? Ease.OutBack : Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
        }

        static void ShowPage(GameObject page)
        {
            var group = page.GetComponent<CanvasGroup>();
            if (group == null) group = page.AddComponent<CanvasGroup>();
            DOTween.Kill(group);
            group.alpha = 0f;
            DOTween.To(() => group.alpha, v => group.alpha = v, 1f, 0.2f).SetTarget(group).SetUpdate(true).SetLink(page);
        }

        void LateUpdate()
        {
            if (dirty) Relayout();
        }

        void OnRectTransformDimensionsChange() => dirty = true;

        void Relayout()
        {
            dirty = false;
            if (weights == null || tabs.Length == 0) return;
            var bar = (RectTransform)transform;
            var total = 0f;
            for (var i = 0; i < tabs.Length; i++) total += Mathf.Max(0.05f, weights[i]);
            var width = bar.rect.width - gap * (tabs.Length + 1);
            var x = gap;
            for (var i = 0; i < tabs.Length; i++)
            {
                var tab = tabs[i];
                var w = width * Mathf.Max(0.05f, weights[i]) / total;
                var p = picked[i];
                var rt = (RectTransform)tab.Button.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                // Grows upward: the bottom edge stays on the bar, the top sticks out by Tab Raise.
                var grow = tabRaise * p;
                rt.anchoredPosition = new Vector2(x + w * 0.5f, grow * 0.5f);
                rt.sizeDelta = new Vector2(w, tabHeight[i] + grow);
                x += w + gap;

                if (tab.Icon != null)
                {
                    tab.Icon.anchoredPosition = iconRest[i] + new Vector3(0f, iconRaise * p, 0f);
                    tab.Icon.localScale = Vector3.one * Mathf.LerpUnclamped(1f, iconScale, p);
                }
                if (tab.Label != null) tab.Label.alpha = Mathf.Clamp01(p);
                if (tab.Background != null) PaintBackground(tab, p);
            }
        }

        // With both pictures set, the picked tab shows Selected Sprite (from halfway through the pick animation), the
        // others Normal Sprite; the pictures are 9-sliced so the stretching tab keeps its frame. Otherwise: colour tint.
        void PaintBackground(Tab tab, float p)
        {
            var image = tab.Background;
            if (!UsesSprites)
            {
                image.color = tab.Locked ? lockedColor : Color.LerpUnclamped(normalColor, selectedColor, Mathf.Clamp01(p));
                return;
            }
            var sprite = !tab.Locked && p >= 0.5f ? selectedSprite : normalSprite;
            if (image.sprite != sprite) image.sprite = sprite;
            if (image.type != Image.Type.Sliced && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            image.color = tab.Locked ? lockedTint : Color.white;
        }
    }
}
