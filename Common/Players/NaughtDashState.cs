using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Player-owned Flash Step charge, recast window, cooldown, and multiplayer
/// client dash-preview / rollback state.
/// </summary>
internal sealed class NaughtDashState
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct DashPreview(
        uint Sequence,
        uint Tick,
        Vector2 Start,
        Vector2 End,
        Vector2 Direction,
        Vector2 PreDashVelocity
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct PreviewStepResult(
        bool ApplyTransform,
        bool RolledBack,
        Vector2 Position,
        Vector2 Velocity,
        int Direction
    );

    internal int Cooldown { get; set; }
    internal int Charges { get; set; } = WeepBalance.Vanilla.DashMaxCharges;
    internal int RecastCooldown { get; set; }
    internal int RecastWindow { get; set; }
    internal int BlinkHideTicks { get; set; }
    internal DashPreview? Preview { get; private set; }

    internal void Reset()
    {
        BlinkHideTicks = 0;
        Cooldown = 0;
        Charges = WeepBalance.Active.DashMaxCharges;
        RecastCooldown = 0;
        RecastWindow = 0;
    }

    internal void ClearPreview() => Preview = null;

    internal bool CanCastPrecheck()
    {
        if (Charges <= 0 || (!ChrysosDebug.NoRecastDebounce && RecastCooldown > 0))
            return false;

        bool fullCharges = Charges >= WeepBalance.Active.DashMaxCharges;
        return fullCharges ? (ChrysosDebug.NoAbilityCooldowns || Cooldown <= 0) : RecastWindow > 0;
    }

    internal bool CanCast(bool inUltimate, bool hasActiveDash) =>
        CanCastPrecheck() && (ChrysosDebug.BypassActiveLocks || (!inUltimate && !hasActiveDash));

    internal int ConsumeCharge(int effectiveCooldownTicks, int effectiveRecastCooldownTicks)
    {
        NaughtBalanceProfile profile = WeepBalance.Active;
        int maxCharges = Math.Max(1, profile.DashMaxCharges);
        int chargeIndex = Math.Clamp(maxCharges - Charges, 0, maxCharges - 1);
        Charges = Math.Max(0, Charges - 1);
        Cooldown = ChrysosDebug.AbilityCooldown(effectiveCooldownTicks);

        if (Charges > 0)
        {
            RecastCooldown = ChrysosDebug.RecastDebounce(effectiveRecastCooldownTicks);
            RecastWindow = profile.DashRecastWindowTicks;
        }
        else
        {
            RecastCooldown = 0;
            RecastWindow = 0;
        }

        return chargeIndex;
    }

    internal bool TickAuthority(bool frozen)
    {
        if (frozen)
            return false;

        bool startCloneChainFuse = false;
        int recastCd = RecastCooldown;
        ChrysosDebug.TickRecastDebounce(ref recastCd);
        RecastCooldown = recastCd;

        if (RecastWindow > 0)
        {
            RecastWindow--;
            if (RecastWindow == 0 && Charges > 0 && Charges < WeepBalance.Active.DashMaxCharges)
            {
                Charges = 0;
                startCloneChainFuse = true;
            }
        }

        int cd = Cooldown;
        bool cooling = ChrysosDebug.TickAbilityCooldown(ref cd);
        Cooldown = cd;
        if (!cooling && Charges <= 0)
            Charges = WeepBalance.Active.DashMaxCharges;

        return startCloneChainFuse;
    }

    internal void TickReplica(bool frozen)
    {
        if (frozen)
            return;

        int recastCd = RecastCooldown;
        ChrysosDebug.TickRecastDebounce(ref recastCd);
        RecastCooldown = recastCd;

        if (RecastWindow > 0)
            RecastWindow--;

        int cd = Cooldown;
        ChrysosDebug.TickAbilityCooldown(ref cd);
        Cooldown = cd;
    }

    internal void EnforceServerRecastFloor()
    {
        if (!ChrysosDebug.NoRecastDebounce)
            RecastCooldown = Math.Max(RecastCooldown, 1);
    }

    internal void BeginPreview(
        uint sequence,
        uint tick,
        Vector2 start,
        Vector2 end,
        Vector2 direction,
        Vector2 preDashVelocity
    ) => Preview = new DashPreview(sequence, tick, start, end, direction, preDashVelocity);

    internal bool TryRollbackPreview(out Vector2 restoredPos, out Vector2 restoredVel)
    {
        if (Preview is not { } preview)
        {
            restoredPos = default;
            restoredVel = default;
            return false;
        }

        restoredPos = preview.Start;
        restoredVel = preview.PreDashVelocity;
        Preview = null;
        return true;
    }

    internal static bool ShouldRollbackPreview(uint inputAck, uint dashAck, uint previewSequence)
    {
        bool inputReached =
            inputAck != 0
            && (inputAck == previewSequence || IsNewerSequence(inputAck, previewSequence));
        if (!inputReached)
            return false;
        bool dashAccepted =
            dashAck != 0
            && (dashAck == previewSequence || IsNewerSequence(dashAck, previewSequence));
        return !dashAccepted;
    }

    internal bool TryRollbackRejectedPreview(
        uint inputAck,
        uint dashAck,
        out Vector2 restoredPos,
        out Vector2 restoredVel
    )
    {
        if (Preview is { } preview && ShouldRollbackPreview(inputAck, dashAck, preview.Sequence))
        {
            restoredPos = preview.Start;
            restoredVel = preview.PreDashVelocity;
            Preview = null;
            return true;
        }

        restoredPos = default;
        restoredVel = default;
        return false;
    }

    internal PreviewStepResult StepPreview(
        uint currentTick,
        int dashDuration,
        bool cancelWithoutRollback
    )
    {
        if (Preview is not { } preview)
            return default;

        int age = (int)unchecked(currentTick - preview.Tick);
        if (age > 20)
        {
            Preview = null;
            return new PreviewStepResult(
                ApplyTransform: true,
                RolledBack: true,
                preview.Start,
                preview.PreDashVelocity,
                Direction: 0
            );
        }

        if (cancelWithoutRollback)
        {
            Preview = null;
            return default;
        }

        if (age <= dashDuration)
        {
            float progress = Math.Clamp(age / (float)dashDuration, 0f, 1f);
            var pos = Vector2.Lerp(preview.Start, preview.End, ChrysosEasing.QuadInOut(progress));
            var vel = preview.Direction * 3f;
            int dir = preview.Direction.X < 0f ? -1 : 1;
            return new PreviewStepResult(ApplyTransform: true, RolledBack: false, pos, vel, dir);
        }

        return default;
    }

    private static bool IsNewerSequence(uint value, uint previous) =>
        unchecked((int)(value - previous)) > 0;
}
