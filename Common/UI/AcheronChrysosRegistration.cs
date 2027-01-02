using System;
using System.Text;
using ChrysosLib;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.UI;

public class AcheronChrysosRegistration : ModSystem
{
    private const string EmblemTexturePath =
        "WeepForTheDeparted/Content/Visuals/CrimsonFlowerBloom";
    private const string UltDeferralPredicateKey = "WeepForTheDeparted.AcheronUltimate";

    private static Asset<Texture2D>? _emblemAsset;

    // Must run in SetStaticDefaults so ChrysosHeirs indexes Naught's item type during PostSetupContent.
    public override void SetStaticDefaults()
    {
        ChrysosHeirs.RegisterCharacter(
            NihilityProgression.AcheronHeirKey,
            ModContent.ItemType<Naught>(),
            isChrysosHeir: false
        );
    }

    public override void PostSetupContent()
    {
        _emblemAsset = Main.dedServ ? null : ModContent.Request<Texture2D>(EmblemTexturePath);
        AcheronUltOrbRenderer.Load(Mod);
        AcheronStatusRegistration.RegisterAll();

        if (!Main.dedServ)
        {
            ChrysosHud.Register(BuildHudDescriptor());
            ChrysosLedger.Register(AcheronLedgerBuilder.BuildDescriptor());
            ChrysosNotifications.RegisterDeferralPredicate(
                UltDeferralPredicateKey,
                IsLocalPlayerInAcheronUltimateOrSuspended
            );
            WeepModPanelStyle.Load(Mod);
            ChrysosModPanel.Register(WeepModPanelStyle.BuildDescriptor());
        }
    }

    public override void OnWorldLoad() => ResetUiSessionState();

    public override void OnWorldUnload() => ResetUiSessionState();

    public override void ClearWorld() => ResetUiSessionState();

    private static void ResetUiSessionState()
    {
        AcheronUltOrbRenderer.ResetRuntimeState();
        AcheronPyramidHudRenderer.ResetRuntimeState();
        if (Main.dedServ)
            return;
        AcheronCharmsTab.ResetSessionState();
        AcheronLedgerBuilder.ResetSessionState();
    }

    public override void Unload()
    {
        ChrysosNotifications.UnregisterDeferralPredicate(UltDeferralPredicateKey);
        _emblemAsset = null;
        AcheronStatusRegistration.Unload();
        AcheronUltOrbRenderer.Unload();
        AcheronLedgerBuilder.Unload();
        AcheronCharmsTab.Unload();
        WeepModPanelStyle.Unload();
    }

    internal static ChrysosHudDescriptor BuildHudDescriptor()
    {
        return new ChrysosHudDescriptor
        {
            HeirKey = NihilityProgression.AcheronHeirKey,
            MaxEnergy = NaughtPlayer.MaxSlashedDream,
            GetEmblemTexture = static () => _emblemAsset?.Value,
            EmblemReadyFlare = true,
            LiquidDeep = new Color(56, 8, 28),
            LiquidBright = NihilityLedgerTheme.AcheronScarlet,
            LiquidHot = new Color(255, 204, 224),
            SlagColor = new Color(16, 10, 20),
            FlecksColor = NihilityLedgerTheme.VioletGlow,
            RimColor = NihilityLedgerTheme.LacquerGold,
            ReadyGoldColor = new Color(255, 86, 114),
            FluidProfile = ChrysosFluidProfile.Default,
            GetUltChargeLabel = static () =>
                Language.GetTextValue(AcheronHudQueries.HudLocalizationPrefix + "UltChargeLabel"),
            GetCustomUltCharge = static player =>
            {
                if (player == null || !player.active)
                    return (0, NaughtPlayer.MaxSlashedDream);
                return (
                    player.GetModPlayer<NaughtPlayer>().SlashedDream,
                    NaughtPlayer.MaxSlashedDream
                );
            },
            GetSkillCooldown = GetDomainCooldown,
            GetSecondaryCooldown = GetDashSecondaryCooldown,
            GetStatus = GetHudStatus,
            GetSecondaryStacks = GetSecondaryStacks,
            GetCustomTooltip = GetCustomTooltip,
            DrawCustomOrb = static (sb, player, ctx) =>
            {
                AcheronUltOrbRenderer.Draw(sb, player, ctx, _emblemAsset?.Value);
                AcheronPyramidHudRenderer.Draw(
                    sb,
                    player,
                    ctx.Center,
                    ctx.OrbRadius,
                    Main.GlobalTimeWrappedHourly
                );
            },
            CustomOrbVisualRadiusScale = AcheronUltOrbTuning.RingDiameterToOrbRadius * 0.5f,
            SuppressDefaultEmblem = true,
            SuppressDefaultPipTooltips = true,
        };
    }

    private static ChrysosPipCooldown GetDomainCooldown(Player player)
    {
        if (player == null || !player.active)
            return new ChrysosPipCooldown(0, WeepBalance.Active.DomainCooldownTicks);

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        return new ChrysosPipCooldown(mp.DomainCooldown, WeepBalance.Active.DomainCooldownTicks);
    }

    private static ChrysosPipCooldown GetDashSecondaryCooldown(Player player)
    {
        NaughtBalanceProfile p = WeepBalance.Active;
        if (player == null || !player.active)
            return new ChrysosPipCooldown(
                0,
                p.DashCooldownTicks,
                "RMB",
                p.DashMaxCharges,
                p.DashMaxCharges
            );

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        int maxCd = mp.GetEffectiveDashCooldownTicks();
        if (mp.DashRecastWindow > 0 && mp.DashCharges > 0)
            return new ChrysosPipCooldown(
                mp.DashRecastWindow,
                p.DashRecastWindowTicks,
                "RMB",
                mp.DashCharges,
                p.DashMaxCharges,
                IsRecastWindow: true
            );

        if (mp.DashCooldown > 0 && mp.DashCharges <= 0)
            return new ChrysosPipCooldown(mp.DashCooldown, maxCd, "RMB", 0, p.DashMaxCharges);

        return new ChrysosPipCooldown(0, maxCd, "RMB", mp.DashCharges, p.DashMaxCharges);
    }

    private static ChrysosHudStatus GetHudStatus(Player player)
    {
        if (player == null || !player.active)
            return default;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        bool domainActive = AcheronHudQueries.IsDomainActiveFor(player);
        int totalHold = WeepBalance.Active.DomainHoldDurationTicks;
        int remHold = domainActive ? Math.Clamp(mp.DomainHoldTimer, 0, totalHold) : 0;
        return new ChrysosHudStatus(
            RemainingTicks: remHold,
            TotalTicks: domainActive ? totalHold : 0,
            IsSummoned: domainActive,
            Stacks: mp.OverflowDream,
            MaxStacks: NaughtPlayer.CurrentMaxOverflowDream
        );
    }

    private static (string label, int stacks, int maxStacks) GetSecondaryStacks(Player player)
    {
        if (player == null || !player.active)
            return default;

        int clones = AcheronHudQueries.CountActiveClones(player);
        if (clones <= 0)
            return default;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        int maxClones = mp.HasShadowMarionette
            ? NaughtClone.MaxMarionetteClones
            : WeepBalance.Active.BasekitMaxClones;
        return (
            Language.GetTextValue(AcheronHudQueries.HudLocalizationPrefix + "SecondaryStackLabel"),
            Math.Min(clones, maxClones),
            maxClones
        );
    }

    private static string GetCustomTooltip(Player player)
    {
        if (player == null || !player.active)
            return string.Empty;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        string domainKey = WeepTextFormatting.ResolveKey(ChrysosKeybinds.SkillKeybind, "C");

        StringBuilder sb = new(160);
        if (mp.RedOniKnotPrimed)
        {
            sb.Append(AcheronHudQueries.FormatRedOniPrimedLine());
            sb.Append('\n');
        }

        if (mp.OverflowDream > 0)
        {
            sb.Append(
                HudText("OverflowDreamLine", mp.OverflowDream, NaughtPlayer.CurrentMaxOverflowDream)
            );
            sb.Append('\n');
        }

        sb.Append(
            HudText("DomainLine", domainKey, AcheronHudQueries.FormatDomainStatus(player, mp))
        );
        sb.Append('\n');
        sb.Append(HudText("DashLine", AcheronHudQueries.FormatDashStatus(mp)));
        return sb.ToString();
    }

    private static bool IsLocalPlayerInAcheronUltimateOrSuspended()
    {
        Player? player = Main.LocalPlayer;
        if (player is null || !player.active)
            return false;

        return ChrysosSuspendedStateHelper.IsPlayerSuspended(player)
            || player.GetModPlayer<NaughtPlayer>().IsInUltimate;
    }

    private static string HudText(string key, params object[] args) =>
        Language.GetTextValue(AcheronHudQueries.HudLocalizationPrefix + key, args);
}
