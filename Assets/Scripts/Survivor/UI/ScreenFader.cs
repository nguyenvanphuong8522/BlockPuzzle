using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // Scene change curtain (Home -> run, run -> Home, Restart): a full-screen color on top of every UI that fades in,
    // the switch happens while the screen is covered, then it fades out. Blocks taps while covering.
    // Made in code (no prefab), one for the whole game: it stays across scene loads (it covers the screen while the
    // next scene loads). Timing and color in HomeSettings "Chuyển cảnh".
    public sealed class ScreenFader : MonoBehaviour
    {
        Image image;
        CanvasGroup group;

        public bool Busy { get; private set; }

        static ScreenFader instance;

        // The curtain (created the first time).
        public static ScreenFader Get(Color color)
        {
            if (instance == null) instance = Create(color);
            instance.image.color = color;
            return instance;
        }

        static ScreenFader Create(Color color)
        {
            var go = new GameObject("ScreenFader", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000; // above HUD (0), popups (200+) and the debug panel
            go.AddComponent<GraphicRaycaster>();
            var fader = go.AddComponent<ScreenFader>();
            fader.group = go.GetComponent<CanvasGroup>();
            var img = new GameObject("Curtain", typeof(RectTransform), typeof(Image));
            img.transform.SetParent(go.transform, false);
            var rt = (RectTransform)img.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            fader.image = img.GetComponent<Image>();
            fader.image.color = color;
            fader.Set(0f);
            return fader;
        }

        void Set(float alpha)
        {
            group.alpha = alpha;
            group.blocksRaycasts = alpha > 0.01f;
        }

        // Cover the screen, run `whileCovered`, then uncover (cuts short a reveal that is still running).
        public void Transition(float coverTime, float revealTime, Action whileCovered)
        {
            Busy = true;
            DOTween.Kill(this);
            group.blocksRaycasts = true;
            Fade(1f, coverTime).SetEase(Ease.InQuad).SetUpdate(true).SetTarget(this).OnComplete(() =>
            {
                whileCovered?.Invoke();
                Reveal(revealTime);
            });
        }

        // Cover the screen and stay covered (e.g. before loading the scene again).
        public void Cover(float time, Action onCovered)
        {
            Busy = true;
            DOTween.Kill(this);
            group.blocksRaycasts = true;
            Fade(1f, time).SetEase(Ease.InQuad).SetUpdate(true).SetTarget(this).OnComplete(() => onCovered?.Invoke());
        }

        // Start covered and fade out (right after a scene load).
        public void Reveal(float time)
        {
            Busy = true;
            DOTween.Kill(this);
            if (group.alpha <= 0f) Set(1f);
            Fade(0f, time).SetEase(Ease.OutQuad).SetUpdate(true).SetTarget(this).OnComplete(() =>
            {
                Set(0f);
                Busy = false;
            });
        }

        Tweener Fade(float to, float time) => DOTween.To(() => group.alpha, a => group.alpha = a, to, time);

        void OnDestroy() => DOTween.Kill(this);
    }
}
