using System;
using ChrysosLib.Rendering;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronUltOrbRenderer
{
    private static Asset<Texture2D>? _petalEmpty;
    private static Asset<Texture2D>? _petalFilled;
    private static Asset<Texture2D>? _petalMask;
    private static Asset<Texture2D>? _ringFullBase;
    private static Asset<Texture2D>? _ringFullGlow;
    private static Asset<Texture2D>? _ringFullMask;
    private static Asset<Texture2D>? _coreNoise;

    private static readonly float[] _slotFlashTimer = new float[AcheronUltOrbTuning.PetalCount];
    private static readonly float[] _slotFlashDelay = new float[AcheronUltOrbTuning.PetalCount];
    private static int _lastObservedStacks = -1;
    private static int _lastObservedPlayer = -1;
    private static float _readyBlend;
    private static float _ultBlend;
    private static float _domainCoreBlend;
    private static float _consumeBurst;

    internal static float ReadyBlend => _readyBlend;
    internal static float UltBlend => _ultBlend;
    internal static float DomainCoreBlend => _domainCoreBlend;
    internal static float ConsumeBurst => _consumeBurst;

    internal static float GetSlotFlashTimer(int slot) => _slotFlashTimer[slot];

    internal static void Load(Mod mod)
    {
        if (Main.dedServ)
            return;

        _petalEmpty = mod.Assets.Request<Texture2D>("Assets/UI/UltGauge/Petal_Empty");
        _petalFilled = mod.Assets.Request<Texture2D>("Assets/UI/UltGauge/Petal_Filled");
        _petalMask = mod.Assets.Request<Texture2D>("Assets/UI/UltGauge/Petal_Mask");
        _ringFullBase = mod.Assets.Request<Texture2D>("Assets/UI/UltGauge/Ring_FullBase");
        _ringFullGlow = mod.Assets.Request<Texture2D>("Assets/UI/UltGauge/Ring_FullGlow");
        _ringFullMask = mod.Assets.Request<Texture2D>("Assets/UI/UltGauge/Ring_FullMask");
        _coreNoise = mod.Assets.Request<Texture2D>("Assets/UI/UltGauge/Core_Noise");
        ResetRuntimeState();
    }

    internal static void Unload()
    {
        _petalEmpty = null;
        _petalFilled = null;
        _petalMask = null;
        _ringFullBase = null;
        _ringFullGlow = null;
        _ringFullMask = null;
        _coreNoise = null;
        ResetRuntimeState();
    }

    internal static void ResetRuntimeState()
    {
        Array.Clear(_slotFlashTimer);
        Array.Clear(_slotFlashDelay);
        _lastObservedStacks = -1;
        _lastObservedPlayer = -1;
        _readyBlend = 0f;
        _ultBlend = 0f;
        _domainCoreBlend = 0f;
        _consumeBurst = 0f;
    }

    internal static void Draw(
        SpriteBatch sb,
        Player player,
        ChrysosCustomOrbContext ctx,
        Texture2D? emblemTexture
    )
    {
        if (Main.dedServ || sb is not { IsDisposed: false } || player is null || !player.active)
            return;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        int stacks = Math.Clamp(mp.SlashedDream, 0, AcheronUltOrbTuning.PetalCount);
        int overflow = Math.Max(0, mp.OverflowDream);
        bool ultActive = mp.FindActiveUltimate() is not null;
        bool domainActive = AcheronChrysosRegistration.IsDomainActiveFor(player);
        bool recastLocked = mp.UltimateRecastCooldown > 0;
        bool isReady = stacks >= AcheronUltOrbTuning.PetalCount && !recastLocked;
        (float domainFrac, float domainLowTimeWeight) = ComputeDomainArcState(
            mp,
            domainActive,
            ultActive
        );

        StepAnimation(
            player.whoAmI,
            stacks,
            isReady,
            ultActive,
            ultActive || domainActive,
            ctx.DeltaSeconds
        );

        float time = Main.GlobalTimeWrappedHourly;
        float scaledRadius =
            ctx.OrbRadius * (1f - (_consumeBurst * AcheronUltOrbTuning.ConsumeCollapseScaleDip));
        float ringDrawDim = scaledRadius * AcheronUltOrbTuning.RingDiameterToOrbRadius;
        float vortexDrawDim = scaledRadius * AcheronUltOrbTuning.VortexDiameterToOrbRadius;
        float arcDrawDim = scaledRadius * AcheronUltOrbTuning.DomainArcDiameterToOrbRadius;

        var snap = ChrysosSpriteBatchSnapshot.Capture(sb);
        bool batchOpen = snap.BeginCalled;
        try
        {
            Effect? shader = ShaderLoader.UltGaugeShader;
            if (shader is { IsDisposed: true })
                shader = null;
            Texture2D? coreNoise = TryGetTex(_coreNoise);
            DrawVortexCore(sb, ref batchOpen, shader, coreNoise, ctx.Center, vortexDrawDim, time);
            DrawAllPetalLayers(
                sb,
                ref batchOpen,
                shader,
                ctx.Center,
                ringDrawDim,
                stacks,
                overflow,
                recastLocked,
                time
            );
            DrawDomainDurationArc(
                sb,
                ref batchOpen,
                shader,
                ctx.Center,
                arcDrawDim,
                domainFrac,
                domainLowTimeWeight,
                time
            );
        }
        finally
        {
            if (!sb.IsDisposed)
            {
                if (batchOpen)
                    sb.End();
                snap.Restore(sb);
            }
        }

        if (snap.BeginCalled && !sb.IsDisposed)
            DrawCenterEmblem(sb, emblemTexture, ctx.Center, scaledRadius, time);
    }

    private static Texture2D? TryGetTex(Asset<Texture2D>? asset) =>
        asset is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;

    private static void SwitchUiBatch(
        SpriteBatch sb,
        ref bool batchOpen,
        SpriteSortMode sortMode,
        BlendState blend,
        SamplerState sampler,
        Effect? effect
    )
    {
        if (batchOpen)
        {
            sb.End();
            batchOpen = false;
        }
        sb.Begin(
            sortMode,
            blend,
            sampler,
            DepthStencilState.None,
            RasterizerState.CullNone,
            effect,
            Main.UIScaleMatrix
        );
        batchOpen = true;
    }

    private static (float Fraction, float LowTimeWeight) ComputeDomainArcState(
        NaughtPlayer mp,
        bool domainActive,
        bool ultActive
    )
    {
        int totalHold = WeepBalance.Active.DomainHoldDurationTicks;
        if (!domainActive || totalHold <= 0 || mp.DomainHoldTimer <= 0)
            return (0f, 0f);

        int remainingHold = Math.Clamp(mp.DomainHoldTimer, 0, totalHold);
        float frac = remainingHold / (float)totalHold;
        float lowTimeWeight = ultActive
            ? 0f
            : Math.Clamp(
                (AcheronUltOrbTuning.DomainArcLowTimeSec - (remainingHold / 60f))
                    / AcheronUltOrbTuning.DomainArcLowTimeSec,
                0f,
                1f
            );
        return (frac, lowTimeWeight);
    }

    internal static void StepAnimation(
        int whoAmI,
        int stacks,
        bool isReady,
        bool ultActive,
        bool domainCoreOpen,
        float deltaSeconds
    )
    {
        float dt =
            float.IsFinite(deltaSeconds) && deltaSeconds > 0f
                ? Math.Clamp(deltaSeconds, 0.0005f, AcheronUltOrbTuning.MaxDeltaSeconds)
                : (1f / 60f);

        if (_lastObservedPlayer != whoAmI)
        {
            ResetRuntimeState();
            _lastObservedPlayer = whoAmI;
            _lastObservedStacks = stacks;
            _readyBlend = isReady ? 1f : 0f;
            _ultBlend = ultActive ? 1f : 0f;
            _domainCoreBlend = domainCoreOpen ? 1f : 0f;
            return;
        }

        HandleStackTransitions(stacks);
        _lastObservedStacks = stacks;

        _readyBlend +=
            ((isReady ? 1f : 0f) - _readyBlend)
            * MathF.Min(1f, dt * AcheronUltOrbTuning.ReadyCrossfadeRate);
        _ultBlend +=
            ((ultActive ? 1f : 0f) - _ultBlend)
            * MathF.Min(1f, dt * AcheronUltOrbTuning.UltCrossfadeRate);
        _domainCoreBlend +=
            ((domainCoreOpen ? 1f : 0f) - _domainCoreBlend)
            * MathF.Min(1f, dt * AcheronUltOrbTuning.DomainCoreCrossfadeRate);
        _consumeBurst = MathF.Max(
            0f,
            _consumeBurst - (dt * AcheronUltOrbTuning.ConsumeBurstDecayRate)
        );

        float flashStep = dt / AcheronUltOrbTuning.PetalFlashDurationSec;
        for (int i = 0; i < AcheronUltOrbTuning.PetalCount; i++)
        {
            if (_slotFlashDelay[i] > 0f)
                _slotFlashDelay[i] = MathF.Max(0f, _slotFlashDelay[i] - dt);
            else if (_slotFlashTimer[i] > 0f)
                _slotFlashTimer[i] = MathF.Max(0f, _slotFlashTimer[i] - flashStep);
        }
    }

    private static void HandleStackTransitions(int stacks)
    {
        if (_lastObservedStacks < 0)
            return;

        if (stacks > _lastObservedStacks)
        {
            int gained = stacks - _lastObservedStacks;
            for (int k = 0; k < gained; k++)
            {
                int slot = _lastObservedStacks + k;
                if (slot is >= 0 and < AcheronUltOrbTuning.PetalCount)
                {
                    _slotFlashDelay[slot] = k * AcheronUltOrbTuning.MultiStackFlashStaggerSec;
                    _slotFlashTimer[slot] = 1f;
                }
            }
        }
        else if (stacks < _lastObservedStacks)
        {
            if (_lastObservedStacks >= AcheronUltOrbTuning.PetalCount)
            {
                _consumeBurst = 1f;
                Array.Clear(_slotFlashTimer);
                Array.Clear(_slotFlashDelay);
            }
            else
            {
                int clearStart = Math.Max(0, stacks);
                for (int slot = clearStart; slot < AcheronUltOrbTuning.PetalCount; slot++)
                {
                    _slotFlashTimer[slot] = 0f;
                    _slotFlashDelay[slot] = 0f;
                }
            }
        }
    }

    private static void DrawVortexCore(
        SpriteBatch sb,
        ref bool batchOpen,
        Effect? shader,
        Texture2D? coreNoise,
        Vector2 center,
        float vortexDrawDim,
        float time
    )
    {
        if (shader is not { IsDisposed: false } || coreNoise is not { IsDisposed: false })
        {
            DrawVortexFallback(sb, ref batchOpen, center, vortexDrawDim);
            return;
        }

        var midCol = Color.Lerp(
            AcheronUltOrbTuning.VortexVioletMid,
            AcheronUltOrbTuning.VortexCrimsonMid,
            _domainCoreBlend
        );
        var rimCol = Color.Lerp(
            AcheronUltOrbTuning.VortexVioletRim,
            AcheronUltOrbTuning.VortexCrimsonRim,
            _domainCoreBlend
        );
        float baseSwirl = MathHelper.Lerp(
            AcheronUltOrbTuning.VortexIdleSwirlSpeed,
            AcheronUltOrbTuning.VortexReadySwirlSpeed,
            _readyBlend
        );
        float swirlSpeed = MathHelper.Lerp(
            baseSwirl,
            AcheronUltOrbTuning.VortexDomainSwirlSpeed,
            _domainCoreBlend
        );

        using var techScope = new ChrysosEffectTechniqueScope(shader);
        if (shader.Techniques["VortexCore"] is { } vortexTech)
            shader.CurrentTechnique = vortexTech;

        shader.Parameters["uTime"]?.SetValue(time);
        shader.Parameters["uSwirlSpeed"]?.SetValue(swirlSpeed);
        shader
            .Parameters["uIntensity"]
            ?.SetValue(0.55f + (0.55f * MathF.Max(_readyBlend, _domainCoreBlend)));
        shader.Parameters["uTintColor"]?.SetValue(midCol.ToVector3());
        shader.Parameters["uHotColor"]?.SetValue(rimCol.ToVector3());

        SwitchUiBatch(
            sb,
            ref batchOpen,
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearWrap,
            shader
        );

        Rectangle vortexRect = new(
            (int)(center.X - (vortexDrawDim * 0.5f)),
            (int)(center.Y - (vortexDrawDim * 0.5f)),
            (int)vortexDrawDim,
            (int)vortexDrawDim
        );
        sb.Draw(coreNoise, vortexRect, Color.White);
    }

    private static void DrawVortexFallback(
        SpriteBatch sb,
        ref bool batchOpen,
        Vector2 center,
        float vortexDrawDim
    )
    {
        if (TextureAssets.MagicPixel is not { IsLoaded: true, Value: { IsDisposed: false } pixel })
            return;

        if (!batchOpen)
        {
            SwitchUiBatch(
                sb,
                ref batchOpen,
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                null
            );
        }

        var fallbackBg = Color.Lerp(new Color(24, 14, 46), new Color(62, 10, 26), _domainCoreBlend);
        Rectangle fallbackRect = new(
            (int)(center.X - (vortexDrawDim * 0.45f)),
            (int)(center.Y - (vortexDrawDim * 0.45f)),
            (int)(vortexDrawDim * 0.9f),
            (int)(vortexDrawDim * 0.9f)
        );
        sb.Draw(pixel, fallbackRect, fallbackBg * 0.92f);
    }

    private static void DrawDomainDurationArc(
        SpriteBatch sb,
        ref bool batchOpen,
        Effect? shader,
        Vector2 center,
        float arcDrawDim,
        float domainFrac,
        float lowTimeWeight,
        float time
    )
    {
        if (
            domainFrac <= 0f
            || TextureAssets.MagicPixel
                is not { IsLoaded: true, Value: { IsDisposed: false } pixel }
        )
            return;

        if (
            shader is not { IsDisposed: false }
            || shader.Techniques["DomainArc"] is not { } arcTech
        )
        {
            DrawDomainArcFallback(sb, ref batchOpen, pixel, center, arcDrawDim, domainFrac);
            return;
        }

        using var techScope = new ChrysosEffectTechniqueScope(shader);
        shader.CurrentTechnique = arcTech;
        shader.Parameters["uTime"]?.SetValue(time);
        shader.Parameters["uProgress"]?.SetValue(domainFrac);
        shader.Parameters["uIntensity"]?.SetValue(lowTimeWeight);
        shader.Parameters["uTintColor"]?.SetValue(AcheronUltOrbTuning.DomainArcCrimson.ToVector3());
        shader.Parameters["uHotColor"]?.SetValue(AcheronUltOrbTuning.DomainArcHot.ToVector3());

        SwitchUiBatch(
            sb,
            ref batchOpen,
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            shader
        );

        Rectangle arcRect = new(
            (int)MathF.Round(center.X - (arcDrawDim * 0.5f)),
            (int)MathF.Round(center.Y - (arcDrawDim * 0.5f)),
            (int)MathF.Round(arcDrawDim),
            (int)MathF.Round(arcDrawDim)
        );
        sb.Draw(pixel, arcRect, Color.White);
    }

    private static void DrawDomainArcFallback(
        SpriteBatch sb,
        ref bool batchOpen,
        Texture2D pixel,
        Vector2 center,
        float arcDrawDim,
        float domainFrac
    )
    {
        SwitchUiBatch(
            sb,
            ref batchOpen,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            null
        );

        float radius = arcDrawDim * AcheronUltOrbTuning.DomainArcFallbackRadiusRatio;
        float dotSize = AcheronUltOrbTuning.DomainArcFallbackDotSize;
        int segments = AcheronUltOrbTuning.DomainArcFallbackSegments;
        for (int i = 0; i < segments; i++)
        {
            float segFrac = i / (float)segments;
            float angle = (segFrac * MathHelper.TwoPi) - MathHelper.PiOver2;
            Vector2 pos = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius);
            Color col =
                segFrac <= domainFrac
                    ? AcheronUltOrbTuning.DomainArcCrimson
                    : AcheronUltOrbTuning.DomainArcTrackDark;
            sb.Draw(
                pixel,
                pos,
                new Rectangle(0, 0, 1, 1),
                col,
                0f,
                new Vector2(0.5f),
                dotSize,
                SpriteEffects.None,
                0f
            );
        }
    }

    private static void DrawCenterEmblem(
        SpriteBatch sb,
        Texture2D? emblem,
        Vector2 center,
        float orbRadius,
        float time
    )
    {
        if (emblem is not { IsDisposed: false })
            return;

        float pulse =
            1f
            + (
                MathF.Max(_domainCoreBlend, _readyBlend * 0.5f)
                * AcheronUltOrbTuning.EmblemPulseAmp
                * MathF.Sin(time * AcheronUltOrbTuning.EmblemPulseSpeed)
            );
        float targetDim = orbRadius * AcheronUltOrbTuning.EmblemDiameterToOrbRadius * pulse;
        float scale = targetDim / MathF.Max(1f, MathF.Max(emblem.Width, emblem.Height));

        var tint = Color.Lerp(
            AcheronUltOrbTuning.EmblemIdleTint,
            AcheronUltOrbTuning.EmblemDomainCrimsonTint,
            _domainCoreBlend
        );
        float alpha = MathHelper.Lerp(
            AcheronUltOrbTuning.EmblemIdleAlpha,
            AcheronUltOrbTuning.EmblemDomainAlpha,
            MathF.Max(_domainCoreBlend, _readyBlend * 0.35f)
        );

        sb.Draw(
            emblem,
            center,
            null,
            tint * alpha,
            0f,
            emblem.Size() * 0.5f,
            scale,
            SpriteEffects.None,
            0f
        );
    }
}
