using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals;

public partial class NihilityDomainSystem
{
    internal static void RunActiveDomainAdmissionTests()
    {
        var saved = (
            Main.netMode,
            IsDomainActive,
            IsPartialDomain,
            DomainRevealActive,
            DomainClosingActive,
            DomainRevealOrigin,
            DomainRevealRadius
        );
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            IsDomainActive = true;
            IsPartialDomain = false;
            DomainRevealActive = DomainClosingActive = false;
            DomainRevealOrigin = Vector2.Zero;
            DomainRevealRadius = 2800f;
            CheckAdmission(new Vector2(3000f, 0f), true);
            DomainRevealActive = true;
            CheckAdmission(new Vector2(3000f, 0f), false);
            CheckAdmission(new Vector2(2800f, 0f), true);
            DomainRevealActive = false;
            DomainClosingActive = true;
            CheckAdmission(new Vector2(3000f, 0f), false);
            DomainClosingActive = false;
            Main.netMode = NetmodeID.MultiplayerClient;
            CheckAdmission(new Vector2(3000f, 0f), false);
            CheckAdmission(new Vector2(100f, 0f), true);
            CheckEntityChainAndDistortionRules();
        }
        finally
        {
            (
                Main.netMode,
                IsDomainActive,
                IsPartialDomain,
                DomainRevealActive,
                DomainClosingActive,
                DomainRevealOrigin,
                DomainRevealRadius
            ) = saved;
        }
    }

    private static void CheckAdmission(Vector2 point, bool expected)
    {
        if (IsPositionInActiveDomain(point) != expected)
            throw new InvalidOperationException(
                "Authored SP held-full admission or MP finite admission changed."
            );
    }

    private static void CheckEntityChainAndDistortionRules()
    {
        if (
            !WeepEntityChainSystem.ShouldSkipChainDraw(true, true, true)
            || !WeepEntityChainSystem.ShouldSkipChainDraw(false, false, true)
            || !WeepEntityChainSystem.ShouldSkipChainDraw(false, true, false)
            || WeepEntityChainSystem.ShouldSkipChainDraw(false, true, true)
        )
            throw new InvalidOperationException("EntityChain draw-skip rules changed.");

        Rectangle zoomedOut = WeepEntityChainSystem.ComputeWorldBounds(
            Vector2.Zero,
            1000,
            500,
            Matrix.CreateScale(0.5f, 0.5f, 1f)
        );
        if (zoomedOut.Width != 2000 || zoomedOut.Height != 1000)
            throw new InvalidOperationException("EntityChain world bounds ignored zoom.");

        Rectangle singular = WeepEntityChainSystem.ComputeWorldBounds(
            new Vector2(10f, 20f),
            100,
            50,
            Matrix.CreateScale(0f)
        );
        if (singular != new Rectangle(10, 20, 100, 50))
            throw new InvalidOperationException("EntityChain singular transform fallback failed.");

        if (
            !WeepDualFieldDistortionSystem.ShouldQueueScreenBreak(false, false, true, false)
            || WeepDualFieldDistortionSystem.ShouldQueueScreenBreak(true, false, true, false)
            || !WeepDualFieldDistortionSystem.ShouldQueueScreenBreak(true, true, true, false)
            || WeepDualFieldDistortionSystem.ShouldQueueScreenBreak(false, true, true, true)
        )
            throw new InvalidOperationException("Distortion screen-break MP gating failed.");
    }
}
