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

    internal override WeepBalance.ProjectileKind ProjectileKind =>
        WeepBalance.ProjectileKind.SlashedDreamUltimate
        | WeepBalance.ProjectileKind.TrueUltimateStrike;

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
    internal readonly UltimateChoreoState choreo = new();
    private readonly UltimateCameraDirector cameraDirector = new();
    private UltimateStrikePlanner.SwingCueState swingCueState;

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

    // Read-only timeline views for choreography, camera, and audio partials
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

    private Vector2 resurgeAnchorWorld;
    private bool resurgeAnchorInitialized;
    private bool resurgeAnchorLocked;
    private bool hiddenCameraReleased;
    private const int UltMusicFadeOutTicks = 30;

    // Absolute freeze anchor in world space (player never moves physically into tiles)
    private Vector2 freezePosition = Vector2.Zero;
    private bool hasSetFreezePos;

    // 3D Coordinate Anchor & Virtual Transform (read by NaughtPlayer & Ult3DRenderHandle)
    public Vector2 UltOrigin { get; private set; }
    public Vector2 SafeFrameOrigin { get; private set; }
    public int LockedFacingDir { get; private set; } = 1;
    public bool IsPartialDomain { get; set; }

    internal UltCoord3D PlayerPos3D => choreo.PlayerPos3D;
    internal UltCoord3D PlayerVel3D => choreo.PlayerVel3D;
    public float PlayerLeanShear => choreo.PlayerLeanShear;
    public float PlayerBodyTilt => choreo.PlayerBodyTilt;
    public float PlayerWidthScale => choreo.PlayerWidthScale;
    public float PlayerSquashY => choreo.PlayerSquashY;
    public Vector2 PlayerStretchDir2D => choreo.PlayerStretchDir2D;
    public float PlayerStretchAmount => choreo.PlayerStretchAmount;
    public int VisualDrawDirection => choreo.VisualDrawDirection;

    internal UltCoord3D Hilt3D => choreo.Hilt3D;
    internal UltCoord3D Tip3D => choreo.Tip3D;
    internal UltCoord3D BladeBroadsideNormal3D => choreo.BladeBroadsideNormal3D;
    public float BladeMidZ => choreo.BladeMidZ;
    public float BladeGlowIntensity => choreo.BladeGlowIntensity;
    public bool IsSheathPoseActive =>
        UltimateChoreographyEvaluator.IsSheathPoseActive(Timer, UnsheathDuration, isSheathing);
    public float CurrentSheathSlideDist => choreo.CurrentSheathSlideDist;

    internal readonly Ult3DScene Scene = new();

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
            choreo.PlayerPos3D,
            choreo.VisualDrawDirection,
            choreo.Hilt3D,
            choreo.Tip3D,
            choreo.BladeBroadsideNormal3D,
            choreo.BladeGlowIntensity,
            IsSheathPoseActive,
            choreo.CurrentSheathSlideDist
        );

    internal UltPlayerPose GetPlayerPose(Player owner) =>
        choreo.GetPlayerPose(owner, hasSetFreezePos, LockedFacingDir);

    private const float WaterPlaneU = UltimateChoreoState.WaterPlaneU;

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
        SyncFinisherAndMusic(canPresent: true, syncMusic: true);

        // Physical Hitstop Micro-Pause (freezes motion & ribbon erosion on blade impact for weighty bite)
        if (AdvanceHitstop(naughtPlayer))
            return;

        if (!Main.dedServ)
            Scene.AdvanceBuffers();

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

        int authorityDir = UpdateAuthorityCueAndAnchorState();
        if (!Main.dedServ)
        {
            UpdateChoreographyAndPlayerPose();
            Owner.direction = VisualDrawDirection >= 0 ? 1 : -1;
            SyncScene();
            UpdateUltCameraDirector(naughtPlayer);
        }
        else
        {
            Owner.direction = authorityDir;
        }
    }

    public override bool PreDraw(ref Color lightColor) => false;
}
