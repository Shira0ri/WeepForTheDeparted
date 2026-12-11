using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

[StructLayout(LayoutKind.Auto)]
internal readonly struct NaughtSlashArcDef
{
    public int SweepFrames { get; init; }
    public int GatherFrames { get; init; }
    public float CreepAmt { get; init; }
    public float BurstTaut { get; init; }
    public float LandPop { get; init; }
    public int Life { get; init; }
    public int ErodeStart { get; init; }
    public int ErodeFrames { get; init; }
    public float ColorShiftDelay { get; init; }
    public float ColorShiftFrames { get; init; }
    public int DamageStart { get; init; }
    public int DamageEnd { get; init; }

    public float Rot { get; init; }
    public float Span { get; init; }
    public float Thick { get; init; }
    public float HalfX { get; init; }
    public float HalfY { get; init; }
    public float Flip { get; init; }
    public float DepthSign { get; init; }
    public float OffsetAlongAim { get; init; }

    public float Opacity { get; init; }
    public float FrontGlow { get; init; }
    public float TailErode { get; init; }
    public float FlashPower { get; init; }
    public float RazorTailWiden { get; init; }
    public float FarDim { get; init; }
    public float Seed { get; init; }

    public float BrushInk { get; init; }
    public float DryBrush { get; init; }
    public float SplitTail { get; init; }

    public Vector3 ColCore { get; init; }
    public Vector3 ColMid { get; init; }
    public Vector3 ColDeep { get; init; }
    public Vector3 ColEdge { get; init; }
}

[StructLayout(LayoutKind.Auto)]
internal readonly struct NaughtSlashBandSample
{
    public readonly Vector2 Center;
    public readonly float Width;

    public NaughtSlashBandSample(Vector2 center, float width)
    {
        Center = center;
        Width = width;
    }
}

/// <summary>
/// Clean-room 2-layer polar crescent renderer & shared parametric 3D-ellipse source.
/// </summary>
internal static partial class NaughtSlashArcRenderer
{
    public static bool BeginDraw(
        GraphicsDevice device,
        out Effect? fx,
        out BlendState prevBlend,
        out RasterizerState prevRaster,
        out DepthStencilState prevDepth
    )
    {
        fx = ShaderLoader.NaughtSlashArcShader;
        Texture2D? brush = ChrysosShaderLoader.SlashBrush01?.Value;
        Texture2D? noise = ChrysosShaderLoader.NoiseSoft01?.Value;
        prevBlend = device.BlendState;
        prevRaster = device.RasterizerState;
        prevDepth = device.DepthStencilState;
        if (fx == null || fx.IsDisposed || brush == null || noise == null)
            return false;

        device.BlendState = BlendState.AlphaBlend;
        device.RasterizerState = RasterizerState.CullNone;
        device.DepthStencilState = DepthStencilState.None;

        fx.Parameters["uTransform"]?.SetValue(WeepRenderScope.BuildWorldViewProjection(device, 1f));
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uBrushTex"]?.SetValue(brush);
        fx.Parameters["uNoiseTex"]?.SetValue(noise);
        return true;
    }

    public static void EndDraw(
        GraphicsDevice device,
        BlendState prevBlend,
        RasterizerState prevRaster,
        DepthStencilState prevDepth
    )
    {
        device.BlendState = prevBlend;
        device.RasterizerState = prevRaster;
        device.DepthStencilState = prevDepth;
    }

    public static void DrawTwoLayers(
        GraphicsDevice device,
        Effect fx,
        in NaughtSlashArcDef def,
        Vector2 center,
        float localTick,
        float depthPass
    )
    {
        EmitPass(device, fx, in def, center, localTick, depthPass, 1f, 1f, 1f, coreOnly: false);
        float coreTick = MathF.Min(localTick + 1f, def.Life - 0.01f);
        EmitPass(
            device,
            fx,
            in def,
            center,
            coreTick,
            depthPass,
            0.90f,
            0.42f,
            1.25f,
            coreOnly: true
        );
    }

    private static Vector2 ComputeDepthSplitAxis(
        in NaughtSlashArcDef def,
        float depthPass,
        Vector2 axisX,
        Vector2 axisY,
        float hx,
        float hy
    )
    {
        if (def.FarDim <= 0f || depthPass == 0f)
            return Vector2.Zero;

        if (def.DepthSign != 0f)
        {
            float flipSign = def.Flip < 0f ? -1f : 1f;
            return def.HalfX >= def.HalfY
                ? new Vector2(0f, -def.DepthSign * flipSign)
                : new Vector2(-def.DepthSign, 0f);
        }

        Vector2 up = new(0f, -1f);
        Vector2 projected = new(
            Vector2.Dot(up, axisX) / MathF.Max(hx, 1f),
            Vector2.Dot(up, axisY) / MathF.Max(hy, 1f)
        );
        return projected.LengthSquared() > 1e-8f ? Vector2.Normalize(projected) : Vector2.Zero;
    }

    private static void EmitPass(
        GraphicsDevice device,
        Effect fx,
        in NaughtSlashArcDef def,
        Vector2 center,
        float localTick,
        float depthPass,
        float opacityScale,
        float thickScale,
        float frontScale,
        bool coreOnly
    )
    {
        if (localTick < 0f || localTick >= def.Life)
            return;

        float alpha = EvaluateAlpha(in def, localTick) * opacityScale;
        if (alpha <= 0.012f)
            return;

        FrameState pose = EvaluateFrameState(in def, localTick);
        Vector2 axisX = (def.Rot + pose.TiltOffset).ToRotationVector2();
        Vector2 axisY = new(-axisX.Y, axisX.X);
        float hx = def.HalfX * pose.RadiusScale;
        float hy = def.HalfY * pose.RadiusScale;
        Vector2 farAxis = ComputeDepthSplitAxis(in def, depthPass, axisX, axisY, hx, hy);

        fx.Parameters["uArcSpan"]?.SetValue(def.Span > 0f ? def.Span : 1f);
        fx.Parameters["uBandThick"]?.SetValue(def.Thick * pose.WidthScale * thickScale);
        fx.Parameters["uSweep"]?.SetValue(Sweep(in def, localTick));
        fx.Parameters["uErode"]?.SetValue(EvaluateDissolve(in def, localTick));
        fx.Parameters["uTailErode"]?.SetValue(pose.TailRetract);
        fx.Parameters["uFlash"]?.SetValue(pose.FlashAmount);
        fx.Parameters["uFrontGlow"]?.SetValue(EvaluateFrontCrest(in def, localTick) * frontScale);
        fx.Parameters["uFlowPhase"]?.SetValue(pose.FlowOffset);
        fx.Parameters["uColorShift"]?.SetValue(coreOnly ? 0f : EvaluateCooling(in def, localTick));
        fx.Parameters["uOpacity"]?.SetValue(alpha);
        fx.Parameters["uFlip"]?.SetValue(def.Flip);
        fx.Parameters["uSeed"]?.SetValue(def.Seed);
        fx.Parameters["uDepthPass"]?.SetValue(def.FarDim > 0f ? depthPass : 0f);
        fx.Parameters["uFarDim"]?.SetValue(def.FarDim);
        fx.Parameters["uFarAxis"]?.SetValue(farAxis);
        fx.Parameters["uRazorTailWiden"]?.SetValue(def.RazorTailWiden);
        fx.Parameters["uBrushInk"]?.SetValue(coreOnly ? 0f : def.BrushInk);
        fx.Parameters["uDryBrush"]?.SetValue(coreOnly ? 0f : def.DryBrush);
        fx.Parameters["uSplitTail"]?.SetValue(def.SplitTail);
        fx.Parameters["uColCore"]?.SetValue(def.ColCore);
        fx.Parameters["uColMid"]?.SetValue(def.ColMid);
        fx.Parameters["uColDeep"]?.SetValue(def.ColDeep);
        fx.Parameters["uColEdge"]?.SetValue(def.ColEdge);

        WeepRenderScope.DrawAxesQuad(device, fx, center, axisX * hx, axisY * hy);
    }
}
