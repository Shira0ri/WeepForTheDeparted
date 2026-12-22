using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

internal sealed class ScreenBreakTexturePack : IDisposable
{
    internal const uint Magic = 0x54425343;
    internal const int ExpectedCount = 8;
    internal const int ExpectedWidth = 960;
    internal const int ExpectedHeight = 540;

    internal static readonly string[] Names =
    [
        "ScreenBreakMasks",
        "ScreenBreakSnap1Emit",
        "ScreenBreakCavity",
        "ScreenBreakCracks",
        "ScreenBreakInnerPanes",
        "ScreenBreakOuterWarp",
        "ScreenBreakOuterShade",
        "ScreenBreakOuterTrench",
    ];

    private readonly Dictionary<string, Texture2D> _textures;
    private Color[]? _maskPixels;
    private bool _disposed;

    internal int Width { get; }
    internal int Height { get; }
    internal Color[] MaskPixels => _maskPixels ?? [];

    private ScreenBreakTexturePack(
        int width,
        int height,
        Dictionary<string, Texture2D> textures,
        Color[] maskPixels
    )
    {
        Width = width;
        Height = height;
        _textures = textures;
        _maskPixels = maskPixels;
    }

    internal static byte[][] DecompressRaw(byte[] data, out int width, out int height)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length < 20)
            throw new InvalidDataException("Truncated CSBT texture pack header.");
        using MemoryStream stream = new(data, false);
        using BinaryReader reader = new(stream);
        uint magic = reader.ReadUInt32();
        uint version = reader.ReadUInt32();
        uint count = reader.ReadUInt32();
        width = reader.ReadInt32();
        height = reader.ReadInt32();
        if (magic != Magic || version != 1 || count != ExpectedCount || width <= 0 || height <= 0)
            throw new InvalidDataException("Unsupported CSBT texture pack header.");
        int stride = width * height * 4;
        byte[][] buffers = new byte[count][];
        using ZLibStream zlib = new(stream, CompressionMode.Decompress, leaveOpen: true);
        for (int i = 0; i < count; i++)
        {
            buffers[i] = new byte[stride];
            ReadExact(zlib, buffers[i]);
        }
        return buffers;
    }

    internal static ScreenBreakTexturePack Load(Mod mod, GraphicsDevice device)
    {
        byte[] data = mod.GetFileBytes("Assets/Data/ScreenBreakTextures.bin");
        byte[][] buffers = DecompressRaw(data, out int width, out int height);
        var textures = new Dictionary<string, Texture2D>(ExpectedCount, StringComparer.Ordinal);
        bool ok = false;
        try
        {
            for (int i = 0; i < Names.Length; i++)
            {
                var texture = new Texture2D(device, width, height, false, SurfaceFormat.Color);
                texture.SetData(buffers[i]);
                textures.Add(Names[i], texture);
            }
            Color[] maskPixels = BytesToColors(buffers[0], width * height);
            ok = true;
            return new ScreenBreakTexturePack(width, height, textures, maskPixels);
        }
        finally
        {
            if (!ok)
            {
                foreach (Texture2D texture in textures.Values)
                    texture.Dispose();
            }
        }
    }

    internal Texture2D Get(string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _textures[name];
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        foreach (Texture2D texture in _textures.Values)
            texture.Dispose();
        _textures.Clear();
        _maskPixels = null;
    }

    private static void ReadExact(Stream stream, byte[] buffer)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = stream.Read(buffer, offset, buffer.Length - offset);
            if (read <= 0)
                throw new InvalidDataException("Unexpected end of CSBT compressed payload.");
            offset += read;
        }
    }

    private static Color[] BytesToColors(byte[] rgba, int pixelCount)
    {
        var pixels = new Color[pixelCount];
        for (int i = 0; i < pixelCount; i++)
        {
            int offset = i * 4;
            pixels[i] = new Color(
                rgba[offset],
                rgba[offset + 1],
                rgba[offset + 2],
                rgba[offset + 3]
            );
        }
        return pixels;
    }
}
