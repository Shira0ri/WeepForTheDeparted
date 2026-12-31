using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal sealed class CrimsonKnotPresentationBridge
{
    internal bool Initialized;
    internal ulong LastTick;
    internal int Stacks;
    internal int PrimaryFlashTimer;
    internal int StackPulseTimer;
    internal KnotVisualMode State;

    internal void Reset()
    {
        Initialized = false;
        LastTick = 0;
        Stacks = 0;
        PrimaryFlashTimer = 0;
        StackPulseTimer = 0;
        State = KnotVisualMode.Purple;
    }

    internal void Advance(
        bool presentedUltimate,
        bool isPresentedPrimary,
        int crimsonKnotStacks,
        uint gameUpdateCount
    ) =>
        CrimsonKnotSpriteRenderer.AdvanceVisualFeedback(
            presentedUltimate,
            isPresentedPrimary,
            crimsonKnotStacks,
            gameUpdateCount,
            ref Initialized,
            ref LastTick,
            ref State,
            ref Stacks,
            ref PrimaryFlashTimer,
            ref StackPulseTimer
        );

    internal delegate bool WitherVisualQuery(
        NPC npc,
        out float fade,
        out float flash,
        out float seed
    );

    internal readonly record struct IndicatorState(
        bool Eligible,
        int KnotStacks,
        int StackPulseTimer,
        int PrimaryFlashTimer,
        float WitheredRiverFade,
        float WitheredRiverFlash,
        bool HasWithered,
        int MarionetteTetherCount,
        int CrucibleOverlapCount,
        float CrucibleDisplayedChargeRatio
    );

    internal readonly record struct DrawContext(
        bool PresentedUltimate,
        NPC? PrimaryAnchor,
        Func<NPC, IndicatorState> ReadIndicatorState,
        Action<SpriteBatch, Vector2, bool> DrawTransferBeams
    );

    internal static void ResetStatics() => CrimsonKnotSpriteRenderer.ResetWitherRenderer();

    internal static void PreDrawBody(
        NPC npc,
        SpriteBatch spriteBatch,
        WitherVisualQuery tryGetWitherState
    )
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        CrimsonKnotSpriteRenderer.RestoreLeakedWitherBatch(spriteBatch);
        if (
            npc == null
            || !npc.active
            || npc.IsABestiaryIconDummy
            || !tryGetWitherState(npc, out float witherFade, out float witherFlash, out float seed)
        )
            return;

        CrimsonKnotSpriteRenderer.TryApplyWitherBodyShader(
            npc,
            spriteBatch,
            witherFade,
            witherFlash,
            seed
        );
    }

    internal static void PostDrawBody(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    )
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (!CrimsonKnotSpriteRenderer.ShouldHandleWitherPostDraw(npc))
            return;

        CrimsonKnotSpriteRenderer.EndWitherShaderBatch(spriteBatch);
        if (npc != null && npc.active && !npc.IsABestiaryIconDummy)
            CrimsonKnotSpriteRenderer.DrawWitherBodyEmissive(
                npc,
                spriteBatch,
                screenPos,
                drawColor
            );
    }

    internal static void DrawAllKnots(
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        in DrawContext context
    )
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (Main.gameMenu || Main.dedServ)
            return;

        CrimsonKnotSpriteRenderer.RestoreLeakedWitherBatch(spriteBatch);
        var outerBatch = ChrysosSpriteBatchSnapshot.Capture(spriteBatch);
        bool startedBatch = !outerBatch.BeginCalled;
        if (startedBatch)
            CrimsonKnotSpriteRenderer.BeginDefaultKnotBatch(spriteBatch);

        try
        {
            Rectangle screenRect = CrimsonKnotSpriteRenderer.BuildKnotScreenRect(screenPos);
            int crucibleDebuffType = CrimsonKnotCharmEngine.CrucibleDebuffType;
            for (int i = 0; i < Main.maxNPCs; i++)
                DrawIndicatorsForAnchor(
                    Main.npc[i],
                    spriteBatch,
                    screenPos,
                    screenRect,
                    crucibleDebuffType,
                    in context
                );
            context.DrawTransferBeams(spriteBatch, screenPos, context.PresentedUltimate);
        }
        finally
        {
            if (startedBatch)
                spriteBatch.End();
        }
    }

    private static void DrawIndicatorsForAnchor(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Rectangle screenRect,
        int crucibleDebuffType,
        in DrawContext context
    )
    {
        if (!npc.active)
            return;

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (anchor == null || anchor.whoAmI != npc.whoAmI)
            return;

        IndicatorState state = context.ReadIndicatorState(anchor);
        if (!state.Eligible)
            return;

        bool hasMarionette = state.MarionetteTetherCount > 0;
        bool hasCrucible = state.CrucibleOverlapCount > 0 || anchor.HasBuff(crucibleDebuffType);
        bool hasWithered = state.HasWithered;
        bool hasKnot = state.KnotStacks > 0;
        if (!hasMarionette && !hasCrucible && !hasWithered && !hasKnot)
            return;

        NPC drawTarget = CrimsonKnotTargeting.ResolveIndicatorDrawTarget(
            anchor,
            screenPos,
            screenRect
        );
        bool isBoss = CrimsonKnotTargeting.IsKnotBoss(drawTarget);
        if (!isBoss && !drawTarget.Hitbox.Intersects(screenRect))
            return;

        bool isPrimary =
            context.PrimaryAnchor != null && context.PrimaryAnchor.whoAmI == anchor.whoAmI;
        KnotVisualMode mode = CrimsonKnotSpriteRenderer.ResolveMode(
            context.PresentedUltimate,
            isPrimary
        );
        var snapshot = new CrimsonKnotVisualSnapshot(
            WhoAmI: drawTarget.whoAmI,
            Center: drawTarget.Center,
            Width: drawTarget.width,
            Height: drawTarget.height,
            IsBoss: isBoss,
            KnotStacks: state.KnotStacks,
            KnotMode: mode,
            StackPulseTimer: state.StackPulseTimer,
            PrimaryFlashTimer: state.PrimaryFlashTimer,
            HasWitheredRiver: hasWithered,
            WitheredRiverFade: state.WitheredRiverFade,
            WitheredRiverFlash: state.WitheredRiverFlash,
            MarionetteTetherCount: state.MarionetteTetherCount,
            HasCrucible: hasCrucible,
            CrucibleOverlapCount: state.CrucibleOverlapCount,
            CrucibleDisplayedChargeRatio: state.CrucibleDisplayedChargeRatio
        );
        CrimsonKnotSpriteRenderer.DrawAnchorIndicatorsAndKnot(spriteBatch, screenPos, in snapshot);
    }

    internal static Vector2 ComputeKnotWorldPosition(NPC npc, out bool isBoss)
    {
        ArgumentNullException.ThrowIfNull(npc);
        return CrimsonKnotCharmFx.ComputeAnchorWorldPosition(
            CrimsonKnotTargeting.ResolveKnotAnchor(npc) ?? npc,
            out isBoss
        );
    }

    internal static void SpawnKnotGainParticlesForAnchor(
        NPC anchor,
        int stacks,
        int naughtOwner,
        bool ultPresented,
        Vector2? visualPos = null
    )
    {
        bool isBoss = CrimsonKnotTargeting.IsKnotBoss(anchor);
        Vector2 center = visualPos
            ?? CrimsonKnotCharmFx.ComputeAnchorWorldPosition(anchor, out isBoss);
        if (center != Vector2.Zero)
            CrimsonKnotCharmFx.SpawnKnotGainParticles(
                center,
                isBoss,
                stacks,
                naughtOwner,
                ultPresented
            );
    }

    internal static void SpawnKnotGainParticlesOnReplica(NPC npc, int stacks, bool ultPresented) =>
        CrimsonKnotCharmFx.SpawnKnotGainParticles(
            CrimsonKnotCharmFx.ComputeAnchorWorldPosition(npc, out bool isBoss),
            isBoss,
            stacks,
            -1,
            ultPresented
        );

    internal static void SpawnAmbientDebuffDust(
        NPC npc,
        bool hasWitheredRiver,
        bool hasAbyssGrip,
        int crimsonKnotStacks,
        bool isUltPresented
    ) =>
        CrimsonKnotCharmFx.SpawnAmbientDebuffDust(
            npc,
            hasWitheredRiver,
            hasAbyssGrip,
            crimsonKnotStacks,
            isUltPresented
        );

    internal static void SpawnCrucibleDetonationFx(
        Vector2 fxPos,
        int finalBurst,
        int maxCap,
        ref bool playedAudio
    ) => CrimsonKnotCharmFx.SpawnCrucibleDetonationFx(fxPos, finalBurst, maxCap, ref playedAudio);

    internal static void PresentMarionetteSharedHitSparksClient(Vector2 position) =>
        CrimsonKnotCharmFx.PresentMarionetteSharedHitSparksClient(position);

    internal static void TriggerMilestoneFeedbackClient(
        Player player,
        NPC? bossAnchor,
        int dreamGain
    ) => CrimsonKnotCharmFx.TriggerMilestoneFeedbackClient(player, bossAnchor, dreamGain);
}
