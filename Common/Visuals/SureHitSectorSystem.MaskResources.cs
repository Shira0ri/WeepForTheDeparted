using System;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class SureHitSectorSystem
{
    private static Texture2D? _rayLut;
    private static bool _lutDirty = true;
    private static readonly SectorRayHit[] RayScratch = new SectorRayHit[
        SureHitSectorTuning.RayLutWidth
    ];
    private static readonly Color[] RayPixelScratch = new Color[SureHitSectorTuning.RayLutWidth];

    private static RenderTarget2D? _bgSnapshot;
    private static bool _bgSnapshotValid;

    private static Texture2D? _occupancyTex;
    private static Color[] _occupancyScratch = Array.Empty<Color>();

    internal static RenderTarget2D? CurrentBgSnapshot =>
        _bgSnapshotValid && _bgSnapshot is not null && !_bgSnapshot.IsDisposed ? _bgSnapshot : null;

    internal static Texture2D? PrepareRayLut(GraphicsDevice device)
    {
        if (device.IsDisposed || _halfAngleRad < SureHitSectorTuning.MinVisibleHalfAngleRad)
            return null;

        if (!_lutDirty && _rayLut is not null && !_rayLut.IsDisposed)
            return _rayLut;

        int count = SureHitSectorGeometry.CastSectorRays(
            _origin,
            _centerAngle,
            _halfAngleRad,
            WeepBalance.SureHitRangePx,
            SureHitSectorTuning.RayCount,
            IsSolidTile,
            RayScratch
        );
        if (count != SureHitSectorTuning.RayLutWidth)
            return null;

        for (int i = 0; i < count; i++)
        {
            int quantized = (int)
                MathF.Round(Math.Clamp(RayScratch[i].NormalizedDistance, 0f, 1f) * 65535f);
            RayPixelScratch[i] = new Color(
                (byte)(quantized >> 8),
                (byte)(quantized & 0xFF),
                (byte)0,
                (byte)255
            );
        }

        if (_rayLut is null || _rayLut.IsDisposed)
        {
            _rayLut = new Texture2D(
                device,
                SureHitSectorTuning.RayLutWidth,
                1,
                mipMap: false,
                SurfaceFormat.Color
            );
        }

        if (ReferenceEquals(device.Textures[1], _rayLut))
            device.Textures[1] = null;

        _rayLut.SetData(RayPixelScratch);
        _lutDirty = false;
        return _rayLut;
    }

    internal static Texture2D? PrepareOccupancyTexture(
        GraphicsDevice device,
        out Vector2 originTile,
        out Vector2 sizeTiles
    )
    {
        originTile = Vector2.Zero;
        sizeTiles = Vector2.One;
        if (device.IsDisposed)
            return null;

        ComputeOccupancyTileRect(
            out int startTileX,
            out int startTileY,
            out int width,
            out int height
        );
        FillOccupancyScratch(startTileX, startTileY, width, height);

        if (
            _occupancyTex is null
            || _occupancyTex.IsDisposed
            || _occupancyTex.Width != width
            || _occupancyTex.Height != height
        )
        {
            if (ReferenceEquals(device.Textures[3], _occupancyTex))
                device.Textures[3] = null;

            _occupancyTex?.Dispose();
            _occupancyTex = new Texture2D(
                device,
                width,
                height,
                mipMap: false,
                SurfaceFormat.Color
            );
        }

        if (ReferenceEquals(device.Textures[3], _occupancyTex))
            device.Textures[3] = null;

        _occupancyTex.SetData(_occupancyScratch);
        originTile = new Vector2(startTileX, startTileY);
        sizeTiles = new Vector2(width, height);
        return _occupancyTex;
    }

    private static void ComputeOccupancyTileRect(
        out int startTileX,
        out int startTileY,
        out int width,
        out int height
    )
    {
        Vector2 zoom = Main.GameViewMatrix.Zoom;
        float viewW = Main.screenWidth / MathF.Max(zoom.X, 0.25f);
        float viewH = Main.screenHeight / MathF.Max(zoom.Y, 0.25f);
        Vector2 worldCenter =
            Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Vector2 minWorld = worldCenter - new Vector2(viewW * 0.5f, viewH * 0.5f);

        int margin = SureHitSectorTuning.OccupancyMarginTiles;
        startTileX = (int)MathF.Floor(minWorld.X / SureHitSectorTuning.TileSizePx) - margin;
        startTileY = (int)MathF.Floor(minWorld.Y / SureHitSectorTuning.TileSizePx) - margin;
        width = Math.Clamp(
            (int)MathF.Ceiling(viewW / SureHitSectorTuning.TileSizePx) + margin * 2,
            1,
            SureHitSectorTuning.MaxOccupancyWidthTiles
        );
        height = Math.Clamp(
            (int)MathF.Ceiling(viewH / SureHitSectorTuning.TileSizePx) + margin * 2,
            1,
            SureHitSectorTuning.MaxOccupancyHeightTiles
        );
    }

    private static void FillOccupancyScratch(int startTileX, int startTileY, int width, int height)
    {
        int total = width * height;
        if (_occupancyScratch.Length != total)
            _occupancyScratch = new Color[total];

        for (int gy = 0; gy < height; gy++)
        {
            int ty = startTileY + gy;
            int rowOffset = gy * width;
            for (int gx = 0; gx < width; gx++)
            {
                int tx = startTileX + gx;
                _occupancyScratch[rowOffset + gx] = IsFullCellOccupied(tx, ty)
                    ? Color.White
                    : Color.Transparent;
            }
        }
    }

    private static void OnDoDrawWallsTilesNPCs(On_Main.orig_DoDraw_WallsTilesNPCs orig, Main self)
    {
        TryCaptureBackgroundSnapshot();
        orig(self);
    }

    private static void TryCaptureBackgroundSnapshot()
    {
        _bgSnapshotValid = false;
        if (Main.dedServ || Main.gameMenu || !IsSectorVisible())
            return;

        GraphicsDevice? gd = Main.instance?.GraphicsDevice;
        RenderTarget2D? screen = Main.screenTarget;
        if (gd is null || gd.IsDisposed || screen is null || screen.IsDisposed)
            return;

        RenderTargetBinding[] prevTargets = gd.GetRenderTargets();
        if (prevTargets.Length == 0 || !ReferenceEquals(prevTargets[0].RenderTarget, screen))
            return;

        if (
            _bgSnapshot is null
            || _bgSnapshot.IsDisposed
            || _bgSnapshot.Width != screen.Width
            || _bgSnapshot.Height != screen.Height
        )
        {
            if (ReferenceEquals(gd.Textures[2], _bgSnapshot))
                gd.Textures[2] = null;

            _bgSnapshot?.Dispose();
            _bgSnapshot = new RenderTarget2D(
                gd,
                screen.Width,
                screen.Height,
                mipMap: false,
                SurfaceFormat.Color,
                DepthFormat.None,
                0,
                RenderTargetUsage.PreserveContents
            );
        }

        CaptureBackgroundSnapshot(gd, screen, prevTargets);
    }

    private static void CaptureBackgroundSnapshot(
        GraphicsDevice gd,
        RenderTarget2D screen,
        RenderTargetBinding[] prevTargets
    )
    {
        Main.spriteBatch.End();
        try
        {
            gd.SetRenderTarget(_bgSnapshot);
            Main.spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.Opaque,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullNone
            );
            try
            {
                Main.spriteBatch.Draw(screen, Vector2.Zero, Color.White);
            }
            finally
            {
                Main.spriteBatch.End();
            }

            _bgSnapshotValid = true;
        }
        finally
        {
            gd.SetRenderTargets(prevTargets);
            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );
        }
    }

    private static bool IsSolidTile(int tileX, int tileY)
    {
        if (!WorldGen.InWorld(tileX, tileY, 1))
            return true;

        Tile tile = Main.tile[tileX, tileY];
        return tile.HasUnactuatedTile
            && Main.tileSolid[tile.TileType]
            && !Main.tileSolidTop[tile.TileType];
    }

    private static bool IsFullCellOccupied(int tileX, int tileY)
    {
        if (!WorldGen.InWorld(tileX, tileY, 0))
            return false;

        Tile tile = Main.tile[tileX, tileY];
        if (tile.WallType != WallID.None)
            return true;

        return tile.HasUnactuatedTile
            && Main.tileSolid[tile.TileType]
            && !Main.tileSolidTop[tile.TileType]
            && tile.Slope == SlopeType.Solid
            && !tile.IsHalfBlock;
    }

    private static void ReleaseGpuResources()
    {
        DisposeOnMainThread(Interlocked.Exchange(ref _rayLut, null));
        DisposeOnMainThread(Interlocked.Exchange(ref _occupancyTex, null));
        DisposeOnMainThread(Interlocked.Exchange(ref _bgSnapshot, null));
        _occupancyScratch = Array.Empty<Color>();
    }

    private static void DisposeOnMainThread(Texture2D? tex)
    {
        if (tex is null || tex.IsDisposed)
            return;

        Main.QueueMainThreadAction(() =>
        {
            if (!tex.IsDisposed)
                tex.Dispose();
        });
    }
}
