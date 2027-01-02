using System;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using static WeepForTheDeparted.Common.DomainWaveTuning;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DomainNet
{
    internal const float MaxRadius = MaxDomainRadius;
    private const float RangeSquared = MaxRadius * MaxRadius;

    internal sealed class Field
    {
        internal uint Session,
            Revision,
            Start,
            WaveStart;
        internal ushort PhaseDuration,
            WaveDuration;
        internal byte Phase,
            Wave;
        internal bool IsPartial;
        internal bool MechanicallyEnded;
        internal int HoldTicks;
        internal Vector2 Origin,
            CloseCenter,
            WaveOrigin;
        internal float StartRadius,
            WaveStartRadius,
            WaterlineWorldY;

        internal float ActiveMaxRadius =>
            IsPartial ? WeepBalance.Active.PartialDomainRadiusPx : MaxRadius;

        internal Vector2 AudienceOrigin(int slot)
        {
            if (Phase != 3)
                return Origin;
            if (Wave == 3)
                return WaveOrigin;
            return Main.player[slot] is { active: true } player ? player.Center : CloseCenter;
        }

        internal float Progress =>
            Phase switch
            {
                3 when Wave == 3 => WaveProgress,
                3 => Math.Max(
                    0f,
                    MathF.Sqrt(StartRadius / Math.Max(1f, ActiveMaxRadius))
                        - Elapsed(Start, PhaseDuration)
                ),
                1 => Elapsed(Start, PhaseDuration),
                _ => 1f,
            };

        internal float Radius =>
            Phase switch
            {
                1 => Expand(Progress) * ActiveMaxRadius,
                2 => ActiveMaxRadius,
                3 when Wave == 3 => WaveRadius,
                3 => Progress * Progress * ActiveMaxRadius,
                _ => 0f,
            };

        internal float RevealRadius =>
            Phase switch
            {
                1 => ExpandRevealRadius(
                    Progress,
                    ActiveMaxRadius,
                    surge: !IsPartial && Main.netMode == NetmodeID.SinglePlayer
                ),
                2 => ActiveMaxRadius,
                3 when Wave == 3 => WaveRadius,
                3 => Progress * Progress * ActiveMaxRadius,
                _ => 0f,
            };

        internal float WaveProgress =>
            Wave switch
            {
                3 => 1f - Elapsed(WaveStart, WaveDuration),
                1 => Elapsed(WaveStart, WaveDuration),
                _ => 1f,
            };
        internal float WaveRadius =>
            Wave switch
            {
                1 => Expand(WaveProgress) * ActiveMaxRadius,
                2 => ActiveMaxRadius,
                3 => WaveStartRadius * WaveProgress * WaveProgress,
                _ => 0f,
            };
    }

    private static readonly Field[] fields = new Field[Main.maxPlayers];
    internal static int SelectedCaster { get; private set; } = -1;
    internal static Field? Selected => SelectedCaster < 0 ? null : fields[SelectedCaster];

    internal static Vector2 GetAudienceOrigin(int slot, Vector2 fallback) =>
        (uint)slot < (uint)fields.Length && fields[slot] is { } field
            ? field.AudienceOrigin(slot)
            : fallback;

    internal static ushort ScalePhaseDuration(ushort baseTicks) =>
        (ushort)ChrysosAnimSpeed.ScaleCinematicTicks(baseTicks, minTicks: 1);

    private static float Elapsed(uint start, int duration) =>
        MathHelper.Clamp(unchecked(WeepNet.Tick - start) / (float)duration, 0f, 1f);

    private static float Expand(float t) => 1f - (1f - t) * (1f - t);

    internal static float ExpandRevealRadius(float progress, float maxRadius, bool surge)
    {
        float t = MathHelper.Clamp(progress, 0f, 1f);
        if (!surge)
            return Expand(t) * maxRadius;
        float split = NihilityDomainVisualTuning.RevealSurgeStart;
        if (t <= split)
            return Expand(t / split) * maxRadius;
        float s = (t - split) / (1f - split);
        float s2 = s * s;
        return maxRadius + NihilityDomainVisualTuning.RevealSurgeDistance * s2 * s2;
    }

    private static bool IsVisuallyPresent(Field? field) =>
        field != null && field.Phase != 0 && (field.Phase != 3 || field.Radius > 0f);

    private static bool IsMechanicallyActive(Field? field) =>
        IsVisuallyPresent(field) && !field!.MechanicallyEnded;

    internal static bool IsActive(int slot) =>
        (uint)slot < (uint)fields.Length && IsMechanicallyActive(fields[slot]);

    internal static bool IsFullActive(int slot) =>
        (uint)slot < (uint)fields.Length
        && IsMechanicallyActive(fields[slot])
        && !fields[slot].IsPartial;

    internal static bool CanCast(int slot) =>
        fields[slot] is { IsPartial: false, MechanicallyEnded: false, Phase: 1 or 2 };

    internal static bool Contains(int slot, Vector2 position)
    {
        if (
            (uint)slot >= (uint)fields.Length
            || fields[slot] is not { } field
            || !IsMechanicallyActive(field)
        )
            return false;
        if (Main.netMode == NetmodeID.SinglePlayer && !field.IsPartial && field.Phase == 2)
            return true;
        float radius = field.IsPartial ? field.WaveRadius : field.RevealRadius;
        return radius > 16f
            && Vector2.DistanceSquared(position, field.AudienceOrigin(slot)) <= radius * radius;
    }

    internal static bool ContainsFull(int slot, Vector2 position) =>
        IsFullActive(slot) && Contains(slot, position);

    internal static bool IsNearby(Vector2 listener, Vector2 origin) =>
        Vector2.DistanceSquared(listener, origin) <= RangeSquared;

    internal static bool CanPresent(Player caster) =>
        !Main.dedServ
        && caster != null
        && (Main.netMode == NetmodeID.SinglePlayer || SelectedCaster == caster.whoAmI);

    internal static void Toggle(NaughtPlayer caster)
    {
        int slot = caster.Player.whoAmI;
        caster.EnsureSession();
        Field field = fields[slot];
        if (field == null || !caster.MatchesSession(field.Session))
            fields[slot] = field = new Field { Session = caster.NetworkSession };

        if ((field.IsPartial || field.Phase == 3) && !ChrysosDebug.BypassActiveLocks)
            return;

        if (field.Phase is 1 or 2 && !field.IsPartial && !field.MechanicallyEnded)
        {
            field.StartRadius = field.Radius;
            field.Phase = 3;
            field.PhaseDuration = ScalePhaseDuration(BaseCloseDurationTicks);
            field.CloseCenter = caster.Player.Center;
            WeepCueRouter.Emit(caster, WeepCueId.DomainClose, field.CloseCenter);
        }
        else
        {
            if (caster.DomainCooldown > 0 && !ChrysosDebug.NoAbilityCooldowns)
                return;

            field.IsPartial = false;
            field.MechanicallyEnded = false;
            field.HoldTicks = WeepBalance.Active.DomainHoldDurationTicks;
            caster.DomainHoldTimer = field.HoldTicks;
            field.Phase = 1;
            field.PhaseDuration = ScalePhaseDuration(BaseOpenDurationTicks);
            field.StartRadius = 0f;
            field.Origin = caster.Player.Center;
            field.CloseCenter = field.Origin;
            field.WaterlineWorldY = caster.Player.Bottom.Y;
            WeepCueRouter.Emit(caster, WeepCueId.DomainOpen, field.Origin);
        }

        field.Start = WeepNet.Tick;
        Send(slot);
    }

    internal static bool BeginUlt(NaughtPlayer caster)
    {
        int slot = caster.Player.whoAmI;
        caster.EnsureSession();
        Field field = fields[slot];
        if (field == null || !caster.MatchesSession(field.Session))
            fields[slot] = field = new Field { Session = caster.NetworkSession };

        if (!field.IsPartial && field.Phase is 1 or 2 or 3 && IsMechanicallyActive(field))
        {
            field.Phase = 2;
            field.PhaseDuration = 0;
            field.StartRadius = MaxRadius;
            field.Start = WeepNet.Tick;
            Send(slot);
            return false;
        }

        field.IsPartial = true;
        field.MechanicallyEnded = false;
        field.Phase = 2;
        field.Wave = 0;
        field.PhaseDuration = 0;
        field.WaveDuration = 0;
        field.StartRadius = field.ActiveMaxRadius;
        field.Origin = caster.Player.MountedCenter;
        field.CloseCenter = field.Origin;
        field.WaveOrigin = field.Origin;
        field.WaterlineWorldY = caster.Player.Bottom.Y;
        field.Start = WeepNet.Tick;
        Send(slot);
        return true;
    }

    internal static void EndUlt(
        NaughtPlayer caster,
        bool isPartial,
        bool interruptedBeforeClick = false
    )
    {
        int slot = caster.Player.whoAmI;
        if (fields[slot] is not { Phase: > 0 } field || !caster.MatchesSession(field.Session))
            return;

        if (field.Phase == 3 && !(interruptedBeforeClick && (isPartial || field.IsPartial)))
            return;

        if (isPartial || field.IsPartial)
        {
            field.Phase = field.Wave = 0;
            field.PhaseDuration = field.WaveDuration = 0;
            field.IsPartial = false;
            field.Start = field.WaveStart = WeepNet.Tick;
            Send(slot);
            return;
        }

        field.Wave = 0;
        field.WaveDuration = 0;
        field.StartRadius = MaxRadius;
        field.Phase = 3;
        field.PhaseDuration = ScalePhaseDuration(BaseCloseDurationTicks);
        field.CloseCenter = caster.Player.Center;
        field.Start = WeepNet.Tick;
        WeepCueRouter.Emit(caster, WeepCueId.DomainClose, field.CloseCenter);
        Send(slot);
    }

    internal static void BeginUltClosure(NaughtPlayer caster, Vector2 origin, int durationTicks)
    {
        if (
            !WeepNet.Authority
            || fields[caster.Player.whoAmI] is not { Phase: 1 or 2 } field
            || !caster.MatchesSession(field.Session)
        )
            return;

        field.WaveStartRadius = field.Wave == 0 ? field.Radius : field.WaveRadius;
        field.StartRadius = field.WaveStartRadius;
        field.Phase = field.Wave = 3;
        ushort clampedDuration = (ushort)
            Math.Clamp(durationTicks, 1, BaseUltWaveCloseDurationTicks);
        field.PhaseDuration = field.WaveDuration = clampedDuration;
        field.Start = field.WaveStart = unchecked(WeepNet.Tick - 1);
        field.CloseCenter = field.WaveOrigin = origin;
        WeepCueRouter.Emit(caster, WeepCueId.DomainClose, origin);
        Send(caster.Player.whoAmI);
    }

    internal static void SetWave(NaughtPlayer caster, byte phase, Vector2 origin, int durationTicks)
    {
        if (
            !WeepNet.Authority
            || fields[caster.Player.whoAmI] is not { Phase: > 0 } field
            || !caster.MatchesActiveSession(field.Session)
        )
            return;

        field.WaveStartRadius = phase == 3 ? field.WaveRadius : 0f;
        field.WaveStart = WeepNet.Tick;
        field.WaveOrigin = origin;
        field.Wave = phase;
        ushort maxDuration =
            phase == 1 ? BaseUltWaveOpenDurationTicks : BaseUltWaveCloseDurationTicks;
        field.WaveDuration = phase is 1 or 3
            ? (ushort)Math.Clamp(durationTicks, 1, maxDuration)
            : (ushort)0;
        Send(caster.Player.whoAmI);
    }

    internal static void Remove(NaughtPlayer caster)
    {
        int slot = caster.Player.whoAmI;
        if (fields[slot] is not { Phase: > 0 } field || !caster.MatchesSession(field.Session))
            return;

        field.Phase = field.Wave = 0;
        field.PhaseDuration = field.WaveDuration = 0;
        field.IsPartial = false;
        field.MechanicallyEnded = false;
        field.HoldTicks = 0;
        field.StartRadius = 0f;
        field.WaveStartRadius = 0f;
        caster.DomainHoldTimer = 0;
        field.Start = field.WaveStart = WeepNet.Tick;
        Send(slot);
    }

    internal static void AbortForBossStart(NaughtPlayer caster)
    {
        int slot = caster.Player.whoAmI;
        if (
            (uint)slot >= (uint)fields.Length
            || fields[slot] is not { Phase: > 0 } field
            || !caster.MatchesSession(field.Session)
        )
            return;

        bool alreadyMechanicallyEnded = field.MechanicallyEnded && field.Phase == 3;
        field.MechanicallyEnded = true;
        field.HoldTicks = 0;
        caster.DomainHoldTimer = 0;

        if (!alreadyMechanicallyEnded)
        {
            float currentRadius = field.Wave == 3 ? field.WaveRadius : field.Radius;
            field.StartRadius = currentRadius > 16f ? currentRadius : field.ActiveMaxRadius;
            field.Wave = 0;
            field.WaveDuration = 0;
            field.Phase = 3;
            field.PhaseDuration = ScalePhaseDuration(BaseCloseDurationTicks);
            field.CloseCenter = caster.Player.Center;
            field.Start = WeepNet.Tick;
            WeepCueRouter.Emit(caster, WeepCueId.DomainClose, field.CloseCenter);
        }

        Send(slot);
    }

    internal static void Clear()
    {
        Array.Clear(fields);
        SelectedCaster = -1;
    }

    internal static void Select()
    {
        SelectedCaster = -1;
        if (Main.dedServ || Main.LocalPlayer is not { active: true } listener)
            return;

        bool bestUltimate = false;
        float bestDistance = float.PositiveInfinity;
        for (int i = 0; i < fields.Length; i++)
        {
            Field field = fields[i];
            Player caster = Main.player[i];
            if (!IsVisuallyPresent(field) || caster is not { active: true, dead: false })
                continue;

            var naught = caster.GetModPlayer<NaughtPlayer>();
            float distance = Vector2.DistanceSquared(listener.Center, field.AudienceOrigin(i));
            if (
                (Main.netMode != NetmodeID.SinglePlayer && distance > RangeSquared)
                || !naught.MatchesActiveSession(field.Session)
            )
                continue;

            if (i == Main.myPlayer)
            {
                SelectedCaster = i;
                return;
            }

            bool ultimate = naught.IsInUltimate;
            if (
                (ultimate && !bestUltimate) || (ultimate == bestUltimate && distance < bestDistance)
            )
            {
                SelectedCaster = i;
                bestUltimate = ultimate;
                bestDistance = distance;
            }
        }
    }
}
