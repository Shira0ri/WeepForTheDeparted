using System;
using System.Globalization;
using System.Runtime.InteropServices;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using WeepForTheDeparted.Common.Players;
using CellKind = WeepForTheDeparted.Common.UI.AcheronPyramidHudState.CellKind;
using CharmCellState = WeepForTheDeparted.Common.UI.AcheronPyramidHudState.CharmCellState;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronPyramidHudRenderer
{
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct PyramidLayout(
        Vector2 Slot0,
        Vector2 Slot1,
        Vector2 Slot2,
        Vector2 DebuffCd,
        Vector2 LastHit,
        Vector2 RedOniApex,
        float Radius
    );

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct PyramidState(
        CharmCellState Slot0,
        CharmCellState Slot1,
        CharmCellState Slot2,
        int SelfCd,
        int AlliedCd,
        int LastHitCount,
        bool RedOniPrimed
    );

    private static readonly string[] SlotNumerals = ["I", "II", "III"];

    private static int _lastObservedPlayer = -1;
    private static uint _lastObservedHitSeq;
    private static float _lastHitPulse;

    internal static void ResetRuntimeState()
    {
        _lastObservedPlayer = -1;
        _lastObservedHitSeq = 0;
        _lastHitPulse = 0f;
    }

    internal static void Draw(
        SpriteBatch sb,
        Player player,
        Vector2 orbCenter,
        float orbRadius,
        float time
    )
    {
        if (
            Main.dedServ
            || sb is not { IsDisposed: false }
            || player is null
            || !player.active
            || TextureAssets.MagicPixel
                is not { IsLoaded: true, Value: { IsDisposed: false } pixel }
            || FontAssets.MouseText is not { IsLoaded: true, Value: { } font }
        )
            return;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        StepPulse(player.whoAmI, mp.Debuffs.LastHitUpdateSequence);

        float chromeRadius = orbRadius * AcheronUltOrbTuning.RingDiameterToOrbRadius * 0.5f;
        float radius = AcheronPyramidHudTuning.MedallionRadiusPx;
        float baseY =
            orbCenter.Y - chromeRadius - AcheronPyramidHudTuning.OrbTopClearancePx - radius;
        float topY = baseY - AcheronPyramidHudTuning.RowPitchPx;
        float col = AcheronPyramidHudTuning.ColumnPitchPx;
        float halfCol = col * 0.5f;

        var layout = new PyramidLayout(
            new Vector2(orbCenter.X - col, baseY),
            new Vector2(orbCenter.X, baseY),
            new Vector2(orbCenter.X + col, baseY),
            new Vector2(orbCenter.X - halfCol, topY),
            new Vector2(orbCenter.X + halfCol, topY),
            new Vector2(orbCenter.X, topY - AcheronPyramidHudTuning.RedOniApexOffsetPx),
            radius
        );
        var state = new PyramidState(
            AcheronPyramidHudState.BuildCharmCellState(mp, 0),
            AcheronPyramidHudState.BuildCharmCellState(mp, 1),
            AcheronPyramidHudState.BuildCharmCellState(mp, 2),
            AcheronPyramidHudState.GetSelfDebuffCd(mp),
            AcheronPyramidHudState.GetAlliedDebuffCd(mp),
            mp.Debuffs.LastHitReadyDebuffCount,
            mp.RedOniKnotPrimed
        );

        DrawCharmCell(sb, pixel, font, layout.Slot0, radius, 0, state.Slot0, time);
        DrawCharmCell(sb, pixel, font, layout.Slot1, radius, 1, state.Slot1, time);
        DrawCharmCell(sb, pixel, font, layout.Slot2, radius, 2, state.Slot2, time);
        DrawDebuffCooldownCell(
            sb,
            pixel,
            font,
            layout.DebuffCd,
            radius,
            state.SelfCd,
            state.AlliedCd
        );
        DrawLastHitCountCell(sb, pixel, font, layout.LastHit, radius, state.LastHitCount);
        if (state.RedOniPrimed)
            AcheronPyramidHudPrimitives.DrawRedOniPrimedGlint(
                sb,
                pixel,
                layout.RedOniApex,
                AcheronPyramidHudTuning.RedOniApexRadiusPx,
                time
            );

        HandleHoverTooltip(player, in layout, in state);
    }

    private static void StepPulse(int whoAmI, uint hitSeq)
    {
        if (_lastObservedPlayer != whoAmI)
        {
            _lastObservedPlayer = whoAmI;
            _lastObservedHitSeq = hitSeq;
            _lastHitPulse = 0f;
            return;
        }

        if (hitSeq != _lastObservedHitSeq)
        {
            _lastObservedHitSeq = hitSeq;
            _lastHitPulse = 1f;
        }
        else if (_lastHitPulse > 0f)
        {
            float dt = 1f / 60f;
            _lastHitPulse = MathF.Max(
                0f,
                _lastHitPulse - (dt / AcheronPyramidHudTuning.LastHitPulseDurationSec)
            );
        }
    }

    private static void DrawCharmCell(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Vector2 center,
        float radius,
        int slot,
        CharmCellState state,
        float time
    )
    {
        AcheronPyramidHudPrimitives.DrawFilledDisc(
            sb,
            pixel,
            center,
            radius,
            AcheronPyramidHudTuning.DiscFill
        );
        DrawCharmArc(sb, pixel, center, radius, state, time);
        AcheronPyramidHudPrimitives.DrawRadialArc(
            sb,
            pixel,
            center,
            radius,
            1f,
            AcheronPyramidHudTuning.BorderThicknessPx,
            ResolveCharmBorder(state.Kind)
        );
        DrawCharmLabel(sb, font, center, slot, state);
    }

    private static Color ResolveCharmBorder(CellKind kind) =>
        kind switch
        {
            CellKind.Empty => AcheronPyramidHudTuning.EmptyBorder,
            CellKind.Passive => AcheronPyramidHudTuning.PassiveBorder,
            CellKind.Ready => AcheronPyramidHudTuning.ReadyGoldBorder * 0.85f,
            CellKind.Cooldown => AcheronPyramidHudTuning.ReadyGoldBorder * 0.55f,
            CellKind.Active => AcheronPyramidHudTuning.ActiveBuffGold,
            CellKind.Charging => AcheronPyramidHudTuning.ChargeViolet * 0.78f,
            CellKind.ChargeFull => AcheronPyramidHudTuning.ChargeFullGold,
            _ => AcheronPyramidHudTuning.EmptyBorder,
        };

    private static void DrawCharmArc(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 center,
        float radius,
        CharmCellState state,
        float time
    )
    {
        float arcRadius = radius - AcheronPyramidHudTuning.ArcRadiusInsetPx;
        if (state.Kind is CellKind.Cooldown or CellKind.Active or CellKind.Charging)
        {
            AcheronPyramidHudPrimitives.DrawRadialArc(
                sb,
                pixel,
                center,
                arcRadius,
                1f,
                AcheronPyramidHudTuning.ArcThicknessPx,
                AcheronPyramidHudTuning.TrackDark
            );
            Color arcColor = state.Kind switch
            {
                CellKind.Cooldown => AcheronPyramidHudTuning.CooldownArcViolet,
                CellKind.Active => AcheronPyramidHudTuning.ActiveBuffGold,
                _ => AcheronPyramidHudTuning.ChargeViolet,
            };
            AcheronPyramidHudPrimitives.DrawRadialArc(
                sb,
                pixel,
                center,
                arcRadius,
                state.Progress,
                AcheronPyramidHudTuning.ArcThicknessPx,
                arcColor
            );
            return;
        }

        if (state.Kind == CellKind.ChargeFull)
        {
            float pulse =
                0.78f + (0.22f * MathF.Sin(time * AcheronPyramidHudTuning.ActiveGlowPulseSpeed));
            AcheronPyramidHudPrimitives.DrawRadialArc(
                sb,
                pixel,
                center,
                arcRadius,
                1f,
                AcheronPyramidHudTuning.ArcThicknessPx,
                AcheronPyramidHudTuning.ChargeFullGold * pulse
            );
        }
    }

    private static void DrawCharmLabel(
        SpriteBatch sb,
        DynamicSpriteFont font,
        Vector2 center,
        int slot,
        CharmCellState state
    )
    {
        if (state.Kind is CellKind.Cooldown or CellKind.Active && state.RemainingTicks > 0)
        {
            Color cdColor =
                state.Kind == CellKind.Active
                    ? AcheronPyramidHudTuning.ActiveBuffGold
                    : AcheronPyramidHudTuning.ActiveTextColor;
            AcheronPyramidHudPrimitives.DrawCenteredText(
                sb,
                font,
                AcheronPyramidHudPrimitives.FormatCompactSeconds(state.RemainingTicks),
                center,
                AcheronPyramidHudTuning.TimerTextScale,
                cdColor
            );
            return;
        }

        Color labelCol = state.Kind switch
        {
            CellKind.Empty => AcheronPyramidHudTuning.DimLabelColor * 0.45f,
            CellKind.Passive => AcheronPyramidHudTuning.DimLabelColor * 0.85f,
            CellKind.ChargeFull => AcheronPyramidHudTuning.ChargeFullGold,
            _ => AcheronPyramidHudTuning.ActiveTextColor * 0.92f,
        };
        AcheronPyramidHudPrimitives.DrawCenteredText(
            sb,
            font,
            SlotNumerals[slot],
            center,
            AcheronPyramidHudTuning.LabelScale,
            labelCol
        );
    }

    private static void DrawDebuffCooldownCell(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Vector2 center,
        float radius,
        int selfCd,
        int alliedCd
    )
    {
        AcheronPyramidHudPrimitives.DrawFilledDisc(
            sb,
            pixel,
            center,
            radius,
            AcheronPyramidHudTuning.DiscFill
        );

        int selfMax = Math.Max(1, NaughtPlayer.SelfDebuffGlobalCooldownTicks);
        int alliedMax = Math.Max(1, NaughtPlayer.AlliedDebuffGlobalCooldownTicks);
        float arcRadius = radius - AcheronPyramidHudTuning.ArcRadiusInsetPx;
        if (selfCd > 0)
        {
            AcheronPyramidHudPrimitives.DrawRadialArc(
                sb,
                pixel,
                center,
                arcRadius,
                1f,
                AcheronPyramidHudTuning.ArcThicknessPx,
                AcheronPyramidHudTuning.TrackDark
            );
            AcheronPyramidHudPrimitives.DrawRadialArc(
                sb,
                pixel,
                center,
                arcRadius,
                Math.Clamp(selfCd / (float)selfMax, 0f, 1f),
                AcheronPyramidHudTuning.ArcThicknessPx,
                AcheronPyramidHudTuning.CooldownArcCrimson
            );
        }

        Color border =
            selfCd > 0
                ? AcheronPyramidHudTuning.ReadyGoldBorder * 0.65f
                : AcheronPyramidHudTuning.ReadyGoldBorder * 0.92f;
        AcheronPyramidHudPrimitives.DrawRadialArc(
            sb,
            pixel,
            center,
            radius,
            1f,
            AcheronPyramidHudTuning.BorderThicknessPx,
            border
        );

        if (alliedCd > 0)
        {
            AcheronPyramidHudPrimitives.DrawRadialArc(
                sb,
                pixel,
                center,
                radius + AcheronPyramidHudTuning.OuterSubArcOffsetPx,
                Math.Clamp(alliedCd / (float)alliedMax, 0f, 1f),
                AcheronPyramidHudTuning.OuterSubArcThicknessPx,
                AcheronPyramidHudTuning.AlliedArcCyan
            );
        }

        AcheronPyramidHudPrimitives.DrawCenteredText(
            sb,
            font,
            selfCd > 0 ? AcheronPyramidHudPrimitives.FormatCompactSeconds(selfCd) : "D",
            center,
            selfCd > 0
                ? AcheronPyramidHudTuning.TimerTextScale
                : AcheronPyramidHudTuning.LabelScale,
            selfCd > 0
                ? AcheronPyramidHudTuning.ActiveTextColor
                : AcheronPyramidHudTuning.ReadyGoldBorder
        );
    }

    private static void DrawLastHitCountCell(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Vector2 center,
        float radius,
        int count
    )
    {
        float drawRadius =
            radius * (1f + (_lastHitPulse * AcheronPyramidHudTuning.LastHitPulseScaleAmp * 0.45f));
        AcheronPyramidHudPrimitives.DrawFilledDisc(
            sb,
            pixel,
            center,
            drawRadius,
            AcheronPyramidHudTuning.DiscFill
        );

        Color border =
            count > 0
                ? Color.Lerp(
                    AcheronPyramidHudTuning.ReadyGoldBorder,
                    AcheronPyramidHudTuning.PulseFlashColor,
                    _lastHitPulse
                )
                : AcheronPyramidHudTuning.PassiveBorder;
        AcheronPyramidHudPrimitives.DrawRadialArc(
            sb,
            pixel,
            center,
            drawRadius,
            1f,
            AcheronPyramidHudTuning.BorderThicknessPx + (_lastHitPulse * 0.8f),
            border
        );

        Color textColor =
            count > 0
                ? Color.Lerp(AcheronPyramidHudTuning.CountHitHot, Color.White, _lastHitPulse)
                : AcheronPyramidHudTuning.CountZeroColor;
        float textScale =
            AcheronPyramidHudTuning.CountTextScale
            * (1f + (_lastHitPulse * AcheronPyramidHudTuning.LastHitPulseScaleAmp));
        AcheronPyramidHudPrimitives.DrawCenteredText(
            sb,
            font,
            count.ToString(CultureInfo.InvariantCulture),
            center,
            textScale,
            textColor
        );
    }

    private static void HandleHoverTooltip(
        Player player,
        in PyramidLayout layout,
        in PyramidState state
    )
    {
        if (ChrysosUiUtils.IsModalUiBlockingHud(blockInventory: true))
            return;

        Vector2 mouse = ChrysosUiUtils.GetUiMousePosition();
        float hitRadiusSq = (layout.Radius + 2.5f) * (layout.Radius + 2.5f);
        string? tooltip = null;
        if (Vector2.DistanceSquared(mouse, layout.Slot0) <= hitRadiusSq)
            tooltip = FormatCharmTooltip(0, state.Slot0);
        else if (Vector2.DistanceSquared(mouse, layout.Slot1) <= hitRadiusSq)
            tooltip = FormatCharmTooltip(1, state.Slot1);
        else if (Vector2.DistanceSquared(mouse, layout.Slot2) <= hitRadiusSq)
            tooltip = FormatCharmTooltip(2, state.Slot2);
        else if (Vector2.DistanceSquared(mouse, layout.DebuffCd) <= hitRadiusSq)
            tooltip = FormatDebuffCooldownTooltip(state.SelfCd, state.AlliedCd);
        else if (Vector2.DistanceSquared(mouse, layout.LastHit) <= hitRadiusSq)
            tooltip = FormatLastHitTooltip(state.LastHitCount);
        else if (
            state.RedOniPrimed
            && AcheronPyramidHudPrimitives.IsInsideRedOniApex(mouse, layout.RedOniApex)
        )
            tooltip = AcheronHudQueries.FormatRedOniPrimedLine();

        if (tooltip is null)
            return;

        player.mouseInterface = true;
        Main.instance.MouseText(tooltip);
    }

    private static string FormatCharmTooltip(int slot, CharmCellState state)
    {
        string header = $"{SlotNumerals[slot]} · {AcheronCharmsCatalog.GetSlotName(slot)}";
        if (state.Kind == CellKind.Empty)
            return $"{header}\nEmpty";

        string title = AcheronCharmsCatalog.GetShortTitle(state.CharmKey);
        string status = state.Kind switch
        {
            CellKind.Cooldown =>
                $"Cooldown: {AcheronPyramidHudPrimitives.FormatTooltipSeconds(state.RemainingTicks)}",
            CellKind.Active =>
                $"Active: {AcheronPyramidHudPrimitives.FormatTooltipSeconds(state.RemainingTicks)}",
            CellKind.Charging => $"Charge: {(int)MathF.Round(state.Progress * 100f)}%",
            CellKind.ChargeFull => "Ready (Full)",
            CellKind.Ready => "Ready",
            _ => "Passive",
        };
        return $"{header} — {title}\n{status}";
    }

    private static string FormatDebuffCooldownTooltip(int selfCd, int alliedCd)
    {
        string selfLine =
            selfCd > 0
                ? $"Self: {AcheronPyramidHudPrimitives.FormatTooltipSeconds(selfCd)}"
                : "Self: Ready";
        return alliedCd > 0
            ? $"Debuff Dream Cooldown\n{selfLine}\nAllied: {AcheronPyramidHudPrimitives.FormatTooltipSeconds(alliedCd)}"
            : $"Debuff Dream Cooldown\n{selfLine}";
    }

    private static string FormatLastHitTooltip(int count) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"Last Hit Ready Debuffs: {count}\nPer-debuff cooldown ready on hit"
        );
}
