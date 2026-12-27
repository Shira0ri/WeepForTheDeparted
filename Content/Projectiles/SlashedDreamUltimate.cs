using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile, IUltSceneProvider
{
    public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/NaughtUltBlade";

    private int cachedOwnerSlot = -1;

    internal int OwnerSlot
    {
        get
        {
            if (cachedOwnerSlot >= 0)
                return cachedOwnerSlot;
            int slot = CasterProjectile.Slot(Projectile);
            if (slot >= 0 && slot < Main.maxPlayers)
                cachedOwnerSlot = slot;
            return slot;
        }
    }

    private void CacheOwnerSlot()
    {
        int slot = CasterProjectile.Slot(Projectile);
        if (slot >= 0 && slot < Main.maxPlayers)
            cachedOwnerSlot = slot;
    }

    public Player? Owner => CasterProjectile.GetCaster(Projectile);

    public int Timer
    {
        get => (int)Projectile.ai[0];
        set => Projectile.ai[0] = value;
    }

    // Slashing stages:
    // 0: Unsheathing stance (240 frames) -> Ready Zanshin stance
    // 1: Rainblade 1 executed
    // 2: Rainblade 2 executed
    // 3: Rainblade 3 executed
    // 4: Stygian Resurge (finale) executed
    public int SlashStage
    {
        get => (int)Projectile.ai[1];
        set => Projectile.ai[1] = value;
    }

    // Unsheath animation duration: 240 frames (4.0 seconds total) at 1x speed
    private const int BaseUnsheathDuration = 240;
    private const int BaseUnsheathCueTick = 35;
    private const int BaseUnsheathWaveTick = 60;
    private const int BaseUnsheathGleamEndTick = 85;
    private const int BaseUnsheathEndGleamStartTick = 220;

    // Snapshotted on authority cast start and synced to replicas so mid-cast config tweaks cannot shift milestones
    private float cinematicSpeed = ChrysosAnimSpeed.MinCinematicSpeed;

    internal bool IsFastUltimateEnabled => cinematicSpeed > ChrysosAnimSpeed.MinCinematicSpeed;

    internal int ScaleUltTicks(int baseTicks, int minTicks = 1) =>
        ChrysosAnimSpeed.ScaleCinematicTicks(baseTicks, cinematicSpeed, minTicks);

    public int UnsheathDuration => ScaleUltTicks(BaseUnsheathDuration, minTicks: 12);
    private int UnsheathCueTick =>
        ChrysosAnimSpeed.ScaleCinematicMilestoneTick(
            BaseUnsheathCueTick,
            cinematicSpeed,
            2,
            UnsheathDuration - 3
        );
    private int UnsheathWaveTick =>
        ChrysosAnimSpeed.ScaleCinematicMilestoneTick(
            BaseUnsheathWaveTick,
            cinematicSpeed,
            UnsheathCueTick + 1,
            UnsheathDuration - 2
        );
    private int UnsheathGleamEndTick =>
        ChrysosAnimSpeed.ScaleCinematicMilestoneTick(
            BaseUnsheathGleamEndTick,
            cinematicSpeed,
            UnsheathWaveTick + 1,
            UnsheathDuration
        );
    private int UnsheathEndGleamStartTick =>
        ChrysosAnimSpeed.ScaleCinematicMilestoneTick(
            BaseUnsheathEndGleamStartTick,
            cinematicSpeed,
            UnsheathWaveTick + 1,
            UnsheathDuration - 1
        );

    // 9 seconds to slash at leisure (540 ticks) starting AFTER unsheathing finishes
    public const int MaxSlashingTime = 540;
    private int remainingSlashingTime = MaxSlashingTime;

    private int slashCooldown;
    private int holdTimer;

    // Active 3D choreography state
    private bool isSwinging;
    private int swingTimer;
    private int swingDuration = 34;
    private int swingType; // 0 = Rainblade 1, 1 = Rainblade 2, 2 = Rainblade 3, 3 = Stygian Resurge
    private int prePhaseEndTick = 12;
    private int coilEndTick = 17;
    private int blurEndTick = 20;
    private bool preRibbonSpawned;
    private bool preRippleSpawned;
    private bool windupAudioPlayed;
    private bool realRibbonSpawned;
    private bool resurgeWindupFlashSpawned;
    private UltCoord3D stageStartPos3D = UltCoord3D.Zero;
    private float stageStartLean;
    private Vector2 resurgeAnchorWorld;
    private bool resurgeAnchorInitialized;
    private bool resurgeAnchorLocked;
    private UltCoord3D resurgeSettlePos3D = UltCoord3D.Zero;
    private Vector2 resurgeCamStartScreenPos;
    private float resurgeCamStartZoom = 1f;
    private float resurgeCamStartVignette = 0.36f;
    private bool resurgeCamStartCaptured;

    // Pending delayed impact strike state
    private bool hasPendingStrike;
    private int pendingStrikeIndex;
    private float pendingStrikeAngle;
    private int impactDelayTimer;
    private bool hasPendingPreemptiveStrike;
    private int preemptiveStrikeStage;
    private float preemptiveStrikeAngle;
    private int preemptiveDelayTimer;
    private bool preemptiveHitDone;
    private int hitstopFrames;

    // Reverse sheathing animation state after final slash (synced to AcheronSheath.ogg: 3.74s total, middle silence 2.57s..3.10s, climax peak @ 3.57s = 214t)
    private bool isSheathing;
    private int sheathTimer;
    private const int BaseSheathSlideDuration = 154;
    private const int BaseSheathGleamDuration = 20;
    private const int BaseSheathFinishDelay = 25;
    private const int BaseSheathSettleDuration = 42;
    public int SheathSlideDuration => ScaleUltTicks(BaseSheathSlideDuration, minTicks: 6);
    public int SheathGleamDuration => ScaleUltTicks(BaseSheathGleamDuration, minTicks: 2);
    public int SheathFinishDelay => ScaleUltTicks(BaseSheathFinishDelay, minTicks: 2);
    private int SheathSettleDuration => ScaleUltTicks(BaseSheathSettleDuration, minTicks: 3);
    public const int MaxSiphonKnotsPerUlt = 9;
    private bool sheathClickDone;
    private bool sheathDamageDone;
    private bool hiddenCameraReleased;
    private UltCoord3D sheathStartPos3D = UltCoord3D.Zero;
    private float sheathStartLean;
    private const int UltMusicFadeOutTicks = 30;

    // Absolute freeze anchor in world space (player never moves physically into tiles)
    private Vector2 freezePosition = Vector2.Zero;
    private bool hasSetFreezePos;

    // 3D Coordinate Anchor & Virtual Transform (read by Ult3DRenderHandle)
    public Vector2 UltOrigin { get; private set; }
    public Vector2 SafeFrameOrigin { get; private set; }
    public int LockedFacingDir { get; private set; } = 1;
    public bool IsPartialDomain { get; set; }

    internal UltCoord3D PlayerPos3D { get; private set; } = UltCoord3D.Zero;
    internal UltCoord3D PlayerVel3D { get; private set; } = UltCoord3D.Zero;
    public float PlayerLeanShear { get; private set; }
    public float PlayerBodyTilt { get; private set; }
    public float PlayerWidthScale { get; private set; } = 1f;
    public float PlayerSquashY { get; private set; } = 1f;
    public Vector2 PlayerStretchDir2D { get; private set; } = Vector2.UnitX;
    public float PlayerStretchAmount { get; private set; }
    public int VisualDrawDirection { get; private set; } = 1;

    internal UltCoord3D Hilt3D { get; private set; } = UltCoord3D.Zero;
    internal UltCoord3D Tip3D { get; private set; } = new(120f, 0f, 0f);
    internal UltCoord3D BladeBroadsideNormal3D { get; private set; } = new(0f, 1f, 0f);
    public float BladeMidZ => (Hilt3D.Z + Tip3D.Z) * 0.5f;
    public float BladeGlowIntensity { get; private set; } = 0.25f;
    public bool IsSheathPoseActive =>
        Timer <= UnsheathDuration
        || (isSheathing && ScreenBreakFinisherSystem.IsClassicSheathEnabled());
    public float CurrentSheathSlideDist { get; private set; }

    private UltCoord3D prevHilt3D = UltCoord3D.Zero;
    private UltCoord3D prevTip3D = UltCoord3D.Zero;
    private bool hasPrevBladePose;
    private int readyStanceTicks;
    private UltPlayerPose? playerPose;

    internal readonly Ult3DScene Scene = new();

    internal List<UltAfterimage3D> Afterimages => Scene.Afterimages;
    internal List<UltBladeGhost3D> BladeGhosts => Scene.BladeGhosts;
    internal List<UltWaterRipple3D> WaterRipples => Scene.WaterRipples;
    internal List<UltSlashRibbon3D> ActiveRibbons => Scene.ActiveRibbons;
    internal List<UltCleaveSeam3D> ActiveSeams => Scene.ActiveSeams;
    internal List<UltGleamFlash3D> ActiveGleams => Scene.ActiveGleams;

    bool IUltSceneProvider.IsRenderActive => Projectile.active;
    int IUltSceneProvider.RenderOwnerSlot => OwnerSlot;
    Player? IUltSceneProvider.RenderOwner => Owner;
    Ult3DScene IUltSceneProvider.Scene => Scene;

    void IUltSceneProvider.SyncScene() => SyncScene();

    internal void SyncScene() =>
        Scene.SyncFrame(
            Projectile.whoAmI,
            Projectile.active,
            OwnerSlot,
            Owner,
            SafeFrameOrigin,
            LockedFacingDir,
            PlayerPos3D,
            VisualDrawDirection,
            Hilt3D,
            Tip3D,
            BladeBroadsideNormal3D,
            BladeGlowIntensity,
            IsSheathPoseActive,
            CurrentSheathSlideDist
        );

    private const float BaseBladeLength3D = 156f;
    private const float WaterPlaneU = -21f;

    [StructLayout(LayoutKind.Auto)]
    private struct PendingResurgeHit
    {
        public int NpcWhoAmI;
        public uint Generation;
        public int Damage;
    }

    private readonly List<PendingResurgeHit> pendingResurgeHits = new();
    private readonly HashSet<int> uniqueKnotRootsScratch = new();
    private readonly HashSet<int> cutRootsScratch = new();
    private readonly List<NaughtClone> syncClonesScratch = new();
    private uint cachedPrimaryTargetTick = uint.MaxValue;
    private int cachedPrimaryTargetSlot = -1;
    private uint cachedPrimaryTargetGen;
    private int totalKnotsDetonatedInUlt;
    private int siphonHealedHpInUlt;

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.aiStyle = -1;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.DamageType = WeepCompatibility.TrueMelee;
        Projectile.scale = 1f;
        Projectile.timeLeft = BaseUnsheathDuration + MaxSlashingTime + 400;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        CacheOwnerSlot();
        if (Owner is not { active: true, dead: false, ghost: false })
        {
            Projectile.Kill();
            return;
        }

        // Strictly lock projectile scale to 1.0f so external accessories/modifiers cannot scale the ultimate sword
        Projectile.scale = 1f;
        if (Projectile.timeLeft < 120)
            Projectile.timeLeft = 120;

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        if (!WeepNet.Authority)
        {
            SampleReplica(naughtPlayer);
            return;
        }

        CastId = CasterProjectile.Generation(Projectile);
        Timer++;

        // Lock initial freeze position, 3D origin, facing axis, cinematic speed, and camera anchor on activation
        if (!hasSetFreezePos)
        {
            cinematicSpeed = ChrysosAnimSpeed.CinematicMultiplier;
            InitializeFreezeAnchor(naughtPlayer);
        }

        LockCaster(naughtPlayer);
        UpdateUltMusic();
        UpdateFinisherProgress();

        // Physical Hitstop Micro-Pause (freezes motion & ribbon erosion on blade impact for weighty bite)
        if (AdvanceHitstop(naughtPlayer))
            return;

        // Advance persistent 3D visual lifetimes
        UpdateVisualBuffers();

        ProcessUnsheathMilestones(naughtPlayer);
        ProcessPendingStrikes();

        // 9-second slashing window begins after unsheathing finishes
        if (Timer > UnsheathDuration)
        {
            if (SlashStage < 4)
            {
                UpdateSlashingWindow(naughtPlayer);
            }
            else if (UpdateSheathingSequence(naughtPlayer))
            {
                return;
            }
        }

        // Evaluate current frame's 3D choreography pose, blade transform, gleams, ripples, & afterimages
        UpdateChoreographyAndPlayerPose();
        Owner.direction = VisualDrawDirection >= 0 ? 1 : -1;
        SyncScene();
        UpdateUltCameraDirector(naughtPlayer);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        // 3D Ultimate visuals are rendered in Ult3DRenderHandle (DrawBeforePlayers / DrawAfterPlayers)
        // bracketing Terraria's native player pass with NaughtPlayer.TransformDrawData.
        return false;
    }
}
