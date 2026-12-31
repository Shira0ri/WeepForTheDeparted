using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronStatusRegistration
{
    internal const string LocalizationPrefix = AcheronStatusSummaries.LocalizationPrefix;

    internal const string AbyssGripId = "WeepForTheDeparted/AbyssGrip";
    internal const string WitheredRiverId = "WeepForTheDeparted/WitheredRiver";
    internal const string NihilityDomainId = "WeepForTheDeparted/NihilityDomain";
    internal const string MirageFizzleId = "WeepForTheDeparted/MirageFizzle";
    internal const string ShadowCrucibleId = "WeepForTheDeparted/ShadowCrucible";
    internal const string CrimsonKnotId = "WeepForTheDeparted/CrimsonKnot";
    internal const string MarionetteBindId = "WeepForTheDeparted/MarionetteBind";
    internal const string CrucibleBrandId = "WeepForTheDeparted/CrucibleBrand";
    internal const string NihilityTimeStopId = "WeepForTheDeparted/NihilityTimeStop";

    internal const int DefaultWitheredRiverDurationTicks =
        WeepBalance.WitheredRiverDebuffDurationTicks;
    internal const int DefaultCrucibleDurationTicks = NaughtClone.DefaultLifetime + 15;

    private const string CrimsonKnotIconPath =
        "WeepForTheDeparted/Content/Visuals/CrimsonFlowerBloom";
    private const string MarionetteBindIconPath =
        "WeepForTheDeparted/Content/Visuals/DriftingPetal";
    private const string CrucibleBrandIconPath =
        "WeepForTheDeparted/Content/Visuals/BloodLotusBloom";
    private const string NihilityTimeStopIconPath =
        "WeepForTheDeparted/Content/Visuals/DimensionalExplosion";

    internal static readonly string[] AllIds =
    [
        AbyssGripId,
        WitheredRiverId,
        NihilityDomainId,
        MirageFizzleId,
        ShadowCrucibleId,
        CrimsonKnotId,
        MarionetteBindId,
        CrucibleBrandId,
        NihilityTimeStopId,
    ];

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct StatusBuffTypes(
        int AbyssGrip,
        int WitheredRiver,
        int NihilityDomain,
        int MirageFizzle,
        int ShadowCrucible
    );

    private static Asset<Texture2D>? _crimsonKnotIcon;
    private static Asset<Texture2D>? _marionetteBindIcon;
    private static Asset<Texture2D>? _crucibleBrandIcon;
    private static Asset<Texture2D>? _nihilityTimeStopIcon;
    private static int _witheredRiverBuffType;
    private static int _crucibleBuffType;
    private static bool _modContentLoaded;

    // Must run on BOTH client and dedicated server so MP status sync includes all descriptors.
    public static void RegisterAll()
    {
        var buffTypes = new StatusBuffTypes(
            AbyssGrip: ModContent.BuffType<AbyssGripDebuff>(),
            WitheredRiver: ModContent.BuffType<WitheredRiverDebuff>(),
            NihilityDomain: ModContent.BuffType<NihilityDomainDebuff>(),
            MirageFizzle: ModContent.BuffType<MirageFizzleDebuff>(),
            ShadowCrucible: ModContent.BuffType<ShadowCrucibleDebuff>()
        );
        RegisterWithBuffTypes(buffTypes, loadIcons: !Main.dedServ, modContentLoaded: true);
    }

    internal static void RegisterAllForTest(in StatusBuffTypes buffTypes) =>
        RegisterWithBuffTypes(buffTypes, loadIcons: false, modContentLoaded: false);

    private static void RegisterWithBuffTypes(
        in StatusBuffTypes buffTypes,
        bool loadIcons,
        bool modContentLoaded
    )
    {
        Unload();
        _witheredRiverBuffType = buffTypes.WitheredRiver;
        _crucibleBuffType = buffTypes.ShadowCrucible;
        _modContentLoaded = modContentLoaded;
        AcheronStatusSummaries.SetModContentLoaded(modContentLoaded);
        if (loadIcons && !Main.dedServ)
        {
            _crimsonKnotIcon = ModContent.Request<Texture2D>(CrimsonKnotIconPath);
            _marionetteBindIcon = ModContent.Request<Texture2D>(MarionetteBindIconPath);
            _crucibleBrandIcon = ModContent.Request<Texture2D>(CrucibleBrandIconPath);
            _nihilityTimeStopIcon = ModContent.Request<Texture2D>(NihilityTimeStopIconPath);
        }

        IReadOnlyList<ChrysosEnemyStatusDescriptor> descriptors = BuildDescriptors(buffTypes);
        for (int i = 0; i < descriptors.Count; i++)
            ChrysosStatusRegistry.Register(descriptors[i]);
    }

    internal static IReadOnlyList<ChrysosEnemyStatusDescriptor> BuildDescriptors(
        in StatusBuffTypes buffTypes
    ) =>
        [
            BuildDebuffDescriptor(
                NihilityDomainId,
                buffTypes.NihilityDomain,
                priority: 190,
                "NihilityDomain",
                "Crimson Nihility",
                AcheronStatusSummaries.GetNihilityDomainSummary
            ),
            BuildDebuffDescriptor(
                AbyssGripId,
                buffTypes.AbyssGrip,
                priority: 180,
                "AbyssGrip",
                "The Abyss",
                AcheronStatusSummaries.GetAbyssGripSummary
            ),
            BuildDebuffDescriptor(
                WitheredRiverId,
                buffTypes.WitheredRiver,
                priority: 170,
                "WitheredRiver",
                "Withered River",
                AcheronStatusSummaries.GetWitheredRiverSummary,
                ReadWitheredRiver
            ),
            BuildDebuffDescriptor(
                MirageFizzleId,
                buffTypes.MirageFizzle,
                priority: 160,
                "MirageFizzle",
                "Mirage Fizzle",
                AcheronStatusSummaries.GetMirageFizzleSummary
            ),
            BuildDebuffDescriptor(
                ShadowCrucibleId,
                buffTypes.ShadowCrucible,
                priority: 150,
                "ShadowCrucible",
                "Shadow Crucible",
                AcheronStatusSummaries.GetShadowCrucibleSummary
            ),
            BuildCustomMarkDescriptor(
                CrimsonKnotId,
                priority: 220,
                unremovable: true,
                "CrimsonKnot",
                "Crimson Knot",
                AcheronStatusSummaries.GetCrimsonKnotSummary,
                static () => ResolveIcon(_crimsonKnotIcon),
                ReadCrimsonKnot
            ),
            BuildCustomMarkDescriptor(
                NihilityTimeStopId,
                priority: 210,
                unremovable: false,
                "NihilityTimeStop",
                "Suspended State",
                AcheronStatusSummaries.GetNihilityTimeStopSummary,
                static () => ResolveIcon(_nihilityTimeStopIcon),
                ReadNihilityTimeStop
            ),
            BuildCustomMarkDescriptor(
                MarionetteBindId,
                priority: 140,
                unremovable: false,
                "MarionetteBind",
                "Marionette Bind",
                AcheronStatusSummaries.GetMarionetteBindSummary,
                static () => ResolveIcon(_marionetteBindIcon),
                ReadMarionetteBind
            ),
            BuildCustomMarkDescriptor(
                CrucibleBrandId,
                priority: 135,
                unremovable: false,
                "CrucibleBrand",
                "Crucible Brand",
                AcheronStatusSummaries.GetCrucibleBrandSummary,
                static () => ResolveIcon(_crucibleBrandIcon),
                ReadCrucibleBrand
            ),
        ];

    public static void Unload()
    {
        for (int i = 0; i < AllIds.Length; i++)
            ChrysosStatusRegistry.Unregister(AllIds[i]);

        _crimsonKnotIcon = null;
        _marionetteBindIcon = null;
        _crucibleBrandIcon = null;
        _nihilityTimeStopIcon = null;
        _witheredRiverBuffType = 0;
        _crucibleBuffType = 0;
        _modContentLoaded = false;
        AcheronStatusSummaries.SetModContentLoaded(false);
    }

    private static ChrysosEnemyStatusDescriptor BuildDebuffDescriptor(
        string id,
        int buffType,
        int priority,
        string locKey,
        string fallbackName,
        Func<NPC?, ChrysosCustomStatusReading, string> summary,
        Func<NPC, ChrysosCustomStatusReading>? readCustomState = null
    ) =>
        new()
        {
            Id = id,
            HeirKey = NihilityProgression.AcheronHeirKey,
            BuffType = buffType,
            Group = ChrysosStatusGroup.Debuff,
            CalamityCategory = ChrysosCalamityCategory.None,
            RegisterCalamityDotScaling = false,
            Unremovable = false,
            DisplayPriority = priority,
            GetDisplayName = () =>
                AcheronStatusSummaries.StatusText(locKey + ".Name", fallbackName),
            GetEffectSummary = summary,
            ReadCustomState = readCustomState,
        };

    private static ChrysosEnemyStatusDescriptor BuildCustomMarkDescriptor(
        string id,
        int priority,
        bool unremovable,
        string locKey,
        string fallbackName,
        Func<NPC?, ChrysosCustomStatusReading, string> summary,
        Func<Texture2D?> icon,
        Func<NPC, ChrysosCustomStatusReading> reader
    ) =>
        new()
        {
            Id = id,
            HeirKey = NihilityProgression.AcheronHeirKey,
            BuffType = 0,
            Group = ChrysosStatusGroup.OtherEffect,
            CalamityCategory = ChrysosCalamityCategory.None,
            RegisterCalamityDotScaling = false,
            Unremovable = unremovable,
            DisplayPriority = priority,
            GetDisplayName = () =>
                AcheronStatusSummaries.StatusText(locKey + ".Name", fallbackName),
            GetEffectSummary = summary,
            GetIconTexture = icon,
            ReadCustomState = reader,
        };

    internal static ChrysosCustomStatusReading BuildWitheredRiverReading(
        int buffRemainingTicks,
        int fallbackTimerTicks
    )
    {
        int remaining = Math.Max(Math.Max(0, buffRemainingTicks), Math.Max(0, fallbackTimerTicks));
        int maxTicks = remaining > 0 ? Math.Max(DefaultWitheredRiverDurationTicks, remaining) : 0;
        return new ChrysosCustomStatusReading(
            Active: remaining > 0,
            RemainingTicks: remaining,
            MaxTicks: maxTicks,
            Stacks: remaining > 0 ? 1 : 0,
            MaxStacks: 1
        );
    }

    internal static ChrysosCustomStatusReading BuildCrucibleBrandReading(
        int overlapCount,
        int remainingTicks,
        bool activeOverride
    )
    {
        int overlap = Math.Clamp(overlapCount, 0, WeepBalance.MaxCrucibleClones);
        int safeRemaining = Math.Max(0, remainingTicks);
        int maxTicks =
            safeRemaining > 0 ? Math.Max(DefaultCrucibleDurationTicks, safeRemaining) : 0;
        bool active = activeOverride || overlap > 0 || safeRemaining > 0;
        return new ChrysosCustomStatusReading(
            Active: active,
            RemainingTicks: safeRemaining,
            MaxTicks: maxTicks,
            Stacks: overlap,
            MaxStacks: WeepBalance.MaxCrucibleClones
        );
    }

    internal static bool IsCrucibleBrandServerActive(
        bool isAuthority,
        float chargeRatio,
        float accumulatedDot,
        bool exposedThisCycle
    ) => chargeRatio > 0f || (isAuthority && (accumulatedDot > 0f || exposedThisCycle));

    private static ChrysosCustomStatusReading ReadWitheredRiver(NPC? npc)
    {
        if (npc is not { active: true })
            return default;

        int buffRemaining = ReadMaxSegmentBuffRemaining(npc, _witheredRiverBuffType);
        int fallbackRemaining = 0;
        if (_modContentLoaded)
        {
            if (npc.type > NPCID.None && npc.TryGetGlobalNPC(out CrimsonKnotGlobalNpc selfData))
                fallbackRemaining = Math.Max(
                    fallbackRemaining,
                    selfData.WitheredRiverFallbackTimer
                );

            if (
                AcheronStatusSummaries.SafeTryGetKnotData(npc, out CrimsonKnotGlobalNpc? anchorData)
                && anchorData != null
            )
                fallbackRemaining = Math.Max(
                    fallbackRemaining,
                    anchorData.WitheredRiverFallbackTimer
                );
        }

        return BuildWitheredRiverReading(buffRemaining, fallbackRemaining);
    }

    private static ChrysosCustomStatusReading ReadCrimsonKnot(NPC? npc)
    {
        if (
            !AcheronStatusSummaries.SafeTryGetKnotData(npc, out CrimsonKnotGlobalNpc? knotData)
            || knotData == null
        )
            return default;

        int stacks = Math.Clamp(knotData.CrimsonKnotStacks, 0, CrimsonKnotGlobalNpc.MaxKnotStacks);
        return new ChrysosCustomStatusReading(
            Active: stacks > 0,
            RemainingTicks: 0,
            MaxTicks: 0,
            Stacks: stacks,
            MaxStacks: CrimsonKnotGlobalNpc.MaxKnotStacks
        );
    }

    private static ChrysosCustomStatusReading ReadMarionetteBind(NPC? npc)
    {
        if (
            !AcheronStatusSummaries.SafeTryGetKnotData(npc, out CrimsonKnotGlobalNpc? knotData)
            || knotData == null
        )
            return default;

        int tethers = Math.Clamp(
            knotData.Marionette.TetherCount,
            0,
            WeepBalance.MaxMarionetteClones
        );
        return new ChrysosCustomStatusReading(
            Active: tethers > 0,
            RemainingTicks: 0,
            MaxTicks: 0,
            Stacks: tethers,
            MaxStacks: WeepBalance.MaxMarionetteClones
        );
    }

    private static ChrysosCustomStatusReading ReadCrucibleBrand(NPC? npc)
    {
        if (
            !AcheronStatusSummaries.SafeTryGetKnotData(npc, out CrimsonKnotGlobalNpc? knotData)
            || knotData == null
        )
            return default;

        int remainingTicks = ReadMaxSegmentBuffRemaining(npc, _crucibleBuffType);
        bool isAuthority = Main.netMode != NetmodeID.MultiplayerClient;
        bool activeOverride = IsCrucibleBrandServerActive(
            isAuthority,
            knotData.Crucible.DisplayedChargeRatio,
            knotData.Crucible.AccumulatedDot,
            knotData.Crucible.ExposedThisCycle
        );
        return BuildCrucibleBrandReading(
            knotData.Crucible.OverlapCount,
            remainingTicks,
            activeOverride
        );
    }

    private static ChrysosCustomStatusReading ReadNihilityTimeStop(NPC? npc)
    {
        if (npc is not { active: true })
            return default;

        bool suspended =
            _modContentLoaded
            && npc.type > NPCID.None
            && npc.TryGetGlobalNPC(out NihilityTimeStopNpc stasis)
            && stasis.IsSuspended;
        bool active =
            suspended || (Main.netMode == NetmodeID.SinglePlayer && NihilityTimeStopState.IsFrozen);
        return new ChrysosCustomStatusReading(
            Active: active,
            RemainingTicks: 0,
            MaxTicks: 0,
            Stacks: active ? 1 : 0,
            MaxStacks: 1
        );
    }

    private static Texture2D? ResolveIcon(Asset<Texture2D>? asset) =>
        Main.dedServ ? null : asset?.Value;

    internal static int ReadMaxSegmentBuffRemaining(NPC? npc, int buffType)
    {
        if (npc is not { active: true } || buffType <= 0)
            return 0;

        NPC head = AcheronStatusSummaries.SafeResolveAnchor(npc) ?? npc;
        int maxTime = Math.Max(
            ReadSingleBuffRemaining(npc, buffType),
            ReadSingleBuffRemaining(head, buffType)
        );
        if (Main.npc is null)
            return maxTime;

        int canonicalWhoAmI = head.whoAmI;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (
                candidate is null
                || !candidate.active
                || candidate.whoAmI == canonicalWhoAmI
                || candidate.realLife != canonicalWhoAmI
            )
                continue;

            int segTime = ReadSingleBuffRemaining(candidate, buffType);
            if (segTime > maxTime)
                maxTime = segTime;
        }

        return maxTime;
    }

    private static int ReadSingleBuffRemaining(NPC npc, int buffType)
    {
        if (npc.buffType is null || npc.buffTime is null)
            return 0;

        int slots = Math.Min(npc.buffType.Length, npc.buffTime.Length);
        int maxTime = 0;
        for (int i = 0; i < slots; i++)
        {
            if (npc.buffType[i] == buffType && npc.buffTime[i] > maxTime)
                maxTime = npc.buffTime[i];
        }

        return maxTime;
    }
}
