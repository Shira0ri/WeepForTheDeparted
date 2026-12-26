using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WeepForTheDeparted.Tests;

internal static class SnapshotAssert
{
    private const string UpdateCommand =
        "dotnet run --project Tests/Runner/HeadlessRunner.csproj -c Debug -- --update-snapshots";

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    internal static bool UpdateSnapshots { get; set; }

    internal static void MatchJson<T>(string snapshotName, T actual)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshotName);

        string fileName = $"{snapshotName}.snapshot.json";
        string snapshotDir = ResolveSnapshotDirectory();
        string path = Path.Combine(snapshotDir, fileName);
        string actualText = NormalizeContent(JsonSerializer.Serialize(actual, SerializerOptions));

        if (UpdateSnapshots)
        {
            Directory.CreateDirectory(snapshotDir);
            if (File.Exists(path))
            {
                string existing = NormalizeContent(File.ReadAllText(path, Utf8NoBom));
                if (string.Equals(existing, actualText, StringComparison.Ordinal))
                {
                    Console.WriteLine($"SNAPSHOT UNCHANGED {fileName}");
                    return;
                }
            }

            File.WriteAllText(path, actualText, Utf8NoBom);
            Console.WriteLine($"SNAPSHOT UPDATED {fileName}");
            return;
        }

        if (!File.Exists(path))
        {
            throw new InvalidOperationException(
                $"Missing snapshot '{path}'. Generate it with: {UpdateCommand}"
            );
        }

        string expectedText = NormalizeContent(File.ReadAllText(path, Utf8NoBom));
        if (!string.Equals(expectedText, actualText, StringComparison.Ordinal))
        {
            string diff = BuildCompactDiff(expectedText, actualText);
            throw new InvalidOperationException(
                $"Snapshot mismatch for '{fileName}' ({path}).\n{diff}\n"
                    + $"If this change is intentional, run: {UpdateCommand}"
            );
        }
    }

    private static string ResolveSnapshotDirectory([CallerFilePath] string callerFilePath = "")
    {
        string? testDir = Path.GetDirectoryName(callerFilePath);
        if (string.IsNullOrEmpty(testDir))
        {
            throw new InvalidOperationException(
                $"Could not resolve snapshot directory from '{callerFilePath}'."
            );
        }

        return Path.Combine(testDir, "Snapshots");
    }

    private static string NormalizeContent(string text)
    {
        string normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal)
            .TrimEnd('\n');
        return normalized + "\n";
    }

    private static string BuildCompactDiff(string expected, string actual)
    {
        string[] expectedLines = expected.Split('\n');
        string[] actualLines = actual.Split('\n');
        int maxLines = Math.Max(expectedLines.Length, actualLines.Length);
        int firstDiff = -1;

        for (int i = 0; i < maxLines; i++)
        {
            string exp = i < expectedLines.Length ? expectedLines[i] : "<EOF>";
            string act = i < actualLines.Length ? actualLines[i] : "<EOF>";
            if (!string.Equals(exp, act, StringComparison.Ordinal))
            {
                firstDiff = i;
                break;
            }
        }

        if (firstDiff < 0)
            return "Content differed without a differing line.";

        int start = Math.Max(0, firstDiff - 2);
        int end = Math.Min(maxLines, start + 10);
        var sb = new StringBuilder();
        sb.Append("First difference at line ").Append(firstDiff + 1).AppendLine(":");

        for (int i = start; i < end; i++)
        {
            string exp = i < expectedLines.Length ? expectedLines[i] : "<EOF>";
            string act = i < actualLines.Length ? actualLines[i] : "<EOF>";
            if (string.Equals(exp, act, StringComparison.Ordinal))
            {
                sb.Append("  ").Append(i + 1).Append(": ").AppendLine(exp);
            }
            else
            {
                sb.Append("- ").Append(i + 1).Append(": ").AppendLine(exp);
                sb.Append("+ ").Append(i + 1).Append(": ").AppendLine(act);
            }
        }

        return sb.ToString().TrimEnd('\n');
    }
}
