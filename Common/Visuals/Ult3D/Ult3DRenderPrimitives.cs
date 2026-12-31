using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

internal static class Ult3DRenderPrimitives
{
    internal static bool ApplyUltQuadPass(
        Effect ultQuad,
        string techniqueName,
        Matrix transformMatrix,
        Texture2D texture,
        Color silhouetteColor,
        float silhouetteStrength
    )
    {
        if (ultQuad.IsDisposed)
            return false;
        using var techniqueScope = new ChrysosEffectTechniqueScope(ultQuad);
        EffectTechnique? tech = ultQuad.Techniques[techniqueName];
        if (tech != null)
            ultQuad.CurrentTechnique = tech;

        EffectTechnique? activeTech = ultQuad.CurrentTechnique;
        Texture2D? quadTex = texture ?? TextureAssets.MagicPixel?.Value;
        if (activeTech is not { Passes.Count: > 0 } || quadTex is not { IsDisposed: false })
            return false;

        ultQuad.Parameters["transformMatrix"]?.SetValue(transformMatrix);
        ultQuad.Parameters["uQuadTex"]?.SetValue(quadTex);
        ultQuad
            .Parameters["uSilhouetteColor"]
            ?.SetValue(
                new Vector4(
                    silhouetteColor.R / 255f,
                    silhouetteColor.G / 255f,
                    silhouetteColor.B / 255f,
                    silhouetteColor.A / 255f
                )
            );
        ultQuad.Parameters["uSilhouetteStrength"]?.SetValue(silhouetteStrength);
        activeTech.Passes[0].Apply();
        return true;
    }

    internal static void ConfigureSlashShaderPass(
        GraphicsDevice gd,
        Effect fx,
        Matrix transformMatrix,
        Texture2D? brushTex,
        Texture2D? noiseTex,
        float? frontGlow
    )
    {
        gd.BlendState = BlendState.AlphaBlend;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;
        gd.Textures[0] = brushTex;
        gd.SamplerStates[0] = ChrysosRenderState.LinearWrapUClampV;
        gd.Textures[1] = noiseTex;
        gd.SamplerStates[1] = SamplerState.LinearWrap;

        fx.Parameters["uWorldViewProjection"]?.SetValue(transformMatrix);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uFarSel"]?.SetValue(0f);
        fx.Parameters["uFarDim"]?.SetValue(0f);
        fx.Parameters["uFarDirLocal"]?.SetValue(new Vector2(0f, -1f));
        if (frontGlow.HasValue)
            fx.Parameters["uFrontGlow"]?.SetValue(frontGlow.Value);
        fx.Parameters["uFlip"]?.SetValue(1f);
        fx.Parameters["uGlint"]?.SetValue(0f);
        fx.Parameters["uColBurn"]?.SetValue(new Vector3(1.15f, 0.24f, 0.36f));
    }
}
