using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static partial class WeepRenderScope
{
    private static Vector2 _captureScale = Vector2.One;

    internal static bool IsReflectionCapture { get; private set; }

    internal static Matrix WorldTransform =>
        Main.GameViewMatrix.TransformationMatrix
        * Matrix.CreateScale(_captureScale.X, _captureScale.Y, 1f);

    internal static bool AllowsOwner(int owner) => !IsReflectionCapture || owner == Main.myPlayer;

    private static void SetCaptureState(bool capturing, Vector2 scale)
    {
        IsReflectionCapture = capturing;
        _captureScale = scale;
    }

    internal readonly struct ReflectionCaptureScope : IDisposable
    {
        private readonly bool _previousCapture;
        private readonly Vector2 _previousScale;

        internal ReflectionCaptureScope(Vector2 scale)
        {
            _previousCapture = IsReflectionCapture;
            _previousScale = _captureScale;
            SetCaptureState(true, scale);
        }

        public void Dispose()
        {
            SetCaptureState(_previousCapture, _previousScale);
        }
    }
}
