using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed partial class ScreenBreakFinisherSystem : ModSystem
{
    private struct Shard
    {
        internal Vector2 Position;
        internal Vector2 Velocity;
        internal float Size;
        internal float Rotation;
        internal float Spin;
        internal bool Foreground;
    }

    private static readonly Shard[] Shards = new Shard[ScreenBreakFinisherTuning.ShardCount];
    private static Color[]? maskPixels;
    private static int maskWidth;
    private static int maskHeight;
    private static int activeOwner = -1;
    private static int activeFacingDir = 1;
    private static Vector2 focalWorld;
    private static Vector2 aftermathAudienceOrigin;
    private static float aftermathAudienceRadius;
    private static ushort targetIndex;
    private static uint targetGeneration;
    private static bool trackTarget;
    private static bool fast;
    private static bool aftermath;
    private static int snapshotHandle;
    private static int age;
    private static int stale;
    private static float progress;
    private static bool endCaptureRan;
    private static readonly Func<Texture2D?> BreakMaskGetter = static () => DomainBreakMask;
    private static readonly Func<Vector2, Vector2, bool> TearTester = IsPointInDomainTear;
    private static Vector2 heldAudienceOrigin;
    private static float heldAudienceRadius;

    internal static bool IsClassicSheathEnabled() => ClassicSheath(WeepClientConfig.Instance);

    internal static bool ClassicSheath(WeepClientConfig? config) =>
        config?.UseClassicSheathFinisher ?? false;

    internal static bool IsSoftenFlashesEnabled() => SoftenFlashes(WeepClientConfig.Instance);

    internal static bool SoftenFlashes(WeepClientConfig? config) =>
        config?.SoftenScreenBreakFlashes ?? false;

    internal static void BeginFracture(
        int owner,
        Vector2 focal,
        ushort target,
        uint generation,
        int facingDir = 1
    )
    {
        if (!CanPresent(owner) || IsClassicSheathEnabled())
            return;
        Start(owner, focal, target, generation, facingDir);
    }

    internal static void Start(
        int owner,
        Vector2 focal,
        ushort target,
        uint generation,
        int facingDir = 1
    )
    {
        ClearAll();
        activeOwner = owner;
        activeFacingDir = facingDir < 0 ? -1 : 1;
        DomainPresentation.HoldSnapshot hold = DomainPresentation.BeginBreakHold();
        heldAudienceOrigin = hold.DomainOrigin;
        heldAudienceRadius = hold.AudienceRadius;
        focalWorld = focal;
        targetIndex = target;
        targetGeneration = generation;
        trackTarget = target < Main.maxNPCs;
        SyncBreakOverlay();
    }

    internal static void UpdateProgress(
        int owner,
        float sheathProgress,
        Vector2 focal,
        bool isFastUlt
    )
    {
        if (activeOwner < 0 || owner != activeOwner || aftermath)
            return;
        progress = float.IsFinite(sheathProgress) ? MathHelper.Clamp(sheathProgress, 0f, 1f) : 0f;
        focalWorld = focal;
        fast = isFastUlt;
        stale = 0;
        FollowTarget();
        SyncBreakOverlay();
    }

    internal static bool ShouldTriggerDetonationJuice(
        bool isMultiplayer,
        bool audienceContainsScreen,
        bool softenFlashes,
        out float rumbleScale,
        out float blurScale,
        out int hitStopTicks
    )
    {
        if (isMultiplayer && !audienceContainsScreen)
        {
            rumbleScale = 0f;
            blurScale = 0f;
            hitStopTicks = 0;
            return false;
        }
        rumbleScale = softenFlashes ? 0.4f : 1f;
        blurScale = softenFlashes ? 0.4f : 1f;
        hitStopTicks = softenFlashes ? 0 : ScreenBreakFinisherTuning.DetonationHitStopTicks;
        return true;
    }

    internal static void TriggerDetonation(int owner, Vector2 focal)
    {
        if (activeOwner < 0 || owner != activeOwner || aftermath)
            return;
        FollowTarget();
        if (!trackTarget)
            focalWorld = focal;
        aftermathAudienceOrigin = heldAudienceOrigin;
        aftermathAudienceRadius = heldAudienceRadius;
        aftermath = true;
        age = 0;
        trackTarget = false;
        DomainPresentation.ClearBreakOverlay();
        SpawnShards();
        bool isMp = Main.netMode == NetmodeID.MultiplayerClient;
        bool inAudience =
            !isMp || AudienceContainsScreen(new Vector2(Main.screenWidth, Main.screenHeight));
        if (
            ShouldTriggerDetonationJuice(
                isMp,
                inAudience,
                IsSoftenFlashesEnabled(),
                out float rumbleScale,
                out float blurScale,
                out int hitStopTicks
            )
        )
        {
            ChrysosCamera.SetDominantRumble(
                ScreenBreakFinisherTuning.DetonationRumble * rumbleScale,
                ScreenBreakFinisherTuning.DetonationRumbleTicks
            );
            if (hitStopTicks > 0)
                ChrysosJuice.TriggerHitStop(hitStopTicks);
            Vector2 blurWorld =
                Main.screenWidth > 0 && Main.screenHeight > 0
                    ? Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f
                    : focalWorld;
            ChrysosJuice.TriggerRadialBlur(
                blurWorld,
                ScreenBreakFinisherTuning.DetonationBlur * blurScale,
                ScreenBreakFinisherTuning.DetonationBlurTicks
            );
        }
        TryTriggerSnapshotFracture();
    }

    internal static void Cancel(int owner)
    {
        if (activeOwner >= 0 && owner == activeOwner && !aftermath)
            ClearAll();
    }

    internal static bool IsHoldingDomainFull() =>
        activeOwner >= 0
        && (
            !aftermath
            || age
                < (
                    fast
                        ? ScreenBreakFinisherTuning.FastDomainHoldTicks
                        : ScreenBreakFinisherTuning.DomainHoldTicks
                )
        );

    internal static bool HasAnyDrawable() => activeOwner >= 0 && !Main.gameMenu;

    internal static bool IsPresentingFor(int owner) =>
        HasAnyDrawable() && !aftermath && activeOwner == owner;

    internal static bool IsCrimsonOpaqueFor(int owner) =>
        IsPresentingFor(owner) && progress >= ScreenBreakFinisherTuning.CrimsonStart;

    internal static (Vector4 Line, Vector2 Params) GetDomainSplit(Vector2 size)
    {
        if (!HasAnyDrawable() || aftermath || size.X <= 0f || size.Y <= 0f)
            return (Vector4.Zero, Vector2.Zero);
        float width = ScreenBreakFinisherTuning.SplitMaxHalfWidth * progress * progress;
        float flipX = activeFacingDir < 0 ? -1f : 1f;
        return (
            new Vector4(
                ScreenBreakFinisherTuning.FocalFallback,
                ScreenBreakFinisherTuning.FocalFallback,
                flipX,
                0f
            ),
            new Vector2(width, 1f)
        );
    }

    internal static Vector4 GetDomainBreakWeights()
    {
        if (!HasAnyDrawable() || aftermath)
            return Vector4.Zero;
        float seam = MathHelper.SmoothStep(
            0f,
            1f,
            MathHelper.Clamp(progress / ScreenBreakFinisherTuning.CraterStart, 0f, 1f)
        );
        float crater = MathHelper.SmoothStep(
            0f,
            1f,
            MathHelper.Clamp(
                (progress - ScreenBreakFinisherTuning.CraterStart)
                    / (
                        ScreenBreakFinisherTuning.CrimsonStart
                        - ScreenBreakFinisherTuning.CraterStart
                    ),
                0f,
                1f
            )
        );
        return new Vector4(seam, crater, crater * ScreenBreakFinisherTuning.RefractionStrength, 1f);
    }

    internal static Texture2D DomainBreakMask => LoadPackedTexture("ScreenBreakMasks");

    internal static bool IsPointInDomainTear(Vector2 screenPos, Vector2 screenSize)
    {
        var weights = GetDomainBreakWeights();
        if (
            weights.W <= 0f
            || screenSize.X <= 0f
            || screenSize.Y <= 0f
            || !float.IsFinite(screenSize.X)
            || !float.IsFinite(screenSize.Y)
            || !float.IsFinite(screenPos.X)
            || !float.IsFinite(screenPos.Y)
        )
            return false;
        Vector2 uv = ScreenUvToArtUv(screenPos / screenSize, screenSize, activeFacingDir);
        if (
            !float.IsFinite(uv.X)
            || !float.IsFinite(uv.Y)
            || uv.X < 0f
            || uv.X >= 1f
            || uv.Y < 0f
            || uv.Y >= 1f
        )
            return false;
        if (maskPixels is null)
        {
            ScreenBreakTexturePack pack = EnsureTexturePack();
            maskWidth = pack.Width;
            maskHeight = pack.Height;
            maskPixels = pack.MaskPixels;
        }
        return SampleMaskTear(maskPixels, maskWidth, maskHeight, uv, weights);
    }

    internal static bool SampleMaskTear(
        Color[]? pixels,
        int width,
        int height,
        Vector2 uv,
        Vector4 weights
    )
    {
        if (
            pixels is null
            || width <= 0
            || height <= 0
            || !float.IsFinite(uv.X)
            || !float.IsFinite(uv.Y)
            || uv.X < 0f
            || uv.X >= 1f
            || uv.Y < 0f
            || uv.Y >= 1f
        )
            return false;
        int x = Math.Clamp((int)(uv.X * width), 0, width - 1);
        int y = Math.Clamp((int)(uv.Y * height), 0, height - 1);
        int index = y * width + x;
        if ((uint)index >= (uint)pixels.Length)
            return false;
        Color pixel = pixels[index];
        float tear = MathF.Max(pixel.R * weights.X, pixel.G * weights.Y) / byte.MaxValue;
        return tear > ScreenBreakFinisherTuning.TearStarThreshold;
    }

    internal static float ComputeCoverScale(Vector2 size) =>
        MathF.Min(1f, ScreenBreakFinisherTuning.CoverAspect / MathF.Max(size.X / size.Y, 0.001f));

    internal static int ActiveShardCount => aftermath ? Shards.Length : 0;
    internal static int ActiveFacingDir => activeFacingDir;
    internal static int AftermathAge => age;
    internal static Vector2 FocalWorld => focalWorld;
    internal static float Progress => progress;
    internal static bool InAftermath => aftermath;
    private static ScreenBreakEnvelope Envelope =>
        new(progress, focalWorld, aftermath, fast, IsSoftenFlashesEnabled());

    private static bool CanPresent(int owner) =>
        owner >= 0
        && owner < Main.maxPlayers
        && Main.player[owner] is { active: true } player
        && DomainNet.CanPresent(player);

    private static void FollowTarget()
    {
        if (!trackTarget || Main.npc == null || targetIndex >= Main.npc.Length)
            return;
        NPC target = Main.npc[targetIndex];
        if (
            target != null
            && target.active
            && target.life > 0
            && target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration == targetGeneration
        )
            focalWorld = target.Center;
        else
            trackTarget = false;
    }

    private static void SpawnShards()
    {
        if (Shards.Length == 0)
            return;
        float denom = Shards.Length > 1 ? Shards.Length - 1 : 1f;
        for (int i = 0; i < Shards.Length; i++)
        {
            float fraction = (i + 0.5f) / Shards.Length;
            float angle = MathHelper.TwoPi * fraction;
            float variation = ((i * 17) % Shards.Length) / denom;
            float speed = MathHelper.Lerp(
                ScreenBreakFinisherTuning.ShardMinSpeed,
                ScreenBreakFinisherTuning.ShardMaxSpeed,
                variation
            );
            Shards[i] = new Shard
            {
                Position = Vector2.Zero,
                Velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed,
                Size = MathHelper.Lerp(
                    ScreenBreakFinisherTuning.ShardMinSize,
                    ScreenBreakFinisherTuning.ShardMaxSize,
                    1f - variation
                ),
                Rotation = angle,
                Spin = (i % 2 == 0 ? 1f : -1f) * ScreenBreakFinisherTuning.ShardSpin,
                Foreground = i % 2 == 0,
            };
        }
    }

    internal static void Tick()
    {
        if (activeOwner < 0)
            return;
        if (!aftermath)
        {
            if (++stale >= ScreenBreakFinisherTuning.StaleTicks)
                ClearAll();
            else
                FollowTarget();
            return;
        }
        age++;
        if (!IsHoldingDomainFull())
            DomainPresentation.EndBreakHold();
        if (
            age
            >= (
                fast
                    ? ScreenBreakFinisherTuning.FastAftermathTicks
                    : ScreenBreakFinisherTuning.AftermathTicks
            )
        )
        {
            ClearAll();
            return;
        }
        for (int i = 0; i < Shards.Length; i++)
        {
            Shards[i].Position += Shards[i].Velocity;
            Shards[i].Velocity *= ScreenBreakFinisherTuning.ShardDrag;
            Shards[i].Rotation += Shards[i].Spin;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu)
            ClearAll();
        else
            Tick();
    }

    private static void SyncBreakOverlay()
    {
        if (activeOwner < 0 || aftermath)
        {
            DomainPresentation.ClearBreakOverlay();
            return;
        }
        var (splitLine, _) = GetDomainSplit(Vector2.One);
        DomainPresentation.SetBreakOverlay(
            new DomainPresentation.BreakOverlay(
                splitLine,
                GetDomainBreakWeights(),
                BreakMaskGetter,
                TearTester
            )
        );
    }

    internal static void ClearAll()
    {
        endCaptureRan = false;
        OffscreenReady = false;
        if (snapshotHandle != 0)
            ChrysosScreenFractureSystem.Clear(snapshotHandle);
        snapshotHandle = 0;
        activeOwner = -1;
        activeFacingDir = 1;
        heldAudienceOrigin = Vector2.Zero;
        heldAudienceRadius = 0f;
        DomainPresentation.ClearBreakState();
        focalWorld = Vector2.Zero;
        aftermathAudienceOrigin = Vector2.Zero;
        aftermathAudienceRadius = 0f;
        targetIndex = 0;
        targetGeneration = 0;
        trackTarget = false;
        fast = false;
        aftermath = false;
        age = 0;
        stale = 0;
        progress = 0f;
        Array.Clear(Shards);
    }

    public override void ClearWorld() => ResetResources();

    public override void OnWorldLoad() => ClearAll();

    public override void OnWorldUnload() => ResetResources();

    public override void Load()
    {
        Main.OnPreDraw += PrepareShardFrame;
        Main.OnPostDraw += DrawAfterShards;
        On_FilterManager.EndCapture += EndCaptureScreenBreak;
        On_FilterManager.CanCapture += CanCaptureScreenBreak;
    }

    private static bool CanCaptureScreenBreak(
        On_FilterManager.orig_CanCapture orig,
        FilterManager self
    ) => orig(self) || HasAnyDrawable();

    public override void Unload()
    {
        Main.OnPreDraw -= PrepareShardFrame;
        Main.OnPostDraw -= DrawAfterShards;
        On_FilterManager.EndCapture -= EndCaptureScreenBreak;
        On_FilterManager.CanCapture -= CanCaptureScreenBreak;
        ResetResources();
    }

    internal static void ResetResources()
    {
        ClearAll();
        cachedEffect = null;
        ResetCaptureCaches();
        ResetMeshResources();
        IDisposable?[] oldResources =
        [
            grabRt,
            workRt,
            origRt,
            bloomHalfA,
            bloomHalfB,
            bloomQuarterA,
            bloomQuarterB,
            texturePack,
            facetEffect,
        ];
        grabRt = workRt = origRt = null;
        bloomHalfA = bloomHalfB = bloomQuarterA = bloomQuarterB = null;
        texturePack = null;
        captureWidth = captureHeight = 0;
        facetEffect = null;
        maskPixels = null;
        maskWidth = maskHeight = 0;
        bool hasAny = false;
        for (int i = 0; i < oldResources.Length; i++)
            hasAny |= oldResources[i] is not null;
        if (!hasAny)
            return;
        void DisposeOldResources()
        {
            for (int i = 0; i < oldResources.Length; i++)
                oldResources[i]?.Dispose();
        }
        if (!Main.dedServ)
            Main.QueueMainThreadAction(DisposeOldResources);
        else
            DisposeOldResources();
    }
}
