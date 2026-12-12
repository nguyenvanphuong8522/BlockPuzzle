using UnityEngine;

namespace Survivor
{
    // Crowd zoom: the more enemies around the hero, the further the camera pulls back (up to Zoom Max), and it slowly
    // comes back in when the crowd thins. Changes are slow and eased so the player barely notices them.
    // The zoom goes into GameConfig.ViewZoom, so the camera, spawn ring, map clamp and magnet area all follow it.
    public sealed class CameraZoom
    {
        const float CountInterval = 0.25f; // enemies are counted 4x per second (the eased zoom hides the steps)

        readonly GameConfig config;
        readonly PlayerTuning tuning;
        readonly EnemySystem enemies;
        readonly Player player;

        float countTimer;
        float target = 1f;
        float velocity;

        public CameraZoom(GameConfig config, PlayerTuning tuning, EnemySystem enemies, Player player)
        {
            this.config = config;
            this.tuning = tuning;
            this.enemies = enemies;
            this.player = player;
            config.ViewZoom = 1f;
        }

        // Game time (stops while paused or on the level-up screen).
        public void Tick(float dt)
        {
            if (!tuning.CrowdZoom)
            {
                target = 1f;
                velocity = 0f;
                config.ViewZoom = 1f;
                return;
            }

            countTimer -= dt;
            if (countTimer <= 0f)
            {
                countTimer = CountInterval;
                target = TargetZoom();
            }

            if (dt <= 0f) return;
            var current = config.ViewZoom;
            var smooth = target > current ? tuning.CrowdZoomOutTime : tuning.CrowdZoomInTime;
            config.ViewZoom = Mathf.SmoothDamp(current, target, ref velocity, Mathf.Max(0.05f, smooth), Mathf.Infinity, dt);
        }

        float TargetZoom()
        {
            var max = Mathf.Max(1f, tuning.CrowdZoomMax);
            if (max <= 1f) return 1f;
            // Counted inside a circle sized on the normal (unzoomed) view, so zooming out does not count more enemies.
            var aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 9f / 16f;
            var halfW = config.BaseViewWidth * 0.5f;
            var halfH = halfW / Mathf.Max(0.1f, aspect);
            var radius = Mathf.Sqrt(halfW * halfW + halfH * halfH) * tuning.CrowdZoomRadius;
            var count = enemies.CountNear(player.Position, radius);
            var start = tuning.CrowdZoomStartCount;
            var full = Mathf.Max(start + 1, tuning.CrowdZoomFullCount);
            var t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, full, count));
            return Mathf.Lerp(1f, max, t);
        }
    }
}
