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
    private const string SheathTexturePath =
        "WeepForTheDeparted/Content/Items/Weapons/NaughtSheath";
    private static Asset<Texture2D>? sheathAsset;

    public override void Load()
    {
        if (!Main.dedServ)
            sheathAsset = ModContent.Request<Texture2D>(SheathTexturePath);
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

        // In NaughtSheath.png (180x180):
        // Tsuba / guard center is at (45f, 138f)
        // Scabbard tip is at (172f, 18f)
        // Pommel is at (7f, 164f)
        var origin = new Vector2(45f, 138f);

        int facing = player.direction < 0 ? -1 : 1;
        int grav = player.gravDir < 0f ? -1 : 1;

        // Position anchored at the player's hip / beltline (matching clone, mirrored within hitbox when gravity-flipped)
        float hipY = grav > 0 ? 25f : player.height - 25f;
        var hipOffset = new Vector2(facing > 0 ? 8f : 12f, hipY);
        Vector2 drawPos =
            drawInfo.Position
            - Main.screenPosition
            + hipOffset
            + drawInfo.drawPlayer.bodyPosition
            + new Vector2(0f, player.gfxOffY);

        // Rotation: 191.5 degrees rotates the scabbard down-backward (+150 deg)
        // and hilt forward towards the hand (-30 deg), exactly like the clone
        float rotation = MathHelper.ToRadians(191.5f) * facing * grav;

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
        float drawScale = 0.42f;

        // Soft ambient Nihility purple aura behind the sheath
        Color auraColor = new Color(175, 45, 240, 0) * 0.30f;
        drawInfo.DrawDataCache.Add(
            new DrawData(
                sheathTex,
                drawPos,
                null,
                auraColor,
                rotation,
                origin,
                drawScale * 1.05f,
                effects,
                0
            )
        );

        // Main sheathed odachi matching torso lighting
        Color bodyLight = drawInfo.colorArmorBody;
        drawInfo.DrawDataCache.Add(
            new DrawData(
                sheathTex,
                drawPos,
                null,
                bodyLight,
                rotation,
                origin,
                drawScale,
                effects,
                0
            )
        );
    }
}
