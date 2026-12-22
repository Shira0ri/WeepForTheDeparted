using Microsoft.Xna.Framework.Graphics;

namespace WeepForTheDeparted.Common.Visuals;

internal readonly struct DomainAuxiliaryState
{
    private readonly Texture? texture1;
    private readonly Texture? texture2;
    private readonly Texture? texture3;
    private readonly SamplerState sampler1;
    private readonly SamplerState sampler2;
    private readonly SamplerState sampler3;

    internal DomainAuxiliaryState(GraphicsDevice device)
    {
        texture1 = device.Textures[1];
        texture2 = device.Textures[2];
        texture3 = device.Textures[3];
        sampler1 = device.SamplerStates[1];
        sampler2 = device.SamplerStates[2];
        sampler3 = device.SamplerStates[3];
    }

    internal void Restore(GraphicsDevice device)
    {
        RestoreFilterSlots(device);
        device.Textures[3] = texture3;
        device.SamplerStates[3] = sampler3;
    }

    internal void RestoreFilterSlots(GraphicsDevice device)
    {
        device.Textures[1] = texture1;
        device.Textures[2] = texture2;
        device.SamplerStates[1] = sampler1;
        device.SamplerStates[2] = sampler2;
    }
}
