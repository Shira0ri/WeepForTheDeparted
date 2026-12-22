using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void Cue(byte cue, byte variant = 0)
    {
        if (Owner is not { } owner)
            return;
        WeepCueRouter.Emit(
            owner.GetModPlayer<NaughtPlayer>(),
            (WeepCueId)cue,
            owner.Center,
            CastId,
            variant
        );
    }

    private ushort seamTarget = ushort.MaxValue;
    private uint seamGeneration;
    private Vector2 finisherFocal;

    private void BeginSinglePlayerFracture(Vector2 position, NPC? target)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Owner == null)
            return;
        finisherFocal = position;
        ScreenBreakFinisherSystem.BeginFracture(
            Owner.whoAmI,
            position,
            target == null ? ushort.MaxValue : (ushort)target.whoAmI,
            target?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0,
            0f
        );
    }

    private void UpdateFinisherProgress()
    {
        if (Owner == null || Main.dedServ)
            return;
        float progress = isSheathing
            ? MathHelper.Clamp(sheathTimer / (float)SheathSlideDuration, 0f, 1f)
            : 0f;
        ScreenBreakFinisherSystem.UpdateProgress(
            Owner.whoAmI,
            progress,
            finisherFocal,
            IsFastUltimateEnabled
        );
    }

    private void SendImpact(byte cue, byte variant, Vector2 position, NPC? target)
    {
        if (Main.netMode == NetmodeID.Server && Owner != null)
            WeepCueRouter.Emit(
                Owner.GetModPlayer<NaughtPlayer>(),
                (WeepCueId)cue,
                position,
                CastId,
                variant,
                target: target == null ? ushort.MaxValue : (ushort)target.whoAmI,
                targetGeneration: target?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0,
                impactSize: target == null ? Vector2.Zero : new Vector2(target.width, target.height)
            );
    }

    private void TrackLiveSeam()
    {
        NPC? target = seamTarget < Main.maxNPCs ? Main.npc[seamTarget] : null;
        if (
            target is not { active: true, life: > 0 }
            || target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration != seamGeneration
        )
        {
            target = FindPrimaryTarget();
            seamTarget = target == null ? ushort.MaxValue : (ushort)target.whoAmI;
            seamGeneration = target?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0;
        }
        Vector2 screenCenter =
            Main.screenWidth > 0 && Main.screenHeight > 0
                ? Main.screenPosition
                    + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f)
                : target?.Center ?? UltOrigin + new Vector2(LockedFacingDir * 160f, 0f);
        for (int i = 0; i < ActiveSeams.Count; i++)
        {
            var seam = ActiveSeams[i];
            if (!seam.PersistUntilSnap)
                continue;
            seam.WorldCenter = screenCenter;
            ActiveSeams[i] = seam;
        }
    }

    internal void PresentImpact(
        byte cue,
        byte variant,
        Vector2 position,
        ushort target,
        uint generation,
        Vector2 impactSize,
        bool cameraFeedback = true
    )
    {
        if (Owner == null || !(DomainNet.CanPresent(Owner) || Owner.whoAmI == Main.myPlayer))
            return;

        float angle = (cue, variant) switch
        {
            (8, 1) => MathHelper.ToRadians(LockedFacingDir > 0 ? 8f : 172f),
            (8, 2) => MathHelper.ToRadians(LockedFacingDir > 0 ? 26f : 154f),
            (9, 1) => LockedFacingDir > 0 ? 0.04f : MathHelper.Pi - 0.04f,
            (9, 2) => MathHelper.ToRadians(-146f),
            (9, 3) => MathHelper.ToRadians(34f),
            (10, _) => MathHelper.Pi,
            _ => 0f,
        };

        if (cue == 13)
        {
            ScreenBreakFinisherSystem.TriggerDetonation(Owner.whoAmI, finisherFocal);
            ActiveSeams.Clear();
            SpawnWaterRipple(new UltCoord3D(0f, WaterPlaneU, 0f), 220f, 26, 0.85f, true);
        }
        else if (cue is 8 or 9 or 10)
        {
            BeginCueFracture(cue, position, target, generation);
            PresentCleaveImpact(cue, variant, position, target, generation, angle);
            PresentRainbladeFlowerCue(cue, variant, position, target, generation, impactSize);
        }

        NihilityDomainSystem.AnomalyPulse = cue switch
        {
            8 => 0.36f,
            13 => 0.85f,
            _ => 1f,
        };
        float rainbladeFlash = variant == 3 ? 0.50f : 0.38f;
        NihilityDomainSystem.NegativeFlash = cue switch
        {
            10 => 1f,
            9 => rainbladeFlash,
            _ => 0f,
        };
        if (cameraFeedback && Owner.whoAmI == Main.myPlayer)
        {
            NaughtPlayer naught = Owner.GetModPlayer<NaughtPlayer>();
            naught.AddUltCameraRecoil(new Vector2(LockedFacingDir * (cue == 8 ? 4.5f : 14f), 2f));
            float zoomPunch = cue switch
            {
                10 => -0.56f,
                8 => -0.08f,
                _ => -0.28f,
            };
            naught.PunchUltCameraZoom(zoomPunch);
        }
    }

    private void BeginCueFracture(byte cue, Vector2 position, ushort target, uint generation)
    {
        if (cue != 10 || Owner == null)
            return;
        finisherFocal = position;
        ScreenBreakFinisherSystem.BeginFracture(Owner.whoAmI, position, target, generation, 0f);
    }

    private void PresentRainbladeFlowerCue(
        byte cue,
        byte variant,
        Vector2 position,
        ushort target,
        uint generation,
        Vector2 impactSize
    )
    {
        if (Owner == null)
            return;
        RainbladeFlowerSystem.SpawnFromImpactCue(
            cue,
            variant,
            Owner.whoAmI,
            position,
            target,
            generation,
            impactSize,
            IsFastUltimateEnabled ? ScaleUltTicks(5, minTicks: 1) / 5f : 1f,
            IsFastUltimateEnabled ? ScaleUltTicks(36, minTicks: 2) / 36f : 1f
        );
    }

    private void PresentCleaveImpact(
        byte cue,
        byte variant,
        Vector2 position,
        ushort target,
        uint generation,
        float angle
    )
    {
        if (cue == 10)
        {
            seamTarget = target;
            seamGeneration = generation;
        }
        float halfLengthScale = cue switch
        {
            8 => 0.42f,
            9 => 0.72f,
            _ => 0.95f,
        };
        float rainbladeHalfWidth = variant == 3 ? 28f : 18f;
        float halfWidth = cue switch
        {
            8 => 8.5f,
            9 => rainbladeHalfWidth,
            _ => 52f,
        };
        bool persistResurgeSeam = cue == 10 && ScreenBreakFinisherSystem.IsClassicSheathEnabled();
        Vector2 seamCenter =
            cue == 10 && Main.screenWidth > 0 && Main.screenHeight > 0
                ? Main.screenPosition
                    + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f)
                : position;
        float seamAngle = cue == 10 ? MathHelper.ToRadians(-11.5f) : angle;
        int maxAge = cue switch
        {
            8 => 20,
            9 => 44,
            _ => persistResurgeSeam ? 240 : 32,
        };
        ActiveSeams.Add(
            new UltCleaveSeam3D
            {
                WorldCenter = seamCenter,
                Angle = seamAngle,
                HalfLength = Main.screenWidth * halfLengthScale,
                HalfWidth = halfWidth,
                Seed = variant * 0.23f,
                MaxAge = maxAge,
                PersistUntilSnap = persistResurgeSeam,
            }
        );
        if (cue == 8)
            SpawnPreemptiveImpactVisuals(CasterProjectile.Slot(Projectile), position, angle);
        else
            SpawnImpactVisuals(
                CasterProjectile.Slot(Projectile),
                position,
                cue == 10,
                suppressPetals: RainbladeFlowerSystem.ShouldCreate(cue, target)
            );
    }
}
