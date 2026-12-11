using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Client-only offscreen mannequin renderer for Naught shadow clones and 2.5D Ultimate ghosts.
/// Preserves the owner's full vanity, armor, accessories, and dyes during a scoped draw pass.
/// </summary>
public sealed partial class NihilityAfterimageRenderer : ModSystem
{
    private enum GhostPassMode : byte
    {
        None = 0,
        FlatTint = 1,
        UltProjected = 2,
        OctoboltClone = 3,
    }

    [StructLayout(LayoutKind.Auto)]
    private struct GhostPassState
    {
        public GhostPassMode Mode;
        public Color FlatTint;
        public Vector2 TargetScreen;
        public Vector2 OffsetScreen;
        public float ScaleX;
        public float ScaleY;
        public float LeanShear;
        public float BodyTilt;
        public Color InkColor;
        public Color RimColor;
        public float TintStrength;
        public float Alpha;
        public float RimAlpha;
        public float RimOffsetPx;
    }

    private static Player? mannequin;
    private static GhostPassState activePass;

    public override void OnModUnload()
    {
        mannequin = null;
        activePass = default;
    }

    public override void OnWorldUnload() => OnModUnload();

    private static void CloneItemSlots(Item[] src, Item[] dst)
    {
        if (src == null || dst == null)
            return;

        int count = src.Length < dst.Length ? src.Length : dst.Length;
        for (int i = 0; i < count; i++)
            dst[i] = src[i]?.Clone() ?? new Item();
    }

    public static void SyncAppearance(Player owner)
    {
        if (owner == null || Main.dedServ)
            return;

        mannequin ??= new Player();
        mannequin.isDisplayDollOrInanimate = true;
        mannequin.CopyVisuals(owner);

        CloneItemSlots(owner.armor, mannequin.armor);
        CloneItemSlots(owner.dye, mannequin.dye);
        CloneItemSlots(owner.miscEquips, mannequin.miscEquips);
        CloneItemSlots(owner.miscDyes, mannequin.miscDyes);

        mannequin.head = owner.head;
        mannequin.body = owner.body;
        mannequin.legs = owner.legs;
        mannequin.handon = owner.handon;
        mannequin.handoff = owner.handoff;
        mannequin.back = owner.back;
        mannequin.front = owner.front;
        mannequin.shoe = owner.shoe;
        mannequin.waist = owner.waist;
        mannequin.wings = owner.wings;
        mannequin.neck = owner.neck;
        mannequin.face = owner.face;
        mannequin.shield = owner.shield;
        mannequin.skinVariant = owner.skinVariant;

        mannequin.ResetEffects();
        mannequin.UpdateDyes();
    }

    private static void ConfigurePose(
        Vector2 position,
        int direction,
        float gravDir,
        Rectangle bodyFrame,
        Rectangle legFrame,
        float fullRotation,
        Vector2 fullRotationOrigin
    )
    {
        if (mannequin == null)
            return;
        mannequin.position = position;
        mannequin.velocity = Vector2.Zero;
        mannequin.direction = direction >= 0 ? 1 : -1;
        mannequin.gravDir = gravDir >= 0f ? 1f : -1f;
        mannequin.bodyFrame = bodyFrame;
        mannequin.legFrame = legFrame;
        mannequin.fullRotation = fullRotation;
        mannequin.fullRotationOrigin = fullRotationOrigin;
        mannequin.heldProj = -1;
        mannequin.itemAnimation = 0;
        mannequin.itemTime = 0;
        mannequin.compositeFrontArm = default;
        mannequin.compositeBackArm = default;
    }

    public static void RenderClone(
        Vector2 position,
        Color tint,
        int direction,
        Rectangle bodyFrame,
        Rectangle legFrame,
        float fullRotation = 0f,
        Vector2 fullRotationOrigin = default,
        float gravDir = 1f
    )
    {
        if (mannequin == null || Main.dedServ)
            return;

        ConfigurePose(
            position,
            direction,
            gravDir,
            bodyFrame,
            legFrame,
            fullRotation,
            fullRotationOrigin
        );
        activePass = new GhostPassState { Mode = GhostPassMode.FlatTint, FlatTint = tint };
        try
        {
            Main.PlayerRenderer.DrawPlayer(
                Main.Camera,
                mannequin,
                mannequin.position,
                mannequin.fullRotation,
                mannequin.fullRotationOrigin
            );
        }
        finally
        {
            activePass = default;
        }
    }

    internal static void RenderUltGhost(
        Player owner,
        Vector2 projectedCenterWorld,
        float perspScale,
        UltAfterimage3D ghost,
        Color inkColor,
        float tintStrength,
        float alpha
    )
    {
        if (mannequin == null || owner == null || Main.dedServ)
            return;

        ConfigureUltGhostPose(mannequin, owner, ghost);

        Ult3DProjection.ComputeAnisotropicScale(
            perspScale,
            ghost.WidthScale,
            ghost.SquashY,
            ghost.StretchDir2D,
            ghost.StretchAmount,
            out float sx,
            out float sy
        );

        activePass = new GhostPassState
        {
            Mode = GhostPassMode.UltProjected,
            TargetScreen = projectedCenterWorld - Main.screenPosition,
            ScaleX = sx,
            ScaleY = sy,
            LeanShear = ghost.LeanShear,
            BodyTilt = ghost.BodyTilt,
            InkColor = inkColor,
            TintStrength = tintStrength,
            Alpha = alpha,
        };
        try
        {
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

    private static void ConfigureUltGhostPose(
        Player ghostPlayer,
        Player owner,
        UltAfterimage3D ghost
    )
    {
        // Anchor mannequin at owner.position for world lighting lookup, then project in TransformDrawData
        UltPlayerPose pose = ghost.Pose
            ?? new UltPlayerPose(
                ghost.DrawDirection,
                owner.gravDir,
                owner.bodyFrame,
                owner.legFrame,
                default,
                default
            );
        ConfigurePose(
            owner.position,
            pose.Direction,
            pose.GravDir,
            pose.BodyFrame,
            pose.LegFrame,
            0f,
            Vector2.Zero
        );
        ghostPlayer.compositeFrontArm = pose.FrontArm;
        ghostPlayer.compositeBackArm = pose.BackArm;
    }

    internal static bool IsGhostPassActive(Player drawPlayer) =>
        activePass.Mode != GhostPassMode.None && ReferenceEquals(drawPlayer, mannequin);

    internal static void ApplyToDrawSet(ref PlayerDrawSet drawInfo)
    {
        if (!ReferenceEquals(drawInfo.drawPlayer, mannequin))
            return;

        if (activePass.Mode == GhostPassMode.UltProjected)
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
                minOpaqueFloor: 0.75f
            );
            return;
        }

        if (activePass.Mode == GhostPassMode.OctoboltClone)
        {
            ApplyOctoboltDrawSet(ref drawInfo);
            return;
        }

        if (activePass.Mode != GhostPassMode.FlatTint)
            return;

        Color tint = activePass.FlatTint;
        float alpha = tint.A / 255f;
        for (int i = 0; i < drawInfo.DrawDataCache.Count; i++)
        {
            DrawData entry = drawInfo.DrawDataCache[i];
            Color c = entry.color;
            byte r = (byte)MathHelper.Clamp(c.R * 0.70f + tint.R * 0.30f, 0, 255);
            byte g = (byte)MathHelper.Clamp(c.G * 0.65f + tint.G * 0.35f, 0, 255);
            byte b = (byte)MathHelper.Clamp(c.B * 0.80f + tint.B * 0.20f, 0, 255);
            byte a = (byte)MathHelper.Clamp(c.A * alpha, 0, 255);
            entry.color = new Color(r, g, b, a) * alpha;
            drawInfo.DrawDataCache[i] = entry;
        }
    }
}

public sealed class NihilityAfterimageTintPlayer : ModPlayer
{
    public override void TransformDrawData(ref PlayerDrawSet drawInfo) =>
        NihilityAfterimageRenderer.ApplyToDrawSet(ref drawInfo);
}
