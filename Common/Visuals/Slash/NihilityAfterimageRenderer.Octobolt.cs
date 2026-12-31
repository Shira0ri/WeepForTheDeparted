using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class NihilityAfterimageRenderer
{
    private static readonly Vector2[] OctoboltRimDirs =
    [
        new(-1f, -1f),
        new(1f, -1f),
        new(-1f, 1f),
        new(1f, 1f),
    ];

    private static readonly List<DrawData> octoboltSourceScratch = new(64);
    private static readonly List<DrawData> octoboltRimPassScratch = new(64);
    private static readonly List<DrawData> octoboltRimScratch = new(64);

    /// <summary>
    /// Single-pass Octobolt silhouette renderer: evaluates PlayerRenderer.DrawPlayer once,
    /// then prepends 4 diagonal additive lavender rim copies ahead of the electric-indigo core.
    /// </summary>
    public static void RenderOctoboltClone(
        Player owner,
        Vector2 worldCenter,
        int direction,
        float gravDir,
        Rectangle bodyFrame,
        Rectangle legFrame,
        Player.CompositeArmData frontArm,
        Player.CompositeArmData backArm,
        float leanShear,
        float bodyTilt,
        float scaleX,
        float scaleY,
        Color bodyInkColor,
        Color rimGlowColor,
        float bodyAlpha,
        float rimAlpha,
        float rimOffsetPx
    )
    {
        if (mannequin == null || owner == null || Main.dedServ)
            return;

        ConfigurePose(owner.position, direction, gravDir, bodyFrame, legFrame, 0f, Vector2.Zero);
        mannequin.compositeFrontArm = frontArm;
        mannequin.compositeBackArm = backArm;

        try
        {
            activePass = new GhostPassState
            {
                Mode = GhostPassMode.OctoboltClone,
                TargetScreen = worldCenter - Main.screenPosition,
                OffsetScreen = Vector2.Zero,
                ScaleX = scaleX,
                ScaleY = scaleY,
                LeanShear = leanShear,
                BodyTilt = bodyTilt,
                InkColor = bodyInkColor,
                RimColor = rimGlowColor,
                TintStrength = WeepOctoboltTuning.CloneTintStrength,
                Alpha = bodyAlpha,
                RimAlpha = rimAlpha * 0.62f,
                RimOffsetPx = rimOffsetPx,
            };
            Main.PlayerRenderer.DrawPlayer(
                Main.Camera,
                mannequin,
                mannequin.position,
                0f,
                Vector2.Zero
            );
        }
        finally
        {
            activePass = default;
        }
    }

    private static void ApplyOctoboltDrawSet(ref PlayerDrawSet drawInfo)
    {
        Vector2 srcCenter = drawInfo.drawPlayer.MountedCenter - Main.screenPosition;
        bool hasRim = drawInfo.DrawDataCache.Count > 0 && activePass.RimAlpha > 0.005f;
        octoboltSourceScratch.Clear();
        try
        {
            if (hasRim)
                octoboltSourceScratch.AddRange(drawInfo.DrawDataCache);
            Ult3DProjection.TransformPlayerDrawData(
                ref drawInfo,
                srcCenter,
                activePass.TargetScreen,
                activePass.ScaleX,
                activePass.ScaleY,
                activePass.LeanShear,
                activePass.BodyTilt,
                activePass.InkColor,
                activePass.TintStrength,
                activePass.Alpha,
                minOpaqueFloor: 0.85f
            );
            if (hasRim)
                AppendOctoboltRims(ref drawInfo, srcCenter);
        }
        finally
        {
            octoboltSourceScratch.Clear();
            octoboltRimPassScratch.Clear();
            octoboltRimScratch.Clear();
        }
    }

    private static void AppendOctoboltRims(ref PlayerDrawSet drawInfo, Vector2 srcCenter)
    {
        octoboltRimScratch.Clear();
        PlayerDrawSet rimInfo = drawInfo;
        rimInfo.DrawDataCache = octoboltRimPassScratch;
        Color rim = activePass.RimColor;
        for (int dir = 0; dir < OctoboltRimDirs.Length; dir++)
        {
            octoboltRimPassScratch.Clear();
            octoboltRimPassScratch.AddRange(octoboltSourceScratch);
            // Apply the fractional target offset before destination-rectangle rounding.
            Ult3DProjection.TransformPlayerDrawData(
                ref rimInfo,
                srcCenter,
                activePass.TargetScreen + OctoboltRimDirs[dir] * activePass.RimOffsetPx,
                activePass.ScaleX,
                activePass.ScaleY,
                activePass.LeanShear,
                activePass.BodyTilt,
                rim,
                1f,
                activePass.RimAlpha,
                minOpaqueFloor: 0.85f
            );
            for (int i = 0; i < octoboltRimPassScratch.Count; i++)
            {
                DrawData data = octoboltRimPassScratch[i];
                float lum = Math.Max(
                    data.color.A / 255f,
                    Math.Max(data.color.R, Math.Max(data.color.G, data.color.B)) / 255f
                );
                data.color = new Color(
                    (byte)Math.Clamp(rim.R * lum, 0, 255),
                    (byte)Math.Clamp(rim.G * lum, 0, 255),
                    (byte)Math.Clamp(rim.B * lum, 0, 255),
                    (byte)0
                );
                data.shader = 0;
                octoboltRimScratch.Add(data);
            }
        }
        drawInfo.DrawDataCache.InsertRange(0, octoboltRimScratch);
    }
}
