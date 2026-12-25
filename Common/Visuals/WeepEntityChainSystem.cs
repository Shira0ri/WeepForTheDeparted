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
        On_Main.DrawNPCs += DrawNpcs;
        On_Main.DrawPlayers_AfterProjectiles += DrawPlayers;
    }

    public override void Unload()
    {
        On_Main.DrawNPCs -= DrawNpcs;
        On_Main.DrawPlayers_AfterProjectiles -= DrawPlayers;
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
        if (Main.gameMenu || ShaderLoader.EntityChainShader is not { IsDisposed: false } shader)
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
        if (npc.type <= NPCID.None || npc.type >= TextureAssets.Npc.Length)
            return;
        var asset = TextureAssets.Npc[npc.type];
        if (asset is null)
            return;
        if (!asset.IsLoaded)
            Main.instance?.LoadNPC(npc.type);
        Texture2D? texture = asset.Value;
        if (texture is null || texture.IsDisposed)
            return;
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
        if (effect.IsDisposed)
            return;
        EffectTechnique? tech = effect.Techniques[technique];
        if (tech is not null)
            effect.CurrentTechnique = tech;
        if (Main.screenWidth > 0 && Main.screenHeight > 0)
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
        if (
            capturing
            || Main.gameMenu
            || Npcs.Count == 0
            || Main.npc is null
            || Main.spriteBatch is not { IsDisposed: false } sb
        )
            return;
        bool restarted = false;
        ChrysosSpriteBatchSnapshot snapshot = default;
        try
        {
            foreach (int index in Npcs)
            {
                if ((uint)index >= (uint)Main.npc.Length)
                    continue;
                NPC npc = Main.npc[index];
                if (
                    !npc.active
                    || npc.behindTiles != behindTiles
                    || !ChrysosEntityShaderChainSystem.TryGetResult(
                        NpcKey(index),
                        out RenderTarget2D? target
                    )
                    || target is not { IsDisposed: false }
                )
                    continue;
                if (!restarted)
                {
                    snapshot = ChrysosSpriteBatchSnapshot.Capture(sb);
                    if (snapshot.BeginCalled)
                        sb.End();
                    try
                    {
                        BeginIdentityBatch();
                    }
                    catch
                    {
                        if (snapshot.BeginCalled && !sb.IsDisposed)
                            snapshot.Restore(sb);
                        throw;
                    }
                    restarted = true;
                }
                sb.Draw(target, Vector2.Zero, Color.White);
            }
        }
        finally
        {
            if (restarted && !sb.IsDisposed)
            {
                sb.End();
                snapshot.Restore(sb);
            }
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
            || target is not { IsDisposed: false }
        )
            return;
        using var scope = WeepSpriteBatchScope.Begin(
            Main.spriteBatch,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            transform: Matrix.Identity
        );
        if (!scope.IsValid)
            return;
        Main.spriteBatch.Draw(target, Vector2.Zero, Color.White);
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
