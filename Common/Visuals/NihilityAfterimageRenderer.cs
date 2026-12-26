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
[Autoload(Side = ModSide.Client)]
public sealed partial class NihilityAfterimageRenderer : ModSystem
{
    private enum GhostPassMode : byte
    {
        None = 0,
        UltProjected = 1,
        OctoboltClone = 2,
    }

    [StructLayout(LayoutKind.Auto)]
    private struct GhostPassState
    {
        public GhostPassMode Mode;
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
    private static int lastSyncOwner = -1;
    private static uint lastSyncTick;

    private static void ResetState()
    {
        mannequin = null;
        activePass = default;
        lastSyncOwner = -1;
        lastSyncTick = 0;
    }

    public override void OnModUnload() => ResetState();

    public override void OnWorldUnload() => ResetState();

    public override void ClearWorld() => ResetState();

    private static bool SyncItemSlots(Item[] src, Item[] dst)
    {
        if (src == null || dst == null)
            return false;

        bool changed = false;
        int count = src.Length < dst.Length ? src.Length : dst.Length;
        for (int i = 0; i < count; i++)
        {
            Item? s = src[i];
            Item? d = dst[i];
            if (s is null || s.IsAir)
            {
                if (d is null)
                {
                    dst[i] = new Item();
                }
                else if (!d.IsAir)
                {
                    d.TurnToAir();
                    changed = true;
                }
                continue;
            }

            if (
                d is null
                || d.IsAir
                || d.type != s.type
                || d.netID != s.netID
                || d.dye != s.dye
                || d.prefix != s.prefix
            )
            {
                dst[i] = s.Clone();
                changed = true;
            }
        }
        return changed;
    }

    public static void SyncAppearance(Player owner)
    {
        if (owner == null || Main.dedServ)
            return;

        bool freshMannequin = mannequin is null;
        mannequin ??= new Player();
        mannequin.isDisplayDollOrInanimate = true;

        bool c0 = SyncItemSlots(owner.armor, mannequin.armor);
        bool c1 = SyncItemSlots(owner.dye, mannequin.dye);
        bool c2 = SyncItemSlots(owner.miscEquips, mannequin.miscEquips);
        bool c3 = SyncItemSlots(owner.miscDyes, mannequin.miscDyes);
        bool slotsChanged = c0 || c1 || c2 || c3;

        if (
            !freshMannequin
            && !slotsChanged
            && !Main.gamePaused
            && lastSyncOwner == owner.whoAmI
            && lastSyncTick == Main.GameUpdateCount
        )
            return;

        lastSyncOwner = owner.whoAmI;
        lastSyncTick = Main.GameUpdateCount;

        mannequin.CopyVisuals(owner);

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
        }
    }
}
