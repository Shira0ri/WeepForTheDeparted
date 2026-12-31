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
    ) =>
        CrimsonKnotDebuffCoordinator.TryGetWitheredRiverVisualState(
            npc,
            static (NPC target, out float f, out float fl) =>
            {
                if (target.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var data))
                {
                    f = data.WitheredRiverVisualFade;
                    fl = data.WitheredRiverApplyFlash;
                    return true;
                }
                f = 0f;
                fl = 0f;
                return false;
            },
            out fade,
            out flash,
            out seed
        );

    public override bool PreDraw(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    )
    {
        CrimsonKnotPresentationBridge.PreDrawBody(npc, spriteBatch, TryGetWitheredRiverVisualState);
        return true;
    }

    public override void PostDraw(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Color drawColor
    ) => CrimsonKnotPresentationBridge.PostDrawBody(npc, spriteBatch, screenPos, drawColor);

    public static void DrawAllKnots(SpriteBatch spriteBatch, Vector2 screenPos)
    {
        NPC? primaryAnchor = ResolvePresentedPrimaryAnchor(out bool presentedUltimate);
        var context = new CrimsonKnotPresentationBridge.DrawContext(
            presentedUltimate,
            primaryAnchor,
            static anchor =>
                anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
                    ? new CrimsonKnotPresentationBridge.IndicatorState(
                        true,
                        knotData.CrimsonKnotStacks,
                        knotData.KnotStackPulseTimer,
                        knotData.KnotPrimaryFlashTimer,
                        knotData.WitheredRiverVisualFade,
                        knotData.WitheredRiverApplyFlash,
                        knotData.WitheredRiverVisualFade > 0.02f || HasWitheredRiverDebuff(anchor),
                        knotData.MarionetteTetherCount,
                        knotData.CrucibleOverlapCount,
                        knotData.CrucibleDisplayedChargeRatio
                    )
                    : default,
            CrimsonKnotTransferBeam.DrawClientBeams
        );
        CrimsonKnotPresentationBridge.DrawAllKnots(spriteBatch, screenPos, in context);
    }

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
        CrimsonKnotPresentationBridge.AdvanceKnotVisualState(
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

    internal static Vector2 ComputeKnotWorldPosition(NPC npc, out bool isBoss) =>
        CrimsonKnotPresentationBridge.ComputeKnotWorldPosition(npc, out isBoss);
}
