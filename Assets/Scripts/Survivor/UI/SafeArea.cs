using System.Collections.Generic;
using UnityEngine;

namespace Survivor
{
    // Keeps a UI container inside the screen's safe area (notch, punch-hole camera, rounded corners, home bar).
    // Put it on a RectTransform stretched over a full-screen canvas: its anchors become the safe rectangle.
    // "Bleed" children (backgrounds, top strips, dims) stay glued to the real screen edges they touch, so the
    // screen has no empty band: only buttons and text move in. Follows rotation / resolution changes.
    // Added in code: BasePopup (AnimatedGroup of every popup, Home included) and HudView.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeArea : MonoBehaviour
    {
        [Tooltip("Children that stay stretched to the screen edges they touch (backgrounds, top strips).")]
        [SerializeField] List<RectTransform> bleed = new List<RectTransform>();

        // Test without a notched device: a safe rectangle in screen pixels (null = the real Screen.safeArea).
        public static Rect? Override;

        RectTransform rect;
        Rect lastSafe;
        Vector2Int lastScreen;
        Vector2 lastParentSize;
        readonly Dictionary<RectTransform, (Vector2 min, Vector2 max)> baseOffsets =
            new Dictionary<RectTransform, (Vector2, Vector2)>();

        // Child names treated as full-screen backgrounds by Fit.
        static readonly string[] BleedNames = { "Background", "Bg", "Dim", "TopStrip", "JoystickArea" };

        // Adds the component to a stretched container (once) and marks its background children as bleed.
        public static SafeArea Fit(RectTransform container)
        {
            if (container == null) return null;
            var area = container.GetComponent<SafeArea>();
            if (area == null) area = container.gameObject.AddComponent<SafeArea>();
            foreach (RectTransform child in container)
                if (System.Array.IndexOf(BleedNames, child.name) >= 0 && !area.bleed.Contains(child)) area.bleed.Add(child);
            area.Apply(true);
            return area;
        }

        // Moves every child of `root` (a full-screen canvas whose children are laid out directly on it, like the HUD)
        // into a new safe-area container, keeping their draw order. Bleed children go in too, behind the rest.
        public static SafeArea WrapChildren(RectTransform root)
        {
            var go = new GameObject("SafeArea", typeof(RectTransform));
            var container = (RectTransform)go.transform;
            container.SetParent(root, false);
            container.anchorMin = Vector2.zero;
            container.anchorMax = Vector2.one;
            container.offsetMin = container.offsetMax = Vector2.zero;
            var children = new List<Transform>();
            foreach (Transform child in root)
                if (child != container) children.Add(child);
            foreach (var child in children) child.SetParent(container, false);
            container.SetAsFirstSibling();
            return Fit(container);
        }

        void Awake() => rect = (RectTransform)transform;

        void OnEnable() => Apply(true);

        void LateUpdate() => Apply(false);

        void Apply(bool force)
        {
            if (rect == null) rect = (RectTransform)transform;
            var screen = new Vector2Int(Screen.width, Screen.height);
            var safe = Override ?? Screen.safeArea;
            var parent = rect.parent as RectTransform;
            var parentSize = parent != null ? parent.rect.size : Vector2.zero; // 0 until the canvas is laid out
            if (!force && safe == lastSafe && screen == lastScreen && parentSize == lastParentSize) return;
            lastParentSize = parentSize;
            if (screen.x <= 0 || screen.y <= 0) return;
            lastSafe = safe;
            lastScreen = screen;

            var min = new Vector2(Mathf.Clamp01(safe.xMin / screen.x), Mathf.Clamp01(safe.yMin / screen.y));
            var max = new Vector2(Mathf.Clamp01(safe.xMax / screen.x), Mathf.Clamp01(safe.yMax / screen.y));
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            // Insets in this container's own units (the parent covers the whole screen).
            if (parent == null) return;
            var size = parentSize;
            var left = min.x * size.x;
            var bottom = min.y * size.y;
            var right = (1f - max.x) * size.x;
            var top = (1f - max.y) * size.y;
            foreach (var child in bleed)
            {
                if (child == null) continue;
                if (!baseOffsets.TryGetValue(child, out var start))
                {
                    start = (child.offsetMin, child.offsetMax);
                    baseOffsets[child] = start;
                }
                child.offsetMin = start.min - new Vector2(child.anchorMin.x <= 0f ? left : 0f, child.anchorMin.y <= 0f ? bottom : 0f);
                child.offsetMax = start.max + new Vector2(child.anchorMax.x >= 1f ? right : 0f, child.anchorMax.y >= 1f ? top : 0f);
            }
        }
    }
}
