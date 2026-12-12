using System;
using System.Collections.Generic;
using Terraria;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

public static partial class HeadlessTests
{
    private static void VerifyPublicReferenceContracts()
    {
        ExpectArgumentNull(() => new WeepForTheDepartedMod().HandlePacket(null!, 0), "reader");
        ExpectArgumentNull(() => NaughtClone.ForEachOwnerClone(0, null!), "action");
        var clone = new NaughtClone();
        ExpectArgumentNull(() => clone.CapturePose(null!), "player");
        ExpectArgumentNull(() => clone.SendExtraAI(null!), "writer");
        ExpectArgumentNull(() => clone.ReceiveExtraAI(null!), "reader");
        ExpectArgumentNull(() => NihilityDismember.CollectGroup(null, null!), "output");
        var output = new List<NPC> { new() };
        NihilityDismember.CollectGroup(null, output);
        if (output.Count != 0)
            throw new InvalidOperationException(
                "Missing group roots must clear the caller's output."
            );
    }

    private static void ExpectArgumentNull(Action action, string parameter)
    {
        try
        {
            action();
        }
        catch (ArgumentNullException exception)
        {
            if (!string.Equals(exception.ParamName, parameter, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "Reference guard identified the wrong parameter.",
                    exception
                );
            return;
        }
        throw new InvalidOperationException("Missing public reference was not rejected.");
    }
}
