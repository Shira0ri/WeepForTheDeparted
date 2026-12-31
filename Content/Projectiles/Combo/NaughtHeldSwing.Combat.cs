using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing : WeepProjectile
{
    private NaughtHeldSwingActiveSlash BuildActiveSlash(
        int beat,
        float aim,
        int facing,
        float reachPx,
        float birthAge
    )
    {
        float seed = (beat * 0.191f + ComboAge * 0.037f) % 1f;
        return new NaughtHeldSwingActiveSlash
        {
            Def = NaughtHeldSwingVfx.BuildBeatDef(beat, aim, facing, reachPx, seed, beatDomainRed),
            DomainRed = beatDomainRed,
            BirthAge = birthAge,
            Beat = beat,
            Aim = aim,
            Facing = facing,
            ReachPx = reachPx,
            GatherFromRot = bladePresenter.Rotation,
            GatherFromDepth = bladePresenter.Depth,
            HasGatherFrom = bladePresenter.HasGatherSource,
        };
    }

    private void PushActiveSlash(NaughtHeldSwingActiveSlash slash)
    {
        if (ActiveSlashes.Count >= 6)
            ActiveSlashes.RemoveAt(0);
        ActiveSlashes.Add(slash);
    }

    private void InitComboBeat()
    {
        if (Owner == null)
            return;

        Vector2 aim = Owner.GetModPlayer<NaughtPlayer>().AimWorld - Owner.MountedCenter;
        if (aim == Vector2.Zero)
            aim = Vector2.UnitX * Owner.direction;

        lockedDirection = aim.X >= 0f ? 1 : -1;
        Owner.direction = lockedDirection;
        beatAimAngle = aim.ToRotation();

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        var swingScaling = naughtPlayer.GetLmbSwingScaling();
        speedMult = swingScaling.AnimSpeed;

        float beatMult = IsFinisher ? 1.30f : 1.10f;
        float baseReach = BladeReach;
        OnBeatStart(ComboStep, ref speedMult, ref baseReach);

        float baseBeatReach = baseReach * beatMult;
        var sizeScaling = naughtPlayer.GetSizeScaling(baseBeatReach);
        float externalSize = naughtPlayer.GetExternalSizeScale();

        Projectile.scale = beatMult * sizeScaling.SizeScale * externalSize;
        currentReachPx = sizeScaling.ScaledReachPx * externalSize;

        beatDomainRed = NaughtDomainAttackVisuals.Capture(
            CasterProjectile.Slot(Projectile),
            Owner.MountedCenter
        );
        beatSerial++;
        beatElapsed = 0f;
        PushActiveSlash(
            BuildActiveSlash(ComboStep, beatAimAngle, lockedDirection, currentReachPx, ComboAge)
        );

        for (int i = 0; i < Projectile.localNPCImmunity.Length; i++)
            Projectile.localNPCImmunity[i] = 0;

        float dmgMult =
            (IsFinisher ? 1.40f : 1.0f)
            * swingScaling.OvercapDamageMult
            * sizeScaling.OvercapDamageMult;
        Projectile.damage = naughtPlayer.GetNaughtDamage(dmgMult);
        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();

        if (Main.netMode == NetmodeID.Server)
            Projectile.netUpdate = true;
    }

    public bool HasHitNPC(int npcWhoAmI)
    {
        if (ActiveSlashes.Count == 0)
            return false;
        NaughtHeldSwingActiveSlash latest = ActiveSlashes[^1];
        return latest.ArcHitTargets.Contains(npcWhoAmI)
            || latest.SureHitTargets.Contains(npcWhoAmI);
    }

    private bool IsSlashHittingTarget(NaughtHeldSwingActiveSlash a, Rectangle greedyBox) =>
        Owner != null && a.IntersectsArc(Owner.MountedCenter, ComboAge, greedyBox);

    private NaughtHeldSwingActiveSlash? FindDamagingSlash(NPC target)
    {
        Rectangle greedyBox = target.Hitbox;
        greedyBox.Inflate(24, 24);

        for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
        {
            NaughtHeldSwingActiveSlash a = ActiveSlashes[i];
            if (!a.ArcHitTargets.Contains(target.whoAmI) && IsSlashHittingTarget(a, greedyBox))
                return a;
        }
        return null;
    }

    private NaughtHeldSwingActiveSlash? ResolveArcSlash(NPC target)
    {
        NaughtHeldSwingActiveSlash? slash = FindDamagingSlash(target);
        if (slash is null && ActiveSlashes.Count > 0)
        {
            NaughtHeldSwingActiveSlash latest = ActiveSlashes[^1];
            if (!latest.ArcHitTargets.Contains(target.whoAmI))
                slash = latest;
        }
        return slash;
    }

    public override bool? CanHitNPC(NPC target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return FindDamagingSlash(target) != null ? base.CanHitNPC(target) : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Rectangle greedyBox = targetHitbox;
        greedyBox.Inflate(24, 24);

        for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
        {
            if (IsSlashHittingTarget(ActiveSlashes[i], greedyBox))
                return true;
        }
        return false;
    }

    public override bool? CanCutTiles()
    {
        if (Owner == null)
            return false;

        for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
        {
            if (ActiveSlashes[i].IsDamageActive(ComboAge))
                return true;
        }
        return false;
    }

    public override void CutTiles()
    {
        if (Owner == null)
            return;

        for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
            ActiveSlashes[i].CutTiles(Owner, Projectile.trap, ComboAge);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Owner == null)
            return;

        ArgumentNullException.ThrowIfNull(target);
        modifiers.HitDirectionOverride = target.Center.X >= Owner.MountedCenter.X ? 1 : -1;

        if (!IsExecutingSureHit)
        {
            NaughtHeldSwingActiveSlash? slash = ResolveArcSlash(target);
            if (slash is not null && slash.SureHitTargets.Contains(target.whoAmI))
                modifiers.FinalDamage *= WeepBalance.SureHitDoubleHitMult;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Owner == null || IsExecutingSureHit)
            return;

        ArgumentNullException.ThrowIfNull(target);
        NaughtHeldSwingActiveSlash? a = ResolveArcSlash(target);
        if (a != null)
            HandleBeatStrikeOnHit(a, target, hit, damageDone, isSureHit: false);
    }

    internal void HandleBeatStrikeOnHit(
        NaughtHeldSwingActiveSlash a,
        NPC target,
        NPC.HitInfo hit,
        int damageDone,
        bool isSureHit
    )
    {
        if (Owner == null)
            return;

        bool isSecondaryEcho = isSureHit
            ? a.ArcHitTargets.Contains(target.whoAmI)
            : a.SureHitTargets.Contains(target.whoAmI);
        bool added = isSureHit
            ? a.SureHitTargets.Add(target.whoAmI)
            : a.ArcHitTargets.Add(target.whoAmI);
        if (!added)
            return;

        OnBeatHit(a.Beat, target, hit, damageDone);
        if (isSecondaryEcho)
        {
            NaughtHeldSwingVfx.SpawnEchoHitParticles(
                CasterProjectile.Slot(Projectile),
                target.Center,
                a.DomainRed
            );
            return;
        }

        WeepCueRouter.Emit(
            Owner.GetModPlayer<NaughtPlayer>(),
            WeepCueId.SlashHit,
            target.Center,
            variant: (byte)a.Beat
        );

        bool finisher = a.Beat == 3;
        NaughtHeldSwingVfx.SpawnHitParticles(
            CasterProjectile.Slot(Projectile),
            target.Center,
            finisher,
            a.DomainRed
        );
        if (!Main.dedServ && ActiveSlashes.Count > 0 && a == ActiveSlashes[^1])
            bladePresenter.NotifyHitRecoil(Owner, in a.Def, a.Aim, a.Facing);
    }
}
