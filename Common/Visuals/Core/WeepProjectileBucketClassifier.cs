using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

internal static class WeepProjectileBucketClassifier
{
    internal enum WeepProjectileBucket
    {
        None,
        Rift,
        CycleSlash,
        Swing,
        Mirror,
        Ultimate,
    }

    internal readonly record struct WeepProjectileSnapshot(
        WeepProjectileBucket Kind,
        bool Active,
        bool HasOwner,
        bool OwnerActive,
        bool OwnerDead,
        bool OwnerGhost,
        bool CanPresent
    );

    internal static WeepProjectileBucket Classify(
        WeepProjectileSnapshot snapshot,
        bool inMenu = false
    )
    {
        if (inMenu || !snapshot.Active)
            return WeepProjectileBucket.None;

        return snapshot.Kind switch
        {
            WeepProjectileBucket.Rift or WeepProjectileBucket.CycleSlash => snapshot.Kind,
            WeepProjectileBucket.Swing
                when snapshot.HasOwner && snapshot.OwnerActive && snapshot.CanPresent =>
                snapshot.Kind,
            WeepProjectileBucket.Mirror when !snapshot.HasOwner || snapshot.CanPresent =>
                snapshot.Kind,
            WeepProjectileBucket.Ultimate
                when snapshot.HasOwner
                    && snapshot.OwnerActive
                    && !snapshot.OwnerDead
                    && !snapshot.OwnerGhost
                    && snapshot.CanPresent => snapshot.Kind,
            _ => WeepProjectileBucket.None,
        };
    }

    internal static void RefreshActiveBuckets()
    {
        WeepVisualFrameBuckets.Clear();
        OctoboltPortalRenderSystem.ClearFrameBuckets();
        if (Main.gameMenu)
            return;

        for (int i = 0; i < Main.maxProjectiles; i++)
            AddProjectile(Main.projectile[i]);
    }

    private static void AddProjectile(Projectile projectile)
    {
        if (!projectile.active)
            return;

        ModProjectile? modProj = projectile.ModProjectile;
        if (modProj is null)
            return;

        WeepProjectileBucket kind = modProj switch
        {
            IRiftRenderable => WeepProjectileBucket.Rift,
            ICycleSlashRenderable => WeepProjectileBucket.CycleSlash,
            INaughtSwingRenderable => WeepProjectileBucket.Swing,
            INaughtMirrorRenderable => WeepProjectileBucket.Mirror,
            IUltSceneProvider => WeepProjectileBucket.Ultimate,
            _ => WeepProjectileBucket.None,
        };
        if (kind == WeepProjectileBucket.None)
            return;

        Player? owner = modProj switch
        {
            INaughtSwingRenderable swing => swing.RenderOwner,
            INaughtMirrorRenderable mirror => mirror.RenderOwner,
            IUltSceneProvider ult => ult.RenderOwner,
            _ => null,
        };
        var snapshot = new WeepProjectileSnapshot(
            kind,
            projectile.active,
            owner != null,
            owner?.active ?? false,
            owner?.dead ?? false,
            owner?.ghost ?? false,
            owner == null || WeepVisualHost.CanPresentPlayer(owner)
        );
        switch (Classify(snapshot))
        {
            case WeepProjectileBucket.Rift:
                OctoboltPortalRenderSystem.AddRift((IRiftRenderable)modProj);
                break;
            case WeepProjectileBucket.CycleSlash:
                OctoboltPortalRenderSystem.AddCycleSlash((ICycleSlashRenderable)modProj);
                break;
            case WeepProjectileBucket.Swing:
                WeepVisualFrameBuckets.AddSwing((INaughtSwingRenderable)modProj);
                break;
            case WeepProjectileBucket.Mirror:
                WeepVisualFrameBuckets.AddMirror((INaughtMirrorRenderable)modProj);
                break;
            case WeepProjectileBucket.Ultimate:
                var ultimate = (IUltSceneProvider)modProj;
                ultimate.SyncScene();
                WeepVisualFrameBuckets.AddUltScene(ultimate.Scene);
                break;
        }
    }
}
