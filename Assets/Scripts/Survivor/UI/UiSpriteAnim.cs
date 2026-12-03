using UnityEngine;
using UnityEngine.UI;

namespace Survivor
{
    // Loops sprite frames on a UI Image (unscaled time), e.g. the hero breathing on the Home hero page.
    [RequireComponent(typeof(Image))]
    public sealed class UiSpriteAnim : MonoBehaviour
    {
        [SerializeField] Sprite[] frames = new Sprite[0];
        [SerializeField, Min(0.1f)] float fps = 6f;
        [Tooltip("Seconds the last frame (e.g. a blink) is shown once per loop; 0 = it is a normal frame.")]
        [SerializeField, Min(0f)] float lastFrameHold = 0.15f;
        [Tooltip("Seconds between two plays of the last frame (blink).")]
        [SerializeField, Min(0f)] float lastFrameEvery = 3f;

        Image image;
        float time, blinkTimer;

        void Awake() => image = GetComponent<Image>();

        void Update()
        {
            if (frames == null || frames.Length == 0) return;
            var dt = Time.unscaledDeltaTime;
            time += dt;
            var loop = lastFrameHold > 0f && frames.Length > 1 ? frames.Length - 1 : frames.Length;
            var sprite = frames[(int)(time * fps) % loop];
            if (loop < frames.Length)
            {
                blinkTimer += dt;
                if (blinkTimer >= lastFrameEvery) sprite = frames[frames.Length - 1];
                if (blinkTimer >= lastFrameEvery + lastFrameHold) blinkTimer = 0f;
            }
            if (image.sprite != sprite) image.sprite = sprite;
        }
    }
}
