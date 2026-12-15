using System;
using System.Globalization;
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
        ChrysosLedgerRegistry.Register(
            AcheronLedgerBuilder.BuildDescriptor(static () => _emblemAsset?.Value)
        );
    }

    public override void OnWorldUnload() => AcheronUltOrbRenderer.ResetRuntimeState();

    public override void ClearWorld() => AcheronUltOrbRenderer.ResetRuntimeState();

    internal static string ResolveKey(ModKeybind? keybind, string fallback) =>
        keybind != null ? RT.ResolveKeybind(keybind, fallback) : fallback;

    public override void Unload()
    {
        _emblemAsset = null;
        AcheronUltOrbRenderer.Unload();
        AcheronLedgerBuilder.Unload();
        AcheronCharmsTab.Unload();
    }

    private static ChrysosHudDescriptor BuildHudDescriptor()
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
            UltChargeLabel = "Slashed Dream",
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
            return mp.DomainHoldTimer > 0 ? $"Active ({mp.DomainHoldTimer / 60f:0.0}s)" : "Closing";

        return mp.DomainCooldown > 0 ? $"Cooldown ({mp.DomainCooldown / 60f:0.0}s)" : "Ready";
    }

    internal static string FormatDashStatus(NaughtPlayer mp, bool verbose)
    {
        int maxCharges = WeepBalance.Active.DashMaxCharges;
        if (mp.DashRecastWindow > 0 && mp.DashCharges > 0)
        {
            return verbose
                ? $"{mp.DashCharges}/{maxCharges} charges (recast {mp.DashRecastWindow / 60f:0.0}s · CD {mp.DashCooldown / 60f:0.0}s)"
                : $"Recast {mp.DashRecastWindow / 60f:0.0}s ({mp.DashCharges}/{maxCharges})";
        }

        if (mp.DashCooldown > 0 && mp.DashCharges <= 0)
        {
            return verbose
                ? $"0/{maxCharges} charges ({mp.DashCooldown / 60f:0.0}s cooldown)"
                : $"CD {mp.DashCooldown / 60f:0.0}s";
        }

        return verbose
            ? $"{mp.DashCharges}/{maxCharges} charges Ready"
            : $"Ready ({mp.DashCharges}/{maxCharges})";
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
        return ("Clones", Math.Min(clones, maxClones), maxClones);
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
            CultureInfo.InvariantCulture,
            $"Overflow Dream: {mp.OverflowDream}/{NaughtPlayer.CurrentMaxOverflowDream}"
        );
        sb.Append(
            CultureInfo.InvariantCulture,
            $"\nNihility Domain [{domainKey}]: {FormatDomainStatus(player, mp)}"
        );
        sb.Append(
            CultureInfo.InvariantCulture,
            $"\nFlash Step [RMB]: {FormatDashStatus(mp, verbose: true)}"
        );

        int clones = CountActiveClones(player);
        if (clones > 0)
        {
            int maxClones = mp.HasShadowMarionette
                ? NaughtClone.MaxMarionetteClones
                : WeepBalance.Active.BasekitMaxClones;
            sb.Append(CultureInfo.InvariantCulture, $"\nShadow Clones: {clones}/{maxClones}");
        }

        AppendUltimateTooltip(sb, mp, ultKey);

        if (mp.IsEmancipatorCritActive)
        {
            int critBonus = (int)MathF.Round(WeepBalance.Active.EmancipatorCritBonus);
            sb.Append(
                CultureInfo.InvariantCulture,
                $"\nSevered Will: +{critBonus}% True Melee Crit ({mp.EmancipatorCritBuffTimer / 60f:0.0}s)"
            );
        }

        sb.Append(CultureInfo.InvariantCulture, $"\nInscriptions: {FormatEquippedSummary(mp)}");
        sb.Append('\n');
        sb.Append(
            Language.GetTextValue(
                HudLocalizationPrefix + "DebuffCharge",
                NaughtPlayer.SelfDebuffGlobalCooldownTicks / 60f,
                NaughtPlayer.SelfDebuffCooldownTicks / 60f,
                NaughtPlayer.AlliedDebuffGlobalCooldownTicks / 60f,
                NaughtPlayer.AlliedDebuffCooldownTicks / 60f,
                NaughtPlayer.BalefireBindCooldownTicks / 60f
            )
        );

        return sb.ToString();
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
            sb.Append(
                CultureInfo.InvariantCulture,
                $"\n[c/FF5672:Primed] — Press [{ultKey}] (Full Domain for Void Echo, or bare Partial Domain)."
            );
        }
    }

    internal static bool IsDomainActiveFor(Player player) =>
        player != null && player.active && DomainNet.IsFullActive(player.whoAmI);

    internal static int CountActiveClones(Player player) =>
        player != null && player.active ? NaughtClone.CountForOwner(player.whoAmI) : 0;

    internal static string FormatEquippedSummary(NaughtPlayer mp)
    {
        if (mp?.EquippedCharms == null)
            return "None / None / None";

        string soul = FormatSlotCharm(mp, 0);
        string tide = FormatSlotCharm(mp, 1);
        string ruin = FormatSlotCharm(mp, 2);
        return $"{soul} · {tide} · {ruin}";
    }

    private static string FormatSlotCharm(NaughtPlayer mp, int slot)
    {
        if (slot < 0 || slot >= mp.EquippedCharms.Length)
            return "None";

        string key = mp.EquippedCharms[slot];
        if (string.IsNullOrEmpty(key))
            return "Empty";

        string name = AcheronCharmsCatalog.GetShortTitle(key);
        return NihilityProgression.IsCharmUnlocked(key) ? name : $"{name} (Locked)";
    }
}
