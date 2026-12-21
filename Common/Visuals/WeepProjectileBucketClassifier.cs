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
}
