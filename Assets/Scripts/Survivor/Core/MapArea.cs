using UnityEngine;

namespace Survivor
{
    // The played chapter's map walls (ChapterData > Bản đồ). One place for every rule about them:
    //   - Player.Tick and the enemy move job stop at the walls (Bounds.Confine)
    //   - EnemySystem.Spawn moves spawn points inside the map, still off screen (SpawnPointFor)
    //   - the camera and the boss arena stay inside (CameraCenter, BossArenaSystem)
    //   - Draw covers the ground beyond the walls; DecorationSystem puts no props there
    // A new map shape only needs a MapLimit value and its walls in ChapterMap.Bounds.
    public sealed class MapArea
    {
        readonly ChapterService chapters;
        readonly GameConfig config;

        public MapArea(ChapterService chapters, GameConfig config)
        {
            this.chapters = chapters;
            this.config = config;
        }

        public ChapterMap Map => chapters?.Current != null ? chapters.Current.Map : null;
        public MapBounds Bounds => Map != null ? Map.Bounds : MapBounds.None;
        public bool HasWalls => Map != null && Map.Limit != MapLimit.Endless;
        public bool FlyersCrossWalls => Map == null || Map.FlyersCrossWalls;
        public Vector2 Start => HasWalls ? (Vector2)Bounds.Center : Vector2.zero;

        // Half the size of the visible world (same numbers as the camera).
        public Vector2 HalfView
        {
            get
            {
                var cam = Camera.main;
                var aspect = cam != null ? cam.aspect : Screen.height > 0 ? (float)Screen.width / Screen.height : 9f / 16f;
                return new Vector2(config.ViewWidth * 0.5f, config.CameraSizeFor(aspect));
            }
        }

        // The camera follows the hero but never shows beyond a wall when the map is bigger than the screen;
        // on an axis where the map is smaller, it stays centered on the map.
        public Vector2 CameraCenter(Vector2 hero) => Bounds.Fit(hero, HalfView);

        // See MapBounds.SpawnPoint. `radius` = the enemy's body.
        public Vector2 SpawnPointFor(Vector2 wanted, Vector2 hero, float radius)
        {
            if (!HasWalls) return wanted;
            var center = CameraCenter(hero);
            var half = HalfView;
            return Bounds.SpawnPoint(wanted, center - half, center + half, radius + 0.5f);
        }

        // Ground beyond the walls darkened, and the wall lines. Only the visible part is drawn.
        public void Draw(InstancedRenderer renderer, Vector2 cameraCenter)
        {
            var map = Map;
            if (!HasWalls) return;
            var b = Bounds;
            Vector2 min = b.Min, max = b.Max;
            var half = HalfView + Vector2.one * 2f;
            var vmin = cameraCenter - half;
            var vmax = cameraCenter + half;

            // Visible part of the map on each axis (the whole view on an endless axis).
            var x0 = Mathf.Max(vmin.x, min.x);
            var x1 = Mathf.Min(vmax.x, max.x);
            var y0 = Mathf.Max(vmin.y, min.y);
            var y1 = Mathf.Min(vmax.y, max.y);

            var outside = map.OutsideColor;
            if (b.LimitsX)
            {
                if (vmin.x < min.x) Fill(renderer, new Vector2(vmin.x, vmin.y), new Vector2(min.x, vmax.y), outside);
                if (vmax.x > max.x) Fill(renderer, new Vector2(max.x, vmin.y), new Vector2(vmax.x, vmax.y), outside);
            }
            if (b.LimitsY && x1 > x0) // between the side walls only, so corners are not darkened twice
            {
                if (vmin.y < min.y) Fill(renderer, new Vector2(x0, vmin.y), new Vector2(x1, min.y), outside);
                if (vmax.y > max.y) Fill(renderer, new Vector2(x0, max.y), new Vector2(x1, vmax.y), outside);
            }

            var t = map.WallThickness;
            if (t <= 0f) return;
            var wall = map.WallColor;
            if (b.LimitsX && y1 > y0)
            {
                var length = y1 - y0 + (b.LimitsY ? t : 0f); // runs past the corners so they close neatly
                var cy = (y0 + y1) * 0.5f;
                if (min.x >= vmin.x) renderer.Rect(RenderLayer.Shadows, new Vector2(min.x, cy), new Vector2(t, length), wall);
                if (max.x <= vmax.x) renderer.Rect(RenderLayer.Shadows, new Vector2(max.x, cy), new Vector2(t, length), wall);
            }
            if (b.LimitsY && x1 > x0)
            {
                var cx = (x0 + x1) * 0.5f;
                if (min.y >= vmin.y) renderer.Rect(RenderLayer.Shadows, new Vector2(cx, min.y), new Vector2(x1 - x0, t), wall);
                if (max.y <= vmax.y) renderer.Rect(RenderLayer.Shadows, new Vector2(cx, max.y), new Vector2(x1 - x0, t), wall);
            }
        }

        static void Fill(InstancedRenderer renderer, Vector2 from, Vector2 to, Color color)
        {
            if (to.x <= from.x || to.y <= from.y) return;
            renderer.Rect(RenderLayer.Shadows, (from + to) * 0.5f, to - from, color);
        }
    }
}
