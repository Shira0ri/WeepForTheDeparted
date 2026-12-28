using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    public static void DetonateShadowCrucibles(NaughtPlayer naughtPlayer)
    {
        if (naughtPlayer == null || !naughtPlayer.HasShadowCrucible || !WeepNet.Authority)
            return;

        int ownerWhoAmI = naughtPlayer.Player.whoAmI;
        var profile = WeepBalance.Active;
        int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();
        int maxCap = Math.Max(
            1,
            naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleWeaponCapMult)
        );
        int floorPerDebuff = naughtPlayer.GetNaughtAbilityDamage(profile.CrucibleFloorPerDebuff);
        bool playedAudio = false;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            TryDetonateCrucibleAnchor(
                Main.npc[i],
                naughtPlayer,
                ownerWhoAmI,
                profile,
                crucibleDebuffType,
                maxCap,
                floorPerDebuff,
                ref playedAudio
            );
        }
    }

    private static void TryDetonateCrucibleAnchor(
        NPC npc,
        NaughtPlayer naughtPlayer,
        int ownerWhoAmI,
        NaughtBalanceProfile profile,
        int crucibleDebuffType,
        int maxCap,
        int floorPerDebuff,
        ref bool playedAudio
    )
    {
        if (!npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
            return;

        NPC? anchor = ResolveKnotAnchor(npc);
        if (
            anchor == null
            || anchor.whoAmI != npc.whoAmI
            || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
        )
            return;

        bool hasDebuff = anchor.HasBuff(crucibleDebuffType);
        if (
            !hasDebuff
            && anchorData.CrucibleAccumulatedDot <= 0f
            && !anchorData.CrucibleExposedThisCycle
        )
            return;

        if (anchorData.CrucibleOwnerWhoAmI >= 0 && anchorData.CrucibleOwnerWhoAmI != ownerWhoAmI)
            return;

        float accumulatedDot = anchorData.CrucibleAccumulatedDot;
        bool wasExposed = hasDebuff || anchorData.CrucibleExposedThisCycle;
        int otherDebuffs = NaughtPlayer.CountUniqueDebuffsAcrossTarget(anchor, crucibleDebuffType);
        if (!wasExposed && accumulatedDot <= 0f)
        {
            ClearCrucibleOnAnchorAndSegments(anchor, crucibleDebuffType);
            return;
        }

        int finalBurst = ComputeCrucibleBurstDamage(
            anchor,
            accumulatedDot,
            otherDebuffs,
            profile,
            maxCap,
            floorPerDebuff
        );
        if (finalBurst <= 0)
        {
            ClearCrucibleOnAnchorAndSegments(anchor, crucibleDebuffType);
            return;
        }

        NPC? hitTarget =
            Main.netMode == NetmodeID.Server
                ? FindClosestDamageableSegment(anchor, naughtPlayer.Player.MountedCenter)
                : FindBestDamageableSegment(anchor, Main.screenPosition);
        if (hitTarget == null)
            return;

        ClearCrucibleOnAnchorAndSegments(anchor, crucibleDebuffType);
        int dealt = StrikeCrucibleDetonation(naughtPlayer, hitTarget, finalBurst);
        if (dealt > 0)
        {
            if (Main.netMode == NetmodeID.Server)
                WeepCueRouter.EmitTargeted(
                    naughtPlayer,
                    WeepCueId.CrucibleDetonation,
                    hitTarget.Center,
                    WeepCueTarget.FromImpactSize(hitTarget.Size),
                    value: dealt
                );
            else if (!Main.dedServ)
                SpawnCrucibleDetonationFx(hitTarget.Center, finalBurst, maxCap, ref playedAudio);
        }
    }

    internal static void PresentCrucibleDetonationClient(Vector2 pos, Vector2 size, int dealt)
    {
        if (Main.dedServ || dealt <= 0)
            return;

        bool playedAudio = false;
        float sizeScale = MathHelper.Clamp(MathF.Max(size.X, size.Y) / 160f, 0.35f, 1f);
        int maxCap = Math.Max(1, (int)MathF.Round(dealt / sizeScale));
        SpawnCrucibleDetonationFx(pos, dealt, maxCap, ref playedAudio);
    }

    private static int ComputeCrucibleBurstDamage(
        NPC anchor,
        float accumulatedDot,
        int otherDebuffs,
        NaughtBalanceProfile profile,
        int maxCap,
        int floorPerDebuff
    )
    {
        int dotBurst = (int)MathF.Round(accumulatedDot * profile.CruciblePopRatio);
        int floorBurst = Math.Min(otherDebuffs, 4) * floorPerDebuff;
        int rawBurst = Math.Max(dotBurst, floorBurst);
        if (rawBurst <= 0)
            return 0;

        int finalBurst = Math.Min(rawBurst, maxCap);
        if (IsBossTarget(anchor) && anchor.type != NPCID.TargetDummy)
        {
            int bossHpCap = Math.Max(1, (int)(anchor.lifeMax * profile.CrucibleBossHpCapRatio));
            finalBurst = Math.Min(finalBurst, bossHpCap);
        }
        return finalBurst;
    }

    private static int StrikeCrucibleDetonation(
        NaughtPlayer naughtPlayer,
        NPC hitTarget,
        int finalBurst
    ) =>
        naughtPlayer.StrikeNPC(
            hitTarget,
            finalBurst,
            hitDirection: 0,
            crit: false,
            knockBack: 0f,
            damageType: WeepCompatibility.TrueMelee,
            damageVariation: false,
            applyHitModifiers: false,
            allowDamageShare: false,
            modifyHit: static (ref NPC.HitModifiers modifiers) =>
            {
                modifiers.DefenseEffectiveness *= 0f;
            }
        );

    private static void SpawnCrucibleDetonationFx(
        Vector2 fxPos,
        int finalBurst,
        int maxCap,
        ref bool playedAudio
    )
    {
        float intensity = MathHelper.Clamp(finalBurst / (float)maxCap, 0.25f, 1f);
        var explosionTint = Color.Lerp(new Color(195, 55, 255), new Color(255, 45, 95), intensity);
        WeepParticles
            .Spawn<DimensionalExplosionPrt>(
                fxPos,
                Vector2.Zero,
                Color.White,
                0.85f + 0.45f * intensity
            )
            ?.Configure(22, explosionTint);

        int sparkCount = 8 + (int)MathF.Round(8f * intensity);
        for (int s = 0; s < sparkCount; s++)
        {
            float ang = MathHelper.TwoPi * s / sparkCount + Main.rand.NextFloat(-0.2f, 0.2f);
            Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(3.5f, 7.5f);
            Color col = s % 2 == 0 ? new Color(205, 60, 255) : new Color(255, 45, 90);
            WeepParticles.Spawn<VoidSparkPrt>(fxPos, vel, col, 0.85f + 0.25f * intensity);
        }

        int petalCount = 3 + (int)MathF.Round(3f * intensity);
        for (int p = 0; p < petalCount; p++)
        {
            Vector2 pVel = Main.rand.NextVector2Circular(4.2f, 4.2f) - Vector2.UnitY * 1.2f;
            WeepParticles.Spawn<CrimsonPetalPrt>(fxPos, pVel, new Color(245, 30, 55, 225), 0.85f);
        }

        if (!playedAudio)
        {
            playedAudio = true;
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.22f, Volume = 0.72f }, fxPos);
        }
    }
}
