using UnityEngine;

namespace Survivor
{
    // Look of a continuous laser beam (blue glow + white core), shared by the laser soldier and the red mech.
    public struct LaserBeamStyle
    {
        public float CoreWidth, GlowWidth, MaxWidthScale, PulseSpeed, PulseSpacing, ThrobSpeed, ImpactSize;
        public Color CoreColor, GlowColor, HotGlowColor;
    }

    public static class LaserBeam
    {
        // One continuous beam from `from` to `to`: blue glow layers fading toward the edges, a bright white core,
        // brighter bands sliding toward the target, a flare with sparks where it hits. Only straight lines, no circles.
        // ramp 0..1 = how heated up it is (wider, brighter); fade 0..1 = fade in/out; seed shifts the animation.
        public static void Draw(InstancedRenderer renderer, in LaserBeamStyle s, Vector2 from, Vector2 to, float ramp,
            float fade, float seed = 0f)
        {
            var d = to - from;
            var length = d.magnitude;
            if (length < 0.05f || fade <= 0.01f) return;
            var dir = d / length;
            var t = Time.time + seed;
            var throb = 1f + 0.18f * Mathf.Sin(t * s.ThrobSpeed * Mathf.PI * 2f);
            var widen = Mathf.Lerp(1f, s.MaxWidthScale, ramp);
            var glow = Color.Lerp(s.GlowColor, s.HotGlowColor, ramp);
            glow.a *= fade;
            var core = s.CoreColor;
            core.a *= fade;

            var w = s.GlowWidth * widen * throb;
            for (var k = 0; k < 4; k++)
            {
                var c = glow;
                c.a *= Alphas[k];
                renderer.Line(RenderLayer.Effects, from, to, w * Widths[k], c);
            }
            var coreWidth = s.CoreWidth * widen * (0.9f + 0.2f * Mathf.Sin(t * 37f));
            var hot = Color.Lerp(core, glow, 0.35f);
            hot.a = core.a * 0.9f;
            renderer.Line(RenderLayer.Effects, from, to, coreWidth * 1.8f, hot);
            renderer.Line(RenderLayer.Effects, from, to, coreWidth, core);

            if (s.PulseSpeed > 0f && s.PulseSpacing > 0.05f)
            {
                var band = Mathf.Min(s.PulseSpacing * 0.45f, length);
                var offset = (t * s.PulseSpeed) % s.PulseSpacing;
                var shine = core;
                shine.a *= 0.55f;
                for (var p = offset - s.PulseSpacing; p < length; p += s.PulseSpacing)
                {
                    var a = Mathf.Clamp(p, 0f, length);
                    var b = Mathf.Clamp(p + band, 0f, length);
                    if (b - a < 0.01f) continue;
                    renderer.Line(RenderLayer.Effects, from + dir * a, from + dir * b, coreWidth * 2.6f, shine);
                }
            }

            var across = new Vector2(-dir.y, dir.x);
            var flare = s.ImpactSize * widen * (0.8f + 0.4f * Mathf.Sin(t * 29f));
            var flareGlow = glow;
            flareGlow.a *= 0.5f;
            renderer.Line(RenderLayer.Effects, to - across * flare, to + across * flare, w * 0.5f, flareGlow);
            renderer.Line(RenderLayer.Effects, to - across * flare * 0.5f, to + across * flare * 0.5f, coreWidth * 1.4f, core);
            for (var k = 0; k < 3; k++)
            {
                var a = t * 11f + k * 2.1f;
                var sd = (-dir * 0.6f + across * Mathf.Sin(a) * 0.9f).normalized;
                renderer.Line(RenderLayer.Effects, to + sd * flare * 0.3f, to + sd * flare * (1.1f + 0.5f * ramp), 0.03f, core);
            }
        }

        static readonly float[] Widths = { 1f, 0.72f, 0.5f, 0.34f };
        static readonly float[] Alphas = { 0.18f, 0.3f, 0.5f, 0.8f };
    }
}
