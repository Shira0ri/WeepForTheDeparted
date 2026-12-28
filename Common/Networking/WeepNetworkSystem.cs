using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.GlobalProjectiles;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.Networking;

public sealed class WeepNetworkSystem : ModSystem
{
    private readonly bool[] joined = new bool[Main.maxPlayers];

    public override void ClearWorld()
    {
        Array.Clear(joined);
        NaughtPlayer.ResetNetworkSessions();
        CasterProjectile.ResetGenerations();
        CrimsonKnotGlobalNpc.ResetGenerations();
        DomainNet.Clear();
        WeepCueRouter.Clear();
        UltimateNet.Clear();
        DismemberNet.Clear();
        WeepNet.ResetMalformedLog();
        WeepProjectile.ResetMalformedLog();
        Content.Projectiles.Charms.VoidFissure.ClearCooldowns();
    }

    public override void OnWorldLoad() => ClearWorld();

    public override void OnWorldUnload() => ClearWorld();

    public override void Load() => WeepVisualHost.RegisterDomain(new DomainVisualHost());

    private sealed class DomainVisualHost : IWeepDomainVisualHost
    {
        public float DefaultDomainMaxRadius => DomainNet.MaxRadius;

        public bool CanDrawIdleSheath(Player player) => NaughtPlayer.CanDrawIdleSheath(player);

        public float GetOctoboltVignetteAlpha(Player player) =>
            player.TryGetModPlayer<NaughtPlayer>(out var naught)
                ? naught.OctoboltVignetteAlpha
                : 0f;

        public float GetUltCameraVignetteIntensity(Player player) =>
            player.TryGetModPlayer<NaughtPlayer>(out var naught)
                ? naught.UltCameraVignetteIntensity
                : 0f;

        public bool IsPlayerInUltimate(Player player) =>
            player.TryGetModPlayer<NaughtPlayer>(out var naught) && naught.IsInUltimate;

        public bool CanPresentPlayer(Player player) => DomainNet.CanPresent(player);

        public bool ViewportInside(Vector2 worldOrigin) => DomainNet.ViewportInside(worldOrigin);

        public bool IsNearby(Vector2 worldPos, Vector2 origin) =>
            DomainNet.IsNearby(worldPos, origin);

        public bool ContainsFull(int owner, Vector2 worldPos) =>
            DomainNet.ContainsFull(owner, worldPos);

        public bool Contains(int owner, Vector2 worldPos) => DomainNet.Contains(owner, worldPos);

        public bool HasActiveUltimateForOwner(int owner) =>
            CasterProjectile.Find<Content.Projectiles.SlashedDreamUltimate>(owner) != null;

        public bool IsUltimateSilencingMusic(int casterSlot) =>
            CasterProjectile.Find<Content.Projectiles.SlashedDreamUltimate>(casterSlot)
                is { Timer: >= 60 };

        public DomainFieldPresentationState SelectDomainField()
        {
            DomainNet.Select();
            int caster = DomainNet.SelectedCaster;
            if (DomainNet.Selected is not { } field)
                return new DomainFieldPresentationState(
                    IsActive: false,
                    SelectedCaster: caster,
                    IsPartial: false,
                    Phase: 0,
                    Wave: 0,
                    ActiveMaxRadius: DomainNet.MaxRadius,
                    AudienceOrigin: Vector2.Zero,
                    RevealRadius: 0f,
                    Progress: 0f,
                    WaveOrigin: Vector2.Zero,
                    WaveRadius: 0f,
                    WaveProgress: 0f,
                    WaterlineWorldY: 0f
                );

            return new DomainFieldPresentationState(
                IsActive: true,
                SelectedCaster: caster,
                IsPartial: field.IsPartial,
                Phase: field.Phase,
                Wave: field.Wave,
                ActiveMaxRadius: field.ActiveMaxRadius,
                AudienceOrigin: field.AudienceOrigin(caster),
                RevealRadius: field.IsPartial ? field.WaveRadius : field.RevealRadius,
                Progress: field.Progress,
                WaveOrigin: field.WaveOrigin,
                WaveRadius: field.WaveRadius,
                WaveProgress: field.WaveProgress,
                WaterlineWorldY: field.WaterlineWorldY
            );
        }
    }

    public override void Unload()
    {
        WeepVisualHost.ClearDomain();
        ClearWorld();
    }

    public override void PostUpdateEverything()
    {
        DomainNet.Update();
        if (Main.netMode == NetmodeID.SinglePlayer)
            return;

        DismemberNet.Update();
        if (Main.netMode == NetmodeID.Server)
        {
            foreach (Player player in Main.ActivePlayers)
                player.GetModPlayer<NaughtPlayer>().PublishState();

            CasterProjectile.FlushSpawns();
            foreach (Projectile projectile in Main.ActiveProjectiles)
                if (projectile.ModProjectile is Content.Projectiles.SlashedDreamUltimate ultimate)
                    ultimate.Publish();

            for (int slot = 0; slot < Main.maxPlayers; slot++)
            {
                bool connected =
                    Main.player[slot].active && Netplay.Clients[slot] is { State: >= 10 };
                if (connected && !joined[slot])
                {
                    foreach (Player player in Main.ActivePlayers)
                        player.GetModPlayer<NaughtPlayer>().SyncPlayer(slot, -1, false);
                    Main.player[slot].GetModPlayer<NaughtPlayer>().HandleServerPlayerJoin();
                    FleetingStepSystem.SendJoinState(slot);
                    DismemberNet.SendJoinState(slot);
                }
                joined[slot] = connected;
            }
        }
    }
}
