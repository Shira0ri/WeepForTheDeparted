using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DomainNet
{
    internal static void RunBladeSpriteTests()
    {
        int savedNetMode = Main.netMode;
        Field saved = fields[0];
        var savedDomain = WeepVisualHost.Domain;
        try
        {
            WeepVisualHost.RegisterDomain(new BladeSpriteTestHost());
            fields[0] = new Field { Phase = 2, Origin = Vector2.Zero };
            Main.netMode = NetmodeID.SinglePlayer;
            CheckBladeSprite(0, Vector2.Zero, true);
            CheckBladeSprite(0, new Vector2(MaxRadius + 1f, 0f), true);
            Main.netMode = NetmodeID.MultiplayerClient;
            CheckBladeSprite(0, new Vector2(MaxRadius + 1f, 0f), false);
            Main.netMode = NetmodeID.SinglePlayer;
            CheckBladeSprite(-1, Vector2.Zero, false);
            CheckBladeSprite(Main.maxPlayers, Vector2.Zero, false);
            fields[0].IsPartial = true;
            fields[0].Wave = 2;
            CheckBladeSprite(0, Vector2.Zero, true);
            CheckBladeSprite(0, new Vector2(fields[0].ActiveMaxRadius + 1f, 0f), false);
            fields[0].Wave = 0;
            CheckBladeSprite(0, Vector2.Zero, false);
            fields[0].Phase = 0;
            CheckBladeSprite(0, Vector2.Zero, false);
        }
        finally
        {
            Main.netMode = savedNetMode;
            if (savedDomain is null)
                WeepVisualHost.ClearDomain();
            else
                WeepVisualHost.RegisterDomain(savedDomain);
            fields[0] = saved;
        }
    }

    private sealed class BladeSpriteTestHost : IWeepDomainVisualHost
    {
        float IWeepDomainVisualHost.DefaultDomainMaxRadius => MaxRadius;

        bool IWeepDomainVisualHost.CanDrawIdleSheath(Player player) => false;

        float IWeepDomainVisualHost.GetOctoboltVignetteAlpha(Player player) => 0f;

        float IWeepDomainVisualHost.GetUltCameraVignetteIntensity(Player player) => 0f;

        bool IWeepDomainVisualHost.IsPlayerInUltimate(Player player) => false;

        bool IWeepDomainVisualHost.CanPresentPlayer(Player player) => false;

        bool IWeepDomainVisualHost.ViewportInside(Vector2 worldOrigin) => false;

        bool IWeepDomainVisualHost.IsNearby(Vector2 worldPos, Vector2 origin) => false;

        bool IWeepDomainVisualHost.ContainsFull(int owner, Vector2 worldPos) => false;

        bool IWeepDomainVisualHost.Contains(int owner, Vector2 worldPos) =>
            Contains(owner, worldPos);

        bool IWeepDomainVisualHost.HasActiveUltimateForOwner(int owner) => false;

        bool IWeepDomainVisualHost.IsUltimateSilencingMusic(int casterSlot) => false;

        DomainFieldPresentationState IWeepDomainVisualHost.SelectDomainField() => default;
    }

    private static void CheckBladeSprite(int owner, Vector2 position, bool red)
    {
        string expected = red ? "/NaughtUltBlade" : "/NaughtBlade";
        if (
            !NaughtDomainAttackVisuals
                .BladeTexturePath(owner, position)
                .EndsWith(expected, StringComparison.Ordinal)
        )
            throw new InvalidOperationException(
                "Blade sprite did not match its owner's full/partial domain."
            );
    }
}
