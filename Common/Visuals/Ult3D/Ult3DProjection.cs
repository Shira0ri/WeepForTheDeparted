using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

/// <summary>
/// 2.5D perspective projection and Acheron motion-curve helpers for SlashedDreamUltimate.
/// </summary>
internal static class Ult3DProjection
{
    public const float FocalLength = 420f;
    public const float MinZ = -420f;
    public const float MaxZ = 180f;
    public const float ZHorizontalSkew = 0.86f;
    public const float ZVerticalHorizonBias = 0.14f;

    public static float GetPerspectiveScale(float z)
    {
        float safeZ = float.IsFinite(z) ? z : 0f;
        float clampedZ = MathHelper.Clamp(safeZ, MinZ, MaxZ);
        return FocalLength / (FocalLength - clampedZ);
    }

    public static Vector2 Project(
        UltCoord3D coord,
        Vector2 ultOrigin,
        int facingDir,
        out float perspScale
    )
    {
        float safeZ = float.IsFinite(coord.Z) ? coord.Z : 0f;
        float safeF = float.IsFinite(coord.F) ? coord.F : 0f;
        float safeU = float.IsFinite(coord.U) ? coord.U : 0f;
        float safeOriginX = float.IsFinite(ultOrigin.X) ? ultOrigin.X : 0f;
        float safeOriginY = float.IsFinite(ultOrigin.Y) ? ultOrigin.Y : 0f;
        float clampedZ = MathHelper.Clamp(safeZ, MinZ, MaxZ);
        perspScale = FocalLength / (FocalLength - clampedZ);

        float dir = facingDir >= 0 ? 1f : -1f;
        float offsetX = safeF * dir * perspScale + clampedZ * ZHorizontalSkew;
        float offsetY = -safeU * perspScale + clampedZ * ZVerticalHorizonBias;

        return new Vector2(safeOriginX + offsetX, safeOriginY + offsetY);
    }

    /// <summary>
    /// Computes a uniform world-space offset so the choreographed 3D staging stays framed
    /// inside the locked viewport even if the Ultimate begins near a world boundary.
    /// </summary>
    public static Vector2 ComputeSafeFrameOrigin(Vector2 ultOrigin, Vector2 lockedScreenPos)
    {
        Vector2 zoom = Main.GameViewMatrix?.Zoom ?? Vector2.One;
        return ComputeSafeFrameOrigin(
            ultOrigin,
            lockedScreenPos,
            new Vector2(Main.screenWidth, Main.screenHeight),
            zoom
        );
    }

    internal static Vector2 ComputeSafeFrameOrigin(
        Vector2 ultOrigin,
        Vector2 lockedScreenPos,
        Vector2 screenSize,
        Vector2 zoom
    )
    {
        float safeOriginX = float.IsFinite(ultOrigin.X) ? ultOrigin.X : lockedScreenPos.X;
        float safeOriginY = float.IsFinite(ultOrigin.Y) ? ultOrigin.Y : lockedScreenPos.Y;
        float zx = zoom.X > 0.01f && float.IsFinite(zoom.X) ? zoom.X : 1f;
        float zy = zoom.Y > 0.01f && float.IsFinite(zoom.Y) ? zoom.Y : 1f;
        float halfW = screenSize.X * 0.5f;
        float halfH = screenSize.Y * 0.5f;
        float centerX = lockedScreenPos.X + halfW;
        float centerY = lockedScreenPos.Y + halfH;
        float visHalfW = halfW / zx;
        float visHalfH = halfH / zy;

        float minX = centerX - visHalfW + 340f;
        float maxX = centerX + visHalfW - 260f;
        float minY = centerY - visHalfH + 210f;
        float maxY = centerY + visHalfH - 210f;

        float x = minX <= maxX ? MathHelper.Clamp(safeOriginX, minX, maxX) : safeOriginX;
        float y = minY <= maxY ? MathHelper.Clamp(safeOriginY, minY, maxY) : safeOriginY;
        return new Vector2(x, y);
    }

    public static float EaseOutCubic(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    public static float EaseInCubic(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        return t * t * t;
    }

    public static float EaseOutQuint(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        float inv = 1f - t;
        return 1f - inv * inv * inv * inv * inv;
    }

    public static float EaseInOutQuart(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        return t < 0.5f ? 8f * t * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 4f) * 0.5f;
    }

    public static void ComputeAnisotropicScale(
        float perspScale,
        float widthScale,
        float squashY,
        Vector2 stretchDir2D,
        float stretchAmount,
        out float scaleX,
        out float scaleY
    )
    {
        float clampedStretch = Math.Clamp(stretchAmount, 0f, 0.55f);
        float stretchBoost = 1f + clampedStretch * 0.45f;
        float perpCompress = 1f / (1f + clampedStretch * 0.16f);
        bool mostlyHoriz = Math.Abs(stretchDir2D.X) >= Math.Abs(stretchDir2D.Y);
        scaleX = perspScale * widthScale * (mostlyHoriz ? stretchBoost : perpCompress);
        scaleY = perspScale * squashY * (mostlyHoriz ? perpCompress : stretchBoost);
    }

    /// <summary>
    /// Transforms Terraria player DrawData items in-place in screen space for 2.5D staging:
    /// translates from <paramref name="sourceCenterScreen"/> to <paramref name="targetCenterScreen"/>,
    /// applies foot-anchored lean shear, non-uniform perspective scaling, body tilt, and optional tint/fade.
    /// Shared by NaughtPlayer (live Ult player) and NihilityAfterimageRenderer (3D Ult afterimages).
    /// </summary>
    public static void TransformPlayerDrawData(
        ref Terraria.DataStructures.PlayerDrawSet drawInfo,
        Vector2 sourceCenterScreen,
        Vector2 targetCenterScreen,
        float scaleX,
        float scaleY,
        float leanShear,
        float bodyTilt,
        Color colorTint,
        float tintStrength,
        float alpha,
        float minOpaqueFloor = 0f
    )
    {
        bool hasTilt = Math.Abs(bodyTilt) > 0.0001f;
        var tintVec = colorTint.ToVector3();

        for (int i = 0; i < drawInfo.DrawDataCache.Count; i++)
        {
            Terraria.DataStructures.DrawData data = drawInfo.DrawDataCache[i];

            TransformDrawDataGeometry(
                ref data,
                sourceCenterScreen,
                targetCenterScreen,
                scaleX,
                scaleY,
                leanShear,
                bodyTilt,
                hasTilt
            );
            TransformDrawDataColor(
                ref data,
                colorTint,
                tintVec,
                tintStrength,
                alpha,
                minOpaqueFloor
            );

            drawInfo.DrawDataCache[i] = data;
        }
    }

    private static void TransformDrawDataGeometry(
        ref Terraria.DataStructures.DrawData data,
        Vector2 sourceCenterScreen,
        Vector2 targetCenterScreen,
        float scaleX,
        float scaleY,
        float leanShear,
        float bodyTilt,
        bool hasTilt
    )
    {
        const float footPivotOffsetY = 21f;
        if (data.useDestinationRectangle)
        {
            Rectangle rect = data.destinationRectangle;
            Vector2 rel = rect.Center.ToVector2() - sourceCenterScreen;
            rel.X += leanShear * (footPivotOffsetY - rel.Y);
            rel.X *= scaleX;
            rel.Y *= scaleY;
            if (hasTilt)
                rel = rel.RotatedBy(bodyTilt);

            int w = Math.Max(1, (int)MathF.Round(rect.Width * scaleX));
            int h = Math.Max(1, (int)MathF.Round(rect.Height * scaleY));
            Vector2 center = targetCenterScreen + rel;
            data.destinationRectangle = new Rectangle(
                (int)MathF.Round(center.X - w * 0.5f),
                (int)MathF.Round(center.Y - h * 0.5f),
                w,
                h
            );
            data.rotation += bodyTilt;
        }
        else
        {
            Vector2 rel = data.position - sourceCenterScreen;
            rel.X += leanShear * (footPivotOffsetY - rel.Y);
            rel.X *= scaleX;
            rel.Y *= scaleY;
            if (hasTilt)
                rel = rel.RotatedBy(bodyTilt);

            data.position = targetCenterScreen + rel;
            data.scale = new Vector2(data.scale.X * scaleX, data.scale.Y * scaleY);
            data.rotation += bodyTilt;
        }
    }

    private static void TransformDrawDataColor(
        ref Terraria.DataStructures.DrawData data,
        Color colorTint,
        Vector3 tintVec,
        float tintStrength,
        float alpha,
        float minOpaqueFloor
    )
    {
        Color src = data.color;
        if (src.A > 0 && minOpaqueFloor > 0f)
        {
            float aNorm = src.A / 255f;
            float floorVal = 255f * aNorm * minOpaqueFloor;
            src = new Color(
                (byte)Math.Clamp(Math.Max(src.R, floorVal), 0, 255),
                (byte)Math.Clamp(Math.Max(src.G, floorVal), 0, 255),
                (byte)Math.Clamp(Math.Max(src.B, floorVal), 0, 255),
                src.A
            );
        }

        if (tintStrength > 0.001f)
        {
            if (src.A == 0)
            {
                var addTint = new Color(
                    (byte)Math.Clamp(src.R * tintVec.X, 0, 255),
                    (byte)Math.Clamp(src.G * tintVec.Y, 0, 255),
                    (byte)Math.Clamp(src.B * tintVec.Z, 0, 255),
                    (byte)0
                );
                data.color = addTint * alpha;
            }
            else
            {
                Color sil = colorTint * (src.A / 255f);
                var mixed = Color.Lerp(src, sil, MathHelper.Clamp(tintStrength, 0f, 1f));
                mixed.A = src.A;
                data.color = mixed * alpha;
            }
        }
        else
        {
            data.color =
                new Color(
                    (byte)Math.Clamp(src.R * tintVec.X, 0, 255),
                    (byte)Math.Clamp(src.G * tintVec.Y, 0, 255),
                    (byte)Math.Clamp(src.B * tintVec.Z, 0, 255),
                    src.A
                ) * alpha;
        }
    }
}
