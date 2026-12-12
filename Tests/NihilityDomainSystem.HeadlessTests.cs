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
}
