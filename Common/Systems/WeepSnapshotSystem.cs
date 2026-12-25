using System.Globalization;
using System.Text;
using ChrysosLib;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.Systems;

public sealed class WeepSnapshotSystem : ModSystem
{
    private const string Section = "weep";

    public override void Load() => ChrysosDebugSnapshot.RegisterProvider(Section, WriteSnapshot);

    public override void Unload() => ChrysosDebugSnapshot.UnregisterProvider(Section);

    private static void WriteSnapshot(Player player, StringBuilder text)
    {
        NaughtPlayer naught = player.GetModPlayer<NaughtPlayer>();
        text.AppendLine(
            CultureInfo.InvariantCulture,
            $"naught active={naught.IsNaughtActive} dream={naught.SlashedDream} overflow={naught.OverflowDream} dash={naught.DashCharges} dashCd={naught.DashCooldown} domainCd={naught.DomainCooldown} domainHold={naught.DomainHoldTimer} ultCd={naught.UltimateRecastCooldown} clones={naught.ActiveCloneCount}"
        );
        text.AppendLine(
            CultureInfo.InvariantCulture,
            $"domain active={NihilityDomainSystem.IsDomainActive} partial={NihilityDomainSystem.IsPartialDomain} intensity={NihilityDomainSystem.DomainIntensity} radius={NihilityDomainSystem.DomainRevealRadius} wave={NihilityDomainSystem.UltWaveRadius} timeFactor={NihilityDomainSystem.TimeStopFactor} frozen={NihilityTimeStopSystem.IsFrozen}"
        );
        foreach (NPC npc in Main.npc)
        {
            if (
                npc.active
                && npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knot)
                && knot.CrimsonKnotStacks > 0
            )
                text.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"knot npc={npc.whoAmI} stacks={knot.CrimsonKnotStacks} tethers={knot.MarionetteTetherCount} overlap={knot.CrucibleOverlapCount} owner={knot.CrucibleOwnerWhoAmI} charge={knot.CrucibleDisplayedChargeRatio} fallback={knot.WitheredRiverFallbackTimer}"
                );
        }
    }
}
