using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

public partial class NihilityDomainSystem
{
    // Client-only Cross-Rift Purple Domain Resonance + fast expand/contract wave state
    public static float ResonanceIntensity { get; private set; }
    public static bool ResonanceWaveActive { get; private set; }
    public static Vector2 ResonanceOrigin { get; private set; }
    public static float ResonanceWaveRadius { get; private set; }
    public static float ResonanceWaveProgress { get; private set; }

    private static bool resonanceClosing;
    private static int lastResonanceRiftIdentity = -1;
    private static float resonanceMaxRadius = WeepOctoboltTuning.RiftResonanceMaxRadius;

    internal static bool IsUltResonanceSuppressed =>
        WorldDarkenAmount > 0.005f || UltWaveActive || UltWaveClosingActive || IsPartialDomain;

    public override void OnWorldLoad() => ResetPurpleResonance();

    public override void ClearWorld() => ResetPurpleResonance();

    internal static void ResetPurpleResonance()
    {
        ResonanceIntensity = 0f;
        ResonanceWaveActive = false;
        ResonanceOrigin = Vector2.Zero;
        ResonanceWaveRadius = 0f;
        ResonanceWaveProgress = 0f;
        resonanceClosing = false;
        lastResonanceRiftIdentity = -1;
        resonanceMaxRadius = WeepOctoboltTuning.RiftResonanceMaxRadius;
    }

    internal static (Vector2 Center, float Radius) ProjectResonanceMask(
        Vector2 worldCenter,
        float radius,
        Vector2 viewOrigin,
        Vector2 targetSize,
        Matrix matrix
    )
    {
        var center = Vector2.Transform(worldCenter - viewOrigin, matrix);
        radius *= Vector2.TransformNormal(Vector2.UnitY, matrix).Length();
        return (center / targetSize, radius / targetSize.Y);
    }

    private static float GetResonanceMaxRadius(Vector2 origin)
    {
        float zoomX = MathHelper.Clamp(MathF.Abs(Main.GameViewMatrix.Zoom.X), 0.25f, 4f);
        float zoomY = MathHelper.Clamp(MathF.Abs(Main.GameViewMatrix.Zoom.Y), 0.25f, 4f);
        float halfW = Main.screenWidth * 0.5f / zoomX;
        float halfH = Main.screenHeight * 0.5f / zoomY;
        Vector2 camCenter =
            Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float dx = MathF.Abs(origin.X - camCenter.X) + halfW;
        float dy = MathF.Abs(origin.Y - camCenter.Y) + halfH;
        float cornerDist = MathF.Sqrt(dx * dx + dy * dy);
        float edgePad = Main.screenHeight * 0.14f / zoomY;
        return MathF.Max(WeepOctoboltTuning.RiftResonanceMaxRadius, cornerDist + edgePad);
    }

    private static void UpdatePurpleResonance()
    {
        if (Main.dedServ)
            return;

        bool ultSuppressed = IsUltResonanceSuppressed;
        bool domainAvailable =
            (IsFullDomainActive || DomainClosingActive)
            && DomainIntensity > 0.02f
            && !ultSuppressed;
        if (!domainAvailable)
        {
            FadeUnavailableResonance(ultSuppressed);
            return;
        }

        var (anyHold, newestIdentity, newestPos, anyCollapsing, collapsePos) = FindResonanceRifts();
        if (anyHold)
            ExpandResonance(newestIdentity, newestPos);
        else if (ResonanceIntensity > 0.001f || ResonanceWaveProgress > 0.001f)
            CloseResonance(anyCollapsing, collapsePos);
    }

    private static void FadeUnavailableResonance(bool ultSuppressed)
    {
        if (ultSuppressed && ResonanceIntensity > 0.005f)
        {
            // Preserve active radial wave mask while fading so unreached monochrome regions never flash purple.
            ResonanceIntensity = MathHelper.Lerp(ResonanceIntensity, 0f, 0.28f);
            if (ResonanceIntensity <= 0.005f)
                ResetPurpleResonance();
        }
        else if (ResonanceIntensity > 0f || ResonanceWaveProgress > 0f || ResonanceWaveActive)
        {
            ResetPurpleResonance();
        }
    }

    private static (
        bool AnyHold,
        int NewestIdentity,
        Vector2 NewestPos,
        bool AnyCollapsing,
        Vector2 CollapsePos
    ) FindResonanceRifts()
    {
        int riftType = ModContent.ProjectileType<OctoboltCrossRift>();
        bool anyHold = false;
        bool anyCollapsing = false;
        int newestIdentity = -1;
        int smallestTimer = int.MaxValue;
        int smallestCollapseTimer = int.MaxValue;
        Vector2 newestPos = Vector2.Zero;
        Vector2 collapsePos = Vector2.Zero;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                !p.active
                || p.type != riftType
                || p.ModProjectile is not OctoboltCrossRift rift
                || !rift.IsPortalVisible
            )
                continue;

            if (!IsPositionInActiveDomain(p.Center))
                continue;

            int age = rift.CurrentTimer;
            if (age < WeepOctoboltTuning.RiftCollapseStartTick)
            {
                anyHold = true;
                if (age < smallestTimer)
                {
                    smallestTimer = age;
                    newestIdentity = p.identity;
                    newestPos = p.Center;
                }
            }
            else
            {
                anyCollapsing = true;
                if (age < smallestCollapseTimer)
                {
                    smallestCollapseTimer = age;
                    collapsePos = p.Center;
                }
            }
        }

        return (anyHold, newestIdentity, newestPos, anyCollapsing, collapsePos);
    }

    private static void ExpandResonance(int newestIdentity, Vector2 newestPos)
    {
        if (newestIdentity != lastResonanceRiftIdentity || resonanceClosing)
        {
            lastResonanceRiftIdentity = newestIdentity;
            if (ResonanceIntensity <= 0.01f || (resonanceClosing && ResonanceWaveRadius < 64f))
            {
                ResonanceOrigin = newestPos;
                resonanceMaxRadius = GetResonanceMaxRadius(newestPos);
                resonanceClosing = false;
                ResonanceWaveActive = true;
                ResonanceWaveProgress = 0f;
                ResonanceWaveRadius = 0f;
            }
            else if (resonanceClosing)
            {
                // Seamlessly convert closing ease-in radius back to expanding ease-out progress (no ring teleport)
                resonanceMaxRadius = MathF.Max(
                    MathF.Max(resonanceMaxRadius, ResonanceWaveRadius),
                    GetResonanceMaxRadius(ResonanceOrigin)
                );
                float currentNorm = MathHelper.Clamp(
                    ResonanceWaveRadius / MathF.Max(resonanceMaxRadius, 1f),
                    0f,
                    1f
                );
                ResonanceWaveProgress = 1f - MathF.Sqrt(MathF.Max(0f, 1f - currentNorm));
                resonanceClosing = false;
                ResonanceWaveActive = true;
            }
        }

        ResonanceIntensity = 1f;
        if (ResonanceWaveProgress < 1f)
        {
            float requiredMax = GetResonanceMaxRadius(ResonanceOrigin);
            if (requiredMax > resonanceMaxRadius)
                resonanceMaxRadius = requiredMax;

            ResonanceWaveProgress = Math.Min(
                1f,
                ResonanceWaveProgress + 1f / WeepOctoboltTuning.RiftResonanceExpandTicks
            );
            float inv = 1f - ResonanceWaveProgress;
            ResonanceWaveRadius = (1f - inv * inv) * resonanceMaxRadius;
            ResonanceWaveActive = ResonanceWaveProgress < 0.999f;
        }
        else
        {
            ResonanceWaveRadius = resonanceMaxRadius;
            ResonanceWaveActive = false;
        }
    }

    private static void CloseResonance(bool anyCollapsing, Vector2 collapsePos)
    {
        if (!resonanceClosing)
        {
            resonanceClosing = true;
            if (!ResonanceWaveActive)
            {
                if (anyCollapsing && collapsePos != Vector2.Zero)
                    ResonanceOrigin = collapsePos;
                resonanceMaxRadius = GetResonanceMaxRadius(ResonanceOrigin);
                ResonanceWaveRadius = resonanceMaxRadius;
                ResonanceWaveProgress = 1f;
            }
            else
            {
                resonanceMaxRadius = MathF.Max(resonanceMaxRadius, ResonanceWaveRadius);
                float currentNorm = MathHelper.Clamp(
                    ResonanceWaveRadius / MathF.Max(resonanceMaxRadius, 1f),
                    0f,
                    1f
                );
                ResonanceWaveProgress = MathF.Sqrt(currentNorm);
            }
        }

        ResonanceWaveProgress = Math.Max(
            0f,
            ResonanceWaveProgress - 1f / WeepOctoboltTuning.RiftResonanceCloseTicks
        );
        float t = ResonanceWaveProgress;
        ResonanceWaveRadius = t * t * resonanceMaxRadius;
        ResonanceWaveActive = true;

        if (ResonanceWaveProgress <= 0.001f)
            ResetPurpleResonance();
    }
}
