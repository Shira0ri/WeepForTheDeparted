using System;
using System.Collections.Generic;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing
{
    private void UpdateActiveSlashEvents()
    {
        if (Owner == null)
            return;

        for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
        {
            ActiveSlash a = ActiveSlashes[i];
            float lt = ComboAge - a.BirthAge;
            if (lt >= a.Def.Life)
            {
                ActiveSlashes.RemoveAt(i);
                continue;
            }

            if (lt >= a.Def.GatherFrames)
            {
                if (!a.SoundPlayed)
                {
                    a.SoundPlayed = true;
                    PlayMelodicSlashSound(a.Beat);
                }
                if (a.Beat == 3 && !a.FinisherReleased)
                {
                    a.FinisherReleased = true;
                    OnFinisherRelease(a.Beat, a.Aim.ToRotationVector2(), Projectile.damage);
                }
            }

            if (lt >= a.Def.GatherFrames && lt <= a.Def.SweepFrames)
            {
                float sweepP = NaughtSlashArcRenderer.Sweep(in a.Def, lt);
                Vector2 center = CenterOf(Owner, a);
                Vector2 tip = NaughtSlashArcRenderer.OuterPointAt(
                    in a.Def,
                    center,
                    MathHelper.Clamp(sweepP, 0.05f, 0.95f),
                    lt
                );
                OnBeatSlash(a.Beat, sweepP, tip);

                if (!a.ExWaveSpawned && sweepP >= 0.45f && a.DomainRed)
                {
                    a.ExWaveSpawned = true;
                    ExecuteSureHit(a, liveWedge: null);
                }

                SpawnActiveSlashParticles(Projectile.owner, a, lt, center, sweepP);
            }

            if (lt >= a.Def.GatherFrames && !a.SureHitSweepFinished)
                ProcessLiveSureHitSweep(a, lt);
        }
    }

    private void ProcessLiveSureHitSweep(ActiveSlash a, float lt)
    {
        if (Owner is not { } owner)
            return;

        if (a.Beat == 3 && !a.DomainRed)
        {
            if (SureHitSectorGeometry.TryComputeLiveBeat3Wedge(in a.Def, lt, out SectorWedge wedge))
            {
                ExecuteSureHit(a, liveWedge: wedge);
                if (!Main.dedServ && Projectile.owner == Main.myPlayer)
                {
                    var naughtPlayer = owner.GetModPlayer<NaughtPlayer>();
                    if (!naughtPlayer.IsTargetInAnyDomainForE4(owner.MountedCenter))
                    {
                        if (lt >= a.Def.SweepFrames)
                            SureHitSectorSystem.BeginDissolve(owner.Center, in wedge);
                        else
                            SureHitSectorSystem.UpdateLiveSweep(owner.Center, in wedge);
                    }
                }
            }

            if (lt >= a.Def.SweepFrames)
                a.SureHitSweepFinished = true;
            return;
        }

        if (lt >= a.Def.SweepFrames)
        {
            if (a.DomainRed && !a.ExWaveSpawned)
            {
                a.ExWaveSpawned = true;
                ExecuteSureHit(a, liveWedge: null);
            }
            a.SureHitSweepFinished = true;
        }
    }

    private static void SpawnActiveSlashParticles(
        int owner,
        ActiveSlash a,
        float lt,
        Vector2 center,
        float sweepP
    )
    {
        if (!Main.dedServ && Main.rand.NextBool(2))
        {
            float u = Main.rand.NextFloat(0.15f, MathF.Max(0.20f, sweepP));
            Vector2 sparkPos = NaughtSlashArcRenderer.OuterPointAt(in a.Def, center, u, lt);
            float dirSign = MathF.Sign(a.Def.Flip);
            Vector2 tangent = (sparkPos - center)
                .SafeNormalize(Vector2.UnitX)
                .RotatedBy(dirSign * MathHelper.PiOver2);
            Color sCol = NaughtDomainAttackVisuals.Tint(
                Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60),
                a.DomainRed
            );
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                sparkPos,
                tangent * Main.rand.NextFloat(2.2f, 4.8f),
                sCol,
                0.85f
            );

            if (a.Beat == 3 && Main.rand.NextBool(3))
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    owner,
                    sparkPos,
                    tangent * Main.rand.NextFloat(1.1f, 2.5f),
                    new Color(245, 30, 55, 220),
                    0.72f
                );
        }
    }
}
