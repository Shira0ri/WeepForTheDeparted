using System;
using System.Globalization;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    internal bool KnotVisualInitialized;
    internal ulong KnotVisualLastTick;
    internal int KnotVisualStacks;
    internal int KnotPrimaryFlashTimer;
    internal int KnotStackPulseTimer;
    internal KnotVisualMode KnotVisualState;

    internal void ResetKnotVisualState()
    {
        KnotVisualInitialized = false;
        KnotVisualLastTick = 0;
        KnotVisualStacks = 0;
        KnotPrimaryFlashTimer = 0;
        KnotStackPulseTimer = 0;
        KnotVisualState = KnotVisualMode.Purple;
    }

    public static void DrawAllKnots(SpriteBatch spriteBatch, Vector2 screenPos)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (Main.gameMenu || Main.dedServ)
            return;

        RestoreLeakedWitherBatch(spriteBatch);
        var outerBatch = ChrysosSpriteBatchSnapshot.Capture(spriteBatch);
        bool startedBatch = !outerBatch.BeginCalled;
        if (startedBatch)
            BeginDefaultKnotBatch(spriteBatch);

        try
        {
            var screenRect = BuildKnotScreenRect(screenPos);
            int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();
            NPC? primaryAnchor = ResolvePresentedPrimaryAnchor(out bool presentedUltimate);
            for (int i = 0; i < Main.maxNPCs; i++)
                DrawIndicatorsForAnchor(
                    Main.npc[i],
                    spriteBatch,
                    screenPos,
                    screenRect,
                    crucibleDebuffType,
                    presentedUltimate,
                    primaryAnchor
                );
            CrimsonKnotTransferBeam.DrawClientBeams(spriteBatch, screenPos, presentedUltimate);
        }
        finally
        {
            if (startedBatch)
                spriteBatch.End();
        }
    }

    private static void BeginDefaultKnotBatch(SpriteBatch spriteBatch)
    {
        witherShaderActive = false;
        witherShaderNpcIndex = -1;
        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
    }

    private static void DrawIndicatorsForAnchor(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Rectangle screenRect,
        int crucibleDebuffType,
        bool presentedUltimate,
        NPC? primaryAnchor
    )
    {
        if (!npc.active)
            return;

        NPC? anchor = ResolveKnotAnchor(npc);
        if (
            anchor == null
            || anchor.whoAmI != npc.whoAmI
            || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
        )
            return;

        bool hasMarionette = knotData.MarionetteTetherCount > 0;
        bool hasCrucible = knotData.CrucibleOverlapCount > 0 || anchor.HasBuff(crucibleDebuffType);
        bool hasWithered =
            knotData.WitheredRiverVisualFade > 0.02f || HasWitheredRiverDebuff(anchor);
        bool hasKnot = knotData.CrimsonKnotStacks > 0;
        if (!hasMarionette && !hasCrucible && !hasWithered && !hasKnot)
            return;

        NPC drawTarget = ResolveIndicatorDrawTarget(anchor, screenPos, screenRect);
        bool isBoss = IsKnotBoss(drawTarget);
        if (!isBoss && !drawTarget.Hitbox.Intersects(screenRect))
            return;

        if (hasWithered)
            DrawWitheredRiverIndicator(drawTarget, spriteBatch, screenPos, knotData);
        if (hasMarionette)
            DrawMarionetteBindIndicator(
                drawTarget,
                spriteBatch,
                screenPos,
                knotData.MarionetteTetherCount
            );
        if (hasCrucible)
            DrawCrucibleBrandIndicator(drawTarget, spriteBatch, screenPos, knotData);
        if (hasKnot)
            DrawKnotDirect(
                drawTarget,
                spriteBatch,
                screenPos,
                presentedUltimate,
                primaryAnchor != null && primaryAnchor.whoAmI == anchor.whoAmI
            );
    }

    internal static NPC ResolveIndicatorDrawTarget(
        NPC anchor,
        Vector2 screenPos,
        Rectangle screenRect
    )
    {
        if (
            (anchor.realLife >= 0 || anchor.aiStyle == NPCAIStyleID.Worm)
            && !anchor.Hitbox.Intersects(screenRect)
        )
            return FindBestVisibleSegment(anchor, screenPos) ?? anchor;
        return anchor;
    }

    internal static bool IsUltPresented() => ResolvePresentedPrimaryAnchor(out bool u) != null || u;

    private static NPC? ResolvePresentedPrimaryAnchor(out bool presentedUltimate)
    {
        presentedUltimate = false;
        if (Main.dedServ || Main.LocalPlayer is not { active: true })
            return null;

        int casterSlot = DomainNet.SelectedCaster;
        if ((uint)casterSlot >= Main.maxPlayers)
            casterSlot = Main.myPlayer;
        if ((uint)casterSlot >= Main.maxPlayers)
            return null;

        Player caster = Main.player[casterSlot];
        if (caster is not { active: true, dead: false } || !DomainNet.CanPresent(caster))
            return null;

        NaughtPlayer naught = caster.GetModPlayer<NaughtPlayer>();
        if (!naught.IsUltVisualActive)
            return null;

        SlashedDreamUltimate? ultimate = naught.FindActiveUltimate();
        if (ultimate == null)
            return null;

        presentedUltimate = true;
        NPC? primary = ultimate.FindPrimaryTarget();
        return primary == null ? null : ResolveKnotAnchor(primary);
    }

    public static void DrawKnotDirect(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos)
    {
        NPC? primaryAnchor = ResolvePresentedPrimaryAnchor(out bool presentedUltimate);
        NPC? anchor = ResolveKnotAnchor(npc);
        DrawKnotDirect(
            npc,
            spriteBatch,
            screenPos,
            presentedUltimate,
            primaryAnchor != null && anchor != null && primaryAnchor.whoAmI == anchor.whoAmI
        );
    }

    private static void DrawKnotDirect(
        NPC npc,
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        bool presentedUltimate,
        bool isPresentedPrimary
    )
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (Main.dedServ || npc == null || !npc.active)
            return;

        NPC? anchor = ResolveKnotAnchor(npc);
        if (anchor == null || !anchor.active)
            return;

        CrimsonKnotGlobalNpc knotData = anchor.GetGlobalNPC<CrimsonKnotGlobalNpc>();
        if (knotData.CrimsonKnotStacks <= 0)
            return;

        KnotVisualMode mode = KnotVisualPolicy.ResolveMode(presentedUltimate, isPresentedPrimary);
        string texturePath = KnotVisualPolicy.GetTexturePath(mode);
        Asset<Texture2D> knotAsset = ModContent.Request<Texture2D>(
            texturePath,
            AssetRequestMode.AsyncLoad
        );
        if (!knotAsset.IsLoaded)
            return;
        Texture2D knotTex = knotAsset.Value;
        Vector2 drawPos = ComputeKnotDrawPosition(npc, screenPos, out bool isBoss);
        float scale = ComputeKnotDrawScale(knotTex, isBoss);
        float pulse = KnotVisualPolicy.Pulse(
            knotData.KnotStackPulseTimer,
            CrimsonKnotVisualTuning.StackPulseTicks
        );
        float flash = KnotVisualPolicy.Pulse(
            knotData.KnotPrimaryFlashTimer,
            CrimsonKnotVisualTuning.PrimaryFlashTicks
        );
        DrawKnotSprite(spriteBatch, knotTex, drawPos, scale, pulse, flash, mode);
        DrawKnotStackCount(spriteBatch, drawPos, knotData.CrimsonKnotStacks, mode, pulse);
    }

    private void UpdateKnotVisualState(NPC npc)
    {
        NPC? anchor = ResolveKnotAnchor(npc);
        if (anchor == null || anchor.whoAmI != npc.whoAmI)
            return;

        if (CrimsonKnotStacks <= 0)
        {
            ResetKnotVisualState();
            return;
        }

        NPC? primaryAnchor = ResolvePresentedPrimaryAnchor(out bool presentedUltimate);
        bool isPresentedPrimary = primaryAnchor != null && primaryAnchor.whoAmI == anchor.whoAmI;
        KnotVisualMode mode = KnotVisualPolicy.ResolveMode(presentedUltimate, isPresentedPrimary);
        TrackKnotVisualFeedback(this, mode, CrimsonKnotStacks, presentedUltimate);
    }

    private static void TrackKnotVisualFeedback(
        CrimsonKnotGlobalNpc knotData,
        KnotVisualMode mode,
        int stacks,
        bool presentedUltimate
    )
    {
        ulong now = Main.GameUpdateCount;
        if (knotData.KnotVisualInitialized && knotData.KnotVisualLastTick == now)
            return;

        int elapsed = (int)Math.Min(now - knotData.KnotVisualLastTick, int.MaxValue);
        knotData.KnotVisualLastTick = now;
        if (!knotData.KnotVisualInitialized)
        {
            knotData.KnotVisualInitialized = true;
            knotData.KnotVisualState = mode;
            knotData.KnotVisualStacks = stacks;
            return;
        }

        knotData.KnotPrimaryFlashTimer = KnotVisualPolicy.AdvancePrimaryFlash(
            knotData.KnotPrimaryFlashTimer,
            elapsed,
            presentedUltimate
        );
        knotData.KnotStackPulseTimer = Math.Max(0, knotData.KnotStackPulseTimer - elapsed);
        if (
            KnotVisualPolicy.ShouldFlashPrimaryTransition(
                knotData.KnotVisualState,
                mode,
                presentedUltimate
            )
        )
            knotData.KnotPrimaryFlashTimer = CrimsonKnotVisualTuning.PrimaryFlashTicks;
        if (knotData.KnotVisualStacks != stacks)
            knotData.KnotStackPulseTimer = CrimsonKnotVisualTuning.StackPulseTicks;
        knotData.KnotVisualState = mode;
        knotData.KnotVisualStacks = stacks;
    }

    internal static Rectangle BuildKnotScreenRect(Vector2 screenPos) =>
        new(
            (int)screenPos.X - CrimsonKnotVisualTuning.ScreenRectPadding,
            (int)screenPos.Y - CrimsonKnotVisualTuning.ScreenRectPadding,
            Main.screenWidth + CrimsonKnotVisualTuning.ScreenRectPadding * 2,
            Main.screenHeight + CrimsonKnotVisualTuning.ScreenRectPadding * 2
        );

    internal static bool IsKnotBoss(NPC npc) =>
        npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] || npc.realLife >= 0;

    internal static Vector2 ComputeAnchorWorldPosition(NPC anchor, out bool isBoss)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        if (Main.dedServ || Main.screenWidth <= 0 || Main.screenHeight <= 0)
        {
            isBoss = IsKnotBoss(anchor);
            return KnotVisualPolicy.ComputeUnclampedWorldPosition(anchor.Center, anchor.height);
        }

        Vector2 screenPos = Main.screenPosition;
        NPC drawTarget = ResolveIndicatorDrawTarget(
            anchor,
            screenPos,
            BuildKnotScreenRect(screenPos)
        );
        return ComputeKnotDrawPosition(drawTarget, screenPos, out isBoss) + screenPos;
    }

    internal static Vector2 ComputeKnotWorldPosition(NPC npc, out bool isBoss)
    {
        ArgumentNullException.ThrowIfNull(npc);
        return ComputeAnchorWorldPosition(ResolveKnotAnchor(npc) ?? npc, out isBoss);
    }

    internal static Vector2 ComputeKnotDrawPosition(NPC npc, Vector2 screenPos, out bool isBoss)
    {
        Vector2 drawPos =
            KnotVisualPolicy.ComputeUnclampedWorldPosition(npc.Center, npc.height) - screenPos;
        isBoss = IsKnotBoss(npc);
        if (isBoss)
            drawPos = KnotVisualPolicy.ClampBossDrawPosition(
                drawPos,
                Main.screenWidth,
                Main.screenHeight
            );
        return drawPos;
    }

    private static float ComputeKnotDrawScale(Texture2D knotTex, bool isBoss)
    {
        float scale = CrimsonKnotVisualTuning.DisplaySize / knotTex.Width;
        return isBoss ? scale * CrimsonKnotVisualTuning.BossScale : scale;
    }

    private static void DrawKnotSprite(
        SpriteBatch spriteBatch,
        Texture2D knotTex,
        Vector2 drawPos,
        float scale,
        float pulse,
        float flash,
        KnotVisualMode mode
    )
    {
        Effect? knotShader = ShaderLoader.CrimsonKnotShader;
        if (knotShader != null)
            ShaderLoader.ConfigureCrimsonKnotShader(
                knotShader,
                pulse,
                flash,
                KnotVisualPolicy.GlowColor(mode)
            );

        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            knotShader != null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            knotShader
        );
        if (!scope.IsValid)
            return;
        spriteBatch.Draw(
            knotTex,
            drawPos,
            null,
            Color.White * CrimsonKnotVisualTuning.SpriteOpacity,
            0f,
            knotTex.Size() * 0.5f,
            scale,
            SpriteEffects.None,
            0f
        );
    }

    private static void DrawKnotStackCount(
        SpriteBatch spriteBatch,
        Vector2 drawPos,
        int stacks,
        KnotVisualMode mode,
        float pulse
    )
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        if (font == null)
            return;

        string stackStr = stacks.ToString(CultureInfo.InvariantCulture);
        Vector2 textDrawPos =
            drawPos
            + CrimsonKnotVisualTuning.StackCountOffset
            - font.MeasureString(stackStr) * 0.5f;
        Color glowColor =
            KnotVisualPolicy.GlowColor(mode)
            * MathHelper.Clamp(CrimsonKnotVisualTuning.StackGlowBaseAlpha + pulse, 0f, 1f);
        Utils.DrawBorderStringFourWay(
            spriteBatch,
            font,
            stackStr,
            textDrawPos.X,
            textDrawPos.Y,
            Color.White,
            glowColor,
            Vector2.Zero,
            1.0f
        );
    }
}
