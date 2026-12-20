using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class WeepEntityChainSystem : ModSystem
{
    private const string PlayerKey = "Weep.Entity.Player";
    private static readonly List<int> Npcs = new();
    private static bool capturing;
    private static bool playerQueued;

    public override void Load()
    {
        if (Main.dedServ)
            return;
        On_Main.DrawNPCs += DrawNpcs;
        On_Main.DrawPlayers_AfterProjectiles += DrawPlayers;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            On_Main.DrawNPCs -= DrawNpcs;
            On_Main.DrawPlayers_AfterProjectiles -= DrawPlayers;
        }
        Reset();
    }

    public override void ClearWorld() => Reset();

    public override void OnWorldUnload() => Reset();

    private static void Reset()
    {
        Npcs.Clear();
        capturing = false;
        playerQueued = false;
    }

    public override void PostUpdateEverything() => QueueEntities();

    private static void QueueEntities()
    {
        Npcs.Clear();
        playerQueued = false;
        if (Main.dedServ || Main.gameMenu || ShaderLoader.EntityChainShader is not Effect shader)
            return;
        Player player = Main.LocalPlayer;
        if (
            player.active
            && !player.dead
            && (
                NihilityDomainSystem.IsPositionInsideDomain(player.Center)
                || player.GetModPlayer<NaughtPlayer>().IsInUltimate
            )
        )
            playerQueued = QueuePlayer(player, shader);
        Rectangle screen = new(
            (int)Main.screenPosition.X,
            (int)Main.screenPosition.Y,
            Main.screenWidth,
            Main.screenHeight
        );
        foreach (NPC npc in Main.npc)
            QueueNpc(npc, screen, shader);
    }

    private static bool QueuePlayer(Player player, Effect shader) =>
        ChrysosEntityShaderChainSystem.QueueEntity(
            new(
                PlayerKey,
                _ => CapturePlayer(player),
                new[] { shader },
                (effect, _) => Configure(effect, "AcheronPhaseTech", 1f),
                SelfManagedBatch: true
            )
        );

    private static void CapturePlayer(Player player)
    {
        capturing = true;
        try
        {
            Main.PlayerRenderer.DrawPlayer(
                Main.Camera,
                player,
                player.position,
                player.fullRotation,
                player.fullRotationOrigin
            );
        }
        finally
        {
            capturing = false;
        }
    }

    private static void QueueNpc(NPC npc, Rectangle screen, Effect shader)
    {
        if (
            !npc.active
            || !npc.Hitbox.Intersects(screen)
            || npc.type <= NPCID.None
            || npc.type >= TextureAssets.Npc.Length
        )
            return;
        bool withered = CrimsonKnotGlobalNpc.TryGetWitheredRiverVisualState(
            npc,
            out float fade,
            out _,
            out _
        );
        NPC anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(npc) ?? npc;
        bool highKnot =
            anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var data)
            && data.CrimsonKnotStacks >= WeepEntityChainTuning.HighKnotStacks;
        if (!withered && !highKnot)
            return;
        float strength = highKnot
            ? System.Math.Max(fade, WeepEntityChainTuning.KnotStrength)
            : fade;
        if (
            ChrysosEntityShaderChainSystem.QueueEntity(
                new(
                    NpcKey(npc.whoAmI),
                    batch => CaptureNpc(batch, npc),
                    new[] { shader },
                    (effect, _) => Configure(effect, "WitheredKnotTech", strength)
                )
            )
        )
            Npcs.Add(npc.whoAmI);
    }

    private static void CaptureNpc(SpriteBatch batch, NPC npc)
    {
        Texture2D texture = TextureAssets.Npc[npc.type].Value;
        Rectangle frame = npc.frame.Width > 0 && npc.frame.Height > 0 ? npc.frame : texture.Bounds;
        batch.Draw(
            texture,
            npc.Center - Main.screenPosition,
            frame,
            Color.White,
            npc.rotation,
            frame.Size() * 0.5f,
            npc.scale,
            npc.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None,
            0f
        );
    }

    private static void Configure(Effect effect, string technique, float strength)
    {
        effect.CurrentTechnique = effect.Techniques[technique];
        effect
            .Parameters["uTexelSize"]
            ?.SetValue(new Vector2(1f / Main.screenWidth, 1f / Main.screenHeight));
        effect.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        effect.Parameters["uStrength"]?.SetValue(strength);
    }

    private static string NpcKey(int index) => $"Weep.Entity.Npc.{index}";

    private static void DrawNpcs(On_Main.orig_DrawNPCs orig, Main self, bool behindTiles)
    {
        orig(self, behindTiles);
        if (capturing || Main.gameMenu || Npcs.Count == 0)
            return;
        bool restarted = false;
        foreach (int index in Npcs)
        {
            NPC npc = Main.npc[index];
            if (
                !npc.active
                || npc.behindTiles != behindTiles
                || !ChrysosEntityShaderChainSystem.TryGetResult(
                    NpcKey(index),
                    out RenderTarget2D? target
                )
                || target is null
            )
                continue;
            if (!restarted)
            {
                Main.spriteBatch.End();
                BeginIdentityBatch();
                restarted = true;
            }
            Main.spriteBatch.Draw(target, Vector2.Zero, Color.White);
        }
        if (restarted)
        {
            Main.spriteBatch.End();
            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );
        }
    }

    private static void DrawPlayers(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main self)
    {
        orig(self);
        if (
            capturing
            || !playerQueued
            || Main.gameMenu
            || !ChrysosEntityShaderChainSystem.TryGetResult(PlayerKey, out RenderTarget2D? target)
            || target is null
        )
            return;
        BeginIdentityBatch();
        Main.spriteBatch.Draw(target, Vector2.Zero, Color.White);
        Main.spriteBatch.End();
    }

    private static void BeginIdentityBatch() =>
        Main.spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
}
