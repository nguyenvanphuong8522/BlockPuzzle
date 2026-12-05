using UnityEngine;

namespace Survivor
{
    // Endless ground props. Nothing is stored: each world cell hashes to the same decoration every frame, so the world
    // looks consistent however far the player walks. The played chapter's Decorations (ChapterData > Bối cảnh) are used
    // when it has some; otherwise SpriteCatalog's (beach rocks and palms).
    public sealed class DecorationSystem
    {
        const float CellSize = 5f;
        const float DefaultDensity = 0.3f; // chance that a cell has a decoration

        readonly SpriteCatalog sprites;
        readonly ChapterService chapters;
        readonly MapArea map; // no props beyond the map walls

        public DecorationSystem(SpriteCatalog sprites, ChapterService chapters, MapArea map)
        {
            this.map = map;
            this.sprites = sprites;
            this.chapters = chapters;
        }

        public void Draw(InstancedRenderer renderer, Camera camera)
        {
            var chapter = chapters != null ? chapters.Current : null;
            var own = chapter != null && chapter.Decorations != null && chapter.Decorations.Length > 0;
            var count = own ? chapter.Decorations.Length : sprites.Decorations?.Length ?? 0;
            if (count == 0) return;
            var density = own ? chapter.DecorationDensity : DefaultDensity;
            var totalWeight = 0f;
            if (own)
                foreach (var d in chapter.Decorations)
                    if (d != null && d.Sprite != null) totalWeight += d.Weight;
            if (own && totalWeight <= 0f) return;

            var halfH = camera.orthographicSize + 3f;
            var halfW = halfH * camera.aspect + 3f;
            var c = (Vector2)camera.transform.position;
            var bounds = map.Bounds;
            int x0 = Mathf.FloorToInt((c.x - halfW) / CellSize), x1 = Mathf.FloorToInt((c.x + halfW) / CellSize);
            int y0 = Mathf.FloorToInt((c.y - halfH) / CellSize), y1 = Mathf.FloorToInt((c.y + halfH) / CellSize);

            for (var x = x0; x <= x1; x++)
            for (var y = y0; y <= y1; y++)
            {
                var h = Hash(x, y);
                if (Rand(h, 0) > density) continue;

                Sprite sprite;
                float height;
                bool flat;
                if (own)
                {
                    var d = Pick(chapter.Decorations, Rand(h, 1) * totalWeight);
                    if (d == null) continue;
                    sprite = d.Sprite;
                    height = d.Height;
                    flat = d.Flat;
                }
                else
                {
                    var index = (int)(Rand(h, 1) * count) % count;
                    sprite = sprites.Decorations[index];
                    height = index < sprites.DecorationHeights.Length ? sprites.DecorationHeights[index] : 1f;
                    flat = height < 0.8f;
                }
                if (sprite == null) continue;

                var pos = new Vector2((x + 0.15f + Rand(h, 2) * 0.7f) * CellSize, (y + 0.15f + Rand(h, 3) * 0.7f) * CellSize);
                if (!bounds.Contains(pos, height * 0.3f)) continue; // beyond (or on) a wall
                // Standing props (rocks, trees) are depth-sorted with characters by their base; flat ones lie on the ground.
                renderer.Sprite(flat ? RenderLayer.Decorations : RenderLayer.World, sprite, pos, height, Color.white,
                    flipX: Rand(h, 4) > 0.5f, sortY: pos.y - height * 0.45f);
            }
        }

        static ChapterDecoration Pick(ChapterDecoration[] list, float roll)
        {
            ChapterDecoration last = null;
            foreach (var d in list)
            {
                if (d == null || d.Sprite == null || d.Weight <= 0f) continue;
                last = d;
                roll -= d.Weight;
                if (roll <= 0f) return d;
            }
            return last;
        }

        static uint Hash(int x, int y)
        {
            unchecked
            {
                var h = (uint)x * 374761393u + (uint)y * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        // Deterministic 0..1 value for this cell; salt picks a different value per property.
        static float Rand(uint hash, uint salt)
        {
            unchecked
            {
                var h = hash ^ (salt * 2654435761u);
                h = (h ^ (h >> 15)) * 2246822519u;
                h ^= h >> 13;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
