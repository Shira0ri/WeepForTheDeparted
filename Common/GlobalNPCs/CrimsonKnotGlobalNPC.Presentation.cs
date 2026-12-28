using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    internal bool KnotVisualInitialized;
    internal ulong KnotVisualLastTick;
    internal int KnotVisualStacks;
    internal int KnotPrimaryFlashTimer;
    internal int KnotStackPulseTimer;
    internal KnotVisualMode KnotVisualState;

    internal void ResetKnotVisualState()
    {
        KnotVisualInitialized = false;
        KnotVisualLastTick = 0;
        KnotVisualStacks = 0;
        KnotPrimaryFlashTimer = 0;
        KnotStackPulseTimer = 0;
        KnotVisualState = KnotVisualMode.Purple;
    }

    public static bool TryGetWitheredRiverVisualState(
        NPC npc,
        out float fade,
        out float flash,
        out float seed
    )
    {
        fade = 0f;
        flash = 0f;
        seed = 0f;
        if (npc == null || !npc.active)
            return false;

        if (
            npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var selfData)
            && selfData.WitheredRiverVisualFade > 0.02f
        )
        {
            fade = selfData.WitheredRiverVisualFade;
            flash = selfData.WitheredRiverApplyFlash;
            seed = (npc.whoAmI * 0.618f) % 1f;
            return true;
        }

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (
            anchor != null
            && anchor.active
            && anchor.whoAmI != npc.whoAmI
            && anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
            && anchorData.WitheredRiverVisualFade > 0.02f
        )
        {
            fade = anchorData.WitheredRiverVisualFade;
            flash = anchorData.WitheredRiverApplyFlash;
            seed = (anchor.whoAmI * 0.618f) % 1f;
            return true;
        }

        return false;
    }

    public override bool PreDraw(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    )
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        CrimsonKnotSpriteRenderer.RestoreLeakedWitherBatch(spriteBatch);
        if (
            npc == null
            || !npc.active
            || npc.IsABestiaryIconDummy
            || !TryGetWitheredRiverVisualState(
                npc,
                out float witherFade,
                out float witherFlash,
                out float witherSeed
            )
        )
            return true;

        CrimsonKnotSpriteRenderer.TryApplyWitherBodyShader(
            npc,
            spriteBatch,
            witherFade,
            witherFlash,
            witherSeed
        );
        return true;
    }

    public override void PostDraw(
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

    public static void DrawAllKnots(SpriteBatch spriteBatch, Vector2 screenPos)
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
            NPC? primaryAnchor = ResolvePresentedPrimaryAnchor(out bool presentedUltimate);
            for (int i = 0; i < Main.maxNPCs; i++)
                DrawIndicatorsForAnchor(
                    Main.npc[i],
                    spriteBatch,
                    screenPos,
                    screenRect,
                    crucibleDebuffType,
                    presentedUltimate,
                    primaryAnchor
                );
            CrimsonKnotTransferBeam.DrawClientBeams(spriteBatch, screenPos, presentedUltimate);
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
        bool presentedUltimate,
        NPC? primaryAnchor
    )
    {
        if (!npc.active)
            return;

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (
            anchor == null
            || anchor.whoAmI != npc.whoAmI
            || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
        )
            return;

        bool hasMarionette = knotData.MarionetteTetherCount > 0;
        bool hasCrucible = knotData.CrucibleOverlapCount > 0 || anchor.HasBuff(crucibleDebuffType);
        bool hasWithered =
            knotData.WitheredRiverVisualFade > 0.02f || HasWitheredRiverDebuff(anchor);
        bool hasKnot = knotData.CrimsonKnotStacks > 0;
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

        bool isPrimary = primaryAnchor != null && primaryAnchor.whoAmI == anchor.whoAmI;
        CrimsonKnotVisualSnapshot snapshot = BuildVisualSnapshot(
            drawTarget,
            knotData,
            isBoss,
            CrimsonKnotSpriteRenderer.ResolveMode(presentedUltimate, isPrimary),
            hasWithered,
            hasCrucible
        );
        CrimsonKnotSpriteRenderer.DrawAnchorIndicatorsAndKnot(spriteBatch, screenPos, in snapshot);
    }

    private static CrimsonKnotVisualSnapshot BuildVisualSnapshot(
        NPC drawTarget,
        CrimsonKnotGlobalNpc knotData,
        bool isBoss,
        KnotVisualMode mode,
        bool hasWithered,
        bool hasCrucible
    ) =>
        new(
            WhoAmI: drawTarget.whoAmI,
            Center: drawTarget.Center,
            Width: drawTarget.width,
            Height: drawTarget.height,
            IsBoss: isBoss,
            KnotStacks: knotData.CrimsonKnotStacks,
            KnotMode: mode,
            StackPulseTimer: knotData.KnotStackPulseTimer,
            PrimaryFlashTimer: knotData.KnotPrimaryFlashTimer,
            HasWitheredRiver: hasWithered,
            WitheredRiverFade: knotData.WitheredRiverVisualFade,
            WitheredRiverFlash: knotData.WitheredRiverApplyFlash,
            MarionetteTetherCount: knotData.MarionetteTetherCount,
            HasCrucible: hasCrucible,
            CrucibleOverlapCount: knotData.CrucibleOverlapCount,
            CrucibleDisplayedChargeRatio: knotData.CrucibleDisplayedChargeRatio
        );

    internal static bool IsUltPresented() => ResolvePresentedPrimaryAnchor(out bool u) != null || u;

    private static NPC? ResolvePresentedPrimaryAnchor(out bool presentedUltimate)
    {
        presentedUltimate = false;
        if (Main.dedServ || Main.LocalPlayer is not { active: true })
            return null;

        int casterSlot = DomainNet.SelectedCaster;
        if ((uint)casterSlot >= Main.maxPlayers)
            casterSlot = Main.myPlayer;
        if ((uint)casterSlot >= Main.maxPlayers)
            return null;

        Player caster = Main.player[casterSlot];
        if (caster is not { active: true, dead: false } || !DomainNet.CanPresent(caster))
            return null;

        NaughtPlayer naught = caster.GetModPlayer<NaughtPlayer>();
        if (
            !naught.IsUltVisualActive || !naught.TryGetActiveUltimatePrimaryTarget(out NPC? primary)
        )
            return null;

        presentedUltimate = true;
        return primary == null ? null : CrimsonKnotTargeting.ResolveKnotAnchor(primary);
    }

    public static void DrawKnotDirect(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (Main.dedServ || npc == null || !npc.active)
            return;

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (anchor == null || !anchor.active)
            return;

        CrimsonKnotGlobalNpc knotData = anchor.GetGlobalNPC<CrimsonKnotGlobalNpc>();
        if (knotData.CrimsonKnotStacks <= 0)
            return;

        NPC? primaryAnchor = ResolvePresentedPrimaryAnchor(out bool presentedUltimate);
        bool isPrimary = primaryAnchor != null && primaryAnchor.whoAmI == anchor.whoAmI;
        CrimsonKnotVisualSnapshot snapshot = BuildVisualSnapshot(
            npc,
            knotData,
            CrimsonKnotTargeting.IsKnotBoss(npc),
            CrimsonKnotSpriteRenderer.ResolveMode(presentedUltimate, isPrimary),
            hasWithered: false,
            hasCrucible: false
        );
        CrimsonKnotSpriteRenderer.DrawKnot(spriteBatch, screenPos, in snapshot);
    }

    private void UpdateKnotVisualState(NPC npc)
    {
        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (anchor == null || anchor.whoAmI != npc.whoAmI)
            return;

        if (CrimsonKnotStacks <= 0)
        {
            ResetKnotVisualState();
            return;
        }

        NPC? primaryAnchor = ResolvePresentedPrimaryAnchor(out bool presentedUltimate);
        bool isPresentedPrimary = primaryAnchor != null && primaryAnchor.whoAmI == anchor.whoAmI;
        CrimsonKnotSpriteRenderer.AdvanceVisualFeedback(
            presentedUltimate,
            isPresentedPrimary,
            CrimsonKnotStacks,
            Main.GameUpdateCount,
            ref KnotVisualInitialized,
            ref KnotVisualLastTick,
            ref KnotVisualState,
            ref KnotVisualStacks,
            ref KnotPrimaryFlashTimer,
            ref KnotStackPulseTimer
        );
    }

    internal static Vector2 ComputeAnchorWorldPosition(NPC anchor, out bool isBoss)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        if (Main.dedServ || Main.screenWidth <= 0 || Main.screenHeight <= 0)
        {
            isBoss = CrimsonKnotTargeting.IsKnotBoss(anchor);
            return CrimsonKnotSpriteRenderer.ComputeUnclampedWorldPosition(
                anchor.Center,
                anchor.height
            );
        }

        Vector2 screenPos = Main.screenPosition;
        NPC drawTarget = CrimsonKnotTargeting.ResolveIndicatorDrawTarget(
            anchor,
            screenPos,
            CrimsonKnotSpriteRenderer.BuildKnotScreenRect(screenPos)
        );
        isBoss = CrimsonKnotTargeting.IsKnotBoss(drawTarget);
        return CrimsonKnotSpriteRenderer.ComputeKnotDrawPosition(
                drawTarget.Center,
                drawTarget.height,
                isBoss,
                screenPos
            ) + screenPos;
    }

    internal static Vector2 ComputeKnotWorldPosition(NPC npc, out bool isBoss)
    {
        ArgumentNullException.ThrowIfNull(npc);
        return ComputeAnchorWorldPosition(
            CrimsonKnotTargeting.ResolveKnotAnchor(npc) ?? npc,
            out isBoss
        );
    }
}
