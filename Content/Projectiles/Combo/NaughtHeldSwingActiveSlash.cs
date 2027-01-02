using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

internal sealed class NaughtHeldSwingActiveSlash
{
    public NaughtSlashArcDef Def;
    public float BirthAge;
    public int Beat;
    public bool DomainRed;
    public float Aim;
    public int Facing;
    public float ReachPx;
    public float GatherFromRot;
    public float GatherFromDepth;
    public bool HasGatherFrom;
    public bool SoundPlayed;
    public bool DomainSureHitTriggered;
    public bool FinisherReleased;
    public bool SureHitSweepFinished;
    public bool SureHitJuiceTriggered;
    public bool RailExecutionJuiceTriggered;
    public bool RedLightningRimSpawned;
    public float LastSureHitCheckAge = float.NegativeInfinity;
    public readonly HashSet<int> ArcHitTargets = new();
    public readonly HashSet<int> SureHitTargets = new();
    public readonly HashSet<int> SureHitNonRailAnchors = new();

    internal Vector2 CenterOf(Vector2 mountedCenter) =>
        mountedCenter + Aim.ToRotationVector2() * Def.OffsetAlongAim;

    internal bool IsDamageActive(float comboAge)
    {
        float lt = comboAge - BirthAge;
        return lt >= Def.DamageStart && lt <= Def.DamageEnd;
    }

    internal bool IntersectsArc(Vector2 mountedCenter, float comboAge, Rectangle greedyBox)
    {
        float lt = comboAge - BirthAge;
        if (lt < Def.DamageStart || lt > Def.DamageEnd)
            return false;

        return NaughtSlashArcGeometry.IntersectsArc(
            in Def,
            CenterOf(mountedCenter),
            mountedCenter,
            lt,
            greedyBox,
            0.03f
        );
    }

    internal void CutTiles(Player owner, bool isTrap, float comboAge)
    {
        if (!IsDamageActive(comboAge))
            return;

        Vector2 rayOrigin = owner.MountedCenter;
        Vector2 arcCenter = CenterOf(rayOrigin);
        DelegateMethods.tilecut_0 = Terraria.Enums.TileCuttingContext.AttackProjectile;
        DelegateMethods.tileCutIgnore = owner.GetTileCutIgnorance(false, isTrap);
        for (int k = 0; k < 12; k++)
        {
            Vector2 tip = NaughtSlashArcGeometry.StaticPointAt(in Def, arcCenter, k / 11f);
            Utils.PlotTileLine(rayOrigin, tip, 36f, DelegateMethods.CutTiles);
        }
    }

    internal float ComputeSweep(float lt) => NaughtSlashArcGeometry.Sweep(in Def, lt);

    internal Vector2 OuterTipAt(Vector2 arcCenter, float lt, float sweepP) =>
        NaughtSlashArcGeometry.OuterPointAt(
            in Def,
            arcCenter,
            MathHelper.Clamp(sweepP, 0.05f, 0.95f),
            lt
        );

    internal static NaughtHeldSwingActiveSlash? FindDamaging(
        List<NaughtHeldSwingActiveSlash> slashes,
        Player? owner,
        float comboAge,
        NPC target
    )
    {
        if (owner is null)
            return null;

        Rectangle greedyBox = target.Hitbox;
        greedyBox.Inflate(24, 24);
        for (int i = slashes.Count - 1; i >= 0; i--)
        {
            NaughtHeldSwingActiveSlash a = slashes[i];
            if (
                !a.ArcHitTargets.Contains(target.whoAmI)
                && a.IntersectsArc(owner.MountedCenter, comboAge, greedyBox)
            )
                return a;
        }
        return null;
    }

    internal static NaughtHeldSwingActiveSlash? ResolveArc(
        List<NaughtHeldSwingActiveSlash> slashes,
        Player? owner,
        float comboAge,
        NPC target
    )
    {
        NaughtHeldSwingActiveSlash? slash = FindDamaging(slashes, owner, comboAge, target);
        if (slash is null && slashes.Count > 0)
        {
            NaughtHeldSwingActiveSlash latest = slashes[^1];
            if (!latest.ArcHitTargets.Contains(target.whoAmI))
                slash = latest;
        }
        return slash;
    }

    internal static bool AnyIntersects(
        List<NaughtHeldSwingActiveSlash> slashes,
        Player? owner,
        float comboAge,
        Rectangle targetHitbox
    )
    {
        if (owner is null)
            return false;

        Rectangle greedyBox = targetHitbox;
        greedyBox.Inflate(24, 24);
        for (int i = slashes.Count - 1; i >= 0; i--)
        {
            if (slashes[i].IntersectsArc(owner.MountedCenter, comboAge, greedyBox))
                return true;
        }
        return false;
    }

    internal static bool AnyDamageActive(
        List<NaughtHeldSwingActiveSlash> slashes,
        Player? owner,
        float comboAge
    )
    {
        if (owner is null)
            return false;

        for (int i = slashes.Count - 1; i >= 0; i--)
        {
            if (slashes[i].IsDamageActive(comboAge))
                return true;
        }
        return false;
    }
}
