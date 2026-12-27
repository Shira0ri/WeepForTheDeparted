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
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Projectiles;
using RT = ChrysosLib.UI.ChrysosLedgerRichText;

namespace WeepForTheDeparted.Common.UI;

public class AcheronChrysosRegistration : ModSystem
{
    private const string EmblemTexturePath =
        "WeepForTheDeparted/Content/Visuals/CrimsonFlowerBloom";
    private const string HudLocalizationPrefix = "Mods.WeepForTheDeparted.AcheronHud.";

    private static Asset<Texture2D>? _emblemAsset;

    // Must run in SetStaticDefaults so HeirRegistrySystem.PostSetupContent indexes Naught's item type.
    public override void SetStaticDefaults()
    {
        HeirRegistrySystem.Instance?.RegisterCharacter(
            NihilityProgression.AcheronHeirKey,
            ModContent.ItemType<Naught>(),
            isChrysosHeir: false
        );
    }

    public override void PostSetupContent()
    {
        _emblemAsset = Main.dedServ ? null : ModContent.Request<Texture2D>(EmblemTexturePath);
        AcheronUltOrbRenderer.Load(Mod);

        ChrysosHudRegistry.Register(BuildHudDescriptor());
        ChrysosLedgerRegistry.Register(AcheronLedgerBuilder.BuildDescriptor());
    }

    public override void OnWorldLoad() => ResetUiSessionState();

    public override void OnWorldUnload() => ResetUiSessionState();

    public override void ClearWorld() => ResetUiSessionState();

    private static void ResetUiSessionState()
    {
        AcheronUltOrbRenderer.ResetRuntimeState();
        if (Main.dedServ)
            return;
        AcheronCharmsTab.ResetSessionState();
        AcheronLedgerBuilder.ResetSessionState();
    }

    internal static string ResolveKey(ModKeybind? keybind, string fallback) =>
        keybind != null ? RT.ResolveKeybind(keybind, fallback) : fallback;

    internal static string? ResolveOptionalKey(ModKeybind? keybind)
    {
        if (keybind == null)
            return null;
        string resolved = RT.ResolveKeybind(keybind, string.Empty);
        return
            string.IsNullOrEmpty(resolved)
            || string.Equals(resolved, "None", StringComparison.OrdinalIgnoreCase)
            ? null
            : resolved;
    }

    public override void Unload()
    {
        _emblemAsset = null;
        AcheronUltOrbRenderer.Unload();
        AcheronLedgerBuilder.Unload();
        AcheronCharmsTab.Unload();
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
                Language.GetTextValue(HudLocalizationPrefix + "UltChargeLabel"),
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
                AcheronUltOrbRenderer.Draw(sb, player, ctx, _emblemAsset?.Value),
            CustomOrbVisualRadiusScale = AcheronUltOrbTuning.RingDiameterToOrbRadius * 0.5f,
            SuppressDefaultEmblem = true,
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

    internal static string FormatDomainStatus(Player player, NaughtPlayer mp)
    {
        if (IsDomainActiveFor(player))
            return mp.DomainHoldTimer > 0
                ? Language.GetTextValue(
                    HudLocalizationPrefix + "DomainActive",
                    mp.DomainHoldTimer / 60f
                )
                : Language.GetTextValue(HudLocalizationPrefix + "DomainClosing");

        return mp.DomainCooldown > 0
            ? Language.GetTextValue(
                HudLocalizationPrefix + "DomainCooldown",
                mp.DomainCooldown / 60f
            )
            : Language.GetTextValue(HudLocalizationPrefix + "DomainReady");
    }

    internal static string FormatDashStatus(NaughtPlayer mp, bool verbose)
    {
        int maxCharges = WeepBalance.Active.DashMaxCharges;
        if (mp.DashRecastWindow > 0 && mp.DashCharges > 0)
        {
            return verbose
                ? Language.GetTextValue(
                    HudLocalizationPrefix + "DashRecastVerbose",
                    mp.DashCharges,
                    maxCharges,
                    mp.DashRecastWindow / 60f,
                    mp.DashCooldown / 60f
                )
                : Language.GetTextValue(
                    HudLocalizationPrefix + "DashRecastCompact",
                    mp.DashRecastWindow / 60f,
                    mp.DashCharges,
                    maxCharges
                );
        }

        if (mp.DashCooldown > 0 && mp.DashCharges <= 0)
        {
            return verbose
                ? Language.GetTextValue(
                    HudLocalizationPrefix + "DashCooldownVerbose",
                    maxCharges,
                    mp.DashCooldown / 60f
                )
                : Language.GetTextValue(
                    HudLocalizationPrefix + "DashCooldownCompact",
                    mp.DashCooldown / 60f
                );
        }

        return verbose
            ? Language.GetTextValue(
                HudLocalizationPrefix + "DashReadyVerbose",
                mp.DashCharges,
                maxCharges
            )
            : Language.GetTextValue(
                HudLocalizationPrefix + "DashReadyCompact",
                mp.DashCharges,
                maxCharges
            );
    }

    private static ChrysosHudStatus GetHudStatus(Player player)
    {
        if (player == null || !player.active)
            return default;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        bool domainActive = IsDomainActiveFor(player);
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

        int clones = CountActiveClones(player);
        if (clones <= 0)
            return default;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        int maxClones = mp.HasShadowMarionette
            ? NaughtClone.MaxMarionetteClones
            : WeepBalance.Active.BasekitMaxClones;
        return (
            Language.GetTextValue(HudLocalizationPrefix + "SecondaryStackLabel"),
            Math.Min(clones, maxClones),
            maxClones
        );
    }

    private static string GetCustomTooltip(Player player)
    {
        if (player == null || !player.active)
            return string.Empty;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        string domainKey = ResolveKey(ChrysosKeybindSystem.SkillKeybind, "C");
        string ultKey = ResolveKey(ChrysosKeybindSystem.UltKeybind, "V");

        StringBuilder sb = new(256);
        sb.Append(
            HudText("OverflowDreamLine", mp.OverflowDream, NaughtPlayer.CurrentMaxOverflowDream)
        );
        AppendHudLine(sb, "DomainLine", domainKey, FormatDomainStatus(player, mp));
        AppendHudLine(sb, "DashLine", FormatDashStatus(mp, verbose: true));

        int clones = CountActiveClones(player);
        if (clones > 0)
        {
            int maxClones = mp.HasShadowMarionette
                ? NaughtClone.MaxMarionetteClones
                : WeepBalance.Active.BasekitMaxClones;
            AppendHudLine(sb, "ClonesLine", clones, maxClones);
        }

        AppendUltimateTooltip(sb, mp, ultKey);

        if (mp.IsEmancipatorCritActive)
        {
            AppendHudLine(
                sb,
                "SeveredWillLine",
                (int)MathF.Round(WeepBalance.Active.EmancipatorCritBonus),
                mp.EmancipatorCritBuffTimer / 60f
            );
        }

        AppendHudLine(sb, "InscriptionsLine", FormatEquippedSummary(mp));
        AppendHudLine(
            sb,
            "DebuffCharge",
            NaughtPlayer.SelfDebuffGlobalCooldownTicks / 60f,
            NaughtPlayer.SelfDebuffCooldownTicks / 60f,
            NaughtPlayer.AlliedDebuffGlobalCooldownTicks / 60f,
            NaughtPlayer.AlliedDebuffCooldownTicks / 60f,
            NaughtPlayer.BalefireBindCooldownTicks / 60f
        );

        return sb.ToString();
    }

    private static string HudText(string key, params object[] args) =>
        Language.GetTextValue(HudLocalizationPrefix + key, args);

    private static void AppendHudLine(StringBuilder sb, string key, params object[] args)
    {
        sb.Append('\n');
        sb.Append(HudText(key, args));
    }

    private static void AppendUltimateTooltip(StringBuilder sb, NaughtPlayer mp, string ultKey)
    {
        if (mp.UltimateRecastCooldown > 0)
        {
            sb.Append('\n');
            sb.Append(
                Language.GetTextValue(
                    HudLocalizationPrefix + "RecastCountdown",
                    mp.UltimateRecastCooldown / 60f
                )
            );
        }
        else if (mp.SlashedDream >= NaughtPlayer.MaxSlashedDream)
        {
            sb.Append('\n');
            sb.Append(Language.GetTextValue(HudLocalizationPrefix + "PrimedTooltip", ultKey));
        }
    }

    internal static bool IsDomainActiveFor(Player? player) =>
        player != null
        && player.active
        && (uint)player.whoAmI < (uint)Main.maxPlayers
        && DomainNet.IsFullActive(player.whoAmI);

    internal static int CountActiveClones(Player player) =>
        player != null && player.active ? NaughtClone.CountForOwner(player.whoAmI) : 0;

    internal static string FormatEquippedSummary(NaughtPlayer mp)
    {
        if (mp?.EquippedCharms == null)
        {
            string none = Language.GetTextValue(HudLocalizationPrefix + "SlotNone");
            return $"{none} / {none} / {none}";
        }

        string soul = FormatSlotCharm(mp, 0);
        string tide = FormatSlotCharm(mp, 1);
        string ruin = FormatSlotCharm(mp, 2);
        return $"{soul} · {tide} · {ruin}";
    }

    private static string FormatSlotCharm(NaughtPlayer mp, int slot)
    {
        if (slot < 0 || slot >= mp.EquippedCharms.Length)
            return Language.GetTextValue(HudLocalizationPrefix + "SlotNone");

        string key = mp.EquippedCharms[slot];
        if (string.IsNullOrEmpty(key))
            return Language.GetTextValue(HudLocalizationPrefix + "SlotEmpty");

        string name = AcheronCharmsCatalog.GetShortTitle(key);
        return NihilityProgression.IsCharmUnlocked(key)
            ? name
            : Language.GetTextValue(HudLocalizationPrefix + "SlotLocked", name);
    }
}
