using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class NihilityAfterimageRenderer
{
    private static readonly Vector2[] OctoboltRimDirs =
    [
        new(-1f, -1f),
        new(1f, -1f),
        new(-1f, 1f),
        new(1f, 1f),
    ];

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

        int coreCount = drawInfo.DrawDataCache.Count;
        if (coreCount == 0 || activePass.RimAlpha <= 0.005f)
            return;

        octoboltRimScratch.Clear();
        Color rim = activePass.RimColor;
        float rimScale = activePass.RimAlpha / MathF.Max(0.05f, activePass.Alpha);

        for (int dir = 0; dir < OctoboltRimDirs.Length; dir++)
        {
            Vector2 offset = OctoboltRimDirs[dir] * activePass.RimOffsetPx;
            for (int i = 0; i < coreCount; i++)
            {
                DrawData d = drawInfo.DrawDataCache[i];
                float lum =
                    Math.Max(
                        d.color.A / 255f,
                        Math.Max(d.color.R, Math.Max(d.color.G, d.color.B)) / 255f
                    ) * rimScale;
                d.position += offset;
                d.color = new Color(
                    (byte)Math.Clamp(rim.R * lum, 0, 255),
                    (byte)Math.Clamp(rim.G * lum, 0, 255),
                    (byte)Math.Clamp(rim.B * lum, 0, 255),
                    (byte)0
                );
                d.shader = 0;
                octoboltRimScratch.Add(d);
            }
        }

        drawInfo.DrawDataCache.InsertRange(0, octoboltRimScratch);
        octoboltRimScratch.Clear();
    }
}
