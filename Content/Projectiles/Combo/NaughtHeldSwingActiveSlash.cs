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
}
