using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Survivor;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

// Map walls (ChapterData > Bản đồ): for each shape, the hero walks into every wall and must stay inside; no enemy that
// was inside may end up outside; the camera never shows past a wall the map is bigger than; the boss arena fits.
// The played chapter's Map is swapped for test shapes and put back afterwards (the asset is not changed).
public class MapWallsTest
{
    [UnityTest]
    public IEnumerator HeroAndEnemiesStayInside()
    {
        SceneFlow.LoadGame(HomeSettings.LoadOrDefault());
        for (var i = 0; i < 600 && Object.FindFirstObjectByType<GameLifetimeScope>() == null; i++) yield return null;
        yield return null;
        yield return null;

        var c = Object.FindFirstObjectByType<GameLifetimeScope>().Container;
        var enemies = c.Resolve<EnemySystem>();
        var player = c.Resolve<Player>();
        var game = c.Resolve<GameController>();
        var input = c.Resolve<InputService>();
        var map = c.Resolve<MapArea>();
        var arena = c.Resolve<BossArenaSystem>();
        var spawner = c.Resolve<EnemySpawner>();
        var debug = c.Resolve<DebugSettings>();
        var chapter = c.Resolve<ChapterService>().Current;

        var savedMap = chapter.Map;
        var godModeBefore = debug.GodMode;
        var shapes = new[]
        {
            new ChapterMap { Limit = MapLimit.Rectangle, Width = 24f, Height = 40f, FlyersCrossWalls = false },
            new ChapterMap { Limit = MapLimit.LeftRight, Width = 14f, FlyersCrossWalls = false },
            new ChapterMap { Limit = MapLimit.TopBottom, Height = 20f, FlyersCrossWalls = false },
        };
        var directions = new[] { Vector2.right, Vector2.up, Vector2.left, Vector2.down, new Vector2(1f, 1f) };
        try
        {
            debug.GodMode = true;
            Time.timeScale = 4f;
            foreach (var shape in shapes)
            {
                chapter.Map = shape;
                var bounds = map.Bounds;
                player.Position = (Vector2)bounds.Center;
                var inside = new HashSet<int>();
                int escapes = 0, samples = 0, maxInside = 0;
                foreach (var dir in directions)
                {
                    var end = Time.realtimeSinceStartup + 1.2f;
                    while (Time.realtimeSinceStartup < end)
                    {
                        if (game.IsChoosing) game.ChooseUpgrade(0);
                        input.Joystick = dir;
                        yield return null;

                        Assert.IsTrue(bounds.Contains(player.Position, player.Radius - 0.01f),
                            $"{shape.Limit}: hero outside at {player.Position}");
                        var cam = (Vector2)Camera.main.transform.position;
                        var fitted = (Vector2)bounds.Fit(cam, map.HalfView);
                        Assert.Less((cam - fitted).magnitude, 0.6f, $"{shape.Limit}: camera shows past a wall at {cam}"); // shake

                        var now = 0;
                        for (var i = 0; i < enemies.Count; i++)
                        {
                            if (!enemies.IsAlive(i)) continue;
                            var id = enemies.Id[i];
                            var isIn = bounds.Contains(enemies.Position[i], enemies.Radius[i] - 0.01f);
                            if (isIn) { inside.Add(id); now++; }
                            else if (inside.Contains(id)) { escapes++; inside.Remove(id); }
                            samples++;
                        }
                        maxInside = Mathf.Max(maxInside, now);
                    }
                }
                input.Joystick = Vector2.zero;
                Debug.Log($"MAP {shape.Limit}: samples={samples} maxInside={maxInside} escapes={escapes} hero={player.Position}");
                Assert.AreEqual(0, escapes, $"{shape.Limit}: enemies left the map");
                Assert.Greater(maxInside, 0, $"{shape.Limit}: no enemy ever got inside");

                // Boss arena: inside the walls.
                spawner.SpawnBoss();
                for (var i = 0; i < 5; i++) yield return null;
                Assert.IsTrue(arena.Active, "arena did not start");
                Assert.IsTrue(bounds.Contains(arena.Center - arena.Half + Vector2.one * 0.001f) &&
                              bounds.Contains(arena.Center + arena.Half - Vector2.one * 0.001f),
                    $"{shape.Limit}: arena {arena.Center} +- {arena.Half} goes past a wall");
                enemies.KillAll();
                for (var i = 0; i < 5; i++) { if (game.IsChoosing) game.ChooseUpgrade(0); yield return null; }
                while (game.IsChoosing) { game.ChooseUpgrade(0); yield return null; }
            }
        }
        finally
        {
            chapter.Map = savedMap;
            debug.GodMode = godModeBefore;
            input.Joystick = Vector2.zero;
            Time.timeScale = 1f;
        }
    }
}
