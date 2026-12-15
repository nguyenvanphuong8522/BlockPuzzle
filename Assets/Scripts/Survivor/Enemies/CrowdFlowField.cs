using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Survivor
{
    // Flow field around the hero: which way each enemy should walk to reach him fastest, going around crowds.
    //
    // A square grid of 1-unit cells (EnemySettings Flow Grid Size) centred on the hero. Every Flow Interval seconds:
    //   1. Crowd density: how much of each cell enemies cover (sum of their areas), smoothed over Flow Smoothing
    //      seconds so the field does not jump (the whole crowd switching sides every update).
    //   2. Cost of walking through a cell: 1 + Flow Crowd Cost x density. Cells outside the map walls are blocked.
    //   3. Dijkstra from the hero's cell: the cheapest way from every cell to him.
    //   4. Direction of each cell: down the slope of that distance.
    //   5. Stored as a TURN, not a direction: how far that direction is rotated from the direction the same Dijkstra
    //      gives on an empty map (octile distance). An 8-neighbour grid bends every way into 8 bands (straight / diagonal,
    //      up to ~20 degrees off); when the hero stepped into the next cell, whole bands of enemies flipped direction at
    //      once. Keeping only the turn caused by crowds and walls, open ground = no turn = straight at the hero.
    // EnemySystem's MoveJob reads it (Sample, bilinear between cells), turns its straight-at-the-hero direction by it and
    // blends that in (Flow Strength). Outside the grid, and close to the hero (Flow Near Hero), enemies walk straight.
    // Cost: one Burst job on the main thread per update (48 x 48 cells: ~0.1 ms), whatever the number of enemies.
    public sealed class CrowdFlowField : IDisposable
    {
        public const float CellSize = 1f;

        int size;
        NativeArray<float> densityA, densityB; // smoothed density, double-buffered (the grid moves with the hero)
        NativeArray<float> cost, distance;
        NativeArray<float2> flow;
        NativeArray<int> heapCell;
        NativeArray<float> heapKey;
        int2 origin;  // cell coordinates of the grid's first cell (bottom left)
        bool hasDensity;
        float timer;

        public int Size => size;
        public int2 Origin => origin;
        public NativeArray<float2> Flow => flow;
        public NativeArray<float> Distance => distance;

        public CrowdFlowField() => Allocate(48);

        void Allocate(int newSize)
        {
            if (flow.IsCreated) DisposeArrays();
            size = newSize;
            var cells = size * size;
            densityA = new NativeArray<float>(cells, Allocator.Persistent);
            densityB = new NativeArray<float>(cells, Allocator.Persistent);
            cost = new NativeArray<float>(cells, Allocator.Persistent);
            distance = new NativeArray<float>(cells, Allocator.Persistent);
            flow = new NativeArray<float2>(cells, Allocator.Persistent);
            // Lazy Dijkstra (a cell can be in the heap several times): at most one entry per edge relaxation.
            heapCell = new NativeArray<int>(cells * 8 + 1, Allocator.Persistent);
            heapKey = new NativeArray<float>(cells * 8 + 1, Allocator.Persistent);
            hasDensity = false;
            timer = 0f;
        }

        // Rebuilds the field when it is due. Enemy arrays must not be in use by a job.
        public void Update(float dt, EnemySettings tuning, float2 hero, MapBounds map, NativeArray<float2> positions,
            NativeArray<float> radius, NativeArray<float> hp, NativeArray<float2> fly, int count)
        {
            if (tuning.FlowStrength <= 0f)
            {
                hasDensity = false; // start fresh when switched back on
                return;
            }
            var wanted = math.clamp(tuning.FlowGridSize, 16, 128);
            if (wanted != size) Allocate(wanted);

            timer -= dt;
            if (timer > 0f && hasDensity) return;
            var interval = Mathf.Max(0.02f, tuning.FlowInterval);
            var elapsed = hasDensity ? interval - timer : interval;
            timer = interval;

            var heroCell = (int2)math.floor(hero / CellSize);
            var newOrigin = heroCell - size / 2;
            new BuildJob
            {
                Size = size,
                OldOrigin = origin,
                Origin = newOrigin,
                HasOld = hasDensity,
                Blend = tuning.FlowSmoothing > 0f ? 1f - math.exp(-elapsed / tuning.FlowSmoothing) : 1f,
                CrowdCost = Mathf.Max(0f, tuning.FlowCrowdCost),
                Map = map,
                Hero = hero,
                Positions = positions, Radius = radius, Hp = hp, Fly = fly, Count = count,
                DensityIn = densityA, DensityOut = densityB,
                Cost = cost, Distance = distance, Flow = flow,
                HeapCell = heapCell, HeapKey = heapKey,
            }.Run();
            (densityA, densityB) = (densityB, densityA);
            origin = newOrigin;
            hasDensity = true;
        }

        // No turn: (cos 0, sin 0).
        public static float2 NoTurn => new float2(1f, 0f);

        // Turn from the field at p (bilinear between the four nearest cell centres) as a unit (cos, sin), or NoTurn
        // outside the grid or where no way to the hero is known. Burst-safe: give it the arrays and numbers from this class.
        public static float2 Sample(NativeArray<float2> flow, int size, int2 origin, float2 p)
        {
            var local = p / CellSize - origin - 0.5f; // in cells, 0 = centre of the first cell
            var c0 = (int2)math.floor(local);
            if (math.any(c0 < 0) || math.any(c0 >= size - 1)) return NoTurn;
            var t = local - c0;
            var i = c0.y * size + c0.x;
            var a = math.lerp(flow[i], flow[i + 1], t.x);
            var b = math.lerp(flow[i + size], flow[i + size + 1], t.x);
            var v = math.lerp(a, b, t.y);
            var len = math.length(v);
            return len > 0.05f ? v / len : NoTurn;
        }

        // Direction `dir` turned by `turn` (unit cos, sin).
        public static float2 Turn(float2 dir, float2 turn) =>
            new float2(dir.x * turn.x - dir.y * turn.y, dir.x * turn.y + dir.y * turn.x);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Debug "Hiện flow field": each cell on screen tinted by its crowd density (clear = empty, red = packed, dark =
        // blocked by the walls) with an arrow the way enemies there are sent; the grid's edge and the Flow Near Hero
        // circle (inside it they walk straight). Not compiled into release builds.
        public void DrawDebug(InstancedRenderer renderer, EnemySettings tuning, Vector2 hero)
        {
            if (!hasDensity || tuning.FlowStrength <= 0f) return;
            var view = renderer.ViewRect;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(view.x / CellSize) - origin.x);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(view.y / CellSize) - origin.y);
            int x1 = Mathf.Min(size - 1, Mathf.CeilToInt(view.z / CellSize) - origin.x);
            int y1 = Mathf.Min(size - 1, Mathf.CeilToInt(view.w / CellSize) - origin.y);
            var cell = new Vector2(CellSize, CellSize) * 0.94f;
            for (var y = y0; y <= y1; y++)
            for (var x = x0; x <= x1; x++)
            {
                var c = y * size + x;
                var centre = new Vector2((x + origin.x + 0.5f) * CellSize, (y + origin.y + 0.5f) * CellSize);
                if (cost[c] >= 1e8f)
                {
                    renderer.Rect(RenderLayer.Overlay, centre, cell, new Color(0.1f, 0.1f, 0.1f, 0.5f));
                    continue;
                }
                var density = Mathf.Clamp01(densityA[c] / 1.2f);
                if (density > 0.02f)
                    renderer.Rect(RenderLayer.Overlay, centre, cell,
                        Color.Lerp(new Color(0.2f, 1f, 0.3f, 0.12f), new Color(1f, 0.15f, 0.1f, 0.45f), density));
                var f = flow[c];
                if (f.x == 0f && f.y == 0f) continue;
                var toHero = hero - centre;
                if (toHero.sqrMagnitude < 0.0001f) continue;
                var d = Turn(((float2)toHero.normalized), f); // the way an enemy there is sent (straight, turned)
                var dir = new Vector2(d.x, d.y);
                var tail = centre - dir * (CellSize * 0.3f);
                var tip = centre + dir * (CellSize * 0.3f);
                var arrow = new Color(0.3f, 0.85f, 1f, 0.9f);
                renderer.Line(RenderLayer.Overlay, tail, tip, 0.05f, arrow);
                renderer.Circle(RenderLayer.Overlay, tip, 0.07f, arrow);
            }

            // Grid edge (outside it enemies walk straight) and the Flow Near Hero circle.
            var min = new Vector2(origin.x, origin.y) * CellSize;
            var max = min + new Vector2(size, size) * CellSize;
            var edge = new Color(1f, 1f, 1f, 0.6f);
            renderer.Line(RenderLayer.Overlay, min, new Vector2(max.x, min.y), 0.08f, edge);
            renderer.Line(RenderLayer.Overlay, new Vector2(max.x, min.y), max, 0.08f, edge);
            renderer.Line(RenderLayer.Overlay, max, new Vector2(min.x, max.y), 0.08f, edge);
            renderer.Line(RenderLayer.Overlay, new Vector2(min.x, max.y), min, 0.08f, edge);
            if (tuning.FlowNearHero > 0f)
                renderer.Ring(RenderLayer.Overlay, hero, tuning.FlowNearHero, 0.03f / Mathf.Max(0.1f, tuning.FlowNearHero),
                    new Color(1f, 1f, 1f, 0.5f));
        }
#endif

        public void Dispose()
        {
            if (flow.IsCreated) DisposeArrays();
        }

        void DisposeArrays()
        {
            densityA.Dispose();
            densityB.Dispose();
            cost.Dispose();
            distance.Dispose();
            flow.Dispose();
            heapCell.Dispose();
            heapKey.Dispose();
        }

        [BurstCompile]
        struct BuildJob : IJob
        {
            public int Size;
            public int2 OldOrigin, Origin;
            public bool HasOld;
            public float Blend, CrowdCost;
            public MapBounds Map;
            public float2 Hero;
            [ReadOnly] public NativeArray<float2> Positions, Fly;
            [ReadOnly] public NativeArray<float> Radius, Hp;
            public int Count;
            [ReadOnly] public NativeArray<float> DensityIn;
            public NativeArray<float> DensityOut, Cost, Distance;
            public NativeArray<float2> Flow;
            public NativeArray<int> HeapCell;
            public NativeArray<float> HeapKey;

            const float Blocked = 1e9f;

            public void Execute()
            {
                var cells = Size * Size;

                // 1. Density now (share of each cell covered by enemies), into DensityOut.
                for (var c = 0; c < cells; c++) DensityOut[c] = 0f;
                for (var i = 0; i < Count; i++)
                {
                    if (Hp[i] <= 0f) continue;
                    var f = Fly[i];
                    if (f.x != 0f || f.y != 0f) continue; // flyers cross the crowd in a straight line
                    var cell = (int2)math.floor(Positions[i] / CellSize) - Origin;
                    if (math.any(cell < 0) || math.any(cell >= Size)) continue;
                    var r = Radius[i];
                    DensityOut[cell.y * Size + cell.x] += math.PI * r * r / (CellSize * CellSize);
                }

                // Smoothed with the last field (the grid moved by Origin - OldOrigin cells since).
                var shift = Origin - OldOrigin;
                for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var c = y * Size + x;
                    var raw = DensityOut[c];
                    var old = new int2(x, y) + shift;
                    if (HasOld && math.all(old >= 0) && math.all(old < Size))
                        DensityOut[c] = math.lerp(DensityIn[old.y * Size + old.x], raw, Blend);
                }

                // 2. Cost of walking through each cell. Outside the walls: blocked.
                for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var c = y * Size + x;
                    var centre = (new float2(x, y) + Origin + 0.5f) * CellSize;
                    Cost[c] = Map.Contains(centre) ? 1f + CrowdCost * math.min(DensityOut[c], 2f) : Blocked;
                    Distance[c] = float.MaxValue;
                }

                // 3. Dijkstra from the hero's cell.
                var heroCell = (int2)math.floor(Hero / CellSize) - Origin;
                heroCell = math.clamp(heroCell, 0, Size - 1);
                var start = heroCell.y * Size + heroCell.x;
                Distance[start] = 0f;
                var heapCount = 0;
                Push(ref heapCount, start, 0f);
                while (heapCount > 0)
                {
                    Pop(ref heapCount, out var cell, out var key);
                    if (key > Distance[cell]) continue; // stale entry
                    int cx = cell % Size, cy = cell / Size;
                    var here = Cost[cell];
                    for (var n = 0; n < 8; n++)
                    {
                        Neighbour(n, out var ox, out var oy, out var length);
                        int nx = cx + ox, ny = cy + oy;
                        if (nx < 0 || ny < 0 || nx >= Size || ny >= Size) continue;
                        var next = ny * Size + nx;
                        var there = Cost[next];
                        if (there >= Blocked) continue;
                        // No cutting a blocked corner diagonally.
                        if (ox != 0 && oy != 0 && (Cost[cy * Size + nx] >= Blocked || Cost[ny * Size + cx] >= Blocked)) continue;
                        var d = key + length * 0.5f * (math.min(here, Blocked * 0.5f) + there);
                        if (d >= Distance[next]) continue;
                        Distance[next] = d;
                        if (heapCount < HeapCell.Length) Push(ref heapCount, next, d);
                    }
                }

                // 4. Direction of each cell: down the slope of the distance (central differences), or towards its
                // cheapest neighbour where the slope is flat (on a ridge between two ways round).
                for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var c = y * Size + x;
                    var dHere = Distance[c];
                    if (dHere >= float.MaxValue || Cost[c] >= Blocked)
                    {
                        Flow[c] = float2.zero;
                        continue;
                    }
                    var gx = At(x + 1, y, dHere) - At(x - 1, y, dHere);
                    var gy = At(x, y + 1, dHere) - At(x, y - 1, dHere);
                    var g = new float2(-gx, -gy);
                    var len = math.length(g);
                    var dir = float2.zero;
                    if (len > 0.01f) dir = g / len;
                    else
                    {
                        var best = dHere;
                        for (var n = 0; n < 8; n++)
                        {
                            Neighbour(n, out var ox, out var oy, out _);
                            var dn = At(x + ox, y + oy, float.MaxValue);
                            if (dn < best)
                            {
                                best = dn;
                                dir = math.normalize(new float2(ox, oy));
                            }
                        }
                    }
                    Flow[c] = dir.x == 0f && dir.y == 0f ? float2.zero : TurnFromOpenGround(x, y, heroCell, dir);
                }
            }

            // 5. The turn from the direction the same steps give on open ground (octile distance to the hero's cell, same
            // edge handling as At) to `dir`, as a unit (cos, sin). Where open ground has no slope (the hero's cell): no turn.
            float2 TurnFromOpenGround(int x, int y, int2 hero, float2 dir)
            {
                var here = Octile(x, y, hero);
                var gx = OctileAt(x + 1, y, hero, here) - OctileAt(x - 1, y, hero, here);
                var gy = OctileAt(x, y + 1, hero, here) - OctileAt(x, y - 1, hero, here);
                var open = new float2(-gx, -gy);
                var len = math.length(open);
                if (len < 0.01f) return NoTurn;
                open /= len;
                // dir x conjugate(open): the rotation that takes `open` onto `dir`.
                return new float2(dir.x * open.x + dir.y * open.y, dir.y * open.x - dir.x * open.y);
            }

            float OctileAt(int x, int y, int2 hero, float fallback) =>
                x < 0 || y < 0 || x >= Size || y >= Size ? fallback : Octile(x, y, hero);

            // Cheapest 8-neighbour walk on an empty grid (every cell costs 1): straight steps 1, diagonal steps sqrt 2.
            static float Octile(int x, int y, int2 hero)
            {
                var d = math.abs(new int2(x, y) - hero);
                int lo = math.min(d.x, d.y), hi = math.max(d.x, d.y);
                return hi - lo + lo * 1.41421356f;
            }

            // Distance of a cell, or `fallback` outside the grid / unreachable (so the slope ignores it).
            float At(int x, int y, float fallback)
            {
                if (x < 0 || y < 0 || x >= Size || y >= Size) return fallback;
                var d = Distance[y * Size + x];
                return d >= float.MaxValue ? fallback : d;
            }

            static void Neighbour(int n, out int ox, out int oy, out float length)
            {
                switch (n)
                {
                    case 0: ox = 1; oy = 0; break;
                    case 1: ox = -1; oy = 0; break;
                    case 2: ox = 0; oy = 1; break;
                    case 3: ox = 0; oy = -1; break;
                    case 4: ox = 1; oy = 1; break;
                    case 5: ox = -1; oy = -1; break;
                    case 6: ox = 1; oy = -1; break;
                    default: ox = -1; oy = 1; break;
                }
                length = ox != 0 && oy != 0 ? 1.41421356f : 1f;
            }

            void Push(ref int count, int cell, float key)
            {
                var i = count++;
                while (i > 0)
                {
                    var parent = (i - 1) >> 1;
                    if (HeapKey[parent] <= key) break;
                    HeapKey[i] = HeapKey[parent];
                    HeapCell[i] = HeapCell[parent];
                    i = parent;
                }
                HeapKey[i] = key;
                HeapCell[i] = cell;
            }

            void Pop(ref int count, out int cell, out float key)
            {
                cell = HeapCell[0];
                key = HeapKey[0];
                count--;
                if (count == 0) return;
                var lastKey = HeapKey[count];
                var lastCell = HeapCell[count];
                var i = 0;
                while (true)
                {
                    var child = i * 2 + 1;
                    if (child >= count) break;
                    if (child + 1 < count && HeapKey[child + 1] < HeapKey[child]) child++;
                    if (HeapKey[child] >= lastKey) break;
                    HeapKey[i] = HeapKey[child];
                    HeapCell[i] = HeapCell[child];
                    i = child;
                }
                HeapKey[i] = lastKey;
                HeapCell[i] = lastCell;
            }
        }
    }
}
