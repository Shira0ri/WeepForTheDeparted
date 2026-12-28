using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Common.Visuals.Water;

namespace WeepForTheDeparted.Tests;

internal static partial class VisualDagTests
{
    private static readonly string[] ForbiddenShaderTargets =
    [
        "WeepForTheDeparted.Common.GlobalNPCs",
        "WeepForTheDeparted.Common.Networking",
        "WeepForTheDeparted.Common.Players",
        "WeepForTheDeparted.Content.Projectiles",
    ];

    private static readonly string[] ForbiddenVisualTargets =
    [
        "WeepForTheDeparted.Content.Projectiles",
        "WeepForTheDeparted.Common.Networking",
        "WeepForTheDeparted.Common.GlobalNPCs",
        "WeepForTheDeparted.Common.Players",
        "WeepForTheDeparted.Common.Systems",
    ];

    private static readonly string[] LeafDisallowedTargets =
    [
        "WeepForTheDeparted.Common.Visuals.WeepWorldRenderHub",
        "WeepForTheDeparted.Common.Visuals.NihilityDomainSystem",
        "WeepForTheDeparted.Common.Visuals.OctoboltPortalRenderSystem",
        "WeepForTheDeparted.Common.Visuals.OctoboltVfxRenderer",
        "WeepForTheDeparted.Common.Visuals.Water.DomainWater",
    ];

    private static readonly string[] UiForbiddenSources =
    [
        "WeepForTheDeparted.Content.Items",
        "WeepForTheDeparted.Content.Buffs",
        "WeepForTheDeparted.Content.Projectiles",
        "WeepForTheDeparted.Content.Visuals",
        "WeepForTheDeparted.Content.Shaders",
        "WeepForTheDeparted.Common.Configs",
        "WeepForTheDeparted.Common.Players",
        "WeepForTheDeparted.Common.GlobalNPCs",
        "WeepForTheDeparted.Common.GlobalProjectiles",
        "WeepForTheDeparted.Common.Systems",
        "WeepForTheDeparted.Common.Networking",
        "WeepForTheDeparted.Common.Visuals",
    ];

    private static readonly string[] DomainNetForbiddenTargets =
    [
        "WeepForTheDeparted.Content.Projectiles",
        "WeepForTheDeparted.Common.GlobalNPCs",
    ];

    private static readonly string[] WeepNetworkSystemForbiddenTargets =
    [
        "WeepForTheDeparted.Content.Projectiles",
    ];

    private static readonly string[] VisualHostForbiddenTargets =
    [
        "WeepForTheDeparted.Common.Visuals.WeepVisualHost",
        "WeepForTheDeparted.Common.Visuals.IWeepDomainVisualHost",
    ];

    private static readonly string[] LeafControllerForbiddenTargets =
    [
        "WeepForTheDeparted.Common.Players.NaughtPlayer",
        "WeepForTheDeparted.Content.Projectiles.SlashedDreamUltimate",
        "WeepForTheDeparted.Common.Networking",
        "WeepForTheDeparted.Common.Visuals",
        "WeepForTheDeparted.Common.UI",
        "WeepForTheDeparted.Common.GlobalNPCs",
        "WeepForTheDeparted.Common.GlobalProjectiles",
        "WeepForTheDeparted.Content.Items",
        "WeepForTheDeparted.Content.Visuals",
        "WeepForTheDeparted.Content.Shaders",
    ];

    private static readonly string[] PlayerLeafControllerForbiddenTargets =
    [
        .. LeafControllerForbiddenTargets,
        "WeepForTheDeparted.Content.Projectiles",
    ];

    internal static void Run()
    {
        TestDomainPresentationLeaf();
        TestDomainPresentationAudienceBounds();
        TestDomainPresentationBreakHold();
        TestWeepVisualFrameBuckets();
        TestOctoboltPortalFrameBuckets();
        TestWeepVisualHostFallbacksAndClear();
        TestScreenBreakUnregisteredHostFailsClosed();
        TestPendingRainDropsClearedWhenDomainInactive();
        TestCompiledIlDagInvariants();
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
                            - DomainWaveTuning.MaxDomainRadius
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

    private static void TestDomainPresentationAudienceBounds()
    {
        float maxRadius = DomainWaveTuning.MaxDomainRadius;
        Assert(
            DomainPresentation.IsNearbyAudience(new Vector2(maxRadius, 0f), Vector2.Zero)
                && !DomainPresentation.IsNearbyAudience(
                    new Vector2(maxRadius + 1f, 0f),
                    Vector2.Zero
                ),
            "IsNearbyAudience must match DomainWaveTuning.MaxDomainRadius."
        );

        Assert(
            DomainPresentation.IsViewportInsideAudience(
                new Vector2(99999f, 99999f),
                Terraria.ID.NetmodeID.SinglePlayer,
                Vector2.Zero,
                1920,
                1080,
                Matrix.CreateScale(0f)
            ),
            "SinglePlayer viewport must always be considered inside audience."
        );

        Assert(
            !DomainPresentation.IsViewportInsideAudience(
                Vector2.Zero,
                Terraria.ID.NetmodeID.MultiplayerClient,
                Vector2.Zero,
                1920,
                1080,
                Matrix.CreateScale(0f)
            ),
            "Singular view transform must fail closed in multiplayer."
        );

        Assert(
            DomainPresentation.IsViewportInsideAudience(
                new Vector2(500f, 500f),
                Terraria.ID.NetmodeID.MultiplayerClient,
                Vector2.Zero,
                1000,
                1000,
                Matrix.Identity
            )
                && !DomainPresentation.IsViewportInsideAudience(
                    Vector2.Zero,
                    Terraria.ID.NetmodeID.MultiplayerClient,
                    Vector2.Zero,
                    2000,
                    1000,
                    Matrix.CreateScale(0.5f, 0.5f, 1f)
                ),
            "Multiplayer viewport containment must account for view transform zoom."
        );

        int savedNetMode = Main.netMode;
        Terraria.Graphics.SpriteViewMatrix savedViewMatrix = Main.GameViewMatrix;
        try
        {
            Main.GameViewMatrix = null!;
            Main.netMode = Terraria.ID.NetmodeID.SinglePlayer;
            Assert(
                DomainPresentation.IsViewportInsideAudience(new Vector2(99999f, 99999f)),
                "1-arg IsViewportInsideAudience must short-circuit true in SinglePlayer without GameViewMatrix."
            );

            Main.netMode = Terraria.ID.NetmodeID.MultiplayerClient;
            Assert(
                !DomainPresentation.IsViewportInsideAudience(Vector2.Zero),
                "1-arg IsViewportInsideAudience must fail closed in multiplayer when GameViewMatrix is null."
            );
        }
        finally
        {
            Main.netMode = savedNetMode;
            Main.GameViewMatrix = savedViewMatrix;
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
                    && WeepVisualFrameBuckets.ActiveSwings.Count == 0
                    && WeepVisualFrameBuckets.ActiveMirrors.Count == 0
                    && WeepVisualFrameBuckets.ActiveUltScenes.Count == 0,
                "Cleared WeepVisualFrameBuckets must be empty."
            );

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
                    && WeepVisualFrameBuckets.ActiveSwings.Count == 0
                    && WeepVisualFrameBuckets.ActiveMirrors.Count == 0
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

    private static void TestOctoboltPortalFrameBuckets()
    {
        OctoboltPortalRenderSystem.ClearFrameBuckets();
        try
        {
            Assert(
                OctoboltPortalRenderSystem.ActiveRifts.Count == 0
                    && OctoboltPortalRenderSystem.ActiveCycleSlashes.Count == 0,
                "Cleared OctoboltPortalRenderSystem buckets must be empty."
            );
            OctoboltPortalRenderSystem.AddRift(new FakeRift());
            OctoboltPortalRenderSystem.AddCycleSlash(new FakeCycleSlash());
            Assert(
                OctoboltPortalRenderSystem.ActiveRifts.Count == 1
                    && OctoboltPortalRenderSystem.ActiveCycleSlashes.Count == 1,
                "OctoboltPortalRenderSystem buckets did not record rift/cycle slash entries."
            );
            OctoboltPortalRenderSystem.ClearFrameBuckets();
            Assert(
                OctoboltPortalRenderSystem.ActiveRifts.Count == 0
                    && OctoboltPortalRenderSystem.ActiveCycleSlashes.Count == 0,
                "OctoboltPortalRenderSystem.ClearFrameBuckets must empty rift/cycle slash entries."
            );
        }
        finally
        {
            OctoboltPortalRenderSystem.ClearFrameBuckets();
        }
    }

    private static void TestWeepVisualHostFallbacksAndClear()
    {
        WeepVisualHost.ClearAll();
        try
        {
            var npc = new NPC();
            var player = new Player();
            DomainFieldPresentationState emptyField = WeepVisualHost.SelectDomainFieldOrDefault();
            LocalPlayerVignetteState emptyVignettes = WeepVisualHost.GetLocalPlayerVignettes();
            Assert(
                WeepVisualHost.Knots is null
                    && WeepVisualHost.Domain is null
                    && !WeepVisualHost.TryGetNpcGeneration(npc, out uint missingGen)
                    && missingGen == 0u
                    && !emptyField.IsActive
                    && !emptyField.IsUltimateSilencingMusic
                    && MathF.Abs(emptyField.ActiveMaxRadius - DomainWaveTuning.MaxDomainRadius)
                        < 0.001f
                    && emptyVignettes == default
                    && !WeepVisualHost.IsLocalPlayerInUltimate()
                    && !WeepVisualHost.CanDrawIdleSheath(player)
                    && !WeepVisualHost.CanPresentPlayer(player)
                    && !WeepVisualHost.CanCaptureDomainAttack(2, Vector2.Zero)
                    && !WeepVisualHost.IsInsideOwnerDomain(2, Vector2.Zero),
                "Unregistered WeepVisualHost must return safe defaults and fail TryGetNpcGeneration."
            );

            WeepVisualHost.RegisterKnots(new FakeKnotHost());
            WeepVisualHost.RegisterDomain(new FakeDomainHost());
            DomainFieldPresentationState activeField = WeepVisualHost.SelectDomainFieldOrDefault();
            LocalPlayerVignetteState vignettes = WeepVisualHost.GetLocalPlayerVignettes();

            Assert(
                WeepVisualHost.Knots is not null
                    && WeepVisualHost.Domain is not null
                    && WeepVisualHost.TryGetNpcGeneration(npc, out uint gen)
                    && gen == 42u
                    && WeepVisualHost.Knots.GetKnotStackCount(npc) == 9
                    && WeepVisualHost.CanPresentPlayer(player)
                    && WeepVisualHost.CanDrawIdleSheath(player)
                    && WeepVisualHost.CanCaptureDomainAttack(2, Vector2.Zero)
                    && WeepVisualHost.IsInsideOwnerDomain(2, Vector2.Zero)
                    && WeepVisualHost.IsLocalPlayerInUltimate()
                    && MathF.Abs(vignettes.OctoboltAlpha - 0.35f) < 0.001f
                    && MathF.Abs(vignettes.UltCameraIntensity - 0.65f) < 0.001f
                    && activeField.IsActive
                    && activeField.IsUltimateSilencingMusic
                    && MathF.Abs(activeField.ActiveMaxRadius - 1500f) < 0.001f,
                "Registered WeepVisualHost interfaces did not fire."
            );

            WeepVisualHost.ClearKnots();
            Assert(
                WeepVisualHost.Knots is null
                    && !WeepVisualHost.TryGetNpcGeneration(npc, out _)
                    && WeepVisualHost.Domain is not null
                    && WeepVisualHost.CanPresentPlayer(player),
                "ClearKnots must only clear the knot host."
            );

            WeepVisualHost.RegisterKnots(new FakeKnotHost());
            WeepVisualHost.ClearDomain();
            Assert(
                WeepVisualHost.Domain is null
                    && !WeepVisualHost.SelectDomainFieldOrDefault().IsActive
                    && WeepVisualHost.Knots is not null
                    && WeepVisualHost.TryGetNpcGeneration(npc, out _),
                "ClearDomain must only clear the domain host."
            );
        }
        finally
        {
            WeepVisualHost.ClearAll();
        }
        Assert(
            WeepVisualHost.Knots is null
                && WeepVisualHost.Domain is null
                && !WeepVisualHost.SelectDomainFieldOrDefault().IsActive,
            "ClearAll must clear both knot and domain hosts."
        );
    }

    private static void TestScreenBreakUnregisteredHostFailsClosed()
    {
        NPC[]? savedNpcs = Main.npc;
        WeepVisualHost.ClearAll();
        ScreenBreakFinisherSystem.ClearAll();
        try
        {
            var target = new NPC
            {
                active = true,
                life = 100,
                position = new Vector2(500f, 600f),
                width = 40,
                height = 40,
            };
            Main.npc = new NPC[Main.maxNPCs + 1];
            Main.npc[0] = target;

            var initialFocal = new Vector2(100f, 200f);
            ScreenBreakFinisherSystem.Start(
                owner: 0,
                focal: initialFocal,
                target: 0,
                generation: 0u
            );
            Assert(
                ScreenBreakFinisherSystem.IsTrackingTarget,
                "Start with valid target index must enable target tracking."
            );

            ScreenBreakFinisherSystem.FollowTarget();
            Assert(
                !ScreenBreakFinisherSystem.IsTrackingTarget
                    && ScreenBreakFinisherSystem.FocalWorld == initialFocal,
                "FollowTarget with unregistered WeepVisualHost must fail closed instead of matching 0u == 0u."
            );
        }
        finally
        {
            ScreenBreakFinisherSystem.ClearAll();
            WeepVisualHost.ClearAll();
            Main.npc = savedNpcs;
        }
    }

    private static void TestPendingRainDropsClearedWhenDomainInactive()
    {
        bool savedGameMenu = Main.gameMenu;
        WeepVisualFrameBuckets.ClearAll();
        DomainPresentation.ClearAll();
        try
        {
            Main.gameMenu = false;
            WeepVisualFrameBuckets.EnqueueRainDrop(new Vector2(32f, 64f));
            Assert(
                WeepVisualFrameBuckets.PendingRainDrops.Count == 1,
                "Expected queued raindrop before inactive wake update."
            );

            var inactiveFrame = DomainPresentation.ResolveFrame();
            Assert(!inactiveFrame.IsDomainActive, "Expected inactive DomainPresentationFrame.");
            DomainWater.UpdateWakes(in inactiveFrame);
            Assert(
                WeepVisualFrameBuckets.PendingRainDrops.Count == 0,
                "UpdateWakes must clear PendingRainDrops when domain is inactive."
            );
        }
        finally
        {
            Main.gameMenu = savedGameMenu;
            WeepVisualFrameBuckets.ClearAll();
            DomainPresentation.ClearAll();
        }
    }

    private static void TestCompiledIlDagInvariants()
    {
        string assemblyPath = typeof(WeepVisualHost).Assembly.Location;
        Dictionary<string, TypeEdgeSet> graph = BuildCompiledDependencyGraph(assemblyPath);

        AssertNegativeSelfTests(graph);

        var violations = new List<string>();
        CollectNamespaceDagViolations(graph, violations);
        CollectTypeDagViolations(graph, violations);

        Assert(
            violations.Count == 0,
            "Compiled-IL DAG violations:\n  - "
                + string.Join("\n  - ", violations.OrderBy(static v => v, StringComparer.Ordinal))
        );
    }

    private static void AssertNegativeSelfTests(Dictionary<string, TypeEdgeSet> graph)
    {
        AssertEdgeExists(
            graph,
            "WeepForTheDeparted.Common.Networking.WeepNetworkSystem",
            "WeepForTheDeparted.Common.Visuals.WeepVisualHost",
            "Negative self-test: WeepNetworkSystem -> WeepVisualHost"
        );
        AssertEdgeExists(
            graph,
            "WeepForTheDeparted.Common.Visuals.OctoboltPortalRenderSystem",
            "WeepForTheDeparted.Common.Visuals.OctoboltVfxRenderer",
            "Negative self-test: OctoboltPortalRenderSystem -> OctoboltVfxRenderer"
        );
        AssertEdgeExists(
            graph,
            "WeepForTheDeparted.Common.Visuals.Water.DomainWater",
            "WeepForTheDeparted.Common.Visuals.WeepVisualFrameBuckets",
            "Negative self-test: DomainWater -> WeepVisualFrameBuckets"
        );
    }

    private static void CollectNamespaceDagViolations(
        Dictionary<string, TypeEdgeSet> graph,
        List<string> violations
    )
    {
        foreach ((string sourceType, TypeEdgeSet edges) in graph)
        {
            if (IsInNamespacePrefix(edges.OuterNamespace, "WeepForTheDeparted.Content.Shaders"))
                CollectForbiddenTargets(
                    sourceType,
                    edges.Targets,
                    ForbiddenShaderTargets,
                    violations
                );

            if (IsInNamespacePrefix(edges.OuterNamespace, "WeepForTheDeparted.Common.Visuals"))
            {
                CollectForbiddenTargets(
                    sourceType,
                    edges.Targets,
                    ForbiddenVisualTargets,
                    violations
                );
                CollectForbiddenTargets(sourceType, edges.Targets, ["ChrysosLib.UI"], violations);
                if (
                    !string.Equals(
                        sourceType,
                        "WeepForTheDeparted.Common.Visuals.WeepVisualHost",
                        StringComparison.Ordinal
                    )
                )
                    CollectForbiddenTargets(
                        sourceType,
                        edges.Targets,
                        ["WeepForTheDeparted.Common.Visuals.IWeepDomainVisualHost"],
                        violations
                    );
            }

            if (UiForbiddenSources.Any(prefix => IsInNamespacePrefix(edges.OuterNamespace, prefix)))
                CollectForbiddenTargets(
                    sourceType,
                    edges.Targets,
                    ["WeepForTheDeparted.Common.UI"],
                    violations
                );
        }
    }

    private static void CollectTypeDagViolations(
        Dictionary<string, TypeEdgeSet> graph,
        List<string> violations
    )
    {
        CheckLeafDisallowed(
            graph,
            "WeepForTheDeparted.Common.Visuals.WeepVisualFrameBuckets",
            violations
        );
        CheckLeafDisallowed(
            graph,
            "WeepForTheDeparted.Common.Visuals.DomainPresentation",
            violations
        );
        CheckTypeDisallowed(
            graph,
            "WeepForTheDeparted.Common.Networking.DomainNet",
            DomainNetForbiddenTargets,
            violations
        );
        CheckTypeDisallowed(
            graph,
            "WeepForTheDeparted.Common.Networking.WeepNetworkSystem",
            WeepNetworkSystemForbiddenTargets,
            violations
        );
        CheckTypeDisallowed(
            graph,
            "WeepForTheDeparted.Common.Visuals.DomainPresentation",
            VisualHostForbiddenTargets,
            violations
        );
        CheckTypeDisallowed(
            graph,
            "WeepForTheDeparted.Common.Visuals.BlackHoleSky",
            VisualHostForbiddenTargets,
            violations
        );
        CheckTypeDisallowed(
            graph,
            "WeepForTheDeparted.Common.Visuals.NihilityDomainShaderData",
            VisualHostForbiddenTargets,
            violations
        );
        CheckTypeDisallowed(
            graph,
            "WeepForTheDeparted.Content.Projectiles.UltimateTimeline",
            LeafControllerForbiddenTargets,
            violations
        );
        CheckTypeDisallowed(
            graph,
            "WeepForTheDeparted.Common.Players.NaughtDashState",
            PlayerLeafControllerForbiddenTargets,
            violations
        );
        CheckTypeDisallowed(
            graph,
            "WeepForTheDeparted.Common.Players.NaughtCharmRuntime",
            PlayerLeafControllerForbiddenTargets,
            violations
        );
    }

    private static bool IsInNamespacePrefix(string ns, string prefix) =>
        string.Equals(ns, prefix, StringComparison.Ordinal)
        || ns.StartsWith(prefix + ".", StringComparison.Ordinal);

    private static void CollectForbiddenTargets(
        string sourceType,
        HashSet<string> targets,
        string[] forbiddenPrefixes,
        List<string> violations
    )
    {
        violations.AddRange(
            targets
                .Where(target =>
                    forbiddenPrefixes.Any(prefix => IsInNamespacePrefix(target, prefix))
                )
                .Select(target => $"{sourceType} -> {target}")
        );
    }

    private static void CheckLeafDisallowed(
        Dictionary<string, TypeEdgeSet> graph,
        string leafType,
        List<string> violations
    ) => CheckTypeDisallowed(graph, leafType, LeafDisallowedTargets, violations);

    private static void CheckTypeDisallowed(
        Dictionary<string, TypeEdgeSet> graph,
        string typeName,
        string[] disallowedTargets,
        List<string> violations
    )
    {
        if (!graph.TryGetValue(typeName, out TypeEdgeSet? edges))
            throw new InvalidOperationException(
                $"[VisualDagTests] Type not found in IL graph: {typeName}"
            );
        CollectForbiddenTargets(typeName, edges.Targets, disallowedTargets, violations);
    }

    private static void AssertEdgeExists(
        Dictionary<string, TypeEdgeSet> graph,
        string sourceType,
        string targetType,
        string label
    )
    {
        Assert(
            graph.TryGetValue(sourceType, out TypeEdgeSet? edges)
                && edges.Targets.Contains(targetType),
            $"{label} was not detected by the compiled-IL inspector."
        );
    }

    private sealed class FakeKnotHost : IWeepKnotVisualHost
    {
        public bool TryGetNpcGeneration(NPC npc, out uint generation)
        {
            generation = 42u;
            return true;
        }

        public void DrawAllKnots(SpriteBatch spriteBatch, Vector2 screenPosition) { }

        public bool TryGetWitheredRiverVisualState(
            NPC npc,
            out float fade,
            out float flash,
            out float seed
        )
        {
            fade = flash = seed = 0f;
            return false;
        }

        public NPC ResolveKnotAnchor(NPC npc) => npc;

        public int GetKnotStackCount(NPC npc) => 9;

        public Vector2 ComputeKnotWorldPosition(NPC npc, out bool isBoss)
        {
            isBoss = false;
            return Vector2.Zero;
        }
    }

    private sealed class FakeDomainHost : IWeepDomainVisualHost
    {
        public LocalPlayerVignetteState GetLocalPlayerVignettes() => new(0.35f, 0.65f);

        public bool IsLocalPlayerInUltimate() => true;

        public bool CanDrawIdleSheath(Player player) => true;

        public bool CanPresentPlayer(Player player) => true;

        public bool CanCaptureDomainAttack(int owner, Vector2 worldPos) => owner == 2;

        public bool Contains(int owner, Vector2 worldPos) => owner == 2;

        public DomainFieldPresentationState SelectDomainField() =>
            new(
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
                WaterlineWorldY: 600f,
                IsUltimateSilencingMusic: true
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

        public void DrawPortalBackground(ref OctoboltVfxRenderer.PassScope scope) { }

        public void DrawForegroundOverlay(ref OctoboltVfxRenderer.PassScope scope) { }
    }

    private sealed class FakeCycleSlash : ICycleSlashRenderable
    {
        public bool IsRenderActive => true;
        public int RenderOwnerSlot => 0;
        public bool IsSlashVfxVisible => false;

        public void DrawSlashVfxDirect(ref OctoboltVfxRenderer.PassScope scope) { }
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
