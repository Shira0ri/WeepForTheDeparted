using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Client-only render coordinator bracketing Terraria player drawing for NaughtHeldSwing
/// and NaughtSlashVisual. Registered and bucket-fed by WeepWorldRenderHub.
/// </summary>
internal static class NaughtSlashRenderSystem
{
    private const int MaxLingeringSlashes = 24;

    [StructLayout(LayoutKind.Auto)]
    private struct LingeringSlash
    {
        public NaughtSlashArcDef Def;
        public int Owner;
        public Vector2 Center;
        public float Age;
        public float SpeedMult;
    }

    private static readonly List<LingeringSlash> lingeringSlashes = new(MaxLingeringSlashes);

    internal static int LingeringCount => lingeringSlashes.Count;

    internal static void ClearAll() => lingeringSlashes.Clear();

    public static void AddLingering(
        in NaughtSlashArcDef def,
        Vector2 frozenCenter,
        float currentAge,
        float speedMult,
        int owner,
        int maxRemainFrames = -1
    )
    {
        if (
            Main.dedServ
            || !float.IsFinite(currentAge)
            || !float.IsFinite(speedMult)
            || !float.IsFinite(def.Life)
            || !float.IsFinite(frozenCenter.X)
            || !float.IsFinite(frozenCenter.Y)
            || currentAge >= def.Life
        )
            return;

        float age = MathF.Max(0f, currentAge);
        if (maxRemainFrames > 0 && (def.Life - age) > maxRemainFrames)
            age = def.Life - maxRemainFrames;

        if (lingeringSlashes.Count >= MaxLingeringSlashes)
            lingeringSlashes.RemoveAt(0);

        lingeringSlashes.Add(
            new LingeringSlash
            {
                Def = def,
                Owner = owner,
                Center = frozenCenter,
                Age = age,
                SpeedMult = MathF.Max(0.1f, speedMult),
            }
        );
    }

    internal static void UpdateLingering()
    {
        if (Main.dedServ || Main.gamePaused || lingeringSlashes.Count == 0)
            return;

        for (int i = lingeringSlashes.Count - 1; i >= 0; i--)
        {
            LingeringSlash item = lingeringSlashes[i];
            item.Age += item.SpeedMult;
            if (item.Age >= item.Def.Life)
                lingeringSlashes.RemoveAt(i);
            else
                lingeringSlashes[i] = item;
        }
    }

    internal static bool HasAnyDrawable()
    {
        if (Main.gameMenu || Main.dedServ)
            return false;

        return lingeringSlashes.Count > 0
            || WeepWorldRenderHub.ActiveSwings.Count > 0
            || WeepWorldRenderHub.ActiveMirrors.Count > 0;
    }

    internal static void DrawFarPass(SpriteBatch sb, GraphicsDevice device)
    {
        IReadOnlyList<NaughtHeldSwing> swings = WeepWorldRenderHub.ActiveSwings;
        if (swings.Count == 0 && lingeringSlashes.Count == 0)
            return;

        DrawFarArcLayers(device, swings);
        DrawFarBladeLayers(sb, swings);
    }

    private static void DrawFarArcLayers(
        GraphicsDevice device,
        IReadOnlyList<NaughtHeldSwing> swings
    )
    {
        if (
            NaughtSlashArcRenderer.BeginDraw(
                device,
                out Effect? fx,
                out var pb,
                out var pr,
                out var pd
            )
        )
        {
            try
            {
                for (int i = 0; i < swings.Count; i++)
                {
                    if (
                        swings[i].Projectile.active
                        && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(swings[i].Projectile))
                    )
                        swings[i].DrawArcLayers(device, fx!, farPass: true);
                }

                for (int i = 0; i < lingeringSlashes.Count; i++)
                {
                    LingeringSlash item = lingeringSlashes[i];
                    if (item.Def.FarDim > 0f && WeepRenderScope.AllowsOwner(item.Owner))
                        NaughtSlashArcRenderer.DrawTwoLayers(
                            device,
                            fx!,
                            in item.Def,
                            item.Center,
                            item.Age,
                            -1f
                        );
                }
            }
            finally
            {
                NaughtSlashArcRenderer.EndDraw(device, pb, pr, pd);
            }
        }
    }

    private static void DrawFarBladeLayers(SpriteBatch sb, IReadOnlyList<NaughtHeldSwing> swings)
    {
        bool anyFarBlade = false;
        for (int i = 0; i < swings.Count; i++)
        {
            if (
                swings[i].Projectile.active
                && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(swings[i].Projectile))
                && swings[i].NeedsFarBladeDraw
            )
            {
                anyFarBlade = true;
                break;
            }
        }

        if (!anyFarBlade)
            return;

        using var scope = WeepSpriteBatchScope.Begin(
            sb,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            null,
            WeepRenderScope.WorldTransform,
            RasterizerState.CullNone
        );
        if (!scope.IsValid)
            return;

        for (int i = 0; i < swings.Count; i++)
        {
            if (
                swings[i].Projectile.active
                && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(swings[i].Projectile))
            )
                swings[i].DrawBladeLayer(sb, nearSide: false);
        }
    }

    internal static void DrawNearSlashPass(SpriteBatch sb, GraphicsDevice device)
    {
        IReadOnlyList<NaughtHeldSwing> swings = WeepWorldRenderHub.ActiveSwings;
        IReadOnlyList<NaughtSlashVisual> mirrors = WeepWorldRenderHub.ActiveMirrors;
        if (swings.Count == 0 && mirrors.Count == 0 && lingeringSlashes.Count == 0)
            return;

        if (
            !NaughtSlashArcRenderer.BeginDraw(
                device,
                out Effect? fx,
                out var pb,
                out var pr,
                out var pd
            )
        )
            return;

        try
        {
            for (int i = 0; i < swings.Count; i++)
            {
                if (
                    swings[i].Projectile.active
                    && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(swings[i].Projectile))
                )
                    swings[i].DrawArcLayers(device, fx!, farPass: false);
            }

            for (int i = 0; i < lingeringSlashes.Count; i++)
            {
                LingeringSlash item = lingeringSlashes[i];
                if (!WeepRenderScope.AllowsOwner(item.Owner))
                    continue;
                float depthPass = item.Def.FarDim > 0f ? 1f : 0f;
                NaughtSlashArcRenderer.DrawTwoLayers(
                    device,
                    fx!,
                    in item.Def,
                    item.Center,
                    item.Age,
                    depthPass
                );
            }

            for (int i = 0; i < mirrors.Count; i++)
            {
                if (
                    mirrors[i].Projectile.active
                    && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(mirrors[i].Projectile))
                )
                    mirrors[i].DrawArc(device, fx!);
            }
        }
        finally
        {
            NaughtSlashArcRenderer.EndDraw(device, pb, pr, pd);
        }
    }

    internal static void DrawNearBladePass(SpriteBatch sb, GraphicsDevice device)
    {
        IReadOnlyList<NaughtHeldSwing> swings = WeepWorldRenderHub.ActiveSwings;
        if (swings.Count == 0)
            return;

        using var scope = WeepSpriteBatchScope.Begin(
            sb,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            null,
            WeepRenderScope.WorldTransform,
            RasterizerState.CullNone
        );
        if (!scope.IsValid)
            return;

        for (int i = 0; i < swings.Count; i++)
        {
            if (
                swings[i].Projectile.active
                && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(swings[i].Projectile))
            )
                swings[i].DrawBladeLayer(sb, nearSide: true);
            if (
                swings[i].Projectile.active
                && WeepRenderScope.AllowsOwner(CasterProjectile.Slot(swings[i].Projectile))
            )
                swings[i].DrawSureHitDebug(sb);
        }
    }
}
