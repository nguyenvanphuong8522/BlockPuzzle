using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Survivor
{
    // Builds the per-instance GPU data for all enemies (shadow + sprite or circle) in Burst jobs,
    // then hands it to the renderer as whole blocks. Thousands of enemies cost well under a millisecond.
    public sealed class EnemyDrawer : IDisposable
    {
        readonly GameConfig config;
        readonly SpriteCatalog sprites;

        // Lookup tables: frames of all enemy types, flattened.
        SpriteAnim[] tableSource;
        bool tablesBuilt;
        readonly List<Texture> textures = new List<Texture>();
        NativeArray<float4> frameUv;
        NativeArray<float> frameAspect;
        NativeArray<float4> frameTrim;
        NativeArray<int> frameTexture;
        NativeArray<int> typeFrameStart;
        NativeArray<int> typeFrameCount;
        NativeArray<float> typeFps;
        NativeArray<float4> typeColor;
        // Per type, refreshed every frame by EnemySystem (live-tunable): drawn sprite height (0 = from the radius) and
        // how much bigger an elite of that type is drawn.
        NativeArray<float> typeHeight, typeEliteScale;

        // Per-frame inputs / outputs
        NativeArray<int> typeNative;
        NativeArray<int> idNative;
        NativeArray<Matrix4x4> matrices, shadowMatrices;
        NativeArray<Vector4> colors, shapes, uvs, shadowColors, shadowShapes, shadowUvs;
        NativeArray<float> keys; // depth (feet y) per instance for the sorted World layer
        NativeArray<int> counts; // [0] = instances written, [1] = shadows written

        public EnemyDrawer(GameConfig config, SpriteCatalog sprites)
        {
            this.config = config;
            this.sprites = sprites;
            counts = new NativeArray<int>(2, Allocator.Persistent);
            typeHeight = new NativeArray<float>(config.Enemies.Length, Allocator.Persistent);
            typeEliteScale = new NativeArray<float>(config.Enemies.Length, Allocator.Persistent);
            Allocate(1024);
        }

        public void SetTypeLook(int type, float spriteHeight, float eliteScale)
        {
            typeHeight[type] = spriteHeight;
            typeEliteScale[type] = eliteScale;
        }

        // Radius the art is drawn at: from the type's Sprite Height when set, else the body radius (old behaviour).
        public float VisualRadius(int type, bool elite, float radius)
        {
            var h = typeHeight[type];
            return h > 0f ? h * (elite ? typeEliteScale[type] : 1f) / (2f * sprites.SpriteScale) : radius;
        }

        public void Draw(InstancedRenderer renderer, NativeArray<Vector2> position, NativeArray<float> radius,
            NativeArray<float> flash, int bossIndex, float bossFlashGap, float bossFlashStrength, Vector2 normalFlash, Vector2 eliteFlash, NativeArray<float> squash, float squashTime, float squashAmount,
            int[] type, int[] id, int count, float playerX, NativeArray<Vector2> fly, NativeArray<byte> elite, Color eliteTint,
            float facingDeadZone)
        {
            if (count == 0) return;
            if (matrices.Length < count) Allocate(Mathf.NextPowerOfTwo(count));
            if (!tablesBuilt || tableSource != sprites.Enemies) BuildTables(renderer);

            NativeArray<int>.Copy(type, typeNative, count);
            NativeArray<int>.Copy(id, idNative, count);

            // One pass for shadows + plain circles (shape material), one pass per sprite texture
            // (normally just one: all enemy sprites live in the same atlas).
            for (var pass = -1; pass < textures.Count; pass++)
            {
                new DrawJob
                {
                    Pos = position.Reinterpret<float2>(), Radius = radius, Flash = flash, BossIndex = bossIndex, BossFlashGap = bossFlashGap, BossFlashStrength = bossFlashStrength,
                    NormalFlash = normalFlash, EliteFlash = eliteFlash,
                    Type = typeNative, Id = idNative,
                    Squash = squash, InverseSquashTime = squashTime > 0.001f ? 1f / squashTime : 0f, SquashAmount = squashAmount,
                    FrameUv = frameUv, FrameAspect = frameAspect, FrameTrim = frameTrim, FrameTexture = frameTexture,
                    TypeFrameStart = typeFrameStart, TypeFrameCount = typeFrameCount, TypeFps = typeFps, TypeColor = typeColor, TypeHeight = typeHeight, TypeEliteScale = typeEliteScale,
                    Count = count, View = renderer.ViewRect, Time = Time.time, SpriteScale = sprites.SpriteScale,
                    PlayerX = playerX, FacingDeadZone = facingDeadZone, Texture = pass, Fly = fly.Reinterpret<float2>(), Elite = elite,
                    EliteTint = new float4(eliteTint.r, eliteTint.g, eliteTint.b, eliteTint.a),
                    Matrices = matrices.Reinterpret<float4x4>(), Colors = colors.Reinterpret<float4>(),
                    Shapes = shapes.Reinterpret<float4>(), Uvs = uvs.Reinterpret<float4>(), Keys = keys,
                    ShadowMatrices = shadowMatrices.Reinterpret<float4x4>(), ShadowColors = shadowColors.Reinterpret<float4>(),
                    ShadowShapes = shadowShapes.Reinterpret<float4>(), ShadowUvs = shadowUvs.Reinterpret<float4>(),
                    Counts = counts,
                }.Run();

                var texture = pass < 0 ? null : textures[pass];
                if (pass < 0) renderer.AddBulk(RenderLayer.Shadows, null, shadowMatrices, shadowColors, shadowShapes, shadowUvs, counts[1]);
                renderer.AddBulk(RenderLayer.World, texture, matrices, colors, shapes, uvs, counts[0], keys);
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Fast)]
        struct DrawJob : IJob
        {
            [ReadOnly] public NativeArray<float2> Pos;
            [ReadOnly] public NativeArray<float> Radius;
            [ReadOnly] public NativeArray<float> Flash;
            public int BossIndex;
            public float BossFlashGap, BossFlashStrength; // boss: white only while its timer is above the gap (EnemySystem.Damage)
            public float2 NormalFlash, EliteFlash;        // the same for normal enemies / elites: x = gap, y = strength
            [ReadOnly] public NativeArray<float> Squash;     // hit squash timer, counts down from the squash time
            [ReadOnly] public NativeArray<float2> Fly;       // flyers face where they fly, others face the hero
            [ReadOnly] public NativeArray<byte> Elite;       // elites are drawn tinted
            public float4 EliteTint;
            public float InverseSquashTime, SquashAmount;
            [ReadOnly] public NativeArray<int> Type;
            [ReadOnly] public NativeArray<int> Id;
            [ReadOnly] public NativeArray<float4> FrameUv;
            [ReadOnly] public NativeArray<float> FrameAspect;
            [ReadOnly] public NativeArray<float4> FrameTrim; // visible part inside the full image (atlas trims borders)
            [ReadOnly] public NativeArray<int> FrameTexture;
            [ReadOnly] public NativeArray<int> TypeFrameStart;
            [ReadOnly] public NativeArray<int> TypeFrameCount;
            [ReadOnly] public NativeArray<float> TypeFps;
            [ReadOnly] public NativeArray<float4> TypeColor;
            [ReadOnly] public NativeArray<float> TypeHeight;     // drawn sprite height per type, 0 = from the radius
            [ReadOnly] public NativeArray<float> TypeEliteScale; // elites of that type are drawn this much bigger

            public int Count;
            public float4 View; // minX, minY, maxX, maxY
            public float Time, SpriteScale, PlayerX, FacingDeadZone;
            public int Texture; // -1 = shapes pass (shadows and plain circles), otherwise texture index

            public NativeArray<float4x4> Matrices;
            public NativeArray<float4> Colors, Shapes, Uvs;
            public NativeArray<float> Keys;
            public NativeArray<float4x4> ShadowMatrices;
            public NativeArray<float4> ShadowColors, ShadowShapes, ShadowUvs;
            public NativeArray<int> Counts;

            public void Execute()
            {
                int n = 0, s = 0;
                var fullUv = new float4(0f, 0f, 1f, 1f);
                for (var i = 0; i < Count; i++)
                {
                    var p = Pos[i];
                    var t = Type[i];
                    // Drawn size: the type's Sprite Height when set (independent of the body radius), else the radius.
                    var h = TypeHeight[t];
                    var r = h > 0f ? h * (Elite[i] != 0 ? TypeEliteScale[t] : 1f) / (2f * SpriteScale) : Radius[i];
                    var e = r * 3f;
                    if (p.x + e < View.x || p.x - e > View.z || p.y + e < View.y || p.y - e > View.w) continue;

                    var frames = TypeFrameCount[t];
                    var look = i == BossIndex ? new float2(BossFlashGap, BossFlashStrength) : Elite[i] != 0 ? EliteFlash : NormalFlash;
                    var flash = Flash[i] > look.x ? look.y : 0f;
                    // Hit squash: wider and shorter for a moment (rises and falls back), feet stay on the ground.
                    var sq = Squash[i] > 0f ? SquashAmount * math.sin(math.PI * math.saturate(Squash[i] * InverseSquashTime)) : 0f;
                    var sx = 1f + sq * 0.8f;
                    var sy = 1f - sq;

                    if (Texture < 0)
                    {
                        ShadowMatrices[s] = Quad(new float2(p.x, p.y - r * 0.85f), new float2(r * 1.9f, r * 0.6f));
                        ShadowColors[s] = new float4(0f, 0f, 0f, 0.22f);
                        ShadowShapes[s] = float4.zero;
                        ShadowUvs[s] = fullUv;
                        s++;

                        if (frames > 0) continue;
                        Matrices[n] = Quad(new float2(p.x, p.y - r * (1f - sy)), new float2(r * 2f * sx, r * 2f * sy)); // no sprite: colored circle
                        Colors[n] = TypeColor[t];
                        Shapes[n] = new float4(0f, 0f, flash, 0f);
                        Uvs[n] = fullUv;
                        Keys[n] = SortKey(p.y - r, Id[i]);
                        n++;
                        continue;
                    }

                    if (frames == 0) continue;
                    // Offset by id so a crowd does not animate in lockstep.
                    var f = ((int)(Time * TypeFps[t]) + Id[i] % 7) % frames;
                    var frame = TypeFrameStart[t] + f;
                    if (FrameTexture[frame] != Texture) continue;

                    var fullHeight = r * 2f * SpriteScale;
                    var height = fullHeight * sy;
                    var width = fullHeight * FrameAspect[frame] * sx;
                    var fx = Fly[i].x;
                    // Sprites face right: turn to the player (flyers: their flight). Right above / below the hero (within
                    // FacingDeadZone sideways) each keeps one side by its id, so it does not flip every frame.
                    var dx = p.x - PlayerX;
                    var faceLeft = fx != 0f ? fx < 0f : math.abs(dx) < FacingDeadZone ? (Id[i] & 1) == 1 : dx > 0f;
                    if (faceLeft) width = -width;
                    var trim = FrameTrim[frame];
                    var centerY = p.y + r * 0.3f - (fullHeight - height) * 0.5f; // keep the bottom edge where it was
                    Matrices[n] = Quad(new float2(p.x + trim.x * width, centerY + trim.y * height),
                        new float2(width * trim.z, height * trim.w));
                    Colors[n] = Elite[i] != 0 ? EliteTint : new float4(1f, 1f, 1f, 1f);
                    Shapes[n] = new float4(3f, 0f, flash, 0f);
                    Uvs[n] = FrameUv[frame];
                    Keys[n] = SortKey(p.y - r, Id[i]); // feet: lower on screen = drawn later = in front
                    n++;
                }
                Counts[0] = n;
                Counts[1] = s;
            }

            // Draw order from the feet height, rounded to 1 cm, ties broken by id: two overlapping enemies at almost
            // the same height keep the same order instead of swapping every frame (flicker).
            static float SortKey(float feetY, int id) => math.round(feetY * 100f) * 0.01f - (id % 89) * 0.0001f;

            static float4x4 Quad(float2 center, float2 size) => new float4x4(
                new float4(size.x, 0f, 0f, 0f),
                new float4(0f, size.y, 0f, 0f),
                new float4(0f, 0f, 1f, 0f),
                new float4(center.x, center.y, 0f, 1f));
        }

        // Flattens SpriteCatalog.Enemies into arrays the job can read. Rebuilt if the catalog changes.
        void BuildTables(InstancedRenderer renderer)
        {
            tableSource = sprites.Enemies;
            tablesBuilt = true;
            textures.Clear();
            var uvList = new List<float4>();
            var aspectList = new List<float>();
            var trimList = new List<float4>();
            var texList = new List<int>();
            var typeCount = config.Enemies.Length;
            var start = new int[typeCount];
            var frameCount = new int[typeCount];
            var fps = new float[typeCount];
            var color = new float4[typeCount];

            for (var t = 0; t < typeCount; t++)
            {
                var c = config.Enemies[t].Color;
                color[t] = new float4(c.r, c.g, c.b, c.a);
                start[t] = uvList.Count;
                var anim = sprites.Enemy(t);
                if (anim == null) continue;
                fps[t] = anim.Fps;
                foreach (var sprite in anim.Frames)
                {
                    if (sprite == null) continue;
                    var texIndex = textures.IndexOf(sprite.texture);
                    if (texIndex < 0)
                    {
                        texIndex = textures.Count;
                        textures.Add(sprite.texture);
                    }
                    var uv = renderer.SpriteUv(sprite);
                    uvList.Add(new float4(uv.x, uv.y, uv.z, uv.w));
                    aspectList.Add(sprite.rect.width / sprite.rect.height);
                    var trim = renderer.SpriteTrim(sprite);
                    trimList.Add(new float4(trim.x, trim.y, trim.z, trim.w));
                    texList.Add(texIndex);
                    frameCount[t]++;
                }
            }

            DisposeTables();
            frameUv = new NativeArray<float4>(Math.Max(1, uvList.Count), Allocator.Persistent);
            frameAspect = new NativeArray<float>(Math.Max(1, uvList.Count), Allocator.Persistent);
            frameTrim = new NativeArray<float4>(Math.Max(1, uvList.Count), Allocator.Persistent);
            frameTexture = new NativeArray<int>(Math.Max(1, uvList.Count), Allocator.Persistent);
            for (var i = 0; i < uvList.Count; i++)
            {
                frameUv[i] = uvList[i];
                frameAspect[i] = aspectList[i];
                frameTrim[i] = trimList[i];
                frameTexture[i] = texList[i];
            }
            typeFrameStart = new NativeArray<int>(start, Allocator.Persistent);
            typeFrameCount = new NativeArray<int>(frameCount, Allocator.Persistent);
            typeFps = new NativeArray<float>(fps, Allocator.Persistent);
            typeColor = new NativeArray<float4>(color, Allocator.Persistent);
        }

        void Allocate(int size)
        {
            DisposeBuffers();
            typeNative = new NativeArray<int>(size, Allocator.Persistent);
            idNative = new NativeArray<int>(size, Allocator.Persistent);
            matrices = new NativeArray<Matrix4x4>(size, Allocator.Persistent);
            colors = new NativeArray<Vector4>(size, Allocator.Persistent);
            shapes = new NativeArray<Vector4>(size, Allocator.Persistent);
            uvs = new NativeArray<Vector4>(size, Allocator.Persistent);
            keys = new NativeArray<float>(size, Allocator.Persistent);
            shadowMatrices = new NativeArray<Matrix4x4>(size, Allocator.Persistent);
            shadowColors = new NativeArray<Vector4>(size, Allocator.Persistent);
            shadowShapes = new NativeArray<Vector4>(size, Allocator.Persistent);
            shadowUvs = new NativeArray<Vector4>(size, Allocator.Persistent);
        }

        void DisposeBuffers()
        {
            if (!typeNative.IsCreated) return;
            typeNative.Dispose();
            idNative.Dispose();
            matrices.Dispose();
            colors.Dispose();
            shapes.Dispose();
            uvs.Dispose();
            keys.Dispose();
            shadowMatrices.Dispose();
            shadowColors.Dispose();
            shadowShapes.Dispose();
            shadowUvs.Dispose();
        }

        void DisposeTables()
        {
            if (!frameUv.IsCreated) return;
            frameUv.Dispose();
            frameAspect.Dispose();
            frameTrim.Dispose();
            frameTexture.Dispose();
            typeFrameStart.Dispose();
            typeFrameCount.Dispose();
            typeFps.Dispose();
            typeColor.Dispose();
        }

        public void Dispose()
        {
            DisposeBuffers();
            DisposeTables();
            counts.Dispose();
            typeHeight.Dispose();
            typeEliteScale.Dispose();
        }
    }
}
