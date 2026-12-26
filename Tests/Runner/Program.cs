using System;
using WeepForTheDeparted.Tests;

namespace WeepForTheDeparted.HeadlessRunner;

internal static class Program
{
    private static void Main(string[] args)
    {
        bool updateSnapshots = ShouldUpdateSnapshots(args);
        HeadlessTests.RunAll(updateSnapshots);
    }

    private static bool ShouldUpdateSnapshots(string[] args)
    {
        if (
            args is not null
            && Array.Exists(args, static arg =>
                string.Equals(arg, "--update-snapshots", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "-u", StringComparison.OrdinalIgnoreCase)
            )
        )
            return true;

        string? env = Environment.GetEnvironmentVariable("WEEP_UPDATE_SNAPSHOTS");
        return string.Equals(env, "1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(env, "true", StringComparison.OrdinalIgnoreCase);
    }
}
