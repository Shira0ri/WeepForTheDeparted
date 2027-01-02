using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

public sealed partial class NihilityDismemberNpc : GlobalNPC
{
    public override bool InstancePerEntity => false;

    private static readonly List<VertexPositionColorTexture> shardVerts = new(256);
    private static VertexPositionColorTexture[] drawVertBuffer = new VertexPositionColorTexture[
        256
    ];
    private static Vector4[] planeGeomBuf = new Vector4[16];
    private static Vector4[] planeStyleBuf = new Vector4[16];

    public override bool PreDraw(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    ) =>
        NihilityDismember.IsDrawHookActive
        || NihilityDismemberRender.IsCapturingSnapshot
        || NihilityDismember.Actors.Count == 0
        || !TryDrawDismembered(npc, spriteBatch, drawColor);

    public static bool CanTakeOverDraw(NPC npc)
    {
        ArgumentNullException.ThrowIfNull(npc);
        return NihilityDismember.Actors.Count > 0
            && TryResolveRenderState(npc, out _, out _, out _);
    }

    public static bool TryDrawDismembered(NPC npc, SpriteBatch spriteBatch)
    {
        ArgumentNullException.ThrowIfNull(npc);
        return TryDrawDismembered(
            npc,
            spriteBatch,
            Lighting.GetColor(npc.Center.ToTileCoordinates())
        );
    }

    public static bool TryDrawDismembered(NPC npc, SpriteBatch spriteBatch, Color drawColor)
    {
        ArgumentNullException.ThrowIfNull(npc);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (Main.dedServ || NihilityDismember.Actors.Count == 0)
            return false;

        if (
            !TryResolveRenderState(
                npc,
                out SeveredActor? actor,
                out RenderTarget2D? rt,
                out Effect? fx
            )
        )
            return false;

        using var scope = WeepPrimitiveScope.Begin(spriteBatch, zRange: 1f);
        if (!scope.IsValid || scope.Device is null)
            return false;

        Color litColor = npc.GetAlpha(drawColor);
        Color captureColor = NihilityDismemberRender.GetCaptureColor(actor.TargetKey);
        Color relativeTint = ComputeRelativeLightTint(litColor, captureColor);
        RenderShards(scope.Device, scope.ViewProjection, actor, rt, fx, relativeTint);
        return true;
    }

    internal static Color ComputeRelativeLightTint(Color drawColor, Color captureColor)
    {
        static byte RelativeChannel(byte current, byte captured)
        {
            if (captured == 0)
                return current;
            int scaled = (current * byte.MaxValue + (captured / 2)) / captured;
            return (byte)Math.Clamp(scaled, 0, byte.MaxValue);
        }

        return new Color(
            RelativeChannel(drawColor.R, captureColor.R),
            RelativeChannel(drawColor.G, captureColor.G),
            RelativeChannel(drawColor.B, captureColor.B),
            RelativeChannel(drawColor.A, captureColor.A)
        );
    }

    internal static Color ComputeShardTint(Color drawColor, float opacity, bool pureMiniCut)
    {
        float alphaScale =
            (drawColor.A / (float)byte.MaxValue) * (pureMiniCut ? 1f : Math.Clamp(opacity, 0f, 1f));
        return new Color(
            (byte)Math.Clamp((int)MathF.Round(drawColor.R * alphaScale), 0, byte.MaxValue),
            (byte)Math.Clamp((int)MathF.Round(drawColor.G * alphaScale), 0, byte.MaxValue),
            (byte)Math.Clamp((int)MathF.Round(drawColor.B * alphaScale), 0, byte.MaxValue),
            (byte)Math.Clamp((int)MathF.Round(byte.MaxValue * alphaScale), 0, byte.MaxValue)
        );
    }

    private static bool TryResolveRenderState(
        NPC npc,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out SeveredActor? actor,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out RenderTarget2D? rt,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Effect? fx
    )
    {
        rt = null;
        fx = null;
        if (NihilityDismember.Actors.Count == 0)
        {
            actor = null;
            return false;
        }

        actor = NihilityDismember.GetEntry(npc.whoAmI);
        if (
            actor == null
            || actor.TypeId != npc.type
            || !actor.HasSnapshot
            || actor.SnapshotWidth <= 0
        )
            return false;

        if (
            !NihilityDismember.Targets.TryGetValue(actor.TargetKey, out rt)
            || rt == null
            || rt.IsDisposed
            || rt.IsContentLost
        )
            return false;

        fx = ShaderLoader.DismemberShader;
        return fx is { IsDisposed: false };
    }

    private static void RenderShards(
        GraphicsDevice gd,
        Matrix viewProjection,
        SeveredActor actor,
        RenderTarget2D rt,
        Effect fx,
        Color drawColor
    )
    {
        BuildShardTriangles(actor, drawColor);

        int batchSize = SyncBatchBuffers(fx);
        int vertCount = shardVerts.Count;
        if (vertCount >= 3 && actor.HasActiveContent && batchSize > 0)
        {
            if (drawVertBuffer.Length < vertCount)
                drawVertBuffer = new VertexPositionColorTexture[vertCount];
            shardVerts.CopyTo(drawVertBuffer);

            BindSharedUniforms(viewProjection, actor, rt, fx);
            int primCount = vertCount / 3;

            if (actor.Planes.Count == 0)
            {
                fx.Parameters["uActiveCuts"]?.SetValue(0);
                fx.Parameters["uBasePass"]?.SetValue(1f);
                NihilityRailBand.BindUniforms(actor, fx, isBasePass: true);
                foreach (EffectPass pass in fx.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    gd.DrawUserPrimitives(PrimitiveType.TriangleList, drawVertBuffer, 0, primCount);
                }
                return;
            }

            for (int offset = 0; offset < actor.Planes.Count; offset += batchSize)
            {
                BindPlaneBatch(actor, fx, offset, batchSize);
                NihilityRailBand.BindUniforms(actor, fx, isBasePass: offset == 0);
                foreach (EffectPass pass in fx.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    gd.DrawUserPrimitives(PrimitiveType.TriangleList, drawVertBuffer, 0, primCount);
                }
            }
        }
    }

    private static int SyncBatchBuffers(Effect fx)
    {
        int geomCap = fx.Parameters["uCutGeom"]?.Elements.Count ?? 0;
        int styleCap = fx.Parameters["uCutStyle"]?.Elements.Count ?? 0;
        int cap = Math.Min(geomCap, styleCap);
        if (cap <= 0)
            cap = 16;

        if (planeGeomBuf.Length != cap)
        {
            planeGeomBuf = new Vector4[cap];
            planeStyleBuf = new Vector4[cap];
        }
        return cap;
    }

    private static void BindSharedUniforms(
        Matrix viewProjection,
        SeveredActor actor,
        RenderTarget2D rt,
        Effect fx
    )
    {
        bool noChill = actor.Planes.Count == 0 || actor.IsPureMiniCut;
        float chillProgress = noChill
            ? 0f
            : NihilityDismemberGeometry.SlideEase(
                actor.Age - actor.Planes[0].SpawnTick,
                actor.Planes[0].HoldTicks
            );

        fx.Parameters["uMatrix"]?.SetValue(viewProjection);
        fx.Parameters["uSnapDims"]
            ?.SetValue(new Vector2(actor.SnapshotWidth, actor.SnapshotHeight));
        fx.Parameters["uColdDesat"]?.SetValue(NihilityDismemberTuning.ColdDesatMax * chillProgress);
        fx.Parameters["uBodyShade"]
            ?.SetValue(1f - NihilityDismemberTuning.BodyShadeDrop * chillProgress);
        fx.Parameters["uCoreColor"]?.SetValue(NihilityDismemberTuning.CoreColor);
        fx.Parameters["uRimColor"]?.SetValue(NihilityDismemberTuning.RimColor);
        fx.Parameters["uSnapshotTex"]?.SetValue(rt);
    }

    private static void BindPlaneBatch(SeveredActor actor, Effect fx, int start, int capacity)
    {
        int count = Math.Min(actor.Planes.Count - start, capacity);
        for (int i = 0; i < count; i++)
        {
            SeverPlane plane = actor.Planes[start + i];
            planeGeomBuf[i] = new Vector4(
                plane.AnchorLocal.X,
                plane.AnchorLocal.Y,
                plane.UnitNormal.X,
                plane.UnitNormal.Y
            );
            planeStyleBuf[i] = new Vector4(
                ComputeGlowEnergy(actor, plane),
                ComputeGlowRadius(actor, plane),
                plane.SeamIntensity,
                0f
            );
        }

        fx.Parameters["uCutGeom"]?.SetValue(planeGeomBuf);
        fx.Parameters["uCutStyle"]?.SetValue(planeStyleBuf);
        fx.Parameters["uActiveCuts"]?.SetValue(count);
        fx.Parameters["uBasePass"]?.SetValue(start == 0 ? 1f : 0f);
    }

    private static float ComputePlaneOpacity(SeveredActor actor, SeverPlane plane)
    {
        if (plane.Duration <= 0)
            return actor.Opacity;

        int planeAge = Math.Max(actor.Age - plane.SpawnTick, 0);
        float lifeFrac = Math.Clamp(planeAge / (float)plane.Duration, 0f, 1f);
        const float fadeStart = 0.55f;
        if (lifeFrac <= fadeStart)
            return actor.IsPureMiniCut ? 1f : actor.Opacity;

        float fadeT = (lifeFrac - fadeStart) / (1f - fadeStart);
        float planeAlpha = 1f - fadeT * fadeT * (3f - 2f * fadeT);
        return actor.IsPureMiniCut ? planeAlpha : planeAlpha * actor.Opacity;
    }

    private static float ComputeGlowEnergy(SeveredActor actor, SeverPlane plane)
    {
        int elapsed = actor.Age - plane.SpawnTick;
        if (elapsed < 0)
            return 0f;

        float energy;
        if (elapsed <= 2)
        {
            energy = 1.35f;
        }
        else if (elapsed < plane.HoldTicks)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(elapsed * 0.55f - MathHelper.PiOver2);
            energy = 0.55f + 0.30f * pulse;
        }
        else
        {
            float slide = NihilityDismemberGeometry.SlideEase(elapsed, plane.HoldTicks);
            energy =
                MathHelper.Lerp(1.15f, 0.72f, slide)
                + 0.06f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5.1f + plane.SpawnTick);
        }

        float scale = plane.EffectiveScale;
        float intensityScale = MathHelper.Lerp(0.55f, 1f, Math.Clamp(scale, 0f, 1f));
        return energy * intensityScale * ComputePlaneOpacity(actor, plane);
    }

    private static float ComputeGlowRadius(SeveredActor actor, SeverPlane plane)
    {
        int elapsed = Math.Max(actor.Age - plane.SpawnTick, 0);
        float rawSizeScale = Math.Max(
            Math.Min(actor.SnapshotWidth, actor.SnapshotHeight) / 160f,
            0.6f
        );
        float sizeScale = plane.IsMiniCut ? Math.Min(rawSizeScale, 1.15f) : rawSizeScale;
        float baseRadius =
            elapsed < plane.HoldTicks && plane.HoldTicks > 0
                ? 7f - 3f * elapsed / (float)plane.HoldTicks
                : 4f - 1.6f * NihilityDismemberGeometry.SlideEase(elapsed, plane.HoldTicks);

        float fadePinch =
            plane.Duration > 0 ? MathHelper.Lerp(0.35f, 1f, ComputePlaneOpacity(actor, plane)) : 1f;
        return baseRadius * sizeScale * plane.EffectiveScale * fadePinch;
    }

    private static void BuildShardTriangles(SeveredActor actor, Color drawColor)
    {
        shardVerts.Clear();
        float invW = 1f / actor.SnapshotWidth;
        float invH = 1f / actor.SnapshotHeight;
        Vector2 halfDims = new(actor.SnapshotWidth * 0.5f, actor.SnapshotHeight * 0.5f);
        bool noMotion = actor.IsPureMiniCut || actor.IsPureRailBand;
        Color tint = ComputeShardTint(drawColor, actor.Opacity, noMotion);

        for (int s = 0; s < actor.Shards.Count; s++)
        {
            SeverShard shard = actor.Shards[s];
            int count = shard.Polygon.Length;
            if (count < 3)
                continue;

            Vector2 shift = Vector2.Zero;
            float angle = 0f;
            if (!noMotion)
                NihilityDismemberGeometry.EvaluateShardMotion(
                    actor,
                    shard,
                    NihilityDismember.ReassembleFactor,
                    out shift,
                    out angle
                );
            float sinA = MathF.Sin(angle);
            float cosA = MathF.Cos(angle);
            Vector2 pivot = actor.WorldPivot + shard.CenterOfMass + shift;

            Vector2 p0 = TransformCorner(shard.Polygon[0], shard.CenterOfMass, pivot, cosA, sinA);
            Vector2 uv0 = ToSnapUv(shard.Polygon[0], halfDims, invW, invH);
            Vector2 prevPos = TransformCorner(
                shard.Polygon[1],
                shard.CenterOfMass,
                pivot,
                cosA,
                sinA
            );
            Vector2 prevUv = ToSnapUv(shard.Polygon[1], halfDims, invW, invH);

            for (int i = 2; i < count; i++)
            {
                Vector2 curPos = TransformCorner(
                    shard.Polygon[i],
                    shard.CenterOfMass,
                    pivot,
                    cosA,
                    sinA
                );
                Vector2 curUv = ToSnapUv(shard.Polygon[i], halfDims, invW, invH);

                shardVerts.Add(new VertexPositionColorTexture(new Vector3(p0, 0f), tint, uv0));
                shardVerts.Add(
                    new VertexPositionColorTexture(new Vector3(prevPos, 0f), tint, prevUv)
                );
                shardVerts.Add(
                    new VertexPositionColorTexture(new Vector3(curPos, 0f), tint, curUv)
                );

                prevPos = curPos;
                prevUv = curUv;
            }
        }
    }

    private static Vector2 TransformCorner(
        Vector2 pt,
        Vector2 com,
        Vector2 worldPivot,
        float cosA,
        float sinA
    )
    {
        Vector2 rel = pt - com;
        return worldPivot + new Vector2(rel.X * cosA - rel.Y * sinA, rel.X * sinA + rel.Y * cosA);
    }

    private static Vector2 ToSnapUv(Vector2 pt, Vector2 halfDims, float invW, float invH) =>
        new((pt.X + halfDims.X) * invW, (pt.Y + halfDims.Y) * invH);
}
