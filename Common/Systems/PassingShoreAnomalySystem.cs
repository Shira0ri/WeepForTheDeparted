using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Systems;

public sealed class PassingShoreAnomalySystem : ModSystem
{
    private const string MapMarkerKey = "Mods.WeepForTheDeparted.PassingShoreAnomaly.MapMarker";

    public override void ClearWorld() => PassingShoreAnomalyAuthority.ResetAllState();

    public override void OnWorldLoad()
    {
        PassingShoreAnomalyAuthority.ResetAllState();
        PassingShoreAnomalyAuthority.MarkLocalWorldReady();
    }

    public override void OnWorldUnload() => PassingShoreAnomalyAuthority.ResetAllState();

    public override void Unload() => PassingShoreAnomalyAuthority.ResetAllState();

    public override void SaveWorldData(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        PassingShoreAnomalyAuthority.WriteWorldTag(tag);
    }

    public override void LoadWorldData(TagCompound tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        PassingShoreAnomalyAuthority.ReadWorldTag(tag);
        PassingShoreAnomalyAuthority.ValidateLoadedAnchor();
    }

    public override void NetSend(BinaryWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        PassingShoreAnomalyAuthority.WriteSyncPayload(writer);
    }

    public override void NetReceive(BinaryReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        PassingShoreAnomalyAuthority.ReadSyncPayload(reader);
    }

    public override void PostUpdateWorld() => PassingShoreAnomalyAuthority.TickWorldAuthority();

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        PassingShorePresentation.VisualSnapshot snapshot = PassingShorePresentation.Current;
        if (!snapshot.IsVisible || snapshot.ProximityBlend <= 0.005f)
            return;

        DomainVfxQuality domainQuality = WeepClientConfig.Instance?.DomainVfxQuality
            ?? DomainVfxQuality.Full;
        bool hasShader = ShaderLoader.PassingShoreAnomalyShader is { IsDisposed: false };
        PassingShoreAnomalyRenderer.RenderQuality quality =
            PassingShoreAnomalyRenderer.ResolveRenderQuality(domainQuality, hasShader);
        float qualityScale = PassingShoreAnomalyRenderer.ResolveSunTintScale(quality);
        if (qualityScale <= 0f)
            return;

        float strength = Math.Clamp(snapshot.ProximityBlend, 0f, 1f) * qualityScale;
        tileColor = Color.Lerp(
            tileColor,
            PassingShoreAnomalyTuning.SunTileTintTarget,
            strength * PassingShoreAnomalyTuning.SunTileBlendMax
        );
        backgroundColor = Color.Lerp(
            backgroundColor,
            PassingShoreAnomalyTuning.SunBgTintTarget,
            strength * PassingShoreAnomalyTuning.SunBgBlendMax
        );
    }

    public override void PostDrawFullscreenMap(ref string mouseText)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        PassingShorePresentation.VisualSnapshot snapshot = PassingShorePresentation.Current;
        if (!snapshot.ShowMapMarker)
            return;

        float uiScale = Math.Max(Main.UIScale, 0.01f);
        Vector2 tilePos = snapshot.WorldAnchor / 16f;
        Vector2 mapScreenPos =
            new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f)
            + (tilePos - Main.mapFullscreenPos) * (Main.mapFullscreenScale / uiScale);

        if (
            mapScreenPos.X < -32f
            || mapScreenPos.X > Main.screenWidth + 32f
            || mapScreenPos.Y < -32f
            || mapScreenPos.Y > Main.screenHeight + 32f
        )
            return;

        bool hovered =
            Vector2.Distance(new Vector2(Main.mouseX, Main.mouseY), mapScreenPos)
            <= PassingShoreAnomalyTuning.MapMarkerHoverRadiusPx;
        PassingShoreAnomalyRenderer.DrawMapMarker(Main.spriteBatch, mapScreenPos, hovered);
        if (hovered)
            mouseText = Language.GetTextValue(MapMarkerKey);
    }
}
