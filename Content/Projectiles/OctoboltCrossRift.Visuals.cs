using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class OctoboltCrossRift : IRiftRenderable, IVolumetricMistEmitter
{
    bool IRiftRenderable.IsRenderActive => Projectile.active;
    int IRiftRenderable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);
    Vector2 IRiftRenderable.RiftWorldCenter => Projectile.Center;
    float IRiftRenderable.RiftVisualHalfSize => VisualHalfSize;
    bool IRiftRenderable.IsPortalVisible => IsPortalVisible;
    float IRiftRenderable.PortalBackgroundFactor => PortalBackgroundFactor;
    bool IRiftRenderable.IsAnyVisualVisible => IsAnyVisualVisible;

    void IRiftRenderable.DrawPortalBackground()
    {
        if (OctoboltVfxRenderer.HasActiveScope)
            DrawPortalBackground(ref OctoboltVfxRenderer.ActiveScopeRef);
    }

    void IRiftRenderable.DrawForegroundOverlay()
    {
        if (OctoboltVfxRenderer.HasActiveScope)
            DrawForegroundOverlay(ref OctoboltVfxRenderer.ActiveScopeRef);
    }

    bool IVolumetricMistEmitter.TryGetVolumetricMistRegion(
        out Vector2 worldCenter,
        out float worldRadius
    )
    {
        if (!IsAnyVisualVisible)
        {
            worldCenter = default;
            worldRadius = 0f;
            return false;
        }
        worldCenter = Projectile.Center;
        worldRadius = VisualHalfSize;
        return true;
    }

    // All rendering is coordinated split-depth by OctoboltPortalRenderSystem (NPCsOverTiles + BeforePlayers)
    // so boss-scale 520-820 px visuals never suffer vanilla tiny-hitbox offscreen culling pop-out.
    public override bool PreDraw(ref Color lightColor) => false;

    private bool TryComputeRiftPhase(out Vector4 phase, out float riftOpacity, out int riftAge)
    {
        int start = WeepOctoboltTuning.RiftPortalStartTick;
        if (!initialized || timer < start || timer >= WeepOctoboltTuning.RiftLifetime)
        {
            phase = Vector4.Zero;
            riftOpacity = 0f;
            riftAge = 0;
            return false;
        }

        riftAge = timer - start;

        // 12-tick rip-open (T5..T18) with snappy overshoot + gentle cosmic breathing during 76t hold
        float ripNorm = MathHelper.Clamp(
            (timer - start) / (float)Math.Max(1, WeepOctoboltTuning.RiftRipOpenEndTick - start),
            0f,
            1f
        );
        float openEase = 1f - MathF.Pow(1f - ripNorm, 3f);
        float overshoot = MathF.Sin(ripNorm * MathHelper.Pi) * 0.045f;
        float breathe =
            ripNorm >= 1f ? MathF.Sin(riftAge * 0.085f + seed * MathHelper.TwoPi) * 0.016f : 0f;
        float openEnv = MathHelper.Clamp(openEase + overshoot + breathe, 0.05f, 1.06f);

        // 26-tick collapse (T94..T120)
        float collapseT = MathHelper.Clamp(
            (timer - WeepOctoboltTuning.RiftCollapseStartTick)
                / (float)
                    Math.Max(
                        1,
                        WeepOctoboltTuning.RiftLifetime - WeepOctoboltTuning.RiftCollapseStartTick
                    ),
            0f,
            1f
        );

        // 20-tick expanding violet shockwave ring on rip-open (T6..T26)
        float shockProg = MathHelper.Clamp(
            (timer - WeepOctoboltTuning.RiftShockwaveStartTick)
                / (float)Math.Max(1, WeepOctoboltTuning.RiftShockwaveDuration),
            0f,
            1f
        );

        phase = new Vector4(openEnv, collapseT, shockProg, domainBlend);
        // Lock portal at 100% solid opacity through open, hold & pinch-close; only fade at the final snap-shut
        riftOpacity = 1f - ChrysosEasing.SmoothStep((collapseT - 0.90f) / 0.10f);
        return riftOpacity > 0.005f;
    }

    internal void DrawPortalBackground(ref OctoboltVfxRenderer.PassScope scope)
    {
        if (domainRed || !domainVisualReady)
            return;
        float portalFactor = PortalBackgroundFactor;
        if (
            portalFactor <= 0.01f
            || !TryComputeRiftPhase(out Vector4 phase, out float riftOpacity, out _)
        )
            return;

        float visualHalf = VisualHalfSize;
        Vector2 parallax = OctoboltVfxRenderer.ComputeRiftParallax(Projectile.Center, visualHalf);
        scope.DrawMiniDomainPortal(
            Projectile.Center,
            visualHalf,
            tiltAngle,
            phase,
            parallax,
            riftOpacity * portalFactor,
            seed
        );

        int triCount = BuildShardBatch(visualHalf, out var shardVerts, Span<Vector2>.Empty, out _);
        if (triCount > 0)
            scope.DrawPortalShards(
                shardVerts,
                triCount,
                tiltAngle,
                phase,
                parallax,
                riftOpacity,
                seed,
                shardPass: 0f
            );
    }

    internal void DrawForegroundOverlay(ref OctoboltVfxRenderer.PassScope scope)
    {
        if (!IsAnyVisualVisible)
            return;

        if (domainRed)
        {
            DrawDomainFinale(ref scope);
            return;
        }
        scope.DomainRed = false;
        float visualHalf = VisualHalfSize;

        DrawImpactFrame(ref scope, visualHalf);

        // 2. Ticks 5-120: Shattered X-rim, shockwave, shard rims/crystals & perimeter lightning
        if (TryComputeRiftPhase(out Vector4 phase, out float riftOpacity, out int riftAge))
        {
            scope.DrawCrossRiftOverlay(
                Projectile.Center,
                visualHalf,
                tiltAngle,
                phase,
                riftOpacity,
                seed
            );

            Span<Vector2> liveShardCenters = stackalloc Vector2[MaxShardCount];
            int triCount = BuildShardBatch(
                visualHalf,
                out var shardVerts,
                liveShardCenters,
                out int liveShardCount
            );
            if (triCount > 0)
                scope.DrawPortalShards(
                    shardVerts,
                    triCount,
                    tiltAngle,
                    phase,
                    Vector2.Zero,
                    riftOpacity,
                    seed,
                    shardPass: 1f
                );

            DrawPerimeterAnimeLightning(
                ref scope,
                visualHalf,
                phase,
                riftOpacity,
                riftAge,
                liveShardCenters.Slice(0, liveShardCount)
            );
        }

        DrawCollapseGlint(ref scope, visualHalf);
    }

    private void DrawCollapseGlint(ref OctoboltVfxRenderer.PassScope scope, float visualHalf)
    {
        // 3. Ticks 110-120: Bright 4-point collapse star glint right as shards snap into the singularity
        if (timer >= WeepOctoboltTuning.RiftCollapseGlintStartTick)
        {
            float glintDur = Math.Max(
                1,
                WeepOctoboltTuning.RiftLifetime - WeepOctoboltTuning.RiftCollapseGlintStartTick
            );
            float glintProg = MathHelper.Clamp(
                (timer - WeepOctoboltTuning.RiftCollapseGlintStartTick) / glintDur,
                0f,
                1f
            );
            scope.DrawStarGlint(
                Projectile.Center,
                visualHalf * 0.56f,
                tiltAngle + 0.14f,
                glintProg,
                1f,
                seed + 0.41f
            );
            scope.DrawStarGlint(
                Projectile.Center,
                visualHalf * 0.30f,
                tiltAngle + MathHelper.PiOver4 + 0.14f,
                glintProg,
                0.85f,
                seed + 0.83f
            );
        }
    }

    private void DrawImpactFrame(ref OctoboltVfxRenderer.PassScope scope, float visualHalf)
    {
        // 1. Ticks 1-6: Bold B&W/violet X-cut impact frame + manga radial speed-lines
        if (timer <= WeepOctoboltTuning.RiftImpactTicks)
        {
            float impactProg = MathHelper.Clamp(
                (timer - 1) / (float)Math.Max(1, WeepOctoboltTuning.RiftImpactTicks - 1),
                0f,
                1f
            );
            scope.DrawImpactShatter(
                Projectile.Center,
                visualHalf * 1.08f,
                tiltAngle,
                impactProg,
                1f,
                seed
            );
        }
    }
}
