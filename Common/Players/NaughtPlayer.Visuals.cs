using System;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Graphics;
using Terraria.Graphics.Renderers;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    public override void Load()
    {
        if (Main.dedServ)
            return;

        On_LegacyPlayerRenderer.DrawPlayerInternal += DrawWithNaughtArmPose;
    }

    public override void Unload()
    {
        if (Main.dedServ)
            return;

        On_LegacyPlayerRenderer.DrawPlayerInternal -= DrawWithNaughtArmPose;
    }

    private static bool IsWorldPlayer(Player player) =>
        player != null
        && (uint)player.whoAmI < Main.maxPlayers
        && ReferenceEquals(Main.player[player.whoAmI], player);

    private static bool IsHoldingNaught(Player player) =>
        player != null
        && player.active
        && !player.dead
        && !player.ghost
        && player.HeldItem?.type == ModContent.ItemType<Naught>();

    private static bool IsIdleSheathPose(Player player, ModProjectile? controller) =>
        player.itemAnimation <= 0 && controller == null;

    internal static bool CanDrawIdleSheath(Player player)
    {
        if (!IsHoldingNaught(player))
            return false;

        if (IsWorldPlayer(player))
            return IsIdleSheathPose(player, FindArmPoseController(player));

        return player.itemAnimation <= 0
            && player.ownedProjectileCounts[ModContent.ProjectileType<NaughtHeldSwing>()] == 0
            && player.ownedProjectileCounts[ModContent.ProjectileType<NaughtDash>()] == 0
            && player.ownedProjectileCounts[ModContent.ProjectileType<SlashedDreamUltimate>()] == 0;
    }

    private static ModProjectile? FindArmPoseController(Player player)
    {
        NaughtDash? dash = null;
        NaughtHeldSwing? swing = null;

        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (
                projectile.ModProjectile
                    is not (SlashedDreamUltimate or NaughtDash or NaughtHeldSwing)
                || CasterProjectile.GetCaster(projectile) != player
            )
                continue;

            switch (projectile.ModProjectile)
            {
                case SlashedDreamUltimate ultimate:
                    return ultimate;
                case NaughtDash activeDash:
                    dash ??= activeDash;
                    break;
                case NaughtHeldSwing activeSwing:
                    if (swing == null || projectile.whoAmI == player.heldProj)
                        swing = activeSwing;
                    break;
            }
        }

        return (ModProjectile?)dash ?? swing;
    }

    private static void DrawWithNaughtArmPose(
        On_LegacyPlayerRenderer.orig_DrawPlayerInternal orig,
        LegacyPlayerRenderer renderer,
        Camera camera,
        Player drawPlayer,
        Vector2 position,
        float rotation,
        Vector2 rotationOrigin,
        float shadow,
        float alpha,
        float scale,
        bool headOnly
    )
    {
        ModProjectile? controller =
            !headOnly
            && IsWorldPlayer(drawPlayer)
            && drawPlayer.active
            && !drawPlayer.dead
            && !drawPlayer.ghost
                ? FindArmPoseController(drawPlayer)
                : null;
        if (
            headOnly
            || !IsWorldPlayer(drawPlayer)
            || !drawPlayer.active
            || drawPlayer.dead
            || drawPlayer.ghost
            || (controller is not SlashedDreamUltimate && !IsHoldingNaught(drawPlayer))
        )
        {
            orig(
                renderer,
                camera,
                drawPlayer,
                position,
                rotation,
                rotationOrigin,
                shadow,
                alpha,
                scale,
                headOnly
            );
            return;
        }

        DrawWithSavedNaughtPose(
            orig,
            renderer,
            camera,
            drawPlayer,
            position,
            rotation,
            rotationOrigin,
            shadow,
            alpha,
            scale,
            headOnly,
            controller
        );
    }

    private static void DrawWithSavedNaughtPose(
        On_LegacyPlayerRenderer.orig_DrawPlayerInternal orig,
        LegacyPlayerRenderer renderer,
        Camera camera,
        Player drawPlayer,
        Vector2 position,
        float rotation,
        Vector2 rotationOrigin,
        float shadow,
        float alpha,
        float scale,
        bool headOnly,
        ModProjectile? controller
    )
    {
        var frontArm = drawPlayer.compositeFrontArm;
        var backArm = drawPlayer.compositeBackArm;
        var bodyFrame = drawPlayer.bodyFrame;
        int direction = drawPlayer.direction;
        float gravDir = drawPlayer.gravDir;
        try
        {
            ApplyNaughtArmPoseOverride(drawPlayer, controller);
            orig(
                renderer,
                camera,
                drawPlayer,
                position,
                rotation,
                rotationOrigin,
                shadow,
                alpha,
                scale,
                headOnly
            );
        }
        finally
        {
            drawPlayer.compositeFrontArm = frontArm;
            drawPlayer.compositeBackArm = backArm;
            if (controller is SlashedDreamUltimate)
            {
                drawPlayer.bodyFrame = bodyFrame;
                drawPlayer.direction = direction;
                drawPlayer.gravDir = gravDir;
            }
        }
    }

    private static void ApplyNaughtArmPoseOverride(Player drawPlayer, ModProjectile? controller)
    {
        if (controller is SlashedDreamUltimate ultimate)
        {
            UltPlayerPose pose = ultimate.GetPlayerPose(drawPlayer);
            drawPlayer.direction = pose.Direction;
            drawPlayer.gravDir = pose.GravDir;
            drawPlayer.bodyFrame = pose.BodyFrame;
            drawPlayer.compositeFrontArm = pose.FrontArm;
            drawPlayer.compositeBackArm = pose.BackArm;
            return;
        }

        if (
            controller is NaughtHeldSwing swing
            && swing.TryGetArmPose(
                out float frontRotation,
                out var frontStretch,
                out float backRotation,
                out var backStretch
            )
        )
        {
            drawPlayer.SetCompositeArmFront(true, frontStretch, frontRotation);
            drawPlayer.SetCompositeArmBack(true, backStretch, backRotation);
            return;
        }

        if (controller is NaughtDash)
        {
            float dir = drawPlayer.direction;
            float g = drawPlayer.gravDir;
            drawPlayer.SetCompositeArmFront(
                true,
                Player.CompositeArmStretchAmount.Full,
                -dir * 1.35f * g
            );
            drawPlayer.SetCompositeArmBack(
                true,
                Player.CompositeArmStretchAmount.ThreeQuarters,
                dir * 0.85f * g
            );
            return;
        }

        if (IsIdleSheathPose(drawPlayer, controller))
        {
            float idleRotation = -drawPlayer.direction * 0.28f * drawPlayer.gravDir;
            drawPlayer.SetCompositeArmFront(
                true,
                Player.CompositeArmStretchAmount.Quarter,
                idleRotation
            );
        }
    }
}
