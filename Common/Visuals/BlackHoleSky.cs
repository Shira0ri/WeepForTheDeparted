using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public class BlackHoleSky : CustomSky
{
    private bool _isActive;
    private float _opacity;

    public const string Name = "WeepForTheDeparted:BlackHoleSky";

    public override void Update(GameTime gameTime)
    {
        _opacity = _isActive
            ? MathHelper.Clamp(_opacity + 0.06f, 0f, 1f)
            : MathHelper.Clamp(_opacity - 0.06f, 0f, 1f);
    }

    public override void Draw(SpriteBatch spriteBatch, float minDepth, float maxDepth)
    {
        // NihilityDomainRender handles the before-tiles and over-tiles passes via ChrysosWorldRenderSystem with wave masking.
        // CustomSky remains active in SkyManager for vanilla lighting calculations and cloud suppression (GetCloudAlpha).
    }

    public override void Activate(Vector2 position, params object[] args) => _isActive = true;

    public override void Deactivate(params object[] args) => _isActive = false;

    public override void Reset()
    {
        _isActive = false;
        _opacity = 0f;
    }

    public override bool IsActive() => _isActive || _opacity > 0.001f;

    public override float GetCloudAlpha() =>
        !NihilityDomainSystem.IsPartialDomain
        && DomainNet.ViewportInside(NihilityDomainSystem.DomainRevealOrigin)
            ? 1f - _opacity * MathHelper.Clamp(NihilityDomainSystem.DomainIntensity, 0f, 1f)
            : 1f;
}
