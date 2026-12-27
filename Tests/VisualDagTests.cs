using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Tests;

internal static class VisualDagTests
{
    internal static void Run()
    {
        TestDomainPresentationLeaf();
        TestDomainPresentationBreakHold();
        TestWeepVisualFrameBuckets();
        TestWeepVisualHostFallbacksAndClear();
    }

    private static DomainPresentation.LiveSnapshot CreateActiveLiveSnapshot() =>
        new(
            IsDomainActive: true,
            IsPartialDomain: false,
            DomainIntensity: 0.9f,
            WorldDarkenAmount: 0.8f,
            DomainRevealActive: false,
            DomainClosingActive: false,
            DomainRevealOrigin: new Vector2(100f, 200f),
            DomainRevealRadius: 400f,
            UltWaveActive: true,
            UltWaveClosingActive: false,
            UltWaveProgress: 0.5f,
            UltWaveOrigin: new Vector2(120f, 220f),
            UltWaveRadius: 250f,
            ActiveAudienceMaxRadius: 2800f,
            HasWaterline: true,
            WaterlineWorldY: 540f,
            NegativeFlash: 0.4f,
            AnomalyPulse: 0.6f,
            SelectedCaster: 2,
            DomainRevealProgress: 0.75f
        );

    private static void TestDomainPresentationLeaf()
    {
        DomainPresentation.ClearAll();
        try
        {
            Assert(
                !DomainPresentation.CurrentLive.IsDomainActive
                    && DomainPresentation.CurrentLive.SelectedCaster == -1
                    && MathF.Abs(
                        DomainPresentation.CurrentLive.ActiveAudienceMaxRadius
                            - WeepVisualHost.DefaultDomainMaxRadius
                    ) < 0.001f,
                "Cleared DomainPresentation must be inactive with caster -1 and default audience radius."
            );

            var live = CreateActiveLiveSnapshot();
            DomainPresentation.PublishLive(in live);

            DomainPresentationFrame resolved = DomainPresentation.ResolveFrame();
            Assert(
                resolved.IsDomainActive
                    && resolved.SelectedCaster == 2
                    && MathF.Abs(resolved.NegativeFlash - 0.4f) < 0.0001f
                    && MathF.Abs(resolved.AnomalyPulse - 0.6f) < 0.0001f
                    && MathF.Abs(resolved.DomainRevealProgress - 0.75f) < 0.0001f,
                "Published DomainPresentation live snapshot did not flow into ResolveFrame."
            );

            Assert(
                DomainPresentation.IsPositionInsideDomain(new Vector2(200f, 200f))
                    && !DomainPresentation.IsPositionInsideDomain(new Vector2(900f, 200f)),
                "DomainPresentation.IsPositionInsideDomain bounds check failed."
            );

            var size = new Vector2(1920f, 1080f);
            float uv = DomainPresentation.ProjectWaterlineUV(
                in resolved,
                Vector2.Zero,
                size,
                Matrix.Identity
            );
            Assert(
                MathF.Abs(uv - 0.5f) < 0.001f,
                "DomainPresentation.ProjectWaterlineUV did not project mid-screen waterline to 0.5."
            );

            var mask = DomainPresentation.ProjectMask(
                new Vector2(500f, 300f),
                100f,
                new Vector2(100f, 100f),
                new Vector2(1000f, 500f),
                Matrix.CreateScale(2f, 2f, 1f)
            );
            Assert(
                Vector2.Distance(mask.Center, new Vector2(0.8f, 0.8f)) < 0.0001f
                    && MathF.Abs(mask.Radius - 0.4f) < 0.0001f,
                "DomainPresentation.ProjectMask zoom2 mismatch."
            );
        }
        finally
        {
            DomainPresentation.ClearAll();
        }
    }

    private static void TestDomainPresentationBreakHold()
    {
        DomainPresentation.ClearAll();
        try
        {
            var live = CreateActiveLiveSnapshot();
            DomainPresentation.PublishLive(in live);
            DomainPresentation.HoldSnapshot hold = DomainPresentation.BeginBreakHold();
            DomainPresentation.ClearLive();
            DomainPresentationFrame heldFrame = DomainPresentation.ResolveFrame();
            Assert(
                heldFrame.IsHeldByBreak
                    && heldFrame.IsDomainActive
                    && heldFrame.HasWaterline
                    && MathF.Abs(heldFrame.WaterlineWorldY - hold.WaterlineWorldY) < 0.001f,
                "Break hold must remain active after ClearLive until EndBreakHold."
            );
        }
        finally
        {
            DomainPresentation.ClearAll();
        }

        float fallbackUv = DomainPresentation.ProjectWaterlineUV(
            Vector2.Zero,
            new Vector2(1920f, 1080f),
            Matrix.Identity
        );
        Assert(
            MathF.Abs(fallbackUv - NihilityDomainVisualTuning.HorizonY) < 0.001f,
            "Cleared DomainPresentation must fall back to HorizonY."
        );
    }

    private static void TestWeepVisualFrameBuckets()
    {
        WeepVisualFrameBuckets.ClearAll();
        try
        {
            Assert(
                !WeepVisualFrameBuckets.HasActiveUltimate
                    && WeepVisualFrameBuckets.ActiveRifts.Count == 0
                    && WeepVisualFrameBuckets.ActiveCycleSlashes.Count == 0
                    && WeepVisualFrameBuckets.ActiveSwings.Count == 0
                    && WeepVisualFrameBuckets.ActiveMirrors.Count == 0
                    && WeepVisualFrameBuckets.ActiveUltScenes.Count == 0,
                "Cleared WeepVisualFrameBuckets must be empty."
            );

            WeepVisualFrameBuckets.AddRift(new FakeRift());
            WeepVisualFrameBuckets.AddCycleSlash(new FakeCycleSlash());
            WeepVisualFrameBuckets.AddSwing(new FakeSwing());
            WeepVisualFrameBuckets.AddMirror(new FakeMirror());

            var inactiveScene = new Ult3DScene();
            WeepVisualFrameBuckets.AddUltScene(inactiveScene);
            Assert(
                !WeepVisualFrameBuckets.HasActiveUltimate,
                "Inactive Ult3DScene must not mark HasActiveUltimate."
            );

            var activeScene = new Ult3DScene();
            activeScene.SyncFrame(
                renderId: 1,
                isActive: true,
                ownerSlot: 3,
                owner: null,
                safeFrameOrigin: Vector2.Zero,
                lockedFacingDir: 1,
                playerPos3D: UltCoord3D.Zero,
                visualDrawDirection: 1,
                hilt3D: UltCoord3D.Zero,
                tip3D: new UltCoord3D(10f, 0f, 0f),
                bladeBroadsideNormal3D: new UltCoord3D(0f, 1f, 0f),
                bladeGlowIntensity: 0.5f,
                isSheathPoseActive: false,
                currentSheathSlideDist: 0f
            );
            WeepVisualFrameBuckets.AddUltScene(activeScene);
            Assert(
                WeepVisualFrameBuckets.HasActiveUltimate
                    && WeepVisualFrameBuckets.ActiveUltScenes.Count == 2,
                "Active Ult3DScene summary failed."
            );

            WeepVisualFrameBuckets.EnqueueRainDrop(new Vector2(10f, 20f));
            Assert(
                WeepVisualFrameBuckets.PendingRainDrops.Count == 1,
                "PendingRainDrops did not record enqueued raindrop."
            );
            WeepVisualFrameBuckets.Clear();
            Assert(
                !WeepVisualFrameBuckets.HasActiveUltimate
                    && WeepVisualFrameBuckets.ActiveRifts.Count == 0
                    && WeepVisualFrameBuckets.PendingRainDrops.Count == 1,
                "Clear() must reset frame buckets without discarding pending raindrops."
            );
        }
        finally
        {
            WeepVisualFrameBuckets.ClearAll();
        }
        Assert(
            WeepVisualFrameBuckets.PendingRainDrops.Count == 0,
            "ClearAll() must discard pending raindrops."
        );
    }

    private static void TestWeepVisualHostFallbacksAndClear()
    {
        WeepVisualHost.ClearAll();
        try
        {
            var npc = new NPC();
            var player = new Player();
            Assert(
                WeepVisualHost.GetNpcGenerationOrDefault(npc) == 0u
                    && WeepVisualHost.GetKnotStackCountOrDefault(npc) == 0
                    && ReferenceEquals(WeepVisualHost.ResolveKnotAnchorOrSelf(npc), npc)
                    && !WeepVisualHost.CanDrawIdleSheathOrDefault(player)
                    && WeepVisualHost.GetOctoboltVignetteAlphaOrDefault(player) == 0f
                    && WeepVisualHost.GetUltCameraVignetteIntensityOrDefault(player) == 0f
                    && !WeepVisualHost.IsPlayerInUltimateOrDefault(player)
                    && !WeepVisualHost.CanPresentPlayerOrDefault(player)
                    && !WeepVisualHost.ViewportInsideOrDefault(Vector2.Zero)
                    && !WeepVisualHost.IsNearbyOrDefault(Vector2.Zero, Vector2.Zero)
                    && !WeepVisualHost.ContainsFullOrDefault(0, Vector2.Zero)
                    && !WeepVisualHost.ContainsOrDefault(0, Vector2.Zero)
                    && !WeepVisualHost.HasActiveUltimateForOwnerOrDefault(0)
                    && !WeepVisualHost.IsUltimateSilencingMusicOrDefault(0)
                    && !WeepVisualHost.SelectDomainFieldOrDefault().IsActive,
                "Unregistered WeepVisualHost must return safe defaults."
            );

            WeepVisualHost.GetNpcGeneration = static _ => 42u;
            WeepVisualHost.GetKnotStackCount = static _ => 9;
            WeepVisualHost.CanPresentPlayer = static _ => true;
            WeepVisualHost.ContainsFull = static (owner, _) => owner == 2;
            WeepVisualHost.SelectDomainField = static () =>
                new DomainFieldPresentationState(
                    IsActive: true,
                    SelectedCaster: 2,
                    IsPartial: false,
                    Phase: 2,
                    Wave: 1,
                    ActiveMaxRadius: 1500f,
                    AudienceOrigin: new Vector2(10f, 20f),
                    RevealRadius: 1500f,
                    Progress: 1f,
                    WaveOrigin: new Vector2(10f, 20f),
                    WaveRadius: 500f,
                    WaveProgress: 0.5f,
                    WaterlineWorldY: 600f
                );

            Assert(
                WeepVisualHost.GetNpcGenerationOrDefault(npc) == 42u
                    && WeepVisualHost.GetKnotStackCountOrDefault(npc) == 9
                    && WeepVisualHost.CanPresentPlayerOrDefault(player)
                    && WeepVisualHost.ContainsFullOrDefault(2, Vector2.Zero)
                    && WeepVisualHost.SelectDomainFieldOrDefault().IsActive,
                "Registered WeepVisualHost callbacks did not fire."
            );

            WeepVisualHost.ClearNpcCallbacks();
            Assert(
                WeepVisualHost.GetNpcGenerationOrDefault(npc) == 0u
                    && WeepVisualHost.CanPresentPlayerOrDefault(player),
                "ClearNpcCallbacks must only clear NPC callbacks."
            );
        }
        finally
        {
            WeepVisualHost.ClearAll();
        }
        Assert(
            !WeepVisualHost.SelectDomainFieldOrDefault().IsActive,
            "ClearAll must clear player/domain callbacks."
        );
    }

    private sealed class FakeRift : IRiftRenderable
    {
        public bool IsRenderActive => true;
        public int RenderOwnerSlot => 0;
        public Vector2 RiftWorldCenter => Vector2.Zero;
        public float RiftVisualHalfSize => 10f;
        public bool IsPortalVisible => false;
        public float PortalBackgroundFactor => 0f;
        public bool IsAnyVisualVisible => false;

        public void DrawPortalBackground() { }

        public void DrawForegroundOverlay() { }
    }

    private sealed class FakeCycleSlash : ICycleSlashRenderable
    {
        public bool IsRenderActive => true;
        public int RenderOwnerSlot => 0;
        public bool IsSlashVfxVisible => false;

        public void DrawSlashVfxDirect() { }
    }

    private sealed class FakeSwing : INaughtSwingRenderable
    {
        public bool IsRenderActive => true;
        public int RenderOwnerSlot => 0;
        public Player? RenderOwner => null;
        public bool NeedsFarBladeDraw => false;

        public void DrawArcLayers(GraphicsDevice device, Effect fx, bool farPass) { }

        public void DrawBladeLayer(SpriteBatch sb, bool nearSide) { }

        public void DrawSureHitDebug(SpriteBatch sb) { }
    }

    private sealed class FakeMirror : INaughtMirrorRenderable
    {
        public bool IsRenderActive => true;
        public int RenderOwnerSlot => 0;
        public Player? RenderOwner => null;

        public void DrawArc(GraphicsDevice device, Effect fx) { }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException($"[VisualDagTests] {message}");
    }
}
