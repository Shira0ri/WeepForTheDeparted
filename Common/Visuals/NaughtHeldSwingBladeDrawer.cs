using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

internal sealed class NaughtHeldSwingBladeDrawer
{
    private const int RingCapacity = 8;
    private const int SmearTicks = 3;
    private const float MaxSliceSpan = 0.85f;
    private const float SliceStepRad = 0.025f;
    private const int MaxSlicesPerFrame = 36;

    private static readonly Vector2 HiltUv = new(0.28f, 0.77f);
    private static readonly Vector2 TipUv = new(0.944f, 0.039f);

    private const string NaughtBladePath = "WeepForTheDeparted/Content/Items/Weapons/NaughtBlade";
    private const string NaughtUltBladePath =
        "WeepForTheDeparted/Content/Items/Weapons/NaughtUltBlade";

    private static Asset<Texture2D>? naughtBladeAsset;
    private static Asset<Texture2D>? naughtUltBladeAsset;

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct SmearSample(
        float Rotation,
        float PrevRotation,
        float Depth,
        float PrevDepth,
        float DrawScale,
        float Opacity,
        bool FlipVertical,
        bool DomainRed
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct BladeDrawState(
        Vector2 HandWorld,
        float Rotation,
        float Depth,
        float Opacity,
        float DrawScale,
        float SpeedFade,
        int Facing,
        bool FlipVertical,
        bool InBurst,
        bool DomainRed,
        bool Landing
    );

    private struct SmearSlice
    {
        public float EndAngle;
        public float DeltaAngle;
        public float EndDepth;
        public float StartDepth;
        public float DrawScale;
        public bool FlipVertical;
        public int TicksLeft;
        public float Intensity;
        public bool DomainRed;
    }

    private readonly SmearSlice[] smearRing = new SmearSlice[RingCapacity];
    private int ringCursor;

    internal static void LoadTextures()
    {
        if (Main.dedServ)
            return;

        naughtBladeAsset = ModContent.Request<Texture2D>(NaughtBladePath);
        naughtUltBladeAsset = ModContent.Request<Texture2D>(NaughtUltBladePath);
    }

    internal static void UnloadTextures()
    {
        naughtBladeAsset = null;
        naughtUltBladeAsset = null;
    }

    internal static Texture2D? FetchBladeTexture(
        int ownerSlot,
        Vector2 ownerMounted,
        Vector2 fallbackPos
    )
    {
        string path = NaughtDomainAttackVisuals.BladeTexturePath(ownerSlot, ownerMounted);
        if (string.IsNullOrEmpty(path))
            path = NaughtDomainAttackVisuals.BladeTexturePath(ownerSlot, fallbackPos);
        Asset<Texture2D>? asset = string.Equals(path, NaughtUltBladePath, StringComparison.Ordinal)
            ? naughtUltBladeAsset
            : naughtBladeAsset;
        return asset is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;
    }

    internal static float MeasureSpriteBladeSpan(Texture2D tex)
    {
        Vector2 dims = tex.Size();
        return MathF.Max(((TipUv - HiltUv) * dims).Length(), 1f);
    }

    internal static float FrontLayerWeight(float depth) =>
        ChrysosEasing.SmoothStep((depth + 0.30f) / 0.30f);

    internal static float FarLayerShade(float depth) =>
        MathHelper.Lerp(1f, 0.72f, ChrysosEasing.Clamp01(-depth));

    internal bool NeedsFarBladeDraw(float bladeOpacity, float bladeDepth) =>
        (bladeOpacity > 0.01f && 1f - FrontLayerWeight(bladeDepth) > 0.02f) || HasLiveSmears();

    internal void AgeSmearRing()
    {
        for (int i = 0; i < smearRing.Length; i++)
        {
            if (smearRing[i].TicksLeft > 0)
                smearRing[i].TicksLeft--;
        }
    }

    internal bool HasLiveSmears()
    {
        for (int i = 0; i < smearRing.Length; i++)
        {
            if (smearRing[i].TicksLeft > 0)
                return true;
        }
        return false;
    }

    internal void RecordSmearSlice(in SmearSample sample)
    {
        if (Main.dedServ || sample.Opacity <= 0.05f)
            return;

        float delta = MathHelper.WrapAngle(sample.Rotation - sample.PrevRotation);
        float absDelta = MathF.Abs(delta);
        if (absDelta < 0.09f)
            return;

        float span = MathF.Min(absDelta, MaxSliceSpan);
        float tailRatio = 1f - span / absDelta;
        smearRing[ringCursor] = new SmearSlice
        {
            EndAngle = sample.Rotation,
            DeltaAngle = MathF.Sign(delta) * span,
            EndDepth = sample.Depth,
            StartDepth = MathHelper.Lerp(sample.PrevDepth, sample.Depth, tailRatio),
            DrawScale = sample.DrawScale,
            FlipVertical = sample.FlipVertical,
            TicksLeft = SmearTicks,
            DomainRed = sample.DomainRed,
            Intensity = MathHelper.Clamp((absDelta - 0.06f) / 0.42f, 0f, 1f) * sample.Opacity,
        };
        ringCursor = (ringCursor + 1) % RingCapacity;
    }

    internal void DrawBladeLayer(
        SpriteBatch sb,
        Player owner,
        int ownerSlot,
        Vector2 fallbackPos,
        bool nearSide,
        bool isFinisher,
        in BladeDrawState state
    )
    {
        Texture2D? tex = FetchBladeTexture(ownerSlot, owner.MountedCenter, fallbackPos);
        if (tex is null)
            return;

        DrawSmearFan(sb, tex, state.HandWorld, nearSide);
        if (state.Opacity <= 0.01f)
            return;

        float layerWeight = nearSide
            ? FrontLayerWeight(state.Depth)
            : 1f - FrontLayerWeight(state.Depth);
        if (layerWeight <= 0.02f)
            return;

        Color ambient = Lighting.GetColor((int)(owner.Center.X / 16f), (int)(owner.Center.Y / 16f));
        float blurFade = state.Landing ? 1f : 1f - 0.50f * state.SpeedFade;

        if (!nearSide)
        {
            float alpha = state.Opacity * layerWeight * FarLayerShade(state.Depth) * blurFade;
            DrawPinnedBlade(
                sb,
                tex,
                state.HandWorld,
                state.Rotation,
                state.DrawScale,
                Color.Lerp(ambient, Color.White, 0.12f) * alpha,
                state.FlipVertical
            );
            return;
        }

        Color dropShadow =
            new Color(18, 4, 24, 190) * (state.Opacity * layerWeight * blurFade * 0.62f);
        DrawPinnedBlade(
            sb,
            tex,
            state.HandWorld,
            state.Rotation,
            state.DrawScale * 1.02f,
            dropShadow,
            state.FlipVertical,
            new Vector2(state.Facing, 1f)
        );

        Color bladeTint =
            Color.Lerp(ambient, Color.White, 0.24f) * (state.Opacity * layerWeight * blurFade);
        DrawPinnedBlade(
            sb,
            tex,
            state.HandWorld,
            state.Rotation,
            state.DrawScale,
            bladeTint,
            state.FlipVertical
        );

        if (isFinisher && state.InBurst)
        {
            Color edgeBloom =
                NaughtDomainAttackVisuals.Tint(new Color(210, 60, 255, 0), state.DomainRed)
                * (0.45f * layerWeight);
            DrawPinnedBlade(
                sb,
                tex,
                state.HandWorld,
                state.Rotation,
                state.DrawScale * 1.04f,
                edgeBloom,
                state.FlipVertical
            );
        }
    }

    private void DrawSmearFan(SpriteBatch sb, Texture2D tex, Vector2 handWorld, bool nearSide)
    {
        for (int i = 0; i < RingCapacity; i++)
        {
            SmearSlice slice = smearRing[(ringCursor + i) % RingCapacity];
            if (slice.TicksLeft <= 0)
                continue;

            float ageT = 1f - slice.TicksLeft / (float)SmearTicks;
            float ageFade = 1f - ageT;
            int steps = Math.Clamp(
                (int)MathF.Ceiling(MathF.Abs(slice.DeltaAngle) / SliceStepRad),
                2,
                MaxSlicesPerFrame
            );
            float trimTail = ageT * 0.65f;
            Color tint = NaughtDomainAttackVisuals.Tint(
                Color.Lerp(new Color(195, 50, 255, 0), new Color(240, 35, 110, 0), ageT),
                slice.DomainRed
            );

            for (int k = 0; k < steps; k++)
            {
                float u = k / (float)(steps - 1);
                if (u < trimTail)
                    continue;

                float depth = MathHelper.Lerp(slice.StartDepth, slice.EndDepth, u);
                float layerWeight = nearSide
                    ? FrontLayerWeight(depth)
                    : 1f - FrontLayerWeight(depth);
                float leadRamp = MathHelper.Lerp(
                    0.22f,
                    1f,
                    (u - trimTail) / MathF.Max(1f - trimTail, 0.01f)
                );
                float alpha = 0.16f * slice.Intensity * ageFade * leadRamp * layerWeight;
                if (alpha <= 0.004f)
                    continue;

                Color c = tint * alpha;
                if (!nearSide)
                    c *= FarLayerShade(depth);

                float angle = slice.EndAngle - slice.DeltaAngle * (1f - u);
                DrawPinnedBlade(sb, tex, handWorld, angle, slice.DrawScale, c, slice.FlipVertical);
            }
        }
    }

    private static void DrawPinnedBlade(
        SpriteBatch sb,
        Texture2D tex,
        Vector2 handWorld,
        float angle,
        float scale,
        Color tint,
        bool flipVertical,
        Vector2 worldOffset = default
    )
    {
        Vector2 dims = tex.Size();
        Vector2 pivot = HiltUv * dims;
        Vector2 tip = TipUv * dims;
        SpriteEffects fx = SpriteEffects.None;
        if (flipVertical)
        {
            fx = SpriteEffects.FlipVertically;
            pivot.Y = dims.Y - pivot.Y;
            tip.Y = dims.Y - tip.Y;
        }

        float baseAngle = (tip - pivot).ToRotation();
        sb.Draw(
            tex,
            handWorld + worldOffset - Main.screenPosition,
            null,
            tint,
            angle - baseAngle,
            pivot,
            scale,
            fx,
            0f
        );
    }
}
