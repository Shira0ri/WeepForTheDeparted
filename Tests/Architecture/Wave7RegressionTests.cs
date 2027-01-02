using System;
using System.Collections.Generic;
using System.IO;
using WeepForTheDeparted.Common.UI;

namespace WeepForTheDeparted.Tests;

public static class Wave7RegressionTests
{
    public static void Run()
    {
        RunLedgerBalanceModeKeyTests();
        RunLocalizationParityTests();
    }

    private static void RunLedgerBalanceModeKeyTests()
    {
        string calamityKey = AcheronLedgerBuilder.GetBalanceProfileLabelKey(isCalamity: true);
        string vanillaKey = AcheronLedgerBuilder.GetBalanceProfileLabelKey(isCalamity: false);

        Check(
            string.Equals(
                calamityKey,
                "Mods.WeepForTheDeparted.Configs.WeepBalanceMode.Calamity.Label",
                StringComparison.Ordinal
            ),
            $"Unexpected Calamity balance profile key: {calamityKey}"
        );
        Check(
            string.Equals(
                vanillaKey,
                "Mods.WeepForTheDeparted.Configs.WeepBalanceMode.Vanilla.Label",
                StringComparison.Ordinal
            ),
            $"Unexpected Vanilla balance profile key: {vanillaKey}"
        );
    }

    private static void RunLocalizationParityTests()
    {
        string hjsonPath = Path.Combine(
            AppContext.BaseDirectory,
            "Localization",
            "en-US_Mods.WeepForTheDeparted.hjson"
        );
        Check(File.Exists(hjsonPath), $"Missing localization file at {hjsonPath}");

        string raw = File.ReadAllText(hjsonPath);
        Check(
            !raw.Contains('\r', StringComparison.Ordinal),
            "Localization HJSON must use LF only."
        );

        HashSet<string> keys = CollectHjsonKeys(raw);

        Check(
            keys.Contains("Configs.WeepBalanceMode.Calamity.Label")
                && keys.Contains("Configs.WeepBalanceMode.Vanilla.Label"),
            "Missing WeepBalanceMode localization labels."
        );
        Check(
            !keys.Contains("AcheronHud.PrimedHint")
                && !keys.Contains("AcheronHud.RecastStatus")
                && !keys.Contains("AcheronHud.RecastHint"),
            "Dead AcheronHud localization keys must remain removed."
        );
        Check(
            keys.Contains("NihilityLedger.Stats.BalanceProfile")
                && keys.Contains("NihilityLedger.Stats.ActiveInscriptions")
                && keys.Contains("NihilityLedger.Eidolons.EX.Description"),
            "Expected NihilityLedger localization keys were missing."
        );
        Check(
            raw.Contains("On Battle Start", StringComparison.Ordinal)
                && !raw.Contains("When a boss fight begins", StringComparison.OrdinalIgnoreCase),
            "Red Oni / Battle Start prose must use canonical 'On Battle Start' wording."
        );
        Check(
            raw.Contains("\"[Single Target]\"", StringComparison.Ordinal)
                && raw.Contains("\"[Blast]\"", StringComparison.Ordinal)
                && raw.Contains("\"[AoE]\"", StringComparison.Ordinal),
            "Ledger ability TagLabels must retain canonical [Single Target], [Blast], and [AoE] tags."
        );
    }

    private static HashSet<string> CollectHjsonKeys(string raw)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        bool inMultiline = false;

        foreach (string rawLine in raw.Split('\n'))
        {
            string line = rawLine.Trim();
            if (inMultiline)
            {
                if (line.StartsWith("'''", StringComparison.Ordinal))
                    inMultiline = false;
                continue;
            }

            if (
                line.Length == 0
                || line.StartsWith('#')
                || line.StartsWith("//", StringComparison.Ordinal)
            )
                continue;

            if (string.Equals(line, "}", StringComparison.Ordinal))
            {
                if (stack.Count > 0)
                    stack.Pop();
                continue;
            }

            int colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                if (line.StartsWith("'''", StringComparison.Ordinal))
                    inMultiline = true;
                continue;
            }

            string key = line[..colon].Trim();
            string rest = line[(colon + 1)..].Trim();
            string fullKey = stack.Count == 0 ? key : $"{stack.Peek()}.{key}";

            if (rest.StartsWith('{') && !rest.EndsWith('}'))
            {
                stack.Push(fullKey);
                continue;
            }

            keys.Add(fullKey);
            if (string.Equals(rest, "'''", StringComparison.Ordinal))
                inMultiline = true;
        }

        return keys;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
