using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    public bool TryActivateUltimate()
    {
        if (!CanActivateUltimate())
            return false;

        if (IsInUltimate)
            CasterProjectile.Find<SlashedDreamUltimate>(Player.whoAmI)?.Projectile.Kill();

        FlushPendingOctoboltCycle();
        bool isPartial = DomainNet.BeginUlt(this);
        ultLockedSlot = IsNaughtHeld ? Player.selectedItem : TrySelectNaughtHotbarSlot();
        ChrysosUltLockHelper.BeginCinematicRelease(Player);

        int projIdx = CasterProjectile.Spawn(
            Player.GetSource_FromThis(),
            Player.MountedCenter,
            Vector2.Zero,
            ModContent.ProjectileType<SlashedDreamUltimate>(),
            GetNaughtAbilityDamage(),
            8f,
            Player.whoAmI
        );
        if (projIdx >= 0 && projIdx < Main.maxProjectiles)
        {
            ConfigureSpawnedUltimate(Main.projectile[projIdx], isPartial);
            return true;
        }

        if (Main.netMode != NetmodeID.SinglePlayer || isPartial)
            DomainNet.EndUlt(this, isPartial);
        ultLockedSlot = -1;
        return false;
    }

    private bool CanActivateUltimate()
    {
        if (
            !WeepNet.Authority
            || !Player.active
            || Player.dead
            || Player.ghost
            || Player.CCed
            || !IsNaughtActive
            || SlashedDream < MaxSlashedDream
            || (!ChrysosDebug.NoAbilityCooldowns && UltimateRecastCooldown > 0)
        )
            return false;

        return !IsInUltimate || ChrysosDebug.BypassActiveLocks;
    }

    private void ConfigureSpawnedUltimate(Projectile proj, bool isPartial)
    {
        ExFollowUpCooldown = 0;
        proj.CritChance = GetNaughtCritChance();
        if (proj.ModProjectile is SlashedDreamUltimate ult)
            ult.IsPartialDomain = isPartial;
        ChrysosAuthoritySystem.NotifyUltCastServer(
            Player.whoAmI,
            NihilityProgression.AcheronHeirKey
        );
        NotifyBladeModUltimateCast();
    }

    public bool TryLaunchExFollowUp(
        NPC triggerTarget,
        DomainEligibilityParams eligibility = DomainEligibilityParams.None
    )
    {
        if (!CanLaunchExFollowUp() || triggerTarget == null || !triggerTarget.active)
            return false;

        NPC anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(triggerTarget) ?? triggerTarget;
        if (
            !anchor.active
            || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
            || knotData.CrimsonKnotStacks <= 0
        )
            return false;

        float maxTriggerDistSq =
            WeepBalance.ExFollowUpTriggerMaxDistPx * WeepBalance.ExFollowUpTriggerMaxDistPx;
        if (Vector2.DistanceSquared(Player.MountedCenter, anchor.Center) > maxTriggerDistSq)
            return false;

        Vector2 toTarget = anchor.Center - Player.MountedCenter;
        float fallbackX = Player.direction >= 0 ? 1f : -1f;
        Vector2 dir =
            toTarget.LengthSquared() > 0.01f
                ? Vector2.Normalize(toTarget)
                : new Vector2(fallbackX, 0f);

        int projIdx = CasterProjectile.Spawn(
            Player.GetSource_FromThis(),
            Player.MountedCenter,
            dir * NaughtExWave.InitialSpeed,
            ModContent.ProjectileType<NaughtExWave>(),
            GetNaughtDamage(WeepBalance.Active.ExFollowUpAoeMult),
            4f,
            Player.whoAmI,
            ai0: NaughtExWave.PhaseWave,
            ai1: anchor.whoAmI
        );
        if (projIdx < 0 || projIdx >= Main.maxProjectiles)
            return false;

        if (Main.projectile[projIdx].ModProjectile is NaughtExWave wave)
        {
            wave.DomainEligibilityParams = eligibility;
            wave.InitializeFollowUp(
                Player.MountedCenter,
                anchor.whoAmI,
                anchor.Center,
                IsTargetInAnyDomainForE4(Player.MountedCenter)
            );
        }

        ExFollowUpCooldown = ChrysosDebug.AbilityCooldown(
            WeepBalance.Active.ExFollowUpCooldownTicks
        );
        return true;
    }

    private bool CanLaunchExFollowUp() =>
        WeepNet.Authority
        && HasEidolonHorizon
        && Player.active
        && !Player.dead
        && !Player.ghost
        && !IsInUltimate
        && HasNaughtInInventory()
        && (ChrysosDebug.NoAbilityCooldowns || ExFollowUpCooldown <= 0);

    private void NotifyBladeModUltimateCast()
    {
        if (bladeUltimateCastId >= int.MaxValue)
            return;

        bladeUltimateCastId++;
        if (!ModLoader.TryGetMod("NowIAmBecomeBlade", out Mod blade))
            return;

        try
        {
            _ = blade.Call("NotifyAllyUltimateCastV2", Player, Player.Center, bladeUltimateCastId);
        }
        catch (Exception ex)
            when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            // Optional cross-mod call; ignore incompatible Blade mod versions.
        }
    }

    public void AddSlashedDream(int amount = 1)
    {
        if (!WeepNet.Authority || amount <= 0)
            return;

        int prevDream = SlashedDream;
        for (int i = 0; i < amount; i++)
        {
            if (SlashedDream < MaxSlashedDream)
                SlashedDream++;
            else if (OverflowDream < CurrentMaxOverflowDream)
                OverflowDream++;
        }

        if (!Main.dedServ && prevDream < MaxSlashedDream && SlashedDream >= MaxSlashedDream)
            SoundEngine.PlaySound(
                SoundID.Item4 with
                {
                    Volume = 0.85f,
                    Pitch = 0.15f,
                },
                Player.MountedCenter
            );
    }

    internal bool CanAwardDebuffDream(NaughtPlayer inflictor, int debuffType, ulong applicationTick)
    {
        if (ChrysosDebug.NoPassiveCooldowns)
            return true;
        bool isSelf = ReferenceEquals(inflictor, this);
        ulong globalReadyAt = isSelf ? selfDebuffGlobalReadyAt : alliedDebuffGlobalReadyAt;
        Dictionary<int, ulong> pool = isSelf ? selfDebuffCooldowns : alliedDebuffCooldowns;
        return applicationTick >= globalReadyAt
            && (!pool.TryGetValue(debuffType, out ulong readyAt) || applicationTick >= readyAt);
    }

    internal bool TryAwardDebuffDream(NaughtPlayer inflictor, int debuffType, ulong applicationTick)
    {
        bool isSelf = ReferenceEquals(inflictor, this);
        int globalCooldown = isSelf
            ? SelfDebuffGlobalCooldownTicks
            : AlliedDebuffGlobalCooldownTicks;
        ref ulong globalReadyAt = ref isSelf
            ? ref selfDebuffGlobalReadyAt
            : ref alliedDebuffGlobalReadyAt;

        int defaultCooldown = isSelf ? SelfDebuffCooldownTicks : AlliedDebuffCooldownTicks;
        int cooldown = AttributedNpcDebuffSystem.IsBalefireBind(debuffType)
            ? BalefireBindCooldownTicks
            : defaultCooldown;
        Dictionary<int, ulong> pool = isSelf ? selfDebuffCooldowns : alliedDebuffCooldowns;

        if (!CanAwardDebuffDream(inflictor, debuffType, applicationTick))
            return false;

        int effectiveGlobalCooldown = ChrysosDebug.PassiveCooldown(globalCooldown);
        globalReadyAt =
            effectiveGlobalCooldown > 0 ? applicationTick + (uint)effectiveGlobalCooldown : 0;

        int effectiveCooldown = ChrysosDebug.PassiveCooldown(cooldown);
        if (effectiveCooldown > 0)
            pool[debuffType] = applicationTick + (uint)effectiveCooldown;
        else
            pool.Remove(debuffType);
        AddSlashedDream(1);
        return true;
    }
}
