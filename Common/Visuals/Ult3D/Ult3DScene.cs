using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

/// <summary>
/// Owns per-cast 3D Ultimate visual buffers and synced frame pose consumed by Ult3DRenderHandle,
/// UltWaterImpulse, and WeepDualFieldDistortionSystem without referencing SlashedDreamUltimate.
/// </summary>
public sealed class Ult3DScene
{
    internal readonly List<UltAfterimage3D> Afterimages = new();
    internal readonly List<UltBladeGhost3D> BladeGhosts = new();
    internal readonly List<UltWaterRipple3D> WaterRipples = new();
    internal readonly List<UltSlashRibbon3D> ActiveRibbons = new();
    internal readonly List<UltCleaveSeam3D> ActiveSeams = new();
    internal readonly List<UltGleamFlash3D> ActiveGleams = new();

    internal int RenderId { get; private set; } = -1;
    internal bool IsActive { get; private set; }
    internal int OwnerSlot { get; private set; } = -1;
    internal Player? Owner { get; private set; }
    internal Vector2 SafeFrameOrigin { get; private set; }
    internal int LockedFacingDir { get; private set; } = 1;

    internal UltCoord3D PlayerPos3D { get; private set; } = UltCoord3D.Zero;
    internal int VisualDrawDirection { get; private set; } = 1;
    internal UltCoord3D Hilt3D { get; private set; } = UltCoord3D.Zero;
    internal UltCoord3D Tip3D { get; private set; } = new(120f, 0f, 0f);
    internal UltCoord3D BladeBroadsideNormal3D { get; private set; } = new(0f, 1f, 0f);
    internal float BladeMidZ => (Hilt3D.Z + Tip3D.Z) * 0.5f;
    internal float BladeGlowIntensity { get; private set; } = 0.25f;
    internal bool IsSheathPoseActive { get; private set; }
    internal float CurrentSheathSlideDist { get; private set; }

    internal void SyncFrame(
        int renderId,
        bool isActive,
        int ownerSlot,
        Player? owner,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D playerPos3D,
        int visualDrawDirection,
        UltCoord3D hilt3D,
        UltCoord3D tip3D,
        UltCoord3D bladeBroadsideNormal3D,
        float bladeGlowIntensity,
        bool isSheathPoseActive,
        float currentSheathSlideDist
    )
    {
        RenderId = renderId;
        IsActive = isActive;
        OwnerSlot = ownerSlot;
        Owner = owner;
        SafeFrameOrigin = safeFrameOrigin;
        LockedFacingDir = lockedFacingDir;
        PlayerPos3D = playerPos3D;
        VisualDrawDirection = visualDrawDirection;
        Hilt3D = hilt3D;
        Tip3D = tip3D;
        BladeBroadsideNormal3D = bladeBroadsideNormal3D;
        BladeGlowIntensity = bladeGlowIntensity;
        IsSheathPoseActive = isSheathPoseActive;
        CurrentSheathSlideDist = currentSheathSlideDist;
    }

    internal Vector2 ProjectPlayerWorld(out float perspectiveScale) =>
        Ult3DProjection.Project(
            PlayerPos3D,
            SafeFrameOrigin,
            LockedFacingDir,
            out perspectiveScale
        );

    internal void Clear()
    {
        RenderId = -1;
        IsActive = false;
        OwnerSlot = -1;
        Owner = null;
        Afterimages.Clear();
        BladeGhosts.Clear();
        WaterRipples.Clear();
        ActiveRibbons.Clear();
        ActiveSeams.Clear();
        ActiveGleams.Clear();
    }

    internal void AdvanceBuffers()
    {
        for (int i = Afterimages.Count - 1; i >= 0; i--)
        {
            var g = Afterimages[i];
            g.Age++;
            if (g.Age >= g.MaxAge)
                Afterimages.RemoveAt(i);
            else
                Afterimages[i] = g;
        }

        for (int i = BladeGhosts.Count - 1; i >= 0; i--)
        {
            var bg = BladeGhosts[i];
            bg.Age++;
            if (bg.Age >= bg.MaxAge)
                BladeGhosts.RemoveAt(i);
            else
                BladeGhosts[i] = bg;
        }

        for (int i = WaterRipples.Count - 1; i >= 0; i--)
        {
            var wr = WaterRipples[i];
            wr.Age++;
            if (wr.Age >= wr.MaxAge)
                WaterRipples.RemoveAt(i);
            else
                WaterRipples[i] = wr;
        }

        for (int i = ActiveRibbons.Count - 1; i >= 0; i--)
        {
            var rib = ActiveRibbons[i];
            rib.Age++;
            if (rib.Age >= rib.MaxAge)
                ActiveRibbons.RemoveAt(i);
            else
                ActiveRibbons[i] = rib;
        }

        for (int i = ActiveSeams.Count - 1; i >= 0; i--)
        {
            var seam = ActiveSeams[i];
            seam.Age++;
            if (!seam.PersistUntilSnap && seam.Age >= seam.MaxAge)
                ActiveSeams.RemoveAt(i);
            else
                ActiveSeams[i] = seam;
        }

        ActiveGleams.Clear();
    }
}
