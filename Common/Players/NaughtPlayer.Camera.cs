using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    public bool UltCameraLocked => Camera.Locked;
    public Vector2 UltLockedScreenPos => Camera.LockedScreenPos;
    public Vector2 UltBaseAnchorScreenPos => Camera.BaseAnchorScreenPos;
    public Vector2 UltCameraVelocity => Camera.Velocity;
    public Vector2 UltCameraRecoil => Camera.Recoil;
    public float UltCameraZoom => Camera.Zoom;
    public float UltCameraAppliedZoom => Camera.AppliedZoom;
    public float UltCameraVignetteIntensity => Camera.VignetteIntensity;
    public int OctoboltVignetteTimer => Camera.OctoboltVignetteTimer;
    public float OctoboltVignetteAlpha => Camera.OctoboltVignetteAlpha;

    public bool IsUltVisualActive { get; set; }
    public int ActiveUltProjIndex { get; set; } = -1;
    private ulong lastUltScanTick = ulong.MaxValue;

    private bool IsLocalClientPlayer => !Main.dedServ && Player.whoAmI == Main.myPlayer;

    internal void RecordUltCameraAppliedZoom(float zoom) => Camera.RecordAppliedZoom(zoom);

    internal SlashedDreamUltimate? FindActiveUltimate()
    {
        if (ActiveUltProjIndex >= 0 && ActiveUltProjIndex < Main.maxProjectiles)
        {
            Projectile cached = Main.projectile[ActiveUltProjIndex];
            if (
                cached.active
                && cached.ModProjectile is SlashedDreamUltimate cachedUlt
                && cachedUlt.Owner == Player
            )
                return cachedUlt;
        }

        if (!IsUltVisualActive && !IsInUltimate)
            return null;

        if (lastUltScanTick == Main.GameUpdateCount)
            return null;
        lastUltScanTick = Main.GameUpdateCount;

        int ultType = WeepProjectileKinds.SlashedDreamUltimateType;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                p.active
                && p.type == ultType
                && p.ModProjectile is SlashedDreamUltimate scannedUlt
                && scannedUlt.Owner == Player
            )
            {
                ActiveUltProjIndex = i;
                return scannedUlt;
            }
        }

        return null;
    }

    internal bool TryGetActiveUltimatePrimaryTarget(out NPC? primary)
    {
        SlashedDreamUltimate? ult = FindActiveUltimate();
        primary = ult?.FindPrimaryTarget();
        return ult != null;
    }

    public static Vector2 ClampScreenPosition(Vector2 pos) =>
        UltCameraController.ClampScreenPosition(pos);

    public void BeginUltCamera(Vector2 initialScreenPos, Vector2 baseAnchorScreenPos)
    {
        bool isLocal = IsLocalClientPlayer;
        if (isLocal)
            NaughtClientSync.ResetUltRenderSessionHealth();
        Camera.Begin(initialScreenPos, baseAnchorScreenPos, isLocal);
    }

    public void SetUltCameraTarget(
        Vector2 desiredScreenPos,
        float posStiffness,
        float desiredZoom,
        float zoomStiffness,
        float desiredVignette
    ) =>
        Camera.SetTarget(
            desiredScreenPos,
            posStiffness,
            desiredZoom,
            zoomStiffness,
            desiredVignette
        );

    public void SetUltCameraExact(Vector2 screenPos, float zoom, float vignette) =>
        Camera.SetExact(screenPos, zoom, vignette);

    public void HoldUltCameraAt(Vector2 screenPos, float zoom = 1f, float? vignette = null) =>
        Camera.HoldAt(screenPos, zoom, vignette);

    public void HoldUltCamera() => Camera.Hold();

    public void UpdateUltBaseAnchor(Vector2 baseAnchorScreenPos) =>
        Camera.UpdateBaseAnchor(baseAnchorScreenPos);

    public void PunchUltCameraZoom(float zoomVelocityKick, float immediateDelta = 0f) =>
        Camera.PunchZoom(zoomVelocityKick, immediateDelta);

    public void LockUltCamera(Vector2 screenPos) => BeginUltCamera(screenPos, screenPos);

    public void AddUltCameraRecoil(Vector2 impulse) => Camera.AddRecoil(impulse);

    public void ReleaseUltCamera(bool immediate = false) =>
        Camera.Release(immediate, IsLocalClientPlayer);

    public void AddOctoboltCameraPunch(Vector2 worldOrigin, float baseStrength) =>
        Camera.AddOctoboltPunch(Player.Center, worldOrigin, baseStrength, IsLocalClientPlayer);

    public void TriggerOctoboltImpactVignette() =>
        Camera.TriggerOctoboltImpactVignette(IsLocalClientPlayer);

    public void ResetUltVisualAndCameraState(bool immediateCamera = true)
    {
        IsUltVisualActive = false;
        ActiveUltProjIndex = -1;
        lastUltScanTick = ulong.MaxValue;
        Camera.Reset(immediateCamera, IsLocalClientPlayer);
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ || Main.gameMenu || Player.whoAmI != Main.myPlayer)
            return;

        Camera.ApplyToScreenPosition(ref Main.screenPosition);
    }
}
