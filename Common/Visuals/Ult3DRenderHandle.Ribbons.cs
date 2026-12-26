using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class Ult3DRenderHandle
{
    private sealed class CachedRibbonGeometry
    {
        public readonly List<ChrysosVertex2D> Far = new();
        public readonly List<ChrysosVertex2D> Near = new();
    }

    private static readonly Dictionary<(int WhoAmI, int Index), CachedRibbonGeometry> ribbonCache =
        new();

    internal static int RibbonCacheEntryCount => ribbonCache.Count;

    private static readonly List<(int WhoAmI, int Index)> staleRibbonKeysScratch = new();

    internal static void ClearRibbonCache()
    {
        foreach (var entry in ribbonCache.Values)
        {
            entry.Far.Clear();
            entry.Near.Clear();
        }
        ribbonCacheValidForFrame = false;
    }

    internal static void PruneInactiveRibbonCache(IReadOnlyList<SlashedDreamUltimate> activeUlts)
    {
        if (ribbonCache.Count == 0)
            return;

        staleRibbonKeysScratch.Clear();
        Dictionary<(int WhoAmI, int Index), CachedRibbonGeometry>.KeyCollection.Enumerator keys =
            ribbonCache.Keys.GetEnumerator();
        try
        {
            while (keys.MoveNext())
            {
                (int WhoAmI, int Index) key = keys.Current;
                if (!IsRibbonKeyActive(activeUlts, key))
                    staleRibbonKeysScratch.Add(key);
            }
        }
        finally
        {
            keys.Dispose();
        }

        for (int i = 0; i < staleRibbonKeysScratch.Count; i++)
            ribbonCache.Remove(staleRibbonKeysScratch[i]);
        staleRibbonKeysScratch.Clear();
    }

    private static bool IsRibbonKeyActive(
        IReadOnlyList<SlashedDreamUltimate> activeUlts,
        (int WhoAmI, int Index) key
    )
    {
        for (int i = 0; i < activeUlts.Count; i++)
        {
            SlashedDreamUltimate ult = activeUlts[i];
            if (
                ult.Projectile.active
                && ult.Projectile.whoAmI == key.WhoAmI
                && key.Index >= 0
                && key.Index < ult.ActiveRibbons.Count
            )
                return true;
        }
        return false;
    }

    internal static void MarkRibbonCacheFrame(int whoAmI, int index, uint currentTick)
    {
        var key = (whoAmI, index);
        if (!ribbonCache.TryGetValue(key, out CachedRibbonGeometry? cached))
        {
            cached = new CachedRibbonGeometry();
            ribbonCache[key] = cached;
        }
        cached.Far.Add(new ChrysosVertex2D(Vector2.Zero, Color.White, Vector3.Zero));
        ribbonCacheTick = currentTick;
        ribbonCacheValidForFrame = true;
    }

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
            fx is not { IsDisposed: false }
            || fx.CurrentTechnique is not { Passes.Count: > 0 } technique
            || cachedBrushTex is not { IsDisposed: false }
            || cachedNoiseTex is not { IsDisposed: false }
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

            var key = (ult.Projectile.whoAmI, r);
            if (!ribbonCache.TryGetValue(key, out CachedRibbonGeometry? cached))
            {
                cached = new CachedRibbonGeometry();
                ribbonCache[key] = cached;
            }
            if (cached.Far.Count == 0 && cached.Near.Count == 0)
            {
                SampleRibbonGeometry(rib, origin, facing, playerZ);
                cached.Far.AddRange(farRibbonVertsScratch);
                cached.Near.AddRange(nearRibbonVertsScratch);
            }
            var activeVerts = drawNearHalf ? cached.Near : cached.Far;
            if (activeVerts.Count < 3)
                continue;

            ApplyRibbonShaderParams(fx, rib, progress, opacity, drawNearHalf);

            if (ribbonDrawBuffer.Length < activeVerts.Count)
                ribbonDrawBuffer = new ChrysosVertex2D[activeVerts.Count];
            activeVerts.CopyTo(ribbonDrawBuffer);

            int primCount = activeVerts.Count / 3;
            if (primCount <= 0)
                continue;
            foreach (EffectPass pass in technique.Passes)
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
        const int Samples = UltRenderTuning.RibbonSamples;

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

        float innerRadius = Math.Max(UltRenderTuning.MinRibbonRadius, radius - width);
        UltCoord3D inner3D = rib.Center3D + radialDir * innerRadius;
        inner3D.Z += rib.ZBiasEnd * u;

        outer2D = Ult3DProjection.Project(outer3D, origin, facing, out float perspOut);
        inner2D = Ult3DProjection.Project(inner3D, origin, facing, out _);

        // Keep visible ribbon thickness even if a slice turns momentarily edge-on
        Vector2 delta = inner2D - outer2D;
        float minPx = width * perspOut * UltRenderTuning.MinRibbonWidth;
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
        float erode = Math.Max(
            0f,
            (progress - UltRenderTuning.RibbonErodeStart) / UltRenderTuning.RibbonErodeSpan
        );
        float tailErode =
            progress
            * (rib.IsPreemptive ? UltRenderTuning.PreemptiveTailErode : UltRenderTuning.TailErode);
        float flash = rib.IsPreemptive
            ? 0f
            : MathHelper.Clamp(
                MathF.Sin(
                    MathHelper.Clamp(sweepT * UltRenderTuning.RibbonFlashSpeed, 0f, 1f)
                        * MathHelper.Pi
                ) * UltRenderTuning.RibbonFlashStrength,
                0f,
                1f
            );
        float farDarken = drawNearHalf
            ? 0f
            : MathHelper.Clamp(
                UltRenderTuning.FarDarken + rib.DepthDimBias,
                0f,
                UltRenderTuning.MaxFarDarken
            );
        float palDim = drawNearHalf ? 1.0f : UltRenderTuning.FarPaletteDim;

        fx.Parameters["uMode"]?.SetValue(1f); // Linear/ribbon UV mode along sampled 3D strip
        fx.Parameters["uSweep"]?.SetValue(sweep);
        fx.Parameters["uErode"]?.SetValue(erode);
        fx.Parameters["uTailErode"]?.SetValue(tailErode);
        fx.Parameters["uFlash"]?.SetValue(flash);
        fx.Parameters["uFlowPhase"]?.SetValue(progress * UltRenderTuning.RibbonFlowPhase);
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
            Vector3 hot = UltRenderTuning.PreemptiveRibbonHot * palDim;
            fx.Parameters["uColHot"]?.SetValue(hot);
            fx.Parameters["uColBright"]
                ?.SetValue(
                    UltRenderTuning.PreemptiveRibbonBright
                        * palDim
                        * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDeep"]
                ?.SetValue(
                    UltRenderTuning.PreemptiveRibbonDeep * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDark"]
                ?.SetValue(
                    UltRenderTuning.PreemptiveRibbonDark * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColGlint"]?.SetValue(hot);
        }
        else if (rib.IsResurge)
        {
            Vector3 hot = UltRenderTuning.ResurgeRibbonHot * palDim;
            fx.Parameters["uColHot"]?.SetValue(hot);
            fx.Parameters["uColBright"]
                ?.SetValue(
                    UltRenderTuning.ResurgeRibbonBright * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDeep"]
                ?.SetValue(
                    UltRenderTuning.ResurgeRibbonDeep * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDark"]
                ?.SetValue(
                    UltRenderTuning.ResurgeRibbonDark * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColGlint"]?.SetValue(hot);
        }
        else
        {
            Vector3 hot = UltRenderTuning.StandardRibbonHot;
            hot *= palDim;
            fx.Parameters["uColHot"]?.SetValue(hot);
            fx.Parameters["uColBright"]
                ?.SetValue(
                    UltRenderTuning.StandardRibbonBright * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDeep"]
                ?.SetValue(
                    UltRenderTuning.StandardRibbonDeep * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColDark"]
                ?.SetValue(
                    UltRenderTuning.StandardRibbonDark * palDim * NihilityDomainSystem.FallbackRed
                );
            fx.Parameters["uColGlint"]?.SetValue(hot);
        }
    }
}
