using UnityEngine;

namespace Survivor
{
    // Small random camera offset that fades out quickly. Weapons add to it, GameController applies it.
    // Big hits (the Buddha's palm) can also add a longer rumble with Add(amount, duration).
    public sealed class CameraShake
    {
        const float MaxStrength = 0.4f;
        const float Decay = 18f;
        const float MaxRumble = 1.2f;

        float strength;
        float rumble, rumbleTime, rumbleDuration;

        public void Add(float amount) => strength = Mathf.Min(MaxStrength, strength + amount);

        // A shake of `amount` (world units) that fades out over `duration` seconds.
        public void Add(float amount, float duration)
        {
            if (duration <= 0f)
            {
                Add(amount);
                return;
            }
            // Keep whichever rumble is stronger right now.
            var current = rumbleDuration > 0f ? rumble * Mathf.Clamp01(rumbleTime / rumbleDuration) : 0f;
            if (amount < current) return;
            rumble = Mathf.Min(MaxRumble, amount);
            rumbleTime = rumbleDuration = duration;
        }

        // Returns this frame's camera offset.
        public Vector2 Tick(float dt)
        {
            strength *= Mathf.Exp(-Decay * dt);
            var total = strength;
            if (rumbleTime > 0f)
            {
                rumbleTime = Mathf.Max(0f, rumbleTime - dt);
                var k = rumbleTime / rumbleDuration;
                total += rumble * k * k; // strong at first, eases out
            }
            return total < 0.001f ? Vector2.zero : Random.insideUnitCircle * total;
        }
    }
}
