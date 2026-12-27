using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals.Water;

internal static class NaughtDustReflection
{
    private sealed record Entry(Dust Dust, int Owner);

    private static readonly Dictionary<Dust, Entry> Tracked = new();
    private static readonly List<Dust> Expired = new();

    internal static int Count => Tracked.Count;

    internal static Dust Spawn(
        int owner,
        Vector2 position,
        int type,
        Vector2? velocity = null,
        int alpha = 0,
        Color color = default,
        float scale = 1f
    )
    {
        var dust = Dust.NewDustPerfect(position, type, velocity, alpha, color, scale);
        if (owner == Main.myPlayer)
            Track(dust, owner);
        return dust;
    }

    internal static void Track(Dust dust, int owner)
    {
        if (
            !dust.active
            || dust.dustIndex >= Main.maxDust
            || dust.type is not (DustID.CrimsonTorch or DustID.Shadowflame)
        )
            return;
        // These vanilla types ignore customData; NewDust clears it on slot reuse.
        var entry = new Entry(dust, owner);
        dust.customData = entry;
        Tracked[dust] = entry;
    }

    private static bool IsCurrent(Entry entry) =>
        entry.Dust.active && ReferenceEquals(entry.Dust.customData, entry);

    internal static void Prune()
    {
        Expired.Clear();
        foreach (var entry in Tracked)
        {
            if (IsCurrent(entry.Value))
                continue;
            Expired.Add(entry.Key);
        }
        foreach (Dust dust in Expired)
            Tracked.Remove(dust);
        Expired.Clear();
    }

    internal static void Draw(SpriteBatch batch, int owner)
    {
        if (!WeepRenderScope.TryGetLoaded(TextureAssets.Dust, out Texture2D? dustTexture))
            return;

        foreach (Entry entry in Tracked.Values)
        {
            if (!IsCurrent(entry) || entry.Owner != owner)
                continue;
            Dust dust = entry.Dust;
            Vector2 lightPosition = dust.position + NihilityDomainVisualTuning.DustOrigin;
            Color lighting = Lighting.GetColor(
                (int)(lightPosition.X / NihilityDomainVisualTuning.TileSize),
                (int)(lightPosition.Y / NihilityDomainVisualTuning.TileSize)
            );
            Color color = dust.GetAlpha(lighting);
            DrawDust(batch, dustTexture, dust, color);
            if (dust.color.PackedValue != 0)
                DrawDust(batch, dustTexture, dust, dust.GetColor(color));
        }
    }

    private static void DrawDust(
        SpriteBatch batch,
        Texture2D dustTexture,
        Dust dust,
        Color color
    ) =>
        batch.Draw(
            dustTexture,
            dust.position - Main.screenPosition,
            dust.frame,
            color,
            dust.GetVisualRotation(),
            NihilityDomainVisualTuning.DustOrigin,
            dust.GetVisualScale(),
            SpriteEffects.None,
            0f
        );

    internal static void Clear()
    {
        foreach (Entry entry in Tracked.Values)
        {
            if (!ReferenceEquals(entry.Dust.customData, entry))
                continue;
            entry.Dust.customData = null;
        }
        Tracked.Clear();
        Expired.Clear();
    }
}
