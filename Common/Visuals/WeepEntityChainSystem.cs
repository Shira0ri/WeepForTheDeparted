using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class WeepEntityChainSystem : ModSystem
{
    private const string PlayerKey = "Weep.Entity.Player";

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct NpcCaptureSnapshot(
        int TypeId,
        Vector2 Center,
        float Rotation,
        float Scale,
        Rectangle Frame,
        SpriteEffects Effects
    );

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct QueuedNpc(int Index, int Type);

    private static readonly List<QueuedNpc> Npcs = new();
    private static Effect? _cachedShader;
    private static Effect[]? _cachedPassArray;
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
        _cachedShader = null;
        _cachedPassArray = null;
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
        if (
            Main.dedServ
            || Main.gameMenu
            || ShaderLoader.EntityChainShader is not { IsDisposed: false } shader
        )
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
        Rectangle screen = ComputeWorldBounds(
            Main.screenPosition,
            Main.screenWidth,
            Main.screenHeight,
            Main.GameViewMatrix.TransformationMatrix
        );
        foreach (NPC npc in Main.ActiveNPCs)
            QueueNpc(npc, screen, shader);
    }

    private static Effect[] GetPassArray(Effect shader)
    {
        if (!ReferenceEquals(_cachedShader, shader) || _cachedPassArray is null)
        {
            _cachedShader = shader;
            _cachedPassArray = [shader];
        }
        return _cachedPassArray;
    }

    internal static Rectangle ComputeWorldBounds(
        Vector2 screenPosition,
        int screenWidth,
        int screenHeight,
        Matrix transform
    )
    {
        if (screenWidth <= 0 || screenHeight <= 0)
            return Rectangle.Empty;

        if (MathF.Abs(transform.Determinant()) <= 1e-6f)
            return new Rectangle(
                (int)screenPosition.X,
                (int)screenPosition.Y,
                screenWidth,
                screenHeight
            );

        var inverse = Matrix.Invert(transform);
        Vector2 c0 = Vector2.Transform(Vector2.Zero, inverse) + screenPosition;
        Vector2 c1 = Vector2.Transform(new Vector2(screenWidth, 0f), inverse) + screenPosition;
        Vector2 c2 = Vector2.Transform(new Vector2(0f, screenHeight), inverse) + screenPosition;
        Vector2 c3 =
            Vector2.Transform(new Vector2(screenWidth, screenHeight), inverse) + screenPosition;
        float minX = MathF.Min(MathF.Min(c0.X, c1.X), MathF.Min(c2.X, c3.X));
        float maxX = MathF.Max(MathF.Max(c0.X, c1.X), MathF.Max(c2.X, c3.X));
        float minY = MathF.Min(MathF.Min(c0.Y, c1.Y), MathF.Min(c2.Y, c3.Y));
        float maxY = MathF.Max(MathF.Max(c0.Y, c1.Y), MathF.Max(c2.Y, c3.Y));
        return new Rectangle(
            (int)MathF.Floor(minX),
            (int)MathF.Floor(minY),
            Math.Max(1, (int)MathF.Ceiling(maxX - minX)),
            Math.Max(1, (int)MathF.Ceiling(maxY - minY))
        );
    }

    private static bool QueuePlayer(Player player, Effect shader) =>
        ChrysosEntityShaderChainSystem.QueueEntity(
            new(
                PlayerKey,
                _ => CapturePlayer(player),
                GetPassArray(shader),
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
        var snapshot = new NpcCaptureSnapshot(
            npc.type,
            npc.Center,
            npc.rotation,
            npc.scale,
            npc.frame,
            npc.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None
        );
        if (
            ChrysosEntityShaderChainSystem.QueueEntity(
                new(
                    NpcKey(npc.whoAmI),
                    batch => CaptureNpc(batch, snapshot),
                    GetPassArray(shader),
                    (effect, _) => Configure(effect, "WitheredKnotTech", strength)
                )
            )
        )
            Npcs.Add(new(npc.whoAmI, npc.type));
    }

    private static void CaptureNpc(SpriteBatch batch, NpcCaptureSnapshot snapshot)
    {
        if (snapshot.TypeId <= NPCID.None || snapshot.TypeId >= TextureAssets.Npc.Length)
            return;
        var asset = TextureAssets.Npc[snapshot.TypeId];
        if (asset is null || !asset.IsLoaded)
            return;
        Texture2D? texture = asset.Value;
        if (texture is null || texture.IsDisposed)
            return;
        Rectangle frame =
            snapshot.Frame.Width > 0 && snapshot.Frame.Height > 0 ? snapshot.Frame : texture.Bounds;
        batch.Draw(
            texture,
            snapshot.Center - Main.screenPosition,
            frame,
            Color.White,
            snapshot.Rotation,
            frame.Size() * 0.5f,
            snapshot.Scale,
            snapshot.Effects,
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

    internal static bool ShouldSkipChainDraw(
        bool dismembered,
        bool active,
        bool behindTilesMatches
    ) => dismembered || !active || !behindTilesMatches;

    private static string NpcKey(int index) => $"Weep.Entity.Npc.{index}";

    private static void DrawNpcs(On_Main.orig_DrawNPCs orig, Main self, bool behindTiles)
    {
        orig(self, behindTiles);
        if (
            Main.dedServ
            || capturing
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
            foreach (QueuedNpc entry in Npcs)
            {
                if ((uint)entry.Index >= (uint)Main.npc.Length)
                    continue;
                NPC npc = Main.npc[entry.Index];
                if (
                    npc.type != entry.Type
                    || ShouldSkipChainDraw(
                        NihilityDismemberNpc.CanTakeOverDraw(npc),
                        npc.active,
                        npc.behindTiles == behindTiles
                    )
                    || !ChrysosEntityShaderChainSystem.TryGetResult(
                        NpcKey(entry.Index),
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
            Main.dedServ
            || capturing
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
