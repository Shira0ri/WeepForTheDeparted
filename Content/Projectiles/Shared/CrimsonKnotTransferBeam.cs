using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public static class CrimsonKnotTransferBeam
{
    public const int BeamDuration = 22;
    private const int MaxClientBeams = 64;

    [StructLayout(LayoutKind.Auto)]
    private struct ClientBeam
    {
        public Vector2 StartPos;
        public WeepNpcRef TargetRef;
        public int TimeLeft;
    }

    private static readonly List<ClientBeam> clientBeams = new();

    internal static void ClearClientBeams() => clientBeams.Clear();

    public static void SpawnBeam(IEntitySource source, Vector2 fromPos, int targetWhoAmI)
    {
        _ = source;
        if (Main.dedServ || Main.netMode == NetmodeID.Server)
            return;

        if ((uint)targetWhoAmI >= Main.maxNPCs || !Main.npc[targetWhoAmI].active)
            return;

        if (clientBeams.Count >= MaxClientBeams)
            clientBeams.RemoveAt(0);

        clientBeams.Add(
            new ClientBeam
            {
                StartPos = fromPos,
                TargetRef = WeepNpcRef.Of(targetWhoAmI),
                TimeLeft = BeamDuration,
            }
        );
    }

    internal static void UpdateClientBeams(bool presentedUltimate)
    {
        if (Main.dedServ || clientBeams.Count == 0)
            return;

        for (int i = clientBeams.Count - 1; i >= 0; i--)
        {
            ClientBeam beam = clientBeams[i];
            beam.TimeLeft--;
            NPC? target = beam.TargetRef.Resolve();
            if (beam.TimeLeft <= 0 || target == null)
            {
                clientBeams.RemoveAt(i);
                continue;
            }

            if (Main.rand.NextBool(2))
            {
                Vector2 targetPos = target.Center;
                float progress = Main.rand.NextFloat(0.1f, 0.95f);
                var particlePos = Vector2.Lerp(beam.StartPos, targetPos, progress);
                Vector2 vel =
                    (targetPos - beam.StartPos).SafeNormalize(Vector2.UnitX)
                    * Main.rand.NextFloat(3f, 7f);
                Color col = ResolveBeamSparkColor(presentedUltimate, Main.rand.NextBool());
                WeepParticles.Spawn<VoidSparkPrt>(particlePos, vel, col, 0.85f);
            }

            clientBeams[i] = beam;
        }
    }

    private static Color ResolveBeamSparkColor(bool presentedUltimate, bool usePrimaryTone)
    {
        if (presentedUltimate)
            return usePrimaryTone
                ? CrimsonKnotVisualTuning.GainSparkCrimsonColor
                : CrimsonKnotVisualTuning.GainSparkUltAccentColor;
        return usePrimaryTone
            ? CrimsonKnotVisualTuning.GainSparkVioletColor
            : CrimsonKnotVisualTuning.GainSparkVioletAccentColor;
    }

    internal static void DrawClientBeams(
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        bool presentedUltimate
    )
    {
        if (Main.dedServ || clientBeams.Count == 0)
            return;

        if (TextureAssets.MagicPixel?.Value is not { IsDisposed: false } pixel)
            return;

        var origin = new Vector2(0f, 0.5f);
        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            SpriteSortMode.Deferred,
            BlendState.Additive,
            SamplerState.LinearClamp,
            transform: Main.GameViewMatrix.TransformationMatrix
        );
        if (!scope.IsValid)
            return;
        for (int i = 0; i < clientBeams.Count; i++)
        {
            ClientBeam beam = clientBeams[i];
            NPC? target = beam.TargetRef.Resolve();
            if (target == null)
                continue;

            Vector2 diff = target.Center - beam.StartPos;
            float length = diff.Length();
            if (length < 2f)
                continue;

            float lifeRatio = beam.TimeLeft / (float)BeamDuration;
            float alpha = MathHelper.Clamp(
                (float)Math.Sin(lifeRatio * MathHelper.Pi) * 1.25f,
                0f,
                1f
            );
            DrawBeamLines(
                spriteBatch,
                pixel,
                beam.StartPos - screenPos,
                origin,
                length,
                diff.ToRotation(),
                alpha,
                presentedUltimate
            );
        }
    }

    private static void DrawBeamLines(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        Vector2 screenStart,
        Vector2 origin,
        float length,
        float rotation,
        float alpha,
        bool presentedUltimate
    )
    {
        Color outerGlow =
            (
                presentedUltimate
                    ? CrimsonKnotVisualTuning.TransferBeamUltOuterGlowColor
                    : CrimsonKnotVisualTuning.TransferBeamVioletOuterGlowColor
            ) * (alpha * 0.70f);
        spriteBatch.Draw(
            pixel,
            screenStart,
            new Rectangle(0, 0, 1, 1),
            outerGlow,
            rotation,
            origin,
            new Vector2(length, 10f),
            SpriteEffects.None,
            0f
        );

        Color innerColor =
            (
                presentedUltimate
                    ? CrimsonKnotVisualTuning.TransferBeamUltInnerColor
                    : CrimsonKnotVisualTuning.TransferBeamVioletInnerColor
            ) * (alpha * 0.85f);
        spriteBatch.Draw(
            pixel,
            screenStart,
            new Rectangle(0, 0, 1, 1),
            innerColor,
            rotation,
            origin,
            new Vector2(length, 5f),
            SpriteEffects.None,
            0f
        );

        Color whiteCore =
            (
                presentedUltimate
                    ? CrimsonKnotVisualTuning.TransferBeamUltCoreColor
                    : CrimsonKnotVisualTuning.TransferBeamCoreColor
            ) * alpha;
        spriteBatch.Draw(
            pixel,
            screenStart,
            new Rectangle(0, 0, 1, 1),
            whiteCore,
            rotation,
            origin,
            new Vector2(length, 2f),
            SpriteEffects.None,
            0f
        );
    }
}
