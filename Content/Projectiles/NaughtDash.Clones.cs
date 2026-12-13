using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles.Charms;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtDash
{
    private void SpawnDashClone(NaughtPlayer naughtPlayer)
    {
        var profile = WeepBalance.Active;
        int cloneType = ModContent.ProjectileType<NaughtClone>();
        int maxClones = naughtPlayer.HasShadowMarionette
            ? NaughtClone.MaxMarionetteClones
            : profile.BasekitMaxClones;
        var activeClones = new List<NaughtClone>(8);

        int existingRemaining = CollectActiveDashClones(naughtPlayer, cloneType, activeClones);

        RemoveExcessDashClones(activeClones, maxClones);

        int cloneIdx = CasterProjectile.Spawn(
            Projectile.GetSource_FromThis(),
            naughtPlayer.Player.position,
            Vector2.Zero,
            cloneType,
            0,
            0f,
            naughtPlayer.Player.whoAmI
        );

        if (
            cloneIdx >= 0
            && cloneIdx < Main.maxProjectiles
            && Main.projectile[cloneIdx].ModProjectile is NaughtClone clone
        )
        {
            if (naughtPlayer.HasShadowMarionette)
            {
                clone.IsMarionetteIndefinite = true;
                clone.AwaitingChainEnd = false;
                clone.Projectile.timeLeft = NaughtClone.DefaultLifetime;
            }
            else
            {
                bool awaiting = naughtPlayer.DashCharges > 0 && naughtPlayer.DashRecastWindow > 0;
                clone.AwaitingChainEnd = awaiting;
                foreach (NaughtClone existing in activeClones)
                {
                    if (!existing.IsMarionetteIndefinite && !existing.SyncDissipating)
                        existing.AwaitingChainEnd = awaiting;
                }

                int baseFuse = profile.CloneExpiryDelayTicks;
                int syncOffset = cloneIdx > Projectile.whoAmI ? 1 : 0;
                int syncTime =
                    existingRemaining > 0 && !awaiting ? existingRemaining + syncOffset : baseFuse;
                clone.Projectile.timeLeft = Math.Max(1, syncTime);
            }

            clone.SpawnSequence = naughtPlayer.AllocateCloneSequence();
            clone.CycleId =
                existingRemaining > 0 && activeClones.Count > 0
                    ? activeClones[^1].CycleId
                    : clone.SpawnSequence;
            dashCycleId = clone.CycleId;
            clone.PoseVariant = PickDistinctClonePose(activeClones);
            clone.CapturePose(naughtPlayer.Player, domainRed);
        }
    }

    private static byte PickDistinctClonePose(List<NaughtClone> activeClones)
    {
        int usedMask = 0;
        for (int i = 0; i < activeClones.Count; i++)
        {
            NaughtClone existing = activeClones[i];
            if (
                !existing.Projectile.active
                || existing.IsBeingCollected
                || existing.SyncDissipating
            )
                continue;
            usedMask |= 1 << (existing.PoseVariant % WeepOctoboltTuning.ClonePoseCount);
        }

        Span<byte> available = stackalloc byte[WeepOctoboltTuning.ClonePoseCount];
        int count = 0;
        for (byte p = 0; p < WeepOctoboltTuning.ClonePoseCount; p++)
        {
            if ((usedMask & (1 << p)) == 0)
                available[count++] = p;
        }

        if (count > 0)
            return available[Main.rand.Next(count)];

        return (byte)Main.rand.Next(WeepOctoboltTuning.ClonePoseCount);
    }

    private int CollectActiveDashClones(
        NaughtPlayer naughtPlayer,
        int cloneType,
        List<NaughtClone> activeClones
    )
    {
        int existingRemaining = -1;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                p.active
                && CasterProjectile.Slot(p) == naughtPlayer.Player.whoAmI
                && p.type == cloneType
                && p.ModProjectile is NaughtClone existingClone
            )
            {
                if (naughtPlayer.HasShadowMarionette)
                {
                    activeClones.Add(existingClone);
                }
                else if (!existingClone.SyncDissipating)
                {
                    // Account for Main.projectile update order so slot reuse never causes a 1-tick expiry desync
                    int rem = p.timeLeft - (i > Projectile.whoAmI ? 1 : 0);
                    if (rem > 0)
                    {
                        if (existingRemaining < 0)
                        {
                            existingRemaining = rem;
                        }
                        activeClones.Add(existingClone);
                    }
                }
            }
        }

        return existingRemaining;
    }

    private static void RemoveExcessDashClones(List<NaughtClone> activeClones, int maxClones)
    {
        if (activeClones.Count >= maxClones)
        {
            activeClones.Sort(
                static (a, b) =>
                {
                    int seqCmp = a.SpawnSequence.CompareTo(b.SpawnSequence);
                    return seqCmp != 0
                        ? seqCmp
                        : a.Projectile.whoAmI.CompareTo(b.Projectile.whoAmI);
                }
            );

            int toRemove = activeClones.Count - maxClones + 1;
            for (int r = 0; r < toRemove; r++)
            {
                activeClones[r].SuppressCycleOnKill = true;
                activeClones[r].Projectile.Kill();
            }
        }
    }
}
