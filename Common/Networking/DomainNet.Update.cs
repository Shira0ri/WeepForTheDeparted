using Terraria;
using WeepForTheDeparted.Common.Players;
using static WeepForTheDeparted.Common.DomainWaveTuning;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DomainNet
{
    internal static void Update()
    {
        if (!WeepNet.Authority)
            return;

        for (int i = 0; i < fields.Length; i++)
        {
            if (fields[i] is not { Phase: > 0 } field)
                continue;

            var caster = Main.player[i].GetModPlayer<NaughtPlayer>();
            if (TryInvalidateField(i, field, caster))
                continue;

            bool changed = AdvanceFieldPhase(field, caster);
            changed |= AdvanceFieldWave(field);
            if (changed)
                Send(i);
        }
    }

    internal static bool TryInvalidateField(int slot, Field field, NaughtPlayer caster)
    {
        if (caster.Player is { active: true, dead: false } && caster.MatchesSession(field.Session))
            return false;

        field.Phase = field.Wave = 0;
        field.PhaseDuration = field.WaveDuration = 0;
        field.IsPartial = false;
        field.MechanicallyEnded = false;
        field.HoldTicks = 0;
        caster.DomainHoldTimer = 0;
        Send(slot);
        return true;
    }

    private static bool AdvanceFieldPhase(Field field, NaughtPlayer caster)
    {
        if (field.Phase == 1 && field.Progress >= 1f)
        {
            field.Phase = 2;
            field.PhaseDuration = 0;
            field.HoldTicks = WeepBalance.Active.DomainHoldDurationTicks;
            caster.DomainHoldTimer = field.HoldTicks;
            return true;
        }

        if (
            field.Phase == 2
            && !field.IsPartial
            && !caster.IsInUltimate
            && !Systems.NihilityTimeStopSystem.IsFrozen
        )
        {
            if (field.HoldTicks > 0)
                field.HoldTicks--;
            caster.DomainHoldTimer = field.HoldTicks;
            if (field.HoldTicks <= 0)
            {
                field.StartRadius = MaxRadius;
                field.Phase = 3;
                field.PhaseDuration = ScalePhaseDuration(BaseCloseDurationTicks);
                field.CloseCenter = caster.Player.Center;
                field.Start = WeepNet.Tick;
                WeepCueRouter.Emit(caster, WeepCueId.DomainClose, field.CloseCenter);
                return true;
            }
            return false;
        }

        if (field.Phase == 3)
        {
            if (field.Wave != 3)
                field.CloseCenter = caster.Player.Center;
            if (field.Progress <= 0f)
            {
                bool isPartial = field.IsPartial;
                bool wasMechanicallyEnded = field.MechanicallyEnded;
                field.Phase = field.Wave = 0;
                field.PhaseDuration = field.WaveDuration = 0;
                field.IsPartial = false;
                field.MechanicallyEnded = false;
                WeepCueRouter.Emit(caster, WeepCueId.DomainFinish, field.CloseCenter);
                if (!isPartial && !wasMechanicallyEnded)
                    caster.StartDomainCooldown();
                return true;
            }
            return WeepNet.Tick % 15 == 0;
        }

        return false;
    }

    private static bool AdvanceFieldWave(Field field)
    {
        if (field.Wave == 1 && field.WaveProgress >= 1f)
        {
            field.Wave = 2;
            field.WaveDuration = 0;
            return true;
        }

        if (field.Wave == 3 && field.WaveProgress <= 0f)
        {
            field.Wave = 0;
            field.WaveDuration = 0;
            return true;
        }

        return false;
    }
}
