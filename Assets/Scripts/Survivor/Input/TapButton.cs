using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Survivor
{
    // Every UI button. Shrinks while held and springs back on release (unscaled time: works while the game is paused),
    // and plays its own sound when clicked. Not interactable = no animation, no sound, OnPressed not called.
    public sealed class TapButton : MonoBehaviour, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler,
        IPointerExitHandler
    {
        public Action OnPressed;

        // Any interactable button was clicked (TutorialService listens).
        public static event Action<TapButton> AnyPressed;

        [Tooltip("Off = the button ignores taps (no animation, no sound, OnPressed not called).")]
        [SerializeField] bool interactable = true;

        [Header("Press animation")]
        [Tooltip("Scale while held down, relative to its normal scale (1 = no press animation).")]
        [SerializeField, Range(0.5f, 1f)] float pressScale = 0.9f;
        [Tooltip("Seconds to shrink when pressed.")]
        [SerializeField, Min(0f)] float pressTime = 0.06f;
        [Tooltip("Seconds to spring back when released.")]
        [SerializeField, Min(0f)] float releaseTime = 0.25f;

        [Header("Sound")]
        [Tooltip("Play a sound when clicked.")]
        [SerializeField] bool playSound = true;
        [Tooltip("Which sound (clips are set in AudioCatalog).")]
        [SerializeField] Sfx sound = Sfx.Click;
        [SerializeField, Range(0f, 1f)] float volume = 1f;
        [Tooltip("1 = original pitch, 2 = one octave up.")]
        [SerializeField, Range(0.5f, 2f)] float pitch = 1f;

        Vector3 rest;
        bool pressed;
        Tween tween;

        public bool Interactable
        {
            get => interactable;
            set
            {
                interactable = value;
                if (!value) Release();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!interactable) return;
            if (playSound) AudioService.Current?.PlayAtPitch(sound, pitch, volume, 0f);
            AnyPressed?.Invoke(this); // tutorials: "tap the highlighted button" (before OnPressed, which may change scene)
            OnPressed?.Invoke();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!interactable || pressScale >= 1f) return;
            if (tween == null || !tween.IsActive()) rest = transform.localScale; // mid-animation: keep the real size
            pressed = true;
            Play(rest * pressScale, pressTime, Ease.OutQuad);
        }

        public void OnPointerUp(PointerEventData eventData) => Release();

        public void OnPointerExit(PointerEventData eventData) => Release();

        void Release()
        {
            if (!pressed) return;
            pressed = false;
            Play(rest, releaseTime, Ease.OutBack);
        }

        void Play(Vector3 target, float time, Ease ease)
        {
            tween?.Kill();
            tween = transform.DOScale(target, time).SetEase(ease).SetUpdate(true).SetLink(gameObject);
        }

        // Hidden mid-press (popup closed): come back at the normal size.
        void OnDisable()
        {
            if (tween != null && tween.IsActive())
            {
                tween.Kill();
                transform.localScale = rest;
            }
            tween = null;
            pressed = false;
        }
    }
}
