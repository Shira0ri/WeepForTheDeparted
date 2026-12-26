using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Visuals;

public class NaughtSheathLayer : PlayerDrawLayer
{
    private static Asset<Texture2D>? sheathAsset;

    public override void Load()
    {
        if (!Main.dedServ)
            sheathAsset = ModContent.Request<Texture2D>(NaughtSheathTuning.TexturePath);
    }

    public override void Unload() => sheathAsset = null;

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        !drawInfo.headOnlyRender && NaughtPlayer.CanDrawIdleSheath(drawInfo.drawPlayer);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (
            Main.dedServ
            || sheathAsset is not { IsLoaded: true, Value: { IsDisposed: false } sheathTex }
        )
            return;

        Player player = drawInfo.drawPlayer;
        Vector2 origin = NaughtSheathTuning.Origin;

        int facing = player.direction < 0 ? -1 : 1;
        int grav = player.gravDir < 0f ? -1 : 1;

        float hipY =
            grav > 0
                ? NaughtSheathTuning.HipOffsetY
                : player.height - NaughtSheathTuning.HipOffsetY;
        var hipOffset = new Vector2(
            facing > 0 ? NaughtSheathTuning.HipOffsetXRight : NaughtSheathTuning.HipOffsetXLeft,
            hipY
        );
        Vector2 drawPos =
            drawInfo.Position
            - Main.screenPosition
            + hipOffset
            + drawInfo.drawPlayer.bodyPosition
            + new Vector2(0f, player.gfxOffY);

        float rotation = MathHelper.ToRadians(NaughtSheathTuning.RotationDegrees) * facing * grav;

        SpriteEffects effects = SpriteEffects.None;
        if (facing < 0)
        {
            effects |= SpriteEffects.FlipHorizontally;
            origin.X = sheathTex.Width - origin.X;
        }
        if (grav < 0)
        {
            effects |= SpriteEffects.FlipVertically;
            origin.Y = sheathTex.Height - origin.Y;
        }

        DrawSheathSprites(ref drawInfo, sheathTex, drawPos, rotation, origin, effects);
    }

    private static void DrawSheathSprites(
        ref PlayerDrawSet drawInfo,
        Texture2D sheathTex,
        Vector2 drawPos,
        float rotation,
        Vector2 origin,
        SpriteEffects effects
    )
    {
        Color auraColor = NaughtSheathTuning.AuraColor * NaughtSheathTuning.AuraAlpha;
        drawInfo.DrawDataCache.Add(
            new DrawData(
                sheathTex,
                drawPos,
                null,
                auraColor,
                rotation,
                origin,
                NaughtSheathTuning.DrawScale * NaughtSheathTuning.AuraScaleMultiplier,
                effects,
                0
            )
        );

        drawInfo.DrawDataCache.Add(
            new DrawData(
                sheathTex,
                drawPos,
                null,
                drawInfo.colorArmorBody,
                rotation,
                origin,
                NaughtSheathTuning.DrawScale,
                effects,
                0
            )
        );
    }
}
