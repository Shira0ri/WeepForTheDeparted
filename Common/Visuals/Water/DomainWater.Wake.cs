using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals.Water;

public static partial class DomainWater
{
    private const string WakeOwner = "Weep.DomainWaterWake";
    private static readonly List<Wake> Wakes = new();
    private static RenderTarget2D? wakeTarget;
    private static SpriteBatch? wakeBatch;
    private static BlendState? wakeAdditive;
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
        DomainPresentation.ResolveFrame().IsDomainActive
        && Wakes.Count > 0
        && wakeTarget is { IsDisposed: false, IsContentLost: false }
            ? wakeTarget
            : null;

    public static void EnqueueSlashWake(Vector2 worldPos, Vector2 dir, float strength, float length)
    {
        if (!CanEnqueueWake(worldPos) || strength <= 0f || length <= 0f)
            return;
        DomainAtmosphereSystem.EnqueueSlash(worldPos, dir, length, strength);
        AddWake(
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
        if (!CanEnqueueWake(worldPos) || strength <= 0f || maxRadius <= 0f)
            return;
        AddWake(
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

    internal static void EnqueueRainDrop(Vector2 position)
    {
        if (rainTimer > 0 || !CanEnqueueWake(position))
            return;
        rainTimer = DomainWaterWakeTuning.RainInterval;
        EnqueueConcentricRing(
            position,
            DomainWaterWakeTuning.RainRadius,
            DomainWaterWakeTuning.RainStrength,
            true
        );
    }

    internal static bool ShouldRenderWakeField(
        bool gameMenu,
        bool domainActive,
        int wakeCount,
        int screenWidth,
        int screenHeight
    ) => !gameMenu && domainActive && wakeCount > 0 && screenWidth > 0 && screenHeight > 0;

    internal static int DownsampleFor(DomainVfxQuality quality) =>
        quality == DomainVfxQuality.Full
            ? DomainWaterWakeTuning.FullDownsample
            : DomainWaterWakeTuning.ReducedDownsample;

    private static bool CanEnqueueWake(Vector2 position) =>
        !Main.dedServ && !Main.gameMenu && DomainPresentation.IsPositionInActiveDomain(position);

    private static void AddWake(Wake wake)
    {
        if (Wakes.Count >= DomainWaterWakeTuning.MaxWakes)
            Wakes.RemoveAt(0);
        Wakes.Add(wake);
    }

    private static void LoadWake() => Main.OnResolutionChanged += ResolutionChanged;

    private static void UnloadWake()
    {
        Main.OnResolutionChanged -= ResolutionChanged;
        ResetWakes();
        DisposeWakeResources();
    }

    private static void DisposeWakeResources()
    {
        SpriteBatch? oldBatch = wakeBatch;
        BlendState? oldAdditive = wakeAdditive;
        wakeBatch = null;
        wakeAdditive = null;
        if (Main.dedServ || (oldBatch is null && oldAdditive is null))
            return;
        Main.QueueMainThreadAction(() =>
        {
            if (oldBatch is { IsDisposed: false })
                oldBatch.Dispose();
            if (oldAdditive is { IsDisposed: false })
                oldAdditive.Dispose();
        });
    }

    private static void ResolutionChanged(Vector2 size) => ReleaseWakeTarget();

    internal static void ResetWakes()
    {
        Wakes.Clear();
        rainTimer = stepTimer = 0;
        wasGrounded = false;
        previousVerticalSpeed = 0f;
        ReleaseWakeTarget();
    }

    private static void ReleaseWakeTarget()
    {
        wakeTarget = null;
        ChrysosRenderTargetPool.Release(WakeOwner);
    }

    internal static void UpdateWakes(in DomainPresentationFrame frame)
    {
        if (Main.gameMenu || !frame.IsDomainActive)
        {
            WeepVisualFrameBuckets.ClearPendingRainDrops();
            if (wakeTarget != null || Wakes.Count != 0)
                ResetWakes();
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
        if (rainTimer > 0)
            rainTimer--;
        var drops = WeepVisualFrameBuckets.PendingRainDrops;
        for (int i = 0; i < drops.Count; i++)
            EnqueueRainDrop(drops[i]);
        WeepVisualFrameBuckets.ClearPendingRainDrops();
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

    private static void PreDrawWake()
    {
        if (
            !ShouldRenderWakeField(
                Main.gameMenu,
                DomainPresentation.ResolveFrame().IsDomainActive,
                Wakes.Count,
                Main.screenWidth,
                Main.screenHeight
            )
            || !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? device)
            || ShaderLoader.DomainWaterWakeShader is not { } shader
        )
            return;
        RenderTargetBinding[] previous = device.GetRenderTargets();
        if (ChrysosRenderState.HasDiscardTarget(previous))
            return;
        int divisor = DownsampleFor(WeepClientConfig.Instance.DomainVfxQuality);
        int width = Math.Max(1, Main.screenWidth / divisor);
        int height = Math.Max(1, Main.screenHeight / divisor);
        if (wakeTarget != null && (wakeTarget.Width != width || wakeTarget.Height != height))
            ReleaseWakeTarget();
        wakeTarget = ChrysosRenderTargetPool
            .Request(
                WakeOwner,
                width,
                height,
                SurfaceFormat.HalfVector4,
                RenderTargetUsage.DiscardContents
            )
            .Target;
        if (wakeTarget == null)
            return;
        DrawWakeField(device, shader);
    }

    private static void DrawWakeField(GraphicsDevice device, Effect shader)
    {
        if (
            device.IsDisposed
            || shader.IsDisposed
            || wakeTarget is not { IsDisposed: false }
            || Wakes.Count == 0
        )
            return;
        using var deviceScope = new ChrysosGraphicsDeviceScope(
            device,
            restoreScissorRectangle: true,
            restoreVertexBuffers: true,
            restoreIndexBuffer: true
        );
        if (wakeBatch is null || wakeBatch.IsDisposed)
            wakeBatch = new SpriteBatch(device);
        if (wakeAdditive is null || wakeAdditive.IsDisposed)
            wakeAdditive = new BlendState
            {
                ColorSourceBlend = Blend.One,
                ColorDestinationBlend = Blend.One,
                AlphaSourceBlend = Blend.One,
                AlphaDestinationBlend = Blend.One,
            };
        bool began = false;
        try
        {
            device.SetRenderTarget(wakeTarget);
            device.Clear(Color.Transparent);
            wakeBatch.Begin(
                SpriteSortMode.Immediate,
                wakeAdditive,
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
                if (began && !wakeBatch.IsDisposed)
                    wakeBatch.End();
            }
            finally
            {
                deviceScope.Dispose();
            }
        }
    }

    private static void DrawWake(Effect shader, Wake wake)
    {
        if (
            wakeTarget is not { IsDisposed: false }
            || wakeTarget.Width <= 0
            || wakeTarget.Height <= 0
            || Main.screenWidth <= 0
            || Main.screenHeight <= 0
            || TextureAssets.MagicPixel?.Value is not { IsDisposed: false } pixel
        )
            return;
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
            (float)Main.screenWidth / wakeTarget.Width,
            (float)Main.screenHeight / wakeTarget.Height
        );
        shader
            .Parameters["uRect"]
            ?.SetValue(
                new Vector4(
                    bounds.X * scale.X,
                    bounds.Y * scale.Y,
                    bounds.Width * scale.X,
                    bounds.Height * scale.Y
                )
            );
        shader.Parameters["uCenter"]?.SetValue(center);
        shader.Parameters["uDirection"]?.SetValue(direction);
        shader.Parameters["uRadius"]?.SetValue(radius);
        shader.Parameters["uStrength"]?.SetValue(wake.Strength);
        shader.Parameters["uAge"]?.SetValue(age);
        shader
            .Parameters["uSquash"]
            ?.SetValue(wake.Elliptical ? DomainWaterWakeTuning.EllipseSquash : 1f);
        shader.Parameters["uMode"]?.SetValue(wake.Ring ? 1f : 0f);
        shader.Parameters["uDouble"]?.SetValue(wake.Double ? 1f : 0f);
        wakeBatch!.Draw(pixel, bounds, Color.White);
    }

    private static Rectangle WakeBounds(Vector2 center, float extent)
    {
        float sx = (float)wakeTarget!.Width / Main.screenWidth;
        float sy = (float)wakeTarget.Height / Main.screenHeight;
        int left = Math.Clamp((int)MathF.Floor((center.X - extent) * sx), 0, wakeTarget.Width);
        int right = Math.Clamp((int)MathF.Ceiling((center.X + extent) * sx), 0, wakeTarget.Width);
        int top = Math.Clamp((int)MathF.Floor((center.Y - extent) * sy), 0, wakeTarget.Height);
        int bottom = Math.Clamp((int)MathF.Ceiling((center.Y + extent) * sy), 0, wakeTarget.Height);
        return new Rectangle(left, top, right - left, bottom - top);
    }
}
