using System;
using Unity.Mathematics;
using UnityEngine;

namespace Survivor
{
    // Which sides of a chapter's map have walls. Saved in assets: only add at the end.
    public enum MapLimit
    {
        Endless,     // no walls (the old endless map)
        Rectangle,   // walls on all four sides: Width x Height
        LeftRight,   // walls left and right (Width), endless up and down
        TopBottom,   // walls top and bottom (Height), endless left and right
    }

    // A chapter's map shape (ChapterData > Bản đồ). Live-tunable.
    [Serializable]
    public sealed class ChapterMap
    {
        [Tooltip("Which sides have walls. Endless = no walls.")]
        public MapLimit Limit = MapLimit.Endless;
        [Tooltip("Distance between the left and right walls (world units; the screen is Camera View Width wide, 18). " +
                 "Used by Rectangle and Left Right.")]
        [Min(2f)] public float Width = 30f;
        [Tooltip("Distance between the top and bottom walls (world units; the screen is about 32 high). " +
                 "Used by Rectangle and Top Bottom.")]
        [Min(2f)] public float Height = 40f;
        [Tooltip("Middle of the map. The hero starts here.")]
        public Vector2 Center;
        [Tooltip("On = flying swarms (SpawnTimeline Swarm events) fly over the walls. Off = they are stopped like everyone.")]
        public bool FlyersCrossWalls = true;

        [Header("Look")]
        [Tooltip("Covers the ground beyond the walls.")]
        public Color OutsideColor = new Color(0.04f, 0.05f, 0.06f, 0.92f);
        [Tooltip("The wall line.")]
        public Color WallColor = new Color(0.95f, 0.85f, 0.55f, 0.9f);
        [Min(0f)] public float WallThickness = 0.25f;

        public bool LimitsX => Limit == MapLimit.Rectangle || Limit == MapLimit.LeftRight;
        public bool LimitsY => Limit == MapLimit.Rectangle || Limit == MapLimit.TopBottom;

        public MapBounds Bounds
        {
            get
            {
                var half = new float2(LimitsX ? Width * 0.5f : MapBounds.Endless, LimitsY ? Height * 0.5f : MapBounds.Endless);
                float2 center = Center;
                // An endless axis is centered on 0, so its huge numbers stay exact.
                if (!LimitsX) center.x = 0f;
                if (!LimitsY) center.y = 0f;
                return new MapBounds { Min = center - half, Max = center + half };
            }
        }
    }

    // Axis-aligned walls of the map. An axis without walls goes from -Endless to +Endless, so every rule below works
    // the same for all shapes (Endless, Rectangle, LeftRight, TopBottom). Plain struct: usable in Burst jobs.
    public struct MapBounds
    {
        public const float Endless = 1e7f;
        public float2 Min, Max;

        public static MapBounds None => new MapBounds { Min = new float2(-Endless), Max = new float2(Endless) };

        public bool LimitsX => Min.x > -Endless;
        public bool LimitsY => Min.y > -Endless;
        public float2 Center => (Min + Max) * 0.5f;
        public float2 Size => Max - Min;

        // Range a body of this radius may stand in. A body bigger than the map stays in its middle.
        void Inner(float2 margin, out float2 lo, out float2 hi)
        {
            var mid = Center;
            lo = math.min(Min + margin, mid);
            hi = math.max(Max - margin, mid);
        }

        public bool Contains(float2 p, float margin = 0f)
        {
            Inner(new float2(margin), out var lo, out var hi);
            return math.all(p >= lo) && math.all(p <= hi);
        }

        public float2 Clamp(float2 p, float margin)
        {
            Inner(new float2(margin), out var lo, out var hi);
            return math.clamp(p, lo, hi);
        }

        // Moving from `from` to `to`: stopped by the walls. One way only: something still outside (it spawned there)
        // can walk in, but can't go further out; once inside it can't leave.
        public float2 Confine(float2 from, float2 to, float margin)
        {
            Inner(new float2(margin), out var lo, out var hi);
            return math.clamp(to, math.min(lo, from), math.max(hi, from));
        }

        // A box of this half size placed as close to `center` as it can while inside the walls; on an axis where it
        // doesn't fit, centered on the map. Used for the camera and the boss arena.
        public float2 Fit(float2 center, float2 half)
        {
            Inner(half, out var lo, out var hi);
            return math.clamp(center, lo, hi);
        }

        // A box size made no bigger than the map (e.g. the boss arena).
        public float2 FitSize(float2 size) => math.min(size, Size);

        // Where an enemy meant for `wanted` (just off screen) appears: unchanged inside the map. Outside, it is pulled
        // inside; if that point is on screen, it moves past the nearest screen edge, still inside the map. If the map
        // has no such point (it is all on screen), it stays outside and walks in (see Confine).
        public float2 SpawnPoint(float2 wanted, float2 viewMin, float2 viewMax, float margin)
        {
            if (Contains(wanted, margin)) return wanted;
            var inside = Clamp(wanted, margin);
            var outMin = viewMin - margin;
            var outMax = viewMax + margin;
            if (math.any(inside <= outMin) || math.any(inside >= outMax)) return inside; // already off screen

            Inner(new float2(margin), out var lo, out var hi);
            var best = wanted;
            var bestSq = float.MaxValue;
            Try(new float2(outMin.x, inside.y), wanted, lo, hi, ref best, ref bestSq);
            Try(new float2(outMax.x, inside.y), wanted, lo, hi, ref best, ref bestSq);
            Try(new float2(inside.x, outMin.y), wanted, lo, hi, ref best, ref bestSq);
            Try(new float2(inside.x, outMax.y), wanted, lo, hi, ref best, ref bestSq);
            return best;
        }

        static void Try(float2 p, float2 wanted, float2 lo, float2 hi, ref float2 best, ref float bestSq)
        {
            if (math.any(p < lo) || math.any(p > hi)) return;
            var sq = math.lengthsq(p - wanted);
            if (sq >= bestSq) return;
            bestSq = sq;
            best = p;
        }
    }
}
