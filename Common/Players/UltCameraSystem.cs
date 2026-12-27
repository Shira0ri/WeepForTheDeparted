using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public sealed class UltCameraSystem : ModSystem
{
    public override void ModifyTransformMatrix(ref SpriteViewMatrix Transform)
    {
        ArgumentNullException.ThrowIfNull(Transform);
        if (Main.dedServ || Main.gameMenu)
            return;

        Player localPlayer = Main.LocalPlayer;
        if (localPlayer == null || !localPlayer.active)
            return;

        if (!localPlayer.TryGetModPlayer<NaughtPlayer>(out var np))
            return;

        float zoom = np.UltCameraZoom;
        if (Math.Abs(zoom - 1f) > 0.0005f)
        {
            Transform.Zoom *= zoom;
            np.RecordUltCameraAppliedZoom(zoom);
        }
        else
        {
            np.RecordUltCameraAppliedZoom(1f);
        }
    }

    public override void ClearWorld() => ResetLocalCamera();

    public override void OnWorldLoad() => ResetLocalCamera();

    public override void OnWorldUnload() => ResetLocalCamera();

    private static void ResetLocalCamera()
    {
        if (
            !Main.dedServ
            && Main.LocalPlayer != null
            && Main.LocalPlayer.TryGetModPlayer<NaughtPlayer>(out var np)
        )
        {
            np.ResetUltVisualAndCameraState(immediateCamera: true);
        }
    }
}
