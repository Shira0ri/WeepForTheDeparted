using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing : WeepProjectile
{
    private ActiveSlash BuildActiveSlash(
        int beat,
        float aim,
        int facing,
        float reachPx,
        float birthAge
    )
    {
        float seed = (beat * 0.191f + ComboAge * 0.037f) % 1f;
        return new ActiveSlash
        {
            Def = NaughtDomainAttackVisuals.Tint(
                NaughtSlashArcRenderer.BuildBeatDef(beat, aim, facing, reachPx, seed),
                beatDomainRed
            ),
            DomainRed = beatDomainRed,
            BirthAge = birthAge,
            Beat = beat,
            Aim = aim,
            Facing = facing,
            ReachPx = reachPx,
            GatherFromRot = bladeRotation,
            GatherFromDepth = bladeDepth,
            HasGatherFrom = bladePoseInitialized && bladeOpacity > 0.05f,
        };
    }

    private void PushActiveSlash(ActiveSlash slash)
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

        beatDomainRed = NaughtDomainAttackVisuals.Capture(Projectile.owner, Owner.MountedCenter);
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

    private void SpawnExWave(ActiveSlash slash)
    {
        if (Owner == null)
            return;

        if (!WeepNet.Authority)
            return;

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        if (naughtPlayer == null || !NaughtPlayer.HasEidolonHorizon)
            return;

        Vector2 aimDir = slash.Aim.ToRotationVector2();
        Vector2 spawnPos = Owner.MountedCenter + aimDir * 32f;
        Vector2 waveVel = aimDir * NaughtExWave.InitialSpeed;
        var swingScaling = naughtPlayer.GetLmbSwingScaling();
        var waveSize = naughtPlayer.GetSizeScaling(NaughtExWave.WaveHalfWidth * 2f);
        float waveScale = waveSize.SizeScale * naughtPlayer.GetExternalSizeScale();
        int waveDamage = naughtPlayer.GetNaughtDamage(
            NaughtExWave.DamageMult * swingScaling.OvercapDamageMult * waveSize.OvercapDamageMult
        );
        int dirSign = slash.Beat == 2 ? -1 : 1;

        Projectile? waveProj = CasterProjectile.SpawnDirect(
            Projectile.GetSource_FromThis(),
            spawnPos,
            waveVel,
            ModContent.ProjectileType<NaughtExWave>(),
            waveDamage,
            Projectile.knockBack * 0.65f,
            Owner.whoAmI,
            ai0: slash.Beat,
            ai1: dirSign * slash.Facing
        );

        if (waveProj != null && waveProj.active)
        {
            waveProj.CritChance = naughtPlayer.GetNaughtCritChance();
            if (waveProj.ModProjectile is NaughtExWave exWave)
            {
                exWave.SharedBeatHits = slash.HitTargets;
                exWave.DomainRed = slash.DomainRed;
                exWave.WaveSizeScale = waveScale;
                waveProj.netUpdate = true;
            }
        }
    }

    public bool HasHitNPC(int npcWhoAmI)
    {
        if (ActiveSlashes.Count == 0)
            return false;
        return ActiveSlashes[^1].HitTargets.Contains(npcWhoAmI);
    }

    private bool IsSlashHittingTarget(ActiveSlash a, Rectangle greedyBox)
    {
        if (Owner == null)
            return false;

        float lt = ComboAge - a.BirthAge;
        if (lt < a.Def.DamageStart || lt > a.Def.DamageEnd)
            return false;

        return NaughtSlashArcRenderer.IntersectsArc(
            in a.Def,
            CenterOf(Owner, a),
            Owner.MountedCenter,
            lt,
            greedyBox,
            0.03f
        );
    }

    private ActiveSlash? FindDamagingSlash(NPC target)
    {
        Rectangle greedyBox = target.Hitbox;
        greedyBox.Inflate(24, 24);

        for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
        {
            ActiveSlash a = ActiveSlashes[i];
            if (!a.HitTargets.Contains(target.whoAmI) && IsSlashHittingTarget(a, greedyBox))
                return a;
        }
        return null;
    }

    public override bool? CanHitNPC(NPC target)
    {
        ArgumentNullException.ThrowIfNull(target);
        for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
        {
            ActiveSlash a = ActiveSlashes[i];
            float lt = ComboAge - a.BirthAge;
            if (
                lt >= a.Def.DamageStart
                && lt <= a.Def.DamageEnd
                && !a.HitTargets.Contains(target.whoAmI)
            )
                return base.CanHitNPC(target);
        }
        return false;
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
            ActiveSlash a = ActiveSlashes[i];
            float lt = ComboAge - a.BirthAge;
            if (lt >= a.Def.DamageStart && lt <= a.Def.DamageEnd)
                return true;
        }
        return false;
    }

    public override void CutTiles()
    {
        if (Owner == null)
            return;

        for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
        {
            ActiveSlash a = ActiveSlashes[i];
            float lt = ComboAge - a.BirthAge;
            if (lt < a.Def.DamageStart || lt > a.Def.DamageEnd)
                continue;

            CutSlashArc(Owner, Projectile.trap, Owner.MountedCenter, CenterOf(Owner, a), in a.Def);
        }
    }

    private static void CutSlashArc(
        Player owner,
        bool isTrap,
        Vector2 rayOrigin,
        Vector2 arcCenter,
        in NaughtSlashArcDef def
    )
    {
        DelegateMethods.tilecut_0 = Terraria.Enums.TileCuttingContext.AttackProjectile;
        DelegateMethods.tileCutIgnore = owner.GetTileCutIgnorance(false, isTrap);
        for (int k = 0; k < 12; k++)
        {
            Vector2 tip = NaughtSlashArcRenderer.StaticPointAt(in def, arcCenter, k / 11f);
            Utils.PlotTileLine(rayOrigin, tip, 36f, DelegateMethods.CutTiles);
        }
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Owner == null)
            return;

        ArgumentNullException.ThrowIfNull(target);
        modifiers.HitDirectionOverride = target.Center.X >= Owner.MountedCenter.X ? 1 : -1;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Owner == null)
            return;

        ArgumentNullException.ThrowIfNull(target);
        ActiveSlash? a = FindDamagingSlash(target);
        if (a == null && ActiveSlashes.Count > 0)
        {
            ActiveSlash latest = ActiveSlashes[^1];
            if (!latest.HitTargets.Contains(target.whoAmI))
                a = latest;
        }

        if (a == null || !a.HitTargets.Add(target.whoAmI))
            return;

        OnBeatHit(a.Beat, target, hit, damageDone);
        WeepCueRouter.Emit(
            Owner.GetModPlayer<NaughtPlayer>(),
            WeepCueId.SlashHit,
            target.Center,
            variant: (byte)a.Beat
        );

        bool finisher = a.Beat == 3;
        if (!Main.dedServ)
        {
            SpawnHitParticles(Projectile.owner, target, finisher, a.DomainRed);

            if (ActiveSlashes.Count > 0 && a == ActiveSlashes[^1])
            {
                impactRecoil = 1f;
                impactRecoilSign = ResolveSweepDirection(Owner, in a.Def, a.Aim, a.Facing);
                bladeScalePulse = 0.045f;
            }
        }
    }

    private static void SpawnHitParticles(int owner, NPC target, bool finisher, bool domainRed)
    {
        int sparkCount = finisher ? 16 : 8;
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 velocity = Main.rand.NextVector2Circular(6f, 6f);
            Color sCol = NaughtDomainAttackVisuals.Tint(
                Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60),
                domainRed
            );
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                target.Center,
                velocity,
                sCol,
                finisher ? 1.25f : 0.90f
            );
        }

        if (finisher)
        {
            for (int p = 0; p < 6; p++)
            {
                Vector2 pVel =
                    Main.rand.NextVector2Circular(4f, 4f)
                    - Vector2.UnitY * Main.rand.NextFloat(1f, 2.5f);
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    owner,
                    target.Center,
                    pVel,
                    new Color(245, 30, 55, 220),
                    0.85f
                );
            }
        }
    }
}
