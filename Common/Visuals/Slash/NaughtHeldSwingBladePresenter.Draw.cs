using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

internal sealed partial class NaughtHeldSwingBladePresenter
{
    private static readonly Vector2 HiltUv = NaughtHeldSwingVfx.BladeHiltUv;
    private static readonly Vector2 TipUv = NaughtHeldSwingVfx.BladeTipUv;

    private const string NaughtBladePath = "WeepForTheDeparted/Content/Items/Weapons/NaughtBlade";
    private const string NaughtUltBladePath =
        "WeepForTheDeparted/Content/Items/Weapons/NaughtUltBlade";

    private static Asset<Texture2D>? naughtBladeAsset;
    private static Asset<Texture2D>? naughtUltBladeAsset;

    private readonly NaughtHeldSwingSmearRing smearRing = new();

    internal bool NeedsFarBladeDraw =>
        (bladeOpacity > 0.01f && 1f - FrontLayerWeight(bladeDepth) > 0.02f) || smearRing.HasLive();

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

    private static Texture2D? FetchBladeTexture(int ownerSlot, Vector2 ownerMounted)
    {
        string path = NaughtDomainAttackVisuals.BladeTexturePath(ownerSlot, ownerMounted);
        Asset<Texture2D>? asset = string.Equals(path, NaughtUltBladePath, StringComparison.Ordinal)
            ? naughtUltBladeAsset
            : naughtBladeAsset;
        return asset is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;
    }

    private static float MeasureSpriteBladeSpan(Texture2D tex) =>
        MathF.Max(((TipUv - HiltUv) * tex.Size()).Length(), 1f);

    private static float FrontLayerWeight(float depth) =>
        ChrysosEasing.SmoothStep((depth + 0.30f) / 0.30f);

    private static float FarLayerShade(float depth) =>
        MathHelper.Lerp(1f, 0.72f, ChrysosEasing.Clamp01(-depth));

    private void AgeSmearRing() => smearRing.Age();

    private void RecordSmearSlice(float prevRotation, float prevDepth)
    {
        var input = new NaughtHeldSwingSmearRing.RecordInput(
            prevRotation,
            bladeRotation,
            prevDepth,
            bladeDepth,
            bladeScale * DepthScaleFactor(bladeDepth),
            bladeFlipVertically,
            bladeDomainRed,
            bladeOpacity
        );
        smearRing.Record(in input);
    }

    internal void DrawBladeLayer(
        SpriteBatch sb,
        Player owner,
        int ownerSlot,
        bool nearSide,
        bool isFinisher
    )
    {
        Texture2D? tex = FetchBladeTexture(ownerSlot, owner.MountedCenter);
        if (tex is null)
            return;

        DrawSmearFan(sb, tex, nearSide);
        if (bladeOpacity <= 0.01f)
            return;

        float layerWeight = nearSide
            ? FrontLayerWeight(bladeDepth)
            : 1f - FrontLayerWeight(bladeDepth);
        if (layerWeight <= 0.02f)
            return;

        float drawScale = bladeScale * DepthScaleFactor(bladeDepth) * (1f + bladeScalePulse);
        Color ambient = Lighting.GetColor((int)(owner.Center.X / 16f), (int)(owner.Center.Y / 16f));
        float blurFade = bladeLanding ? 1f : 1f - 0.50f * bladeSpeedFade;

        if (!nearSide)
        {
            float alpha = bladeOpacity * layerWeight * FarLayerShade(bladeDepth) * blurFade;
            DrawPinnedBlade(
                sb,
                tex,
                bladeRotation,
                drawScale,
                Color.Lerp(ambient, Color.White, 0.12f) * alpha,
                bladeFlipVertically
            );
            return;
        }

        Color dropShadow =
            new Color(18, 4, 24, 190) * (bladeOpacity * layerWeight * blurFade * 0.62f);
        DrawPinnedBlade(
            sb,
            tex,
            bladeRotation,
            drawScale * 1.02f,
            dropShadow,
            bladeFlipVertically,
            new Vector2(bladeFacing, 1f)
        );

        Color bladeTint =
            Color.Lerp(ambient, Color.White, 0.24f) * (bladeOpacity * layerWeight * blurFade);
        DrawPinnedBlade(sb, tex, bladeRotation, drawScale, bladeTint, bladeFlipVertically);

        if (isFinisher && bladeInBurst)
        {
            Color edgeBloom =
                NaughtDomainAttackVisuals.Tint(new Color(210, 60, 255, 0), bladeDomainRed)
                * (0.45f * layerWeight);
            DrawPinnedBlade(
                sb,
                tex,
                bladeRotation,
                drawScale * 1.04f,
                edgeBloom,
                bladeFlipVertically
            );
        }
    }

    private void DrawSmearFan(SpriteBatch sb, Texture2D tex, bool nearSide) =>
        smearRing.Draw(sb, tex, bladeHandWorld, nearSide, FrontLayerWeight, FarLayerShade);

    private void DrawPinnedBlade(
        SpriteBatch sb,
        Texture2D tex,
        float angle,
        float scale,
        Color tint,
        bool flipVertical,
        Vector2 worldOffset = default
    )
    {
        NaughtHeldSwingVfx.ResolvePinnedBladeDrawTransform(
            tex.Size(),
            angle,
            flipVertical,
            out Vector2 pivot,
            out float drawRot,
            out SpriteEffects fx
        );
        sb.Draw(
            tex,
            bladeHandWorld + worldOffset - Main.screenPosition,
            null,
            tint,
            drawRot,
            pivot,
            scale,
            fx,
            0f
        );
    }
}
