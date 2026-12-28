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

    internal override bool ExemptFromTimeStop => true;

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

    internal readonly UltimateTimeline timeline = new();

    internal bool IsFastUltimateEnabled => timeline.IsFastUltimateEnabled;

    internal int ScaleUltTicks(int baseTicks, int minTicks = 1) =>
        timeline.ScaleTicks(baseTicks, minTicks);

    public int UnsheathDuration => timeline.UnsheathDuration;
    private int UnsheathCueTick => timeline.UnsheathCueTick;
    private int UnsheathWaveTick => timeline.UnsheathWaveTick;
    private int UnsheathGleamEndTick => timeline.UnsheathGleamEndTick;
    private int UnsheathEndGleamStartTick => timeline.UnsheathEndGleamStartTick;

    // 9 seconds to slash at leisure (540 ticks) starting AFTER unsheathing finishes
    public const int MaxSlashingTime = UltimateTimeline.MaxSlashingTime;
    public int SheathSlideDuration => timeline.SheathSlideDuration;
    public int SheathGleamDuration => timeline.SheathGleamDuration;
    public int SheathFinishDelay => timeline.SheathFinishDelay;
    private int SheathSettleDuration => timeline.SheathSettleDuration;
    public const int MaxSiphonKnotsPerUlt = 9;

    // Read-only timeline views for 3D pose, camera, and audio partials
    private bool isSwinging => timeline.IsSwinging;
    private int swingTimer => timeline.SwingTimer;
    private int swingDuration => timeline.SwingDuration;
    private int swingType => timeline.SwingType;
    private int prePhaseEndTick => timeline.PrePhaseEndTick;
    private int coilEndTick => timeline.CoilEndTick;
    private int blurEndTick => timeline.BlurEndTick;
    private bool isSheathing => timeline.IsSheathing;
    private int sheathTimer => timeline.SheathTimer;
    private bool sheathDamageDone => timeline.SheathDamageDone;
    private int hitstopFrames => timeline.HitstopFrames;
    private float cinematicSpeed => timeline.CinematicSpeed;

    // Active 3D choreography presentation state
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
        Projectile.timeLeft = UltimateTimeline.BaseUnsheathDuration + MaxSlashingTime + 400;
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
            timeline.SetCinematicSpeed(ChrysosAnimSpeed.CinematicMultiplier);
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
