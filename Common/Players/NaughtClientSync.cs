using System;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Owned client-side presentation transition tracker, VFX/audio/draw helper, and buff-mirror
/// synchronizer for NaughtPlayer. Bridges NaughtPlayer to visual/buff leaves without adding
/// particle, shader, or buff-mirror edges to NaughtPlayer. Pure 0-cycle leaf.
/// </summary>
internal sealed class NaughtClientSync
{
    private int prevVoidPhasingTimer;
    private int prevVoidPhasingCooldown;
    private bool prevStillWaterReady;

    internal void Reset()
    {
        prevVoidPhasingTimer = 0;
        prevVoidPhasingCooldown = 0;
        prevStillWaterReady = false;
    }

    internal void LatchVoidPhasingAndBurst(int owner, Vector2 mountedCenter, int voidPhasingTimer)
    {
        prevVoidPhasingTimer = voidPhasingTimer;
        SpawnVoidPhasingBurst(owner, mountedCenter);
    }

    internal static void ResetUltRenderSessionHealth() => Ult3DRenderHandle.ResetSessionHealth();

    internal static bool IsUltRenderHealthy => Ult3DRenderHandle.IsUltShaderAndRenderHealthy;

    internal static bool IsGhostDrawPassActive(Player drawPlayer) =>
        NihilityAfterimageRenderer.IsGhostPassActive(drawPlayer);

    internal static void PlayRedOniOpenerSound(Vector2 pos)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.25f, Volume = 0.8f }, pos);
    }

    internal static void PlayOctoboltCycleRewardSound(Vector2 pos)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.65f, Pitch = 0.35f }, pos);
    }

    internal static void PlaySlashedDreamFullSound(Vector2 pos)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.85f, Pitch = 0.15f }, pos);
    }

    internal static void SpawnStillWaterBreakFx(int owner, Vector2 center, Vector2 mountedCenter)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.25f, Volume = 0.55f }, center);
        for (int i = 0; i < 8; i++)
        {
            float ang = MathHelper.TwoPi * i / 8f + Main.rand.NextFloat(-0.2f, 0.2f);
            Vector2 dir = ang.ToRotationVector2();
            Color col = i % 2 == 0 ? new Color(140, 220, 255) : new Color(195, 165, 255);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                mountedCenter + dir * 8f,
                dir * Main.rand.NextFloat(2.5f, 4.5f),
                col,
                0.65f
            );
        }
    }

    internal static void SpawnPassiveDreamSparks(int playerSlot, Vector2 center)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < 6; i++)
        {
            Vector2 dir = Main.rand.NextVector2CircularEdge(1f, 1f);
            Color col = i % 2 == 0 ? new Color(185, 65, 255) : new Color(245, 35, 75);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                playerSlot,
                center + dir * 10f,
                dir * Main.rand.NextFloat(1.8f, 3.8f),
                col,
                0.72f
            );
        }
    }

    internal static void SpawnWitheredRiverApplyBurst(int owner, Vector2 center, bool isFirstApply)
    {
        if (Main.dedServ)
            return;

        int sparkCount = isFirstApply ? 9 : 5;
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(4.2f, 4.2f) + new Vector2(0f, 0.8f);
            Color col = i % 3 == 0 ? new Color(215, 195, 200) : new Color(215, 32, 60);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                center,
                vel,
                col,
                isFirstApply ? 0.85f : 0.70f
            );
        }

        int petalCount = isFirstApply ? 3 : 1;
        for (int p = 0; p < petalCount; p++)
        {
            Vector2 pVel = Main.rand.NextVector2Circular(2.6f, 2.2f) + Vector2.UnitY * 0.9f;
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                owner,
                center,
                pVel,
                new Color(185, 32, 54, 215),
                0.78f
            );
        }
    }

    internal static void ApplyUltPlayerProjection(
        ref PlayerDrawSet drawInfo,
        Vector2 mountedCenter,
        UltCoord3D playerPos3D,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        float widthScale,
        float squashY,
        Vector2 stretchDir2D,
        float stretchAmount,
        float leanShear,
        float bodyTilt
    )
    {
        Vector2 sourceCenterScreen = mountedCenter - Main.screenPosition;
        Vector2 targetWorld = Ult3DProjection.Project(
            playerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            out float perspScale
        );
        Ult3DProjection.ComputeAnisotropicScale(
            perspScale,
            widthScale,
            squashY,
            stretchDir2D,
            stretchAmount,
            out float scaleX,
            out float scaleY
        );

        float farFactor = MathHelper.Clamp(-playerPos3D.Z / 340f, 0f, 1f);
        var depthTint = Color.Lerp(Color.White, new Color(155, 108, 138), farFactor * 0.55f);
        Ult3DProjection.TransformPlayerDrawData(
            ref drawInfo,
            sourceCenterScreen,
            targetWorld - Main.screenPosition,
            scaleX,
            scaleY,
            leanShear,
            bodyTilt,
            depthTint,
            tintStrength: 0f,
            alpha: 1f,
            minOpaqueFloor: 0.72f
        );
    }

    internal static void ApplyVoidPhasingTint(ref PlayerDrawSet drawInfo, int voidPhasingTimer)
    {
        float pulse = 0.38f + MathF.Sin(Main.GlobalTimeWrappedHourly * 14f) * 0.06f;
        float alpha =
            voidPhasingTimer < 15 ? MathHelper.Lerp(1f, pulse, voidPhasingTimer / 15f) : pulse;
        var ghostTint = new Color(175, 115, 255);
        float tintStrength =
            voidPhasingTimer < 15 ? MathHelper.Lerp(0f, 0.45f, voidPhasingTimer / 15f) : 0.45f;

        for (int i = 0; i < drawInfo.DrawDataCache.Count; i++)
        {
            DrawData data = drawInfo.DrawDataCache[i];
            Color src = data.color;
            var blended = Color.Lerp(src, ghostTint, tintStrength);
            blended.A = src.A;
            data.color = blended * alpha;
            drawInfo.DrawDataCache[i] = data;
        }
    }

    internal static void SyncLocalBuffMirrors(
        Player player,
        bool timeStopFrozen,
        int voidPhasingCooldown,
        bool emancipatorActive,
        int emancipatorCritBuffTimer,
        bool siphonActive,
        int siphonMoveSpeedTimer,
        bool stillWaterActive
    )
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer)
            return;

        bool alive = player.active && !player.dead && !player.ghost;

        int rainleafTicks = 0;
        if (voidPhasingCooldown > 0)
            rainleafTicks = timeStopFrozen ? Math.Max(2, voidPhasingCooldown) : voidPhasingCooldown;
        ChrysosBuffMirrorHelper.SyncLocalBuff(
            player,
            ModContent.BuffType<RainleafCooldownBuff>(),
            alive && rainleafTicks > 0,
            rainleafTicks
        );

        int emancipatorTicks = emancipatorActive ? Math.Max(2, emancipatorCritBuffTimer) : 0;
        ChrysosBuffMirrorHelper.SyncLocalBuff(
            player,
            ModContent.BuffType<EmancipatorWillBuff>(),
            alive && emancipatorTicks > 0,
            emancipatorTicks
        );

        int siphonTicks = siphonActive ? Math.Max(2, siphonMoveSpeedTimer) : 0;
        ChrysosBuffMirrorHelper.SyncLocalBuff(
            player,
            ModContent.BuffType<SiphonHasteBuff>(),
            alive && siphonTicks > 0,
            siphonTicks
        );

        ChrysosBuffMirrorHelper.SyncLocalBuff(
            player,
            ModContent.BuffType<StillWaterFocusBuff>(),
            alive && stillWaterActive,
            2
        );
    }

    internal void UpdateAmbientEffects(
        Player player,
        bool timeStopFrozen,
        bool isInUltimate,
        bool hasRainleafPhasing,
        int voidPhasingTimer,
        int voidPhasingCooldown,
        bool stillWaterReady,
        bool hasEmancipatorWill,
        int emancipatorCritBuffTimer,
        bool hasDepartedSiphon,
        int siphonMoveSpeedTimer,
        bool hasFleetingStep,
        int fleetingStepSlowTimer
    )
    {
        if (
            Main.netMode == NetmodeID.MultiplayerClient
            && prevVoidPhasingTimer == 0
            && voidPhasingTimer > 0
        )
            SpawnVoidPhasingBurst(player.whoAmI, player.MountedCenter);
        prevVoidPhasingTimer = voidPhasingTimer;

        if (voidPhasingTimer > 0 && voidPhasingTimer % 4 == 0)
            SpawnVoidPhasingSpark(player.whoAmI, player.MountedCenter, player.velocity);

        bool isLocal = player.whoAmI == Main.myPlayer;
        if (
            isLocal
            && prevVoidPhasingCooldown > 0
            && voidPhasingCooldown == 0
            && hasRainleafPhasing
        )
            PlayRainleafReadySound(player.Center);
        prevVoidPhasingCooldown = voidPhasingCooldown;

        if (
            isLocal
            && !prevStillWaterReady
            && stillWaterReady
            && !isInUltimate
            && player.active
            && !player.dead
            && !player.ghost
        )
            SpawnStillWaterReadyFx(player.whoAmI, player.Center, player.MountedCenter);
        prevStillWaterReady = stillWaterReady;

        if (!isLocal || !player.active || player.dead || player.ghost || timeStopFrozen)
            return;

        SpawnLocalCharmAmbientParticles(
            player.whoAmI,
            player.MountedCenter,
            player.velocity,
            isInUltimate,
            hasEmancipatorWill,
            emancipatorCritBuffTimer,
            hasDepartedSiphon,
            siphonMoveSpeedTimer,
            hasFleetingStep,
            fleetingStepSlowTimer
        );
    }

    private static void PlayRainleafReadySound(Vector2 center)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = 0.25f, Volume = 0.65f }, center);
    }

    private static void SpawnVoidPhasingBurst(int owner, Vector2 mountedCenter)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < 16; i++)
        {
            float ang = MathHelper.TwoPi * i / 16f + Main.rand.NextFloat(-0.12f, 0.12f);
            Vector2 dir = ang.ToRotationVector2();
            Color sparkCol = i % 2 == 0 ? new Color(185, 95, 255) : new Color(255, 65, 110);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                mountedCenter + dir * 10f,
                dir * Main.rand.NextFloat(3.5f, 7.5f),
                sparkCol,
                0.9f
            );
        }

        for (int i = 0; i < 8; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(3.2f, 3.2f) + new Vector2(0f, -1.0f);
            Color petalCol = Main.rand.NextBool()
                ? new Color(210, 120, 255, 225)
                : new Color(245, 45, 85, 225);
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                owner,
                mountedCenter + Main.rand.NextVector2Circular(16f, 22f),
                vel,
                petalCol,
                0.75f
            );
        }
    }

    private static void SpawnVoidPhasingSpark(
        int owner,
        Vector2 mountedCenter,
        Vector2 playerVelocity
    )
    {
        if (Main.dedServ)
            return;

        Vector2 offset = Main.rand.NextVector2Circular(14f, 20f);
        Vector2 vel = -playerVelocity * 0.25f + Main.rand.NextVector2Circular(0.8f, 0.8f);
        Color col = Main.rand.NextBool()
            ? new Color(185, 95, 255, 210)
            : new Color(245, 55, 110, 200);
        WeepParticles.SpawnNaught<VoidSparkPrt>(owner, mountedCenter + offset, vel, col, 0.7f);
    }

    private static void SpawnStillWaterReadyFx(int owner, Vector2 center, Vector2 mountedCenter)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.55f }, center);
        for (int i = 0; i < 12; i++)
        {
            float ang = MathHelper.TwoPi * i / 12f;
            Vector2 dir = ang.ToRotationVector2();
            Color col = i % 2 == 0 ? new Color(150, 230, 255) : new Color(210, 175, 255);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                mountedCenter + dir * 10f,
                dir * 3.2f,
                col,
                0.70f
            );
        }
    }

    private static void SpawnLocalCharmAmbientParticles(
        int owner,
        Vector2 mountedCenter,
        Vector2 playerVelocity,
        bool isInUltimate,
        bool hasEmancipatorWill,
        int emancipatorCritBuffTimer,
        bool hasDepartedSiphon,
        int siphonMoveSpeedTimer,
        bool hasFleetingStep,
        int fleetingStepSlowTimer
    )
    {
        if (Main.dedServ)
            return;

        if (
            hasEmancipatorWill
            && emancipatorCritBuffTimer > 0
            && !isInUltimate
            && emancipatorCritBuffTimer % 10 == 0
        )
        {
            Vector2 offset = Main.rand.NextVector2Circular(26f, 34f);
            var vel = new Vector2(
                Main.rand.NextFloat(-0.4f, 0.4f),
                Main.rand.NextFloat(-1.4f, -0.5f)
            );
            Color col = Main.rand.NextBool() ? new Color(255, 45, 75) : new Color(255, 195, 75);
            WeepParticles.SpawnNaught<VoidSparkPrt>(owner, mountedCenter + offset, vel, col, 0.58f);
        }

        if (
            hasDepartedSiphon
            && siphonMoveSpeedTimer > 0
            && !isInUltimate
            && playerVelocity.LengthSquared() > 4f
            && siphonMoveSpeedTimer % 5 == 0
        )
        {
            Vector2 offset = Main.rand.NextVector2Circular(12f, 16f);
            Vector2 vel = -playerVelocity * 0.2f + Main.rand.NextVector2Circular(0.6f, 0.6f);
            Color col = Main.rand.NextBool()
                ? new Color(255, 75, 115, 220)
                : new Color(235, 30, 65, 210);
            WeepParticles.SpawnNaught<VoidSparkPrt>(owner, mountedCenter + offset, vel, col, 0.65f);
        }

        if (hasFleetingStep && fleetingStepSlowTimer > 0 && fleetingStepSlowTimer % 8 == 0)
        {
            Vector2 offset = Main.rand.NextVector2Circular(34f, 38f);
            var vel = new Vector2(
                Main.rand.NextFloat(-0.6f, 0.6f),
                Main.rand.NextFloat(-1.2f, -0.3f)
            );
            Color col = Main.rand.NextBool()
                ? new Color(238, 26, 56, 220)
                : new Color(185, 45, 255, 210);
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                owner,
                mountedCenter + offset,
                vel,
                col,
                0.65f
            );
        }
    }
}
