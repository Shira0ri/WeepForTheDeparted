using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework.Graphics;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

public static partial class NihilityDismemberRender
{
    internal static void RunCaptureAdmissionTests()
    {
        // Uninitialized managed targets provide identity and default metadata only; no GPU calls.
        var screen = (RenderTarget2D)RuntimeHelpers.GetUninitializedObject(typeof(RenderTarget2D));
        var alternate = (RenderTarget2D)
            RuntimeHelpers.GetUninitializedObject(typeof(RenderTarget2D));
        CheckAdmission([], screen, false);
        CheckAdmission([new RenderTargetBinding(screen)], null, false);
        CheckAdmission([new RenderTargetBinding(alternate)], screen, false);
        CheckAdmission(
            [new RenderTargetBinding(screen), new RenderTargetBinding(alternate)],
            screen,
            false
        );
        CheckAdmission(
            [new RenderTargetBinding(alternate), new RenderTargetBinding(screen)],
            screen,
            false
        );
        // The normal color-only DiscardContents screen target must be admitted.
        CheckAdmission([new RenderTargetBinding(screen)], screen, true);
    }

    private static void CheckAdmission(
        RenderTargetBinding[] bindings,
        RenderTarget2D? screen,
        bool expected
    )
    {
        bool accepted = TryGetCaptureTarget(bindings, screen, out RenderTarget2D? target);
        if (accepted != expected || (accepted ? !ReferenceEquals(target, screen) : target != null))
            throw new InvalidOperationException("Unexpected bounded capture admission.");
    }
}
