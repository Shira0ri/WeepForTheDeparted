using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed partial class DomainWaterWakeSystem : ModSystem
{
    private const string Owner = "Weep.DomainWaterWake";
    private static readonly List<Wake> Wakes = new();
    private static RenderTarget2D? target;
    private static SpriteBatch? batch;
    private static BlendState? additive;
    private static int rainTimer;
    private static int stepTimer;
    private static bool wasGrounded;
    private static float previousVerticalSpeed;

    private struct Wake
    {
        internal Vector2 Position;
        internal Vector2 Direction;
        internal float Strength;
        internal float Radius;
        internal int Age;
        internal bool Ring;
        internal bool Elliptical;
        internal bool Double;
    }

    public static RenderTarget2D? ActiveWakeTarget =>
        NihilityDomainSystem.IsDomainActive && target is { IsDisposed: false } ? target : null;

    public static void EnqueueSlashWake(Vector2 worldPos, Vector2 dir, float strength, float length)
    {
        if (!CanEnqueue(worldPos) || strength <= 0f || length <= 0f)
            return;
        DomainAtmosphereSystem.EnqueueSlash(worldPos, dir, length);
        Add(
            new Wake
            {
                Position = worldPos,
                Direction = dir.SafeNormalize(Vector2.UnitX),
                Strength = strength,
                Radius = length,
            }
        );
    }

    public static void EnqueueConcentricRing(
        Vector2 worldPos,
        float maxRadius,
        float strength,
        bool elliptical = false,
        bool doubleRing = false
    )
    {
        if (!CanEnqueue(worldPos) || strength <= 0f || maxRadius <= 0f)
            return;
        Add(
            new Wake
            {
                Position = worldPos,
                Direction = Vector2.UnitX,
                Strength = strength,
                Radius = maxRadius,
                Ring = true,
                Elliptical = elliptical,
                Double = doubleRing,
            }
        );
    }

    private static bool CanEnqueue(Vector2 position) =>
        !Main.dedServ && !Main.gameMenu && NihilityDomainSystem.IsPositionInActiveDomain(position);

    private static void Add(Wake wake)
    {
        if (Wakes.Count >= DomainWaterWakeTuning.MaxWakes)
            Wakes.RemoveAt(0);
        Wakes.Add(wake);
    }

    public override void Load()
    {
        Main.OnResolutionChanged += ResolutionChanged;
    }

    public override void Unload()
    {
        Main.OnResolutionChanged -= ResolutionChanged;
        Reset();
        DisposeResources();
    }

    private static void DisposeResources()
    {
        batch?.Dispose();
        batch = null;
        additive?.Dispose();
        additive = null;
    }

    public override void ClearWorld() => Reset();

    public override void OnWorldLoad() => Reset();

    public override void OnWorldUnload() => Reset();

    private static void ResolutionChanged(Vector2 size) => ReleaseRenderTarget();

    private static void Reset()
    {
        Wakes.Clear();
        rainTimer = stepTimer = 0;
        wasGrounded = false;
        previousVerticalSpeed = 0f;
        ReleaseRenderTarget();
    }

    private static void ReleaseRenderTarget()
    {
        target = null;
        ChrysosRenderTargetPool.Release(Owner);
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !NihilityDomainSystem.IsDomainActive)
        {
            if (target != null || Wakes.Count != 0)
                Reset();
            return;
        }
        for (int i = Wakes.Count - 1; i >= 0; i--)
        {
            Wake wake = Wakes[i];
            wake.Age++;
            if (wake.Age >= DomainWaterWakeTuning.Lifetime)
                Wakes.RemoveAt(i);
            else
                Wakes[i] = wake;
        }
        UpdateFootsteps();
        UpdateRain();
    }

    private static void UpdateFootsteps()
    {
        Player player = Main.LocalPlayer;
        if (!player.active || player.dead || player.ghost)
        {
            wasGrounded = false;
            previousVerticalSpeed = 0f;
            return;
        }
        bool grounded = player.velocity.Y == 0f;
        if (stepTimer > 0)
            stepTimer--;
        if (
            grounded
            && !wasGrounded
            && previousVerticalSpeed >= DomainWaterWakeTuning.LandingVelocity
        )
            EnqueueConcentricRing(
                player.Bottom,
                DomainWaterWakeTuning.StepRadius,
                DomainWaterWakeTuning.LandingStrength,
                true,
                true
            );
        else if (
            grounded
            && Math.Abs(player.velocity.X) >= DomainWaterWakeTuning.StepSpeed
            && stepTimer <= 0
        )
        {
            EnqueueConcentricRing(
                player.Bottom,
                DomainWaterWakeTuning.StepRadius,
                DomainWaterWakeTuning.StepStrength,
                true
            );
            stepTimer = DomainWaterWakeTuning.StepInterval;
        }
        wasGrounded = grounded;
        previousVerticalSpeed = player.velocity.Y;
    }

    private static void UpdateRain()
    {
        if (++rainTimer < DomainWaterWakeTuning.RainInterval)
            return;
        rainTimer = 0;
        float horizon = NihilityDomainSystem.ProjectWaterlineUV(
            Main.screenPosition,
            new Vector2(Main.screenWidth, Main.screenHeight),
            Main.GameViewMatrix.TransformationMatrix
        );
        float y = MathHelper.Clamp(horizon, 0f, 1f);
        Vector2 screen = new(
            Main.rand.NextFloat(Main.screenWidth),
            Main.rand.NextFloat(y * Main.screenHeight, Main.screenHeight)
        );
        Vector2 world =
            Vector2.Transform(screen, Matrix.Invert(Main.GameViewMatrix.TransformationMatrix))
            + Main.screenPosition;
        EnqueueConcentricRing(
            world,
            DomainWaterWakeTuning.RainRadius,
            DomainWaterWakeTuning.RainStrength,
            true
        );
    }

    internal static void PreDraw(GameTime time)
    {
        if (
            Main.gameMenu
            || !NihilityDomainSystem.IsDomainActive
            || Main.screenWidth <= 0
            || Main.screenHeight <= 0
            || Main.graphics?.GraphicsDevice is not { IsDisposed: false } device
            || ShaderLoader.DomainWaterWakeShader is not { } shader
        )
            return;
        RenderTargetBinding[] previous = device.GetRenderTargets();
        if (
            Array.Exists(previous, static b =>
                b.RenderTarget
                    is RenderTarget2D { RenderTargetUsage: RenderTargetUsage.DiscardContents }
                        or RenderTargetCube { RenderTargetUsage: RenderTargetUsage.DiscardContents }
            )
        )
            return;
        int divisor = DownsampleFor(WeepClientConfig.Instance.DomainVfxQuality);
        int width = Math.Max(1, Main.screenWidth / divisor);
        int height = Math.Max(1, Main.screenHeight / divisor);
        if (target != null && (target.Width != width || target.Height != height))
            ReleaseRenderTarget();
        target = ChrysosRenderTargetPool
            .Request(
                Owner,
                width,
                height,
                SurfaceFormat.HalfVector4,
                RenderTargetUsage.DiscardContents
            )
            .Target;
        if (target == null)
            return;
        DrawField(device, shader, previous);
    }

    internal static int DownsampleFor(DomainVfxQuality quality) =>
        quality == DomainVfxQuality.Full
            ? DomainWaterWakeTuning.FullDownsample
            : DomainWaterWakeTuning.ReducedDownsample;

    private static void DrawField(
        GraphicsDevice device,
        Effect shader,
        RenderTargetBinding[] previous
    )
    {
        Viewport viewport = device.Viewport;
        Rectangle scissor = device.ScissorRectangle;
        BlendState oldBlend = device.BlendState;
        DepthStencilState oldDepth = device.DepthStencilState;
        RasterizerState oldRaster = device.RasterizerState;
        Texture oldTexture = device.Textures[0];
        SamplerState oldSampler = device.SamplerStates[0];
        VertexBufferBinding[] vertices = device.GetVertexBuffers();
        IndexBuffer indices = device.Indices;
        batch ??= new SpriteBatch(device);
        additive ??= new BlendState
        {
            ColorSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.One,
            AlphaSourceBlend = Blend.One,
            AlphaDestinationBlend = Blend.One,
        };
        bool began = false;
        try
        {
            device.SetRenderTarget(target);
            device.Clear(Color.Transparent);
            batch.Begin(
                SpriteSortMode.Immediate,
                additive,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                shader
            );
            began = true;
            foreach (Wake wake in Wakes)
                DrawWake(shader, wake);
        }
        finally
        {
            try
            {
                if (began)
                    batch.End();
            }
            finally
            {
                RestoreFieldState(
                    device,
                    previous,
                    viewport,
                    scissor,
                    oldBlend,
                    oldDepth,
                    oldRaster,
                    oldTexture,
                    oldSampler,
                    vertices,
                    indices
                );
            }
        }
    }

    private static void RestoreFieldState(
        GraphicsDevice device,
        RenderTargetBinding[] previous,
        Viewport viewport,
        Rectangle scissor,
        BlendState oldBlend,
        DepthStencilState oldDepth,
        RasterizerState oldRaster,
        Texture oldTexture,
        SamplerState oldSampler,
        VertexBufferBinding[] vertices,
        IndexBuffer indices
    )
    {
        ChrysosRenderState.RestoreRenderTargetsIfChanged(device, previous);
        device.Viewport = viewport;
        device.ScissorRectangle = scissor;
        device.BlendState = oldBlend;
        device.DepthStencilState = oldDepth;
        device.RasterizerState = oldRaster;
        device.Textures[0] = oldTexture;
        device.SamplerStates[0] = oldSampler;
        device.SetVertexBuffers(vertices);
        device.Indices = indices;
    }

    private static void DrawWake(Effect shader, Wake wake)
    {
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
        var center = Vector2.Transform(wake.Position - Main.screenPosition, matrix);
        Vector2 direction = Vector2
            .TransformNormal(wake.Direction, matrix)
            .SafeNormalize(Vector2.UnitX);
        float zoom = Vector2.TransformNormal(Vector2.UnitX, matrix).Length();
        float age = wake.Age / (float)DomainWaterWakeTuning.Lifetime;
        float radius = wake.Radius * zoom * (wake.Ring ? age : 1f);
        float extent =
            radius * (wake.Ring ? 1f : DomainWaterWakeTuning.SlashExtent)
            + DomainWaterWakeTuning.FieldPadding;
        Rectangle bounds = WakeBounds(center, extent);
        if (bounds.IsEmpty)
            return;
        var scale = new Vector2(
            (float)Main.screenWidth / target!.Width,
            (float)Main.screenHeight / target.Height
        );
        shader
            .Parameters["uRect"]
            .SetValue(
                new Vector4(
                    bounds.X * scale.X,
                    bounds.Y * scale.Y,
                    bounds.Width * scale.X,
                    bounds.Height * scale.Y
                )
            );
        shader.Parameters["uCenter"].SetValue(center);
        shader.Parameters["uDirection"].SetValue(direction);
        shader.Parameters["uRadius"].SetValue(radius);
        shader.Parameters["uStrength"].SetValue(wake.Strength);
        shader.Parameters["uAge"].SetValue(age);
        shader
            .Parameters["uSquash"]
            .SetValue(wake.Elliptical ? DomainWaterWakeTuning.EllipseSquash : 1f);
        shader.Parameters["uMode"].SetValue(wake.Ring ? 1f : 0f);
        shader.Parameters["uDouble"].SetValue(wake.Double ? 1f : 0f);
        batch!.Draw(TextureAssets.MagicPixel.Value, bounds, Color.White);
    }

    private static Rectangle WakeBounds(Vector2 center, float extent)
    {
        float sx = (float)target!.Width / Main.screenWidth;
        float sy = (float)target.Height / Main.screenHeight;
        int left = Math.Clamp((int)MathF.Floor((center.X - extent) * sx), 0, target.Width);
        int right = Math.Clamp((int)MathF.Ceiling((center.X + extent) * sx), 0, target.Width);
        int top = Math.Clamp((int)MathF.Floor((center.Y - extent) * sy), 0, target.Height);
        int bottom = Math.Clamp((int)MathF.Ceiling((center.Y + extent) * sy), 0, target.Height);
        return new Rectangle(left, top, right - left, bottom - top);
    }
}
