using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DomainNet
{
    internal static void RunAttackVisualSnapshotTests()
    {
        int savedNetMode = Main.netMode;
        Field savedOwner = fields[0];
        Field savedOther = fields[1];
        Projectile[] savedProjectiles = Main.projectile;
        var savedDomain = WeepVisualHost.Domain;
        try
        {
            WeepVisualHost.RegisterDomain(new AttackVisualTestHost());
            Main.projectile = new Projectile[Main.maxProjectiles + 1];
            for (int i = 0; i < Main.projectile.Length; i++)
                Main.projectile[i] = new Projectile { active = false };
            RunAttackVisualSnapshotChecks();
            VerifyAudienceOriginFallback();
            VerifyRevealSurgeCurve();
        }
        finally
        {
            Main.netMode = savedNetMode;
            if (savedDomain is null)
                WeepVisualHost.ClearDomain();
            else
                WeepVisualHost.RegisterDomain(savedDomain);
            fields[0] = savedOwner;
            fields[1] = savedOther;
            Main.projectile = savedProjectiles;
        }
    }

    private sealed class AttackVisualTestHost : IWeepDomainVisualHost
    {
        float IWeepDomainVisualHost.DefaultDomainMaxRadius => MaxRadius;

        bool IWeepDomainVisualHost.CanDrawIdleSheath(Player player) => false;

        float IWeepDomainVisualHost.GetOctoboltVignetteAlpha(Player player) => 0f;

        float IWeepDomainVisualHost.GetUltCameraVignetteIntensity(Player player) => 0f;

        bool IWeepDomainVisualHost.IsPlayerInUltimate(Player player) => false;

        bool IWeepDomainVisualHost.CanPresentPlayer(Player player) => false;

        bool IWeepDomainVisualHost.ViewportInside(Vector2 worldOrigin) => false;

        bool IWeepDomainVisualHost.IsNearby(Vector2 worldPos, Vector2 origin) => false;

        bool IWeepDomainVisualHost.ContainsFull(int owner, Vector2 worldPos) =>
            ContainsFull(owner, worldPos);

        bool IWeepDomainVisualHost.Contains(int owner, Vector2 worldPos) =>
            Contains(owner, worldPos);

        bool IWeepDomainVisualHost.HasActiveUltimateForOwner(int owner) => false;

        bool IWeepDomainVisualHost.IsUltimateSilencingMusic(int casterSlot) => false;

        DomainFieldPresentationState IWeepDomainVisualHost.SelectDomainField() => default;
    }

    private static void RunAttackVisualSnapshotChecks()
    {
        fields[0] = new Field { Phase = 2, Origin = Vector2.Zero };
        fields[1] = null!;
        Main.netMode = NetmodeID.SinglePlayer;
        CheckAttackSnapshot(0, Vector2.Zero, true);
        CheckAttackSnapshot(1, Vector2.Zero, false);
        CheckAttackSnapshot(-1, Vector2.Zero, false);
        CheckAttackSnapshot(Main.maxPlayers, Vector2.Zero, false);
        CheckAttackSnapshot(0, new Vector2(MaxRadius + 1f, 0f), true);
        Main.netMode = NetmodeID.Server;
        CheckAttackSnapshot(0, new Vector2(MaxRadius, 0f), true);
        CheckAttackSnapshot(0, new Vector2(MaxRadius + 1f, 0f), false);
        Main.netMode = NetmodeID.SinglePlayer;
        fields[0].IsPartial = true;
        CheckAttackSnapshot(0, Vector2.Zero, false);
        fields[0].IsPartial = false;
        fields[0].Phase = 1;
        fields[0].PhaseDuration = DomainWaveTuning.BaseOpenDurationTicks;
        fields[0].Start = WeepNet.Tick;
        CheckAttackSnapshot(0, Vector2.Zero, false);
        fields[0].Phase = 3;
        fields[0].PhaseDuration = DomainWaveTuning.BaseCloseDurationTicks;
        fields[0].StartRadius = MaxRadius;
        CheckAttackSnapshot(0, Vector2.Zero, true);
        fields[0].StartRadius = 0f;
        CheckAttackSnapshot(0, Vector2.Zero, false);
        fields[0].Phase = 0;
        CheckAttackSnapshot(0, Vector2.Zero, false);
    }

    private static void VerifyAudienceOriginFallback()
    {
        fields[0] = new Field { Phase = 2, Origin = new Vector2(320f, 180f) };
        fields[1] = null!;
        var fallback = new Vector2(99f, 77f);
        if (
            GetAudienceOrigin(0, fallback) != fields[0].Origin
            || GetAudienceOrigin(1, fallback) != fallback
        )
            throw new InvalidOperationException(
                "GetAudienceOrigin must return active field origin and fallback for null slots."
            );
    }

    private static void VerifyRevealSurgeCurve()
    {
        float split = NihilityDomainVisualTuning.RevealSurgeStart;
        float atTouch = ExpandRevealRadius(split, MaxRadius, surge: true);
        float atEnd = ExpandRevealRadius(1f, MaxRadius, surge: true);
        float mpAtEnd = ExpandRevealRadius(1f, MaxRadius, surge: false);
        float earlyStep =
            ExpandRevealRadius(split, MaxRadius, surge: true)
            - ExpandRevealRadius(split - 0.05f, MaxRadius, surge: true);
        float surgeStep =
            ExpandRevealRadius(1f, MaxRadius, surge: true)
            - ExpandRevealRadius(0.95f, MaxRadius, surge: true);
        if (
            !float.IsFinite(atTouch)
            || !float.IsFinite(atEnd)
            || !float.IsFinite(mpAtEnd)
            || !float.IsFinite(earlyStep)
            || !float.IsFinite(surgeStep)
            || Math.Abs(atTouch - MaxRadius) > 0.01f
            || atEnd < MaxRadius + NihilityDomainVisualTuning.RevealSurgeDistance - 1f
            || Math.Abs(mpAtEnd - MaxRadius) > 0.01f
            || surgeStep <= earlyStep * 100f
        )
            throw new InvalidOperationException(
                "Reveal wave must decelerate to MaxRadius then surge across the world in SP."
            );
    }

    private static void CheckAttackSnapshot(int owner, Vector2 position, bool expected)
    {
        if (NaughtDomainAttackVisuals.Capture(owner, position) != expected)
            throw new InvalidOperationException(
                "Attack visuals must use the owner's contained full field."
            );
    }
}
