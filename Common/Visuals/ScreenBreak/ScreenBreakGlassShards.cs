using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

internal static class ScreenBreakGlassShards
{
    private struct Shard
    {
        internal Vector2 Position;
        internal Vector2 Velocity;
        internal float Size;
        internal float Rotation;
        internal float Spin;
        internal bool Foreground;
    }

    private static readonly Shard[] Shards = new Shard[ScreenBreakFinisherTuning.ShardCount];
    private static int snapshotHandle;
    private static BasicEffect? facetEffect;
    private static readonly VertexPositionColor[] facetVertexScratch = new VertexPositionColor[
        ScreenBreakFinisherTuning.ShardCount * 3
    ];

    internal static int Capacity => Shards.Length;
    internal static bool HasActiveSnapshot => ChrysosScreenFracture.HasSnapshotFor(snapshotHandle);

    internal static bool ShouldUseSnapshot(ChrysosVfxQuality quality, bool fullCoverage) =>
        quality != ChrysosVfxQuality.Low && fullCoverage;

    internal static ChrysosScreenFractureParams CreateFractureSettings(
        Vector2 focal,
        Matrix transform,
        bool isFast,
        float angle = 0f
    )
    {
        var origin = Vector2.Transform(focal, transform);
        var direction = Vector2.TransformNormal(
            new Vector2(MathF.Cos(angle), MathF.Sin(angle)),
            transform
        );
        return new ChrysosScreenFractureParams(
            ChrysosScreenFractureParams.FracturePattern.SlashRadial,
            origin,
            direction,
            isFast
                ? ScreenBreakFinisherTuning.FastAftermathTicks
                : ScreenBreakFinisherTuning.AftermathTicks,
            ScreenBreakFinisherTuning.SnapshotOutwardSpeed,
            ScreenBreakFinisherTuning.SnapshotAngularSpeed,
            ScreenBreakFinisherTuning.SnapshotEdgeTint,
            HoldTicks: 0,
            Gravity: 0f,
            Drag: ScreenBreakFinisherTuning.SnapshotDrag,
            StylizedGlass: true
        );
    }

    internal static void TryTriggerSnapshot(
        bool fast,
        int facingDir,
        Func<Vector2, bool> audienceContainsScreen
    )
    {
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (Main.dedServ || Main.gameMenu || size.X <= 0f || size.Y <= 0f)
            return;
        bool fullCoverage =
            Main.netMode != NetmodeID.MultiplayerClient || audienceContainsScreen(size);
        if (!ShouldUseSnapshot(ModContent.GetInstance<ChrysosHudConfig>().VfxQuality, fullCoverage))
            return;
        Vector2 epicenter = ScreenBreakKinetics.GetEpicenterScreenPos(size, facingDir);
        var settings = CreateFractureSettings(
            epicenter,
            Matrix.Identity,
            fast,
            ScreenBreakKinetics.GetSeamAngle(facingDir)
        );
        snapshotHandle = ChrysosScreenFracture.TriggerFracture(settings);
    }

    internal static void ValidateSnapshotCoverage(Func<Vector2, bool> audienceContainsScreen)
    {
        if (snapshotHandle == 0)
            return;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (!ChrysosScreenFracture.IsActiveFor(snapshotHandle))
            snapshotHandle = 0;
        else if (
            size.X <= 0f
            || size.Y <= 0f
            || (Main.netMode == NetmodeID.MultiplayerClient && !audienceContainsScreen(size))
        )
        {
            ChrysosScreenFracture.Clear(snapshotHandle);
            snapshotHandle = 0;
        }
    }

    internal static void Spawn()
    {
        if (Shards.Length == 0)
            return;
        float denom = Shards.Length > 1 ? Shards.Length - 1 : 1f;
        for (int i = 0; i < Shards.Length; i++)
        {
            float fraction = (i + 0.5f) / Shards.Length;
            float angle = MathHelper.TwoPi * fraction;
            float variation = ((i * 17) % Shards.Length) / denom;
            float speed = MathHelper.Lerp(
                ScreenBreakFinisherTuning.ShardMinSpeed,
                ScreenBreakFinisherTuning.ShardMaxSpeed,
                variation
            );
            Shards[i] = new Shard
            {
                Position = Vector2.Zero,
                Velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed,
                Size = MathHelper.Lerp(
                    ScreenBreakFinisherTuning.ShardMinSize,
                    ScreenBreakFinisherTuning.ShardMaxSize,
                    1f - variation
                ),
                Rotation = angle,
                Spin = (i % 2 == 0 ? 1f : -1f) * ScreenBreakFinisherTuning.ShardSpin,
                Foreground = i % 2 == 0,
            };
        }
    }

    internal static void Tick()
    {
        for (int i = 0; i < Shards.Length; i++)
        {
            Shards[i].Position += Shards[i].Velocity;
            Shards[i].Velocity *= ScreenBreakFinisherTuning.ShardDrag;
            Shards[i].Rotation += Shards[i].Spin;
        }
    }

    internal static void Clear()
    {
        if (snapshotHandle != 0)
            ChrysosScreenFracture.Clear(snapshotHandle);
        snapshotHandle = 0;
        Array.Clear(Shards);
    }

    internal static void ResetResources()
    {
        Clear();
        BasicEffect? oldEffect = facetEffect;
        facetEffect = null;
        if (oldEffect is null)
            return;
        if (!Main.dedServ)
            Main.QueueMainThreadAction(oldEffect.Dispose);
        else
            oldEffect.Dispose();
    }

    internal static void DrawShards(SpriteBatch batch, int age, bool fast, int facingDir)
    {
        float fade =
            1f
            - age
                / (float)(
                    fast
                        ? ScreenBreakFinisherTuning.FastAftermathTicks
                        : ScreenBreakFinisherTuning.AftermathTicks
                );
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        Vector2 burstCenter = ScreenBreakKinetics.GetEpicenterScreenPos(size, facingDir);
        int vertCount = BuildShardFacetVertices(burstCenter, fade);
        if (vertCount >= 3)
        {
            var snap = ChrysosSpriteBatchSnapshot.Capture(batch);
            if (snap.BeginCalled)
                batch.End();
            try
            {
                DrawShardFacets(vertCount);
            }
            finally
            {
                if (snap.BeginCalled && !batch.IsDisposed)
                    snap.Restore(batch);
            }
        }
        DrawShardEdges(batch, burstCenter, fade);
    }

    private static int BuildShardFacetVertices(Vector2 screenCenter, float fade)
    {
        int vertCount = 0;
        for (int layer = 0; layer < 2; layer++)
        {
            for (int i = 0; i < Shards.Length; i++)
            {
                Shard shard = Shards[i];
                if (shard.Foreground != (layer == 1))
                    continue;
                GetShardTriangle(
                    screenCenter,
                    shard,
                    out Vector2 tip,
                    out Vector2 left,
                    out Vector2 right
                );
                Color fill =
                    (
                        shard.Foreground
                            ? ScreenBreakFinisherTuning.ForegroundFill
                            : ScreenBreakFinisherTuning.MidgroundFill
                    ) * fade;
                facetVertexScratch[vertCount++] = new VertexPositionColor(
                    new Vector3(tip, 0f),
                    fill
                );
                facetVertexScratch[vertCount++] = new VertexPositionColor(
                    new Vector3(left, 0f),
                    fill
                );
                facetVertexScratch[vertCount++] = new VertexPositionColor(
                    new Vector3(right, 0f),
                    fill
                );
            }
        }
        return vertCount;
    }

    private static void DrawShardEdges(SpriteBatch batch, Vector2 screenCenter, float fade)
    {
        using var scope = WeepSpriteBatchScope.Begin(
            batch,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            transform: Matrix.Identity
        );
        if (!scope.IsValid)
            return;
        for (int layer = 0; layer < 2; layer++)
        {
            for (int i = 0; i < Shards.Length; i++)
            {
                Shard shard = Shards[i];
                if (shard.Foreground != (layer == 1))
                    continue;
                GetShardTriangle(
                    screenCenter,
                    shard,
                    out Vector2 tip,
                    out Vector2 left,
                    out Vector2 right
                );
                Color rim =
                    (
                        shard.Foreground
                            ? ScreenBreakFinisherTuning.ForegroundRim
                            : ScreenBreakFinisherTuning.MidgroundRim
                    ) * fade;
                DrawGlassEdge(batch, tip, left, right, screenCenter, rim);
                DrawGlassEdge(batch, left, right, tip, screenCenter, rim);
                DrawGlassEdge(batch, right, tip, left, screenCenter, rim);
            }
        }
    }

    private static void GetShardTriangle(
        Vector2 screenCenter,
        Shard shard,
        out Vector2 tip,
        out Vector2 left,
        out Vector2 right
    )
    {
        Vector2 center = screenCenter + shard.Position;
        Vector2 axis = new(MathF.Cos(shard.Rotation), MathF.Sin(shard.Rotation));
        Vector2 side = new(-axis.Y, axis.X);
        tip = center + axis * shard.Size;
        left =
            center
            - axis * shard.Size * ScreenBreakFinisherTuning.ShardBaseOffset
            + side * shard.Size * ScreenBreakFinisherTuning.ShardHalfWidth;
        right =
            center
            - axis * shard.Size * ScreenBreakFinisherTuning.ShardBaseOffset
            - side * shard.Size * ScreenBreakFinisherTuning.ShardHalfWidth;
    }

    private static void DrawShardFacets(int vertCount)
    {
        if (
            Main.screenWidth <= 0
            || Main.screenHeight <= 0
            || !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd)
            || gd.IsDisposed
        )
            return;

        if (facetEffect is null || facetEffect.IsDisposed)
        {
            facetEffect = new BasicEffect(gd)
            {
                VertexColorEnabled = true,
                TextureEnabled = false,
                LightingEnabled = false,
            };
        }

        facetEffect.World = Matrix.Identity;
        facetEffect.View = Matrix.Identity;
        facetEffect.Projection = Matrix.CreateOrthographicOffCenter(
            0f,
            Main.screenWidth,
            Main.screenHeight,
            0f,
            -1f,
            1f
        );

        BlendState prevBlend = gd.BlendState;
        RasterizerState prevRaster = gd.RasterizerState;
        DepthStencilState prevDepth = gd.DepthStencilState;
        try
        {
            gd.BlendState = BlendState.AlphaBlend;
            gd.RasterizerState = RasterizerState.CullNone;
            gd.DepthStencilState = DepthStencilState.None;
            foreach (EffectPass pass in facetEffect.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserPrimitives(
                    PrimitiveType.TriangleList,
                    facetVertexScratch,
                    0,
                    vertCount / 3
                );
            }
        }
        finally
        {
            if (!gd.IsDisposed)
            {
                ChrysosRenderState.JanitorAfterPrimitives(gd);
                gd.BlendState = prevBlend;
                gd.RasterizerState = prevRaster;
                gd.DepthStencilState = prevDepth;
            }
        }
    }

    private static void DrawGlassEdge(
        SpriteBatch batch,
        Vector2 a,
        Vector2 b,
        Vector2 opposite,
        Vector2 focus,
        Color rim
    )
    {
        Vector2 edge = b - a;
        if (edge.LengthSquared() <= 0f)
            return;
        var normal = Vector2.Normalize(new Vector2(-edge.Y, edge.X));
        Vector2 midpoint = (a + b) * 0.5f;
        if (Vector2.Dot(normal, opposite - midpoint) < 0f)
            normal = -normal;
        Vector2 toFocus = focus - midpoint;
        float facing =
            toFocus.LengthSquared() > 0f
                ? MathF.Max(0f, Vector2.Dot(-normal, Vector2.Normalize(toFocus)))
                : 0f;
        float light = MathF.Pow(facing, ScreenBreakFinisherTuning.ShardEdgeLightPower);
        float glint = MathF.Pow(
            MathF.Abs(edge.X) / edge.Length(),
            ScreenBreakFinisherTuning.ShardSpecularPower
        );
        float fade = rim.A / 255f;
        Weep2DPrimitives.DrawLine(
            batch,
            a,
            b,
            ScreenBreakFinisherTuning.ShardDarkEdge * fade,
            ScreenBreakFinisherTuning.ShardDarkEdgeWidth
        );
        Vector2 offset = normal * ScreenBreakFinisherTuning.ShardDispersionOffset;
        Weep2DPrimitives.DrawLine(
            batch,
            a + offset,
            b + offset,
            ScreenBreakFinisherTuning.ShardRedDispersion * (fade * light),
            ScreenBreakFinisherTuning.ShardRimWidth
        );
        Weep2DPrimitives.DrawLine(
            batch,
            a - offset,
            b - offset,
            ScreenBreakFinisherTuning.ShardCyanDispersion * (fade * light),
            ScreenBreakFinisherTuning.ShardRimWidth
        );
        Weep2DPrimitives.DrawLine(
            batch,
            a,
            b,
            rim
                * (
                    light
                    * (
                        ScreenBreakFinisherTuning.ShardGlintBase
                        + ScreenBreakFinisherTuning.ShardGlintGain * glint
                    )
                ),
            ScreenBreakFinisherTuning.ShardRimWidth
        );
    }
}
