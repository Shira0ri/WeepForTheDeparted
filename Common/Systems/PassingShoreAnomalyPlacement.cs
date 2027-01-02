using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Systems;

internal static class PassingShoreAnomalyPlacement
{
    internal enum OceanSide : byte
    {
        None = 0,
        Left = 1,
        Right = 2,
    }

    internal readonly record struct TileProbe(bool HasSolidTile, bool HasWater);

    internal static TileProbe ProbeWorldTile(int tileX, int tileY)
    {
        if (
            Main.tile.Width <= 0
            || Main.tile.Height <= 0
            || tileX < 0
            || tileY < 0
            || tileX >= Main.maxTilesX
            || tileY >= Main.maxTilesY
        )
            return default;

        Tile tile = Main.tile[tileX, tileY];
        bool solid = tile.HasUnactuatedTile && Main.tileSolid[tile.TileType];
        bool water = tile.LiquidAmount > 0 && tile.LiquidType == LiquidID.Water;
        return new TileProbe(solid, water);
    }

    internal static OceanSide TryDetectOuterOceanSide(
        Vector2 playerWorldCenter,
        int maxTilesX,
        double worldSurfaceTiles
    )
    {
        if (
            maxTilesX <= PassingShoreAnomalyTuning.OuterOceanTriggerTiles * 2
            || !float.IsFinite(playerWorldCenter.X)
            || !float.IsFinite(playerWorldCenter.Y)
        )
            return OceanSide.None;

        float tileX = playerWorldCenter.X / 16f;
        float tileY = playerWorldCenter.Y / 16f;
        double maxSurfaceY = worldSurfaceTiles + PassingShoreAnomalyTuning.SurfaceBandPaddingTiles;
        if (tileY < 0f || tileY > maxSurfaceY)
            return OceanSide.None;

        if (tileX <= PassingShoreAnomalyTuning.OuterOceanTriggerTiles)
            return OceanSide.Left;

        if (tileX >= maxTilesX - PassingShoreAnomalyTuning.OuterOceanTriggerTiles)
            return OceanSide.Right;

        return OceanSide.None;
    }

    internal static Vector2 ComputeAnchor(
        OceanSide side,
        int maxTilesX,
        int maxTilesY,
        double worldSurfaceTiles,
        Func<int, int, TileProbe> probe
    )
    {
        ArgumentNullException.ThrowIfNull(probe);

        (int minBandX, int maxBandX) = ResolveScanBandX(side, maxTilesX);
        int margin = PassingShoreAnomalyTuning.PlayableEdgeMarginTiles;
        int minScanY = Math.Clamp(
            PassingShoreAnomalyTuning.SurfaceScanMinTileY,
            10,
            Math.Max(10, maxTilesY - margin)
        );
        int maxScanY = Math.Clamp(
            (int)Math.Ceiling(worldSurfaceTiles)
                + PassingShoreAnomalyTuning.SurfaceScanExtraDepthTiles,
            minScanY,
            Math.Max(minScanY, maxTilesY - margin)
        );

        (int chosenX, int chosenY) = FindBestSurfaceTile(
            minBandX,
            maxBandX,
            minScanY,
            maxScanY,
            worldSurfaceTiles,
            probe
        );

        Vector2 rawAnchor = new(
            (chosenX + 0.5f) * 16f,
            chosenY * 16f - PassingShoreAnomalyTuning.HoverAboveWaterPx
        );
        return ValidateAndResolveAnchor(rawAnchor, maxTilesX, maxTilesY, probe);
    }

    internal static Vector2 ValidateAndResolveAnchor(
        Vector2 savedAnchor,
        int maxTilesX,
        int maxTilesY,
        Func<int, int, TileProbe> probe
    )
    {
        ArgumentNullException.ThrowIfNull(probe);

        int margin = PassingShoreAnomalyTuning.PlayableEdgeMarginTiles;
        float minX = margin * 16f;
        float maxX = Math.Max(minX, (maxTilesX - margin) * 16f);
        float minY = margin * 16f;
        float maxY = Math.Max(minY, (maxTilesY - margin) * 16f);

        float x = float.IsFinite(savedAnchor.X) ? Math.Clamp(savedAnchor.X, minX, maxX) : minX;
        float y = float.IsFinite(savedAnchor.Y) ? Math.Clamp(savedAnchor.Y, minY, maxY) : minY;

        int tileX = (int)MathF.Floor(x / 16f);
        int tileY = (int)MathF.Floor(y / 16f);
        int liftedTileY = tileY;

        for (int lift = 0; lift <= PassingShoreAnomalyTuning.MaxObstructionLiftTiles; lift++)
        {
            int candidateY = Math.Max(margin, tileY - lift);
            if (!HasSolidObstruction(tileX, candidateY, maxTilesX, maxTilesY, probe))
            {
                liftedTileY = candidateY;
                break;
            }

            liftedTileY = candidateY;
            if (candidateY == margin)
                break;
        }

        float resolvedY = liftedTileY == tileY ? y : (liftedTileY + 0.5f) * 16f;
        return new Vector2(x, Math.Clamp(resolvedY, minY, maxY));
    }

    private static (int MinX, int MaxX) ResolveScanBandX(OceanSide side, int maxTilesX)
    {
        int margin = PassingShoreAnomalyTuning.PlayableEdgeMarginTiles;
        int upperLimit = Math.Max(margin, maxTilesX - margin - 1);
        int rawMin =
            side == OceanSide.Right
                ? maxTilesX - PassingShoreAnomalyTuning.OceanScanMaxFromEdgeTiles
                : PassingShoreAnomalyTuning.OceanScanMinFromEdgeTiles;
        int rawMax =
            side == OceanSide.Right
                ? maxTilesX - PassingShoreAnomalyTuning.OceanScanMinFromEdgeTiles
                : PassingShoreAnomalyTuning.OceanScanMaxFromEdgeTiles;
        int minX = Math.Clamp(rawMin, margin, upperLimit);
        int maxX = Math.Clamp(rawMax, minX, upperLimit);
        return (minX, maxX);
    }

    private static (int TileX, int TileY) FindBestSurfaceTile(
        int minBandX,
        int maxBandX,
        int minScanY,
        int maxScanY,
        double worldSurfaceTiles,
        Func<int, int, TileProbe> probe
    )
    {
        int centerBandX = (minBandX + maxBandX) / 2;
        int bestWaterX = -1;
        int bestWaterY = int.MaxValue;
        int bestSolidX = -1;
        int bestSolidY = int.MaxValue;

        for (int x = minBandX; x <= maxBandX; x++)
            ScanColumn(
                x,
                centerBandX,
                minScanY,
                maxScanY,
                probe,
                ref bestWaterX,
                ref bestWaterY,
                ref bestSolidX,
                ref bestSolidY
            );

        if (bestWaterX >= 0)
            return (bestWaterX, bestWaterY);
        if (bestSolidX >= 0)
            return (bestSolidX, bestSolidY);

        int fallbackY = Math.Clamp((int)(worldSurfaceTiles * 0.72), minScanY + 20, maxScanY);
        return (centerBandX, fallbackY);
    }

    private static void ScanColumn(
        int x,
        int centerBandX,
        int minScanY,
        int maxScanY,
        Func<int, int, TileProbe> probe,
        ref int bestWaterX,
        ref int bestWaterY,
        ref int bestSolidX,
        ref int bestSolidY
    )
    {
        bool foundWater = false;
        bool foundSolid = false;
        for (int y = minScanY; y <= maxScanY; y++)
        {
            TileProbe cell = probe(x, y);
            if (!foundWater && cell.HasWater)
            {
                foundWater = true;
                UpdateBest(x, y, centerBandX, ref bestWaterX, ref bestWaterY);
            }

            if (!foundSolid && cell.HasSolidTile)
            {
                foundSolid = true;
                UpdateBest(x, y, centerBandX, ref bestSolidX, ref bestSolidY);
            }

            if (foundWater && foundSolid)
                return;
        }
    }

    private static void UpdateBest(int x, int y, int centerBandX, ref int bestX, ref int bestY)
    {
        if (y < bestY || (y == bestY && Math.Abs(x - centerBandX) < Math.Abs(bestX - centerBandX)))
        {
            bestX = x;
            bestY = y;
        }
    }

    private static bool HasSolidObstruction(
        int centerTileX,
        int centerTileY,
        int maxTilesX,
        int maxTilesY,
        Func<int, int, TileProbe> probe
    )
    {
        int hw = PassingShoreAnomalyTuning.ClearanceHalfWidthTiles;
        int hh = PassingShoreAnomalyTuning.ClearanceHalfHeightTiles;
        for (int dx = -hw; dx <= hw; dx++)
        {
            int tx = centerTileX + dx;
            if (tx < 0 || tx >= maxTilesX)
                continue;
            for (int dy = -hh; dy <= hh; dy++)
            {
                int ty = centerTileY + dy;
                if (ty < 0 || ty >= maxTilesY)
                    continue;
                if (probe(tx, ty).HasSolidTile)
                    return true;
            }
        }

        return false;
    }
}
