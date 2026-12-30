using System;
using System.Text;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common.UI;

namespace WeepForTheDeparted.Tests;

internal static class WeepModPanelStyleTests
{
    internal static void Run()
    {
        TestIconCutoutRectScaling();
        TestNaughtFrameIndexCycling();
        TestTitleWaveShimmerAndStrip();
        TestReducedFlashAndDisabledClamping();
        TestStatePillStyles();
    }

    private static void TestIconCutoutRectScaling()
    {
        Rectangle full = WeepModPanelStyle.ComputeIconCutoutRect(new Rectangle(10, 20, 80, 80));
        Check(full == new Rectangle(14, 24, 72, 72));

        Rectangle compact = WeepModPanelStyle.ComputeIconCutoutRect(new Rectangle(0, 0, 40, 40));
        Check(compact == new Rectangle(2, 2, 36, 36));

        Rectangle tiny = WeepModPanelStyle.ComputeIconCutoutRect(new Rectangle(5, 5, 20, 20));
        Check(tiny == new Rectangle(6, 6, 18, 18));

        Check(WeepModPanelStyle.ComputeIconCutoutRect(Rectangle.Empty) == Rectangle.Empty);
    }

    private static void TestNaughtFrameIndexCycling()
    {
        int count = WeepModPanelTuning.NaughtFrameCount;
        Check(WeepModPanelStyle.ComputeNaughtFrameIndex(0f, true, false) == 0);
        Check(WeepModPanelStyle.ComputeNaughtFrameIndex(0.2f, true, false) == 1);
        Check(WeepModPanelStyle.ComputeNaughtFrameIndex(0.4f, true, false) == 2);
        Check(WeepModPanelStyle.ComputeNaughtFrameIndex(0.6f, true, false) == 3);
        Check(WeepModPanelStyle.ComputeNaughtFrameIndex(0.8f, true, false) == 0);
        Check(WeepModPanelStyle.ComputeNaughtFrameIndex(-5f, true, false) == 0);
        Check(WeepModPanelStyle.ComputeNaughtFrameIndex(float.NaN, true, false) == 0);

        // Disabled and ReducedFlash advance slower than normal playback.
        int normal = WeepModPanelStyle.ComputeNaughtFrameIndex(0.5f, true, false);
        int disabled = WeepModPanelStyle.ComputeNaughtFrameIndex(0.5f, false, false);
        int reduced = WeepModPanelStyle.ComputeNaughtFrameIndex(0.5f, true, true);
        Check(normal >= 0 && normal < count);
        Check(disabled < normal);
        Check(reduced <= normal);
    }

    private static void TestTitleWaveShimmerAndStrip()
    {
        const string original = "Weep for the Departed v0.1.0";
        var ctx = new ChrysosModTitleContext(original, 1.25f, 0.5f, true, false);
        string formatted = WeepModPanelStyle.FormatTitle(ctx);
        Check(!string.Equals(formatted, original, StringComparison.Ordinal));
        Check(formatted.Contains("[c/", StringComparison.Ordinal));
        Check(string.Equals(StripColorTags(formatted), original, StringComparison.Ordinal));
        Check(
            string.IsNullOrEmpty(
                WeepModPanelStyle.FormatTitle(
                    new ChrysosModTitleContext(string.Empty, 0f, 0f, true, false)
                )
            )
        );

        // Existing chat tags and bare brackets pass through without tag corruption.
        const string tagged = "Weep [i:1] v1]";
        string formattedTagged = WeepModPanelStyle.FormatTitle(
            new ChrysosModTitleContext(tagged, 0.5f, 0f, true, false)
        );
        Check(formattedTagged.Contains("[i:1]", StringComparison.Ordinal));
        Check(string.Equals(StripColorTags(formattedTagged), tagged, StringComparison.Ordinal));
    }

    private static void TestReducedFlashAndDisabledClamping()
    {
        const string sample = "ABCDEFGH";
        Color[] normal = ExtractTagColors(
            WeepModPanelStyle.FormatTitle(new ChrysosModTitleContext(sample, 0.4f, 0f, true, false))
        );
        Color[] reduced = ExtractTagColors(
            WeepModPanelStyle.FormatTitle(new ChrysosModTitleContext(sample, 0.4f, 0f, true, true))
        );
        Color[] disabled = ExtractTagColors(
            WeepModPanelStyle.FormatTitle(
                new ChrysosModTitleContext(sample, 0.4f, 0f, false, false)
            )
        );

        Check(normal.Length == sample.Length);
        Check(reduced.Length == sample.Length);
        Check(disabled.Length == sample.Length);

        int normalSpread = MaxChannelSpread(normal);
        int reducedSpread = MaxChannelSpread(reduced);
        int disabledSpread = MaxChannelSpread(disabled);
        Check(reducedSpread < normalSpread);
        Check(disabledSpread < normalSpread);
    }

    private static void TestStatePillStyles()
    {
        ChrysosModStatePillStyle enabledIdle = WeepModPanelStyle.ComputeStatePillStyle(true, false);
        ChrysosModStatePillStyle enabledHover = WeepModPanelStyle.ComputeStatePillStyle(true, true);
        ChrysosModStatePillStyle disabledIdle = WeepModPanelStyle.ComputeStatePillStyle(
            false,
            false
        );

        Check(enabledIdle.TextColor != disabledIdle.TextColor);
        Check(enabledIdle.Border != enabledHover.Border);
        Check(enabledIdle.PanelBg != enabledHover.PanelBg);
    }

    private static string StripColorTags(string text)
    {
        var sb = new StringBuilder(text.Length);
        int i = 0;
        while (i < text.Length)
        {
            if (
                i + 10 <= text.Length
                && text[i] == '['
                && text[i + 1] == 'c'
                && text[i + 2] == '/'
                && text[i + 9] == ':'
            )
            {
                int end = text.IndexOf(']', i + 10);
                if (end > i + 10)
                {
                    sb.Append(text, i + 10, end - (i + 10));
                    i = end + 1;
                    continue;
                }
            }

            sb.Append(text[i]);
            i++;
        }

        return sb.ToString();
    }

    private static Color[] ExtractTagColors(string text)
    {
        var colors = new System.Collections.Generic.List<Color>();
        int i = 0;
        while (i + 10 < text.Length)
        {
            if (text[i] == '[' && text[i + 1] == 'c' && text[i + 2] == '/' && text[i + 9] == ':')
            {
                byte r = Convert.ToByte(text.Substring(i + 3, 2), 16);
                byte g = Convert.ToByte(text.Substring(i + 5, 2), 16);
                byte b = Convert.ToByte(text.Substring(i + 7, 2), 16);
                colors.Add(new Color(r, g, b));
                int end = text.IndexOf(']', i + 10);
                i = end >= 0 ? end + 1 : i + 1;
                continue;
            }

            i++;
        }

        return colors.ToArray();
    }

    private static int MaxChannelSpread(Color[] colors)
    {
        int minR = 255,
            maxR = 0,
            minG = 255,
            maxG = 0,
            minB = 255,
            maxB = 0;
        foreach (Color c in colors)
        {
            if (c.R < minR)
                minR = c.R;
            if (c.R > maxR)
                maxR = c.R;
            if (c.G < minG)
                minG = c.G;
            if (c.G > maxG)
                maxG = c.G;
            if (c.B < minB)
                minB = c.B;
            if (c.B > maxB)
                maxB = c.B;
        }

        return Math.Max(maxR - minR, Math.Max(maxG - minG, maxB - minB));
    }

    private static void Check(bool condition)
    {
        if (!condition)
            throw new InvalidOperationException("WeepModPanelStyleTests assertion failed.");
    }
}
