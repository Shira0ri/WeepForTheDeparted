using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing : WeepProjectile, INaughtSwingRenderable
{
    private const int RingCapacity = 8;
    private const int SmearTicks = 3;
    private const float MaxSliceSpan = 0.85f;
    private const float SliceStepRad = 0.025f;
    private const int MaxSlicesPerFrame = 36;

    // Measured on NaughtBlade.png (180x180): grip beneath guard -> tip
    private static readonly Vector2 HiltUv = new(0.28f, 0.77f);
    private static readonly Vector2 TipUv = new(0.944f, 0.039f);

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

    private const string NaughtBladePath = "WeepForTheDeparted/Content/Items/Weapons/NaughtBlade";
    private const string NaughtUltBladePath =
        "WeepForTheDeparted/Content/Items/Weapons/NaughtUltBlade";

    private static Asset<Texture2D>? naughtBladeAsset;
    private static Asset<Texture2D>? naughtUltBladeAsset;

    private readonly SmearSlice[] smearRing = new SmearSlice[RingCapacity];
    private int ringCursor;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        naughtBladeAsset = ModContent.Request<Texture2D>(NaughtBladePath);
        naughtUltBladeAsset = ModContent.Request<Texture2D>(NaughtUltBladePath);
    }

    public override void Unload()
    {
        naughtBladeAsset = null;
        naughtUltBladeAsset = null;
    }

    bool INaughtSwingRenderable.IsRenderActive => Projectile.active;
    int INaughtSwingRenderable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);
    Player? INaughtSwingRenderable.RenderOwner => Owner;
    bool INaughtSwingRenderable.NeedsFarBladeDraw => NeedsFarBladeDraw;

    void INaughtSwingRenderable.DrawArcLayers(GraphicsDevice device, Effect fx, bool farPass) =>
        DrawArcLayers(device, fx, farPass);

    void INaughtSwingRenderable.DrawBladeLayer(SpriteBatch sb, bool nearSide) =>
        DrawBladeLayer(sb, nearSide);

    void INaughtSwingRenderable.DrawSureHitDebug(SpriteBatch sb) => DrawSureHitDebug(sb);

    internal bool NeedsFarBladeDraw =>
        (bladeOpacity > 0.01f && 1f - FrontLayerWeight(bladeDepth) > 0.02f) || HasLiveSmears();

    private Texture2D? FetchBladeTexture()
    {
        string path = NaughtDomainAttackVisuals.BladeTexturePath(
            CasterProjectile.Slot(Projectile),
            Owner?.MountedCenter ?? Projectile.Center
        );
        Asset<Texture2D>? asset = string.Equals(path, NaughtUltBladePath, StringComparison.Ordinal)
            ? naughtUltBladeAsset
            : naughtBladeAsset;
        return asset is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;
    }

    private static float MeasureSpriteBladeSpan(Texture2D tex)
    {
        Vector2 dims = tex.Size();
        return MathF.Max(((TipUv - HiltUv) * dims).Length(), 1f);
    }

    private void AgeSmearRing()
    {
        for (int i = 0; i < smearRing.Length; i++)
        {
            if (smearRing[i].TicksLeft > 0)
                smearRing[i].TicksLeft--;
        }
    }

    private bool HasLiveSmears()
    {
        for (int i = 0; i < smearRing.Length; i++)
        {
            if (smearRing[i].TicksLeft > 0)
                return true;
        }
        return false;
    }

    private void RecordSmearSlice(float prevDepth)
    {
        if (Main.dedServ || bladeOpacity <= 0.05f)
            return;

        float delta = MathHelper.WrapAngle(bladeRotation - bladePrevRotation);
        float absDelta = MathF.Abs(delta);
        if (absDelta < 0.09f)
            return;

        float span = MathF.Min(absDelta, MaxSliceSpan);
        float tailRatio = 1f - span / absDelta;
        smearRing[ringCursor] = new SmearSlice
        {
            EndAngle = bladeRotation,
            DeltaAngle = MathF.Sign(delta) * span,
            EndDepth = bladeDepth,
            StartDepth = MathHelper.Lerp(prevDepth, bladeDepth, tailRatio),
            DrawScale = bladeScale * DepthScaleFactor(bladeDepth),
            FlipVertical = bladeFlipVertically,
            TicksLeft = SmearTicks,
            DomainRed = bladeDomainRed,
            Intensity = MathHelper.Clamp((absDelta - 0.06f) / 0.42f, 0f, 1f) * bladeOpacity,
        };
        ringCursor = (ringCursor + 1) % RingCapacity;
    }

    public override bool PreDraw(ref Color lightColor) => false;

    internal void DrawArcLayers(GraphicsDevice device, Effect fx, bool farPass)
    {
        if (Owner == null)
            return;

        for (int i = 0; i < ActiveSlashes.Count; i++)
        {
            ActiveSlash slash = ActiveSlashes[i];
            float localTick = ComboAge - slash.BirthAge;
            if (localTick < 0f || localTick >= slash.Def.Life)
                continue;
            if (farPass && slash.Def.FarDim <= 0f)
                continue;

            float nearDepth = slash.Def.FarDim > 0f ? 1f : 0f;
            float depthPass = farPass ? -1f : nearDepth;
            NaughtSlashArcRenderer.DrawTwoLayers(
                device,
                fx,
                in slash.Def,
                CenterOf(Owner, slash),
                localTick,
                depthPass
            );
        }
    }

    internal void DrawBladeLayer(SpriteBatch sb, bool nearSide)
    {
        if (Owner == null)
            return;

        Texture2D? tex = FetchBladeTexture();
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

        Color ambient = Lighting.GetColor((int)(Owner.Center.X / 16f), (int)(Owner.Center.Y / 16f));
        float scale = bladeScale * DepthScaleFactor(bladeDepth) * (1f + bladeScalePulse);
        float blurFade = bladeLanding ? 1f : 1f - 0.50f * bladeSpeedFade;

        if (!nearSide)
        {
            float alpha = bladeOpacity * layerWeight * FarLayerShade(bladeDepth) * blurFade;
            DrawPinnedBlade(
                sb,
                tex,
                bladeRotation,
                scale,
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
            scale * 1.02f,
            dropShadow,
            bladeFlipVertically,
            new Vector2(bladeFacing, 1f)
        );

        Color bladeTint =
            Color.Lerp(ambient, Color.White, 0.24f) * (bladeOpacity * layerWeight * blurFade);
        DrawPinnedBlade(sb, tex, bladeRotation, scale, bladeTint, bladeFlipVertically);

        if (IsFinisher && bladeInBurst)
        {
            Color edgeBloom =
                NaughtDomainAttackVisuals.Tint(new Color(210, 60, 255, 0), bladeDomainRed)
                * (0.45f * layerWeight);
            DrawPinnedBlade(sb, tex, bladeRotation, scale * 1.04f, edgeBloom, bladeFlipVertically);
        }
    }

    private void DrawSmearFan(SpriteBatch sb, Texture2D tex, bool nearSide)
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
            var tint = NaughtDomainAttackVisuals.Tint(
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
                DrawPinnedBlade(sb, tex, angle, slice.DrawScale, c, slice.FlipVertical);
            }
        }
    }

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
            bladeHandWorld + worldOffset - Main.screenPosition,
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
