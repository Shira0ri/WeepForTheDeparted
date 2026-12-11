using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class Ult3DRenderHandle
{
    private static void DrawSlashRibbonsSplit(
        GraphicsDevice gd,
        Matrix transformMatrix,
        SlashedDreamUltimate ult,
        Vector2 origin,
        int facing,
        float playerZ,
        bool drawNearHalf
    )
    {
        Effect? fx = ChrysosShaderLoader.SlashShader?.Value;
        if (
            fx == null
            || cachedBrushTex == null
            || cachedNoiseTex == null
            || ult.ActiveRibbons.Count == 0
        )
            return;

        ConfigureRibbonPass(gd, fx, transformMatrix);

        for (int r = 0; r < ult.ActiveRibbons.Count; r++)
        {
            UltSlashRibbon3D rib = ult.ActiveRibbons[r];
            float progress = MathHelper.Clamp(rib.Age / (float)Math.Max(1, rib.MaxAge), 0f, 1f);
            if (progress >= 1f)
                continue;

            float opacity = (1f - progress * progress) * rib.Opacity;
            if (opacity <= 0.01f)
                continue;

            SampleRibbonGeometry(rib, origin, facing, playerZ);
            var activeVerts = drawNearHalf ? nearRibbonVertsScratch : farRibbonVertsScratch;
            if (activeVerts.Count < 3)
                continue;

            ApplyRibbonShaderParams(fx, rib, progress, opacity, drawNearHalf);

            if (ribbonDrawBuffer.Length < activeVerts.Count)
                ribbonDrawBuffer = new ChrysosVertex2D[activeVerts.Count];
            activeVerts.CopyTo(ribbonDrawBuffer);

            int primCount = activeVerts.Count / 3;
            foreach (EffectPass pass in fx.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserPrimitives(PrimitiveType.TriangleList, ribbonDrawBuffer, 0, primCount);
            }
        }

        gd.Textures[1] = null;
        gd.SamplerStates[1] = SamplerState.LinearClamp;
    }

    private static void ConfigureRibbonPass(GraphicsDevice gd, Effect fx, Matrix transformMatrix)
    {
        gd.BlendState = BlendState.AlphaBlend;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;
        gd.Textures[0] = cachedBrushTex;
        gd.SamplerStates[0] = ChrysosRenderState.LinearWrapUClampV;
        gd.Textures[1] = cachedNoiseTex;
        gd.SamplerStates[1] = SamplerState.LinearWrap;

        fx.Parameters["uWorldViewProjection"]?.SetValue(transformMatrix);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uFarSel"]?.SetValue(0f);
        fx.Parameters["uFarDim"]?.SetValue(0f);
        fx.Parameters["uFarDirLocal"]?.SetValue(new Vector2(0f, -1f));
        fx.Parameters["uFrontGlow"]?.SetValue(0.85f);
        fx.Parameters["uFlip"]?.SetValue(1f);
        fx.Parameters["uGlint"]?.SetValue(0f);
        fx.Parameters["uColBurn"]?.SetValue(new Vector3(1.15f, 0.24f, 0.36f));
    }

    private static void SampleRibbonGeometry(
        UltSlashRibbon3D rib,
        Vector2 origin,
        int facing,
        float playerZ
    )
    {
        const int Samples = 34;

        farRibbonVertsScratch.Clear();
        nearRibbonVertsScratch.Clear();

        Vector2 prevOuter = Vector2.Zero;
        Vector2 prevInner = Vector2.Zero;
        float prevU = 0f;
        float prevZ = 0f;

        for (int i = 0; i < Samples; i++)
        {
            float u = i / (float)(Samples - 1);
            SampleRibbonSlice(
                rib,
                origin,
                facing,
                u,
                out Vector2 outer2D,
                out Vector2 inner2D,
                out float sampleZ
            );

            if (i > 0)
            {
                float segMidZ = (prevZ + sampleZ) * 0.5f;
                var targetList =
                    segMidZ >= playerZ ? nearRibbonVertsScratch : farRibbonVertsScratch;

                // TexCoords.y = 0.50f on outer razor edge (h=0), 1.00f on inner brush-torn tail (h=1)
                var v0 = new ChrysosVertex2D(prevOuter, Color.White, new Vector3(prevU, 0.50f, 1f));
                var v1 = new ChrysosVertex2D(outer2D, Color.White, new Vector3(u, 0.50f, 1f));
                var v2 = new ChrysosVertex2D(prevInner, Color.White, new Vector3(prevU, 1.00f, 1f));
                var v3 = new ChrysosVertex2D(inner2D, Color.White, new Vector3(u, 1.00f, 1f));

                targetList.Add(v0);
                targetList.Add(v1);
                targetList.Add(v2);

                targetList.Add(v1);
                targetList.Add(v3);
                targetList.Add(v2);
            }

            prevOuter = outer2D;
            prevInner = inner2D;
            prevU = u;
            prevZ = sampleZ;
        }
    }

    private static void SampleRibbonSlice(
        UltSlashRibbon3D rib,
        Vector2 origin,
        int facing,
        float u,
        out Vector2 outer2D,
        out Vector2 inner2D,
        out float sampleZ
    )
    {
        float phi = MathHelper.Lerp(rib.StartAngle, rib.EndAngle, u);
        float radius = MathHelper.Lerp(rib.RadiusStart, rib.RadiusEnd, u);
        float width = MathHelper.Lerp(rib.WidthStart, rib.WidthEnd, u);

        float cosP = MathF.Cos(phi);
        float sinP = MathF.Sin(phi);
        UltCoord3D radialDir = (rib.AxisU3D * cosP + rib.AxisV3D * sinP).SafeNormalize(
            new UltCoord3D(1f, 0f, 0f)
        );

        UltCoord3D outer3D = rib.Center3D + radialDir * radius;
        outer3D.Z += rib.ZBiasEnd * u;

        float innerRadius = Math.Max(10f, radius - width);
        UltCoord3D inner3D = rib.Center3D + radialDir * innerRadius;
        inner3D.Z += rib.ZBiasEnd * u;

        outer2D = Ult3DProjection.Project(outer3D, origin, facing, out float perspOut);
        inner2D = Ult3DProjection.Project(inner3D, origin, facing, out _);

        // Keep visible ribbon thickness even if a slice turns momentarily edge-on
        Vector2 delta = inner2D - outer2D;
        float minPx = width * perspOut * 0.32f;
        if (delta.LengthSquared() < minPx * minPx)
        {
            Vector2 center2D = Ult3DProjection.Project(rib.Center3D, origin, facing, out _);
            Vector2 fallbackDir = (center2D - outer2D).SafeNormalize(new Vector2(0f, 1f));
            inner2D = outer2D + fallbackDir * minPx;
        }

        sampleZ = (outer3D.Z + inner3D.Z) * 0.5f;
    }

    private static void ApplyRibbonShaderParams(
        Effect fx,
        UltSlashRibbon3D rib,
        float progress,
        float opacity,
        bool drawNearHalf
    )
    {
        float sweepT = MathHelper.Clamp(rib.Age / (float)Math.Max(1, rib.SweepFrames), 0f, 1f);
        float sweep = Ult3DProjection.EaseOutCubic(sweepT);
        float erode = Math.Max(0f, (progress - 0.36f) / 0.64f);
        float tailErode = progress * (rib.IsPreemptive ? 0.90f : 0.68f);
        float flash = rib.IsPreemptive
            ? 0f
            : MathHelper.Clamp(
                MathF.Sin(MathHelper.Clamp(sweepT * 1.15f, 0f, 1f) * MathHelper.Pi) * 0.90f,
                0f,
                1f
            );
        float farDarken = drawNearHalf ? 0f : MathHelper.Clamp(0.22f + rib.DepthDimBias, 0f, 0.45f);
        float palDim = drawNearHalf ? 1.0f : 0.78f;

        fx.Parameters["uMode"]?.SetValue(1f); // Linear/ribbon UV mode along sampled 3D strip
        fx.Parameters["uSweep"]?.SetValue(sweep);
        fx.Parameters["uErode"]?.SetValue(erode);
        fx.Parameters["uTailErode"]?.SetValue(tailErode);
        fx.Parameters["uFlash"]?.SetValue(flash);
        fx.Parameters["uFlowPhase"]?.SetValue(progress * 0.45f);
        fx.Parameters["uColorShift"]?.SetValue(farDarken);
        fx.Parameters["uOpacity"]?.SetValue(opacity);
        fx.Parameters["uSeed"]?.SetValue(rib.Seed);
        fx.Parameters["uThick"]?.SetValue(rib.Thick);
        fx.Parameters["uRazorTailWiden"]?.SetValue(rib.RazorWiden);

        ApplyRibbonPalette(fx, rib, palDim);
    }

    private static void ApplyRibbonPalette(Effect fx, UltSlashRibbon3D rib, float palDim)
    {
        if (rib.IsPreemptive)
        {
            Vector3 hot = new Vector3(0.95f, 0.72f, 0.80f) * palDim;
            fx.Parameters["uColHot"]?.SetValue(hot);
            fx.Parameters["uColBright"]
                ?.SetValue(
                    new Vector3(0.88f, 0.14f, 0.30f) * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDeep"]
                ?.SetValue(
                    new Vector3(0.48f, 0.04f, 0.18f) * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDark"]
                ?.SetValue(
                    new Vector3(0.14f, 0.01f, 0.05f) * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColGlint"]?.SetValue(hot);
        }
        else if (rib.IsResurge)
        {
            Vector3 hot = new Vector3(1.15f, 1.04f, 1.08f) * palDim;
            fx.Parameters["uColHot"]?.SetValue(hot);
            fx.Parameters["uColBright"]
                ?.SetValue(
                    new Vector3(1.08f, 0.16f, 0.28f) * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDeep"]
                ?.SetValue(
                    new Vector3(0.76f, 0.04f, 0.16f) * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDark"]
                ?.SetValue(
                    new Vector3(0.22f, 0.01f, 0.04f) * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColGlint"]?.SetValue(hot);
        }
        else
        {
            Vector3 hot = new(1.02f, 0.94f, 0.96f);
            hot *= palDim;
            fx.Parameters["uColHot"]?.SetValue(hot);
            fx.Parameters["uColBright"]
                ?.SetValue(
                    new Vector3(1.00f, 0.12f, 0.25f) * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDeep"]
                ?.SetValue(
                    new Vector3(0.70f, 0.04f, 0.14f) * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDark"]
                ?.SetValue(
                    new Vector3(0.20f, 0.01f, 0.04f) * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColGlint"]?.SetValue(hot);
        }
    }
}
