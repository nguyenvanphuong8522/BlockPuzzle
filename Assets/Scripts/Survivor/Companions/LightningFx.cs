using UnityEngine;

namespace Survivor
{
    // Jagged lightning drawn with InstancedRenderer lines (a wide soft glow under a thin bright core).
    // The same seed gives the same zigzag, so change it a few times a second to make the bolt crackle.
    public static class LightningFx
    {
        public static void Bolt(InstancedRenderer renderer, RenderLayer layer, Vector2 from, Vector2 to, int segments,
            float jitter, int seed, float coreWidth, float glowWidth, Color core, Color glow)
        {
            var dir = to - from;
            if (dir.sqrMagnitude < 0.0001f) return;
            var across = new Vector2(-dir.y, dir.x).normalized;
            segments = Mathf.Max(1, segments);
            var prev = from;
            for (var k = 1; k <= segments; k++)
            {
                var t = (float)k / segments;
                var next = Vector2.Lerp(from, to, t);
                if (k < segments) next += across * ((Hash(seed + k * 17) - 0.5f) * 2f * jitter);
                renderer.Line(layer, prev, next, glowWidth, glow);
                renderer.Line(layer, prev, next, coreWidth, core);
                prev = next;
            }
        }

        // Point k of the same zigzag Bolt() draws (to start a fork from it).
        public static Vector2 PointOn(Vector2 from, Vector2 to, int segments, float jitter, int seed, int k)
        {
            var dir = to - from;
            var across = dir.sqrMagnitude > 0.0001f ? new Vector2(-dir.y, dir.x).normalized : Vector2.zero;
            var p = Vector2.Lerp(from, to, (float)k / Mathf.Max(1, segments));
            if (k > 0 && k < segments) p += across * ((Hash(seed + k * 17) - 0.5f) * 2f * jitter);
            return p;
        }

        // 0..1, stable for the same input.
        public static float Hash(int x)
        {
            unchecked
            {
                var h = (uint)x * 2654435761u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFF) / 65535f;
            }
        }
    }
}
