using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class WeepCueRouter
{
    private static Action<IEntitySource, Vector2, int>? transferBeamSpawner;

    internal static void RegisterTransferBeamSpawner(
        Action<IEntitySource, Vector2, int>? spawner
    ) => transferBeamSpawner = spawner;

    internal static void EmitTransferBeam(NaughtPlayer caster, Vector2 origin, NPC target)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            transferBeamSpawner?.Invoke(caster.Player.GetSource_FromThis(), origin, target.whoAmI);
        else
            EmitTargeted(caster, WeepCueId.KnotTransferBeam, origin, WeepCueTarget.FromNpc(target));
    }

    internal static void Emit(
        NaughtPlayer caster,
        WeepCueId cue,
        Vector2 position,
        byte variant = 0,
        int value = 0,
        float? escalation = null
    )
    {
        if (Main.netMode == NetmodeID.Server)
        {
            SendCue(caster, cue, position, cast: 0, variant, value, WeepCueTarget.None);
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            WeepCueRouterAudio.Play(cue, position, variant, escalation);
    }

    internal static void EmitCast(
        NaughtPlayer caster,
        WeepCueId cue,
        Vector2 position,
        uint cast,
        byte variant = 0
    )
    {
        if (Main.netMode == NetmodeID.Server)
        {
            SendCue(caster, cue, position, cast, variant, value: 0, WeepCueTarget.None);
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            WeepCueRouterAudio.Play(cue, position, variant);
    }

    internal static void EmitTargeted(
        NaughtPlayer caster,
        WeepCueId cue,
        Vector2 position,
        WeepCueTarget target,
        byte variant = 0,
        int value = 0,
        uint cast = 0
    )
    {
        if (Main.netMode == NetmodeID.Server)
        {
            SendCue(caster, cue, position, cast, variant, value, target);
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
            WeepCueRouterAudio.Play(cue, position, variant);
    }

    internal static void PlayCue(
        WeepCueId cue,
        Vector2 position,
        byte variant = 0,
        float? escalation = null
    ) => WeepCueRouterAudio.Play(cue, position, variant, escalation);
}
