using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

internal static partial class OctoboltVfxRenderer
{
    internal partial struct PassScope
    {
        public void DrawStarGlint(
            Vector2 worldCenter,
            float halfSize,
            float angle,
            float progress,
            float opacity,
            float seed = 0f
        )
        {
            Effect? fx = ShaderLoader.OctoboltSlashShader;
            Texture2D? noise = GetRiftNoiseTexture();
            if (
                !IsValid
                || ended
                || device is not { IsDisposed: false }
                || fx is not { IsDisposed: false }
                || noise == null
                || opacity <= 0.01f
            )
                return;

            if (fx.Techniques["StarGlintTech"] is not { } tech)
                return;

            using var techScope = new ChrysosEffectTechniqueScope(fx);
            fx.CurrentTechnique = tech;
            SetSlashCommon(fx, noise, progress, 1f, opacity, seed, angle, 0f, 0f, 1f, 1f);
            DrawCenteredQuad(device, fx, worldCenter, halfSize);
        }

        public void DrawRazorBeam(
            Vector2 worldStart,
            Vector2 worldEnd,
            float halfWidth,
            float progress,
            float flash,
            float opacity,
            float seed
        )
        {
            Effect? fx = ShaderLoader.OctoboltSlashShader;
            Texture2D? noise = GetRiftNoiseTexture();
            Vector2 span = worldEnd - worldStart;
            float lenSq = span.LengthSquared();
            if (
                !IsValid
                || ended
                || device is not { IsDisposed: false }
                || fx is not { IsDisposed: false }
                || noise == null
                || opacity <= 0.01f
                || lenSq < 16f
            )
                return;

            if (fx.Techniques["RazorBeamTech"] is not { } tech)
                return;

            Vector2 dir = span / MathF.Sqrt(lenSq);
            Vector2 perp = new Vector2(-dir.Y, dir.X) * halfWidth;

            using var techScope = new ChrysosEffectTechniqueScope(fx);
            fx.CurrentTechnique = tech;
            SetSlashCommon(fx, noise, progress, flash, opacity, seed, 0f, 0f, 0f, 1f, 1f);

            quadScratch[0] = new VertexPositionColorTexture(
                new Vector3(worldStart - perp, 0f),
                Color.White,
                new Vector2(0f, 0f)
            );
            quadScratch[1] = new VertexPositionColorTexture(
                new Vector3(worldEnd - perp, 0f),
                Color.White,
                new Vector2(1f, 0f)
            );
            quadScratch[2] = new VertexPositionColorTexture(
                new Vector3(worldStart + perp, 0f),
                Color.White,
                new Vector2(0f, 1f)
            );
            quadScratch[3] = new VertexPositionColorTexture(
                new Vector3(worldEnd + perp, 0f),
                Color.White,
                new Vector2(1f, 1f)
            );
            ApplyAndDraw(device, fx);
        }

        public void DrawCrescentArc(
            Vector2 worldCenter,
            float radius,
            float angle,
            float arcSpan,
            float thick,
            float flip,
            float progress,
            float flash,
            float opacity,
            float seed,
            float ellipseY = 1f
        )
        {
            Effect? fx = ShaderLoader.OctoboltSlashShader;
            Texture2D? noise = GetRiftNoiseTexture();
            if (
                !IsValid
                || ended
                || device is not { IsDisposed: false }
                || fx is not { IsDisposed: false }
                || noise == null
                || opacity <= 0.01f
                || radius <= 2f
            )
                return;

            if (fx.Techniques["CrescentArcTech"] is not { } tech)
                return;

            using var techScope = new ChrysosEffectTechniqueScope(fx);
            fx.CurrentTechnique = tech;
            SetSlashCommon(
                fx,
                noise,
                progress,
                flash,
                opacity,
                seed,
                angle,
                arcSpan,
                thick,
                flip,
                ellipseY
            );
            DrawCenteredQuad(device, fx, worldCenter, radius);
        }

        public void DrawCleaveSeam(
            Vector2 worldCenter,
            float angle,
            float halfLength,
            float halfWidth,
            float ageTicks,
            float snapFade,
            float seed,
            float flashBoost = 0f
        )
        {
            Texture2D? noiseTex = GetRiftNoiseTexture();
            if (
                !IsValid
                || ended
                || device is not { IsDisposed: false }
                || !WeepRenderScope.TryGetLoaded(ChrysosShaderLoader.SlashShader, out Effect? fx)
                || !WeepRenderScope.TryGetLoaded(
                    ChrysosShaderLoader.SlashBrush01,
                    out Texture2D? brushTex
                )
                || noiseTex == null
                || snapFade <= 0.01f
                || halfLength <= 2f
            )
                return;

            float holdOpacity = MathHelper.Lerp(
                1.0f,
                0.64f,
                MathHelper.Clamp(ageTicks / 24f, 0f, 1f)
            );
            float seamOpacity = holdOpacity * MathHelper.Clamp(snapFade, 0f, 1f);
            if (seamOpacity <= 0.01f)
                return;

            device.Textures[0] = brushTex;
            device.SamplerStates[0] = ChrysosRenderState.LinearWrapUClampV;
            device.Textures[1] = noiseTex;
            device.SamplerStates[1] = SamplerState.LinearWrap;

            SetCleaveSeamParams(fx, ageTicks, seamOpacity, snapFade, seed, flashBoost);

            float thinT = MathHelper.Clamp(ageTicks / 20f, 0f, 1f);
            float thinInv = 1f - thinT;
            float widthScale = MathHelper.Lerp(1.05f, 0.37f, 1f - thinInv * thinInv * thinInv);

            DrawCleaveSeamQuad(device, fx, worldCenter, angle, halfLength, halfWidth * widthScale);

            device.Textures[0] = noiseTex;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            device.Textures[1] = null;
            device.SamplerStates[1] = origS1;
        }

        private static void DrawCleaveSeamQuad(
            GraphicsDevice dev,
            Effect fx,
            Vector2 worldCenter,
            float angle,
            float halfLength,
            float scaledHalfWidth
        )
        {
            Vector2 dir = angle.ToRotationVector2();
            Vector2 perp = new(-dir.Y, dir.X);
            Vector2 start = worldCenter - dir * halfLength;
            Vector2 end = worldCenter + dir * halfLength;
            Vector2 halfPerp = perp * scaledHalfWidth;

            seamQuadScratch[0] = new ChrysosVertex2D(
                start - halfPerp,
                Color.White,
                new Vector3(0f, 0f, 1f)
            );
            seamQuadScratch[1] = new ChrysosVertex2D(
                end - halfPerp,
                Color.White,
                new Vector3(1f, 0f, 1f)
            );
            seamQuadScratch[2] = new ChrysosVertex2D(
                start + halfPerp,
                Color.White,
                new Vector3(0f, 1f, 1f)
            );
            seamQuadScratch[3] = new ChrysosVertex2D(
                end + halfPerp,
                Color.White,
                new Vector3(1f, 1f, 1f)
            );

            foreach (EffectPass pass in fx.CurrentTechnique.Passes)
            {
                pass.Apply();
                dev.DrawUserPrimitives(PrimitiveType.TriangleStrip, seamQuadScratch, 0, 2);
            }
        }

        private void SetCleaveSeamParams(
            Effect fx,
            float ageTicks,
            float opacity,
            float snapFade,
            float seed,
            float flashBoost
        )
        {
            float sweepT = MathHelper.Clamp(ageTicks / 3f, 0f, 1f);
            float inv = 1f - sweepT;
            float sweep = 1f - inv * inv * inv;
            float flash = MathHelper.Clamp((1f - ageTicks / 5f) * (1f + flashBoost), 0f, 1.5f);
            float holdErode = MathHelper.Clamp((ageTicks / 24f - 0.55f) * 0.45f, 0f, 0.25f);
            float erode = MathHelper.Lerp(0.82f, holdErode, MathHelper.Clamp(snapFade, 0f, 1f));

            fx.Parameters["uWorldViewProjection"]?.SetValue(ViewProjection);
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uFarSel"]?.SetValue(0f);
            fx.Parameters["uFarDim"]?.SetValue(0f);
            fx.Parameters["uFarDirLocal"]?.SetValue(new Vector2(0f, -1f));
            fx.Parameters["uFlip"]?.SetValue(1f);
            fx.Parameters["uGlint"]?.SetValue(0f);
            fx.Parameters["uMode"]?.SetValue(1f);
            fx.Parameters["uSweep"]?.SetValue(sweep);
            fx.Parameters["uErode"]?.SetValue(erode);
            fx.Parameters["uTailErode"]?.SetValue(0f);
            fx.Parameters["uFlash"]?.SetValue(flash);
            fx.Parameters["uFlowPhase"]?.SetValue(0f);
            fx.Parameters["uColorShift"]?.SetValue(0.12f);
            fx.Parameters["uOpacity"]?.SetValue(opacity);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uThick"]?.SetValue(0.56f);
            fx.Parameters["uFrontGlow"]?.SetValue(1.1f);
            fx.Parameters["uRazorTailWiden"]?.SetValue(0.35f);

            Vector3 hot = DomainRed ? NaughtDomainAttackTuning.Hot : WeepOctoboltTuning.ColHotVec;
            Vector3 bright = DomainRed
                ? NaughtDomainAttackTuning.Bright
                : WeepOctoboltTuning.ColBrightVec;
            Vector3 deep = DomainRed
                ? NaughtDomainAttackTuning.Deep
                : WeepOctoboltTuning.ColDeepVec;
            Vector3 dark = DomainRed
                ? NaughtDomainAttackTuning.Dark
                : WeepOctoboltTuning.ColAbyssVec;
            Vector3 burn = DomainRed
                ? new Vector3(1.15f, 0.24f, 0.36f)
                : WeepOctoboltTuning.ColBrightVec;

            fx.Parameters["uColHot"]?.SetValue(hot);
            fx.Parameters["uColBright"]?.SetValue(bright);
            fx.Parameters["uColDeep"]?.SetValue(deep);
            fx.Parameters["uColDark"]?.SetValue(dark);
            fx.Parameters["uColBurn"]?.SetValue(burn);
            fx.Parameters["uColGlint"]?.SetValue(hot);
        }

        private void SetSlashCommon(
            Effect fx,
            Texture2D noise,
            float progress,
            float flash,
            float opacity,
            float seed,
            float angle,
            float arcSpan,
            float thick,
            float flip,
            float ellipseY
        )
        {
            if (device == null)
                return;
            device.Textures[0] = noise;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            fx.Parameters["transformMatrix"]?.SetValue(ViewProjection);
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uProgress"]?.SetValue(MathHelper.Clamp(progress, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uOpacity"]?.SetValue(opacity);
            fx.Parameters["uFlash"]?.SetValue(flash);
            fx.Parameters["uAngle"]?.SetValue(angle);
            fx.Parameters["uArcSpan"]?.SetValue(arcSpan);
            fx.Parameters["uThick"]?.SetValue(thick);
            fx.Parameters["uFlip"]?.SetValue(flip);
            fx.Parameters["uEllipseY"]?.SetValue(ellipseY);
            fx.Parameters["uColHot"]
                ?.SetValue(DomainRed ? NaughtDomainAttackTuning.Hot : WeepOctoboltTuning.ColHotVec);
            fx.Parameters["uColBright"]
                ?.SetValue(
                    DomainRed ? NaughtDomainAttackTuning.Bright : WeepOctoboltTuning.ColBrightVec
                );
            fx.Parameters["uColDeep"]
                ?.SetValue(
                    DomainRed ? NaughtDomainAttackTuning.Deep : WeepOctoboltTuning.ColDeepVec
                );
            fx.Parameters["uNoiseTex"]?.SetValue(noise);
        }

        private static void DrawCenteredQuad(
            GraphicsDevice dev,
            Effect fx,
            Vector2 center,
            float halfSize
        )
        {
            quadScratch[0] = new VertexPositionColorTexture(
                new Vector3(center.X - halfSize, center.Y - halfSize, 0f),
                Color.White,
                new Vector2(0f, 0f)
            );
            quadScratch[1] = new VertexPositionColorTexture(
                new Vector3(center.X + halfSize, center.Y - halfSize, 0f),
                Color.White,
                new Vector2(1f, 0f)
            );
            quadScratch[2] = new VertexPositionColorTexture(
                new Vector3(center.X - halfSize, center.Y + halfSize, 0f),
                Color.White,
                new Vector2(0f, 1f)
            );
            quadScratch[3] = new VertexPositionColorTexture(
                new Vector3(center.X + halfSize, center.Y + halfSize, 0f),
                Color.White,
                new Vector2(1f, 1f)
            );
            ApplyAndDraw(dev, fx);
        }
    }
}
