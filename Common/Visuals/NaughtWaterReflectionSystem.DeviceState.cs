using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class NaughtWaterReflectionSystem
{
    private readonly struct ReflectionDeviceState
    {
        private readonly Viewport _viewport;
        private readonly Rectangle _scissor;
        private readonly BlendState _blend;
        private readonly DepthStencilState _depth;
        private readonly RasterizerState _raster;
        private readonly Texture _texture0;
        private readonly Texture _texture1;
        private readonly Texture _texture2;
        private readonly Texture _texture3;
        private readonly SamplerState _sampler0;
        private readonly SamplerState _sampler1;
        private readonly SamplerState _sampler2;
        private readonly SamplerState _sampler3;
        private readonly VertexBufferBinding[] _vertices;
        private readonly IndexBuffer _indices;

        internal ReflectionDeviceState(GraphicsDevice device)
        {
            _viewport = device.Viewport;
            _scissor = device.ScissorRectangle;
            _blend = device.BlendState;
            _depth = device.DepthStencilState;
            _raster = device.RasterizerState;
            _texture0 = device.Textures[0];
            _texture1 = device.Textures[1];
            _texture2 = device.Textures[2];
            _texture3 = device.Textures[3];
            _sampler0 = device.SamplerStates[0];
            _sampler1 = device.SamplerStates[1];
            _sampler2 = device.SamplerStates[2];
            _sampler3 = device.SamplerStates[3];
            _vertices = device.GetVertexBuffers();
            _indices = device.Indices;
        }

        internal void Restore(GraphicsDevice device)
        {
            device.Viewport = _viewport;
            device.ScissorRectangle = _scissor;
            device.BlendState = _blend;
            device.DepthStencilState = _depth;
            device.RasterizerState = _raster;
            device.Textures[0] = _texture0;
            device.Textures[1] = _texture1;
            device.Textures[2] = _texture2;
            device.Textures[3] = _texture3;
            device.SamplerStates[0] = _sampler0;
            device.SamplerStates[1] = _sampler1;
            device.SamplerStates[2] = _sampler2;
            device.SamplerStates[3] = _sampler3;
            device.SetVertexBuffers(_vertices);
            device.Indices = _indices;
        }
    }
}
