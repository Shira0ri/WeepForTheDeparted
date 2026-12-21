using WeepForTheDeparted.Tests;

namespace WeepForTheDeparted.HeadlessRunner;

internal static class Program
{
    private static void Main()
    {
        HeadlessTests.RunAll();
        WeepProjectileBucketClassifierTests.Run();
    }
}
