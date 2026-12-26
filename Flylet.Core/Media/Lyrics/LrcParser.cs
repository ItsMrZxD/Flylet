using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Flylet.Core.Media.Lyrics;

public sealed record LyricsLine(long Milliseconds, string Text);

public static partial class LrcParser
{
    [GeneratedRegex(@"\G\[(\d{1,6}):([0-5]\d)(?:[.:](\d{1,3}))?\]")]
    private static partial Regex Timestamp();

    [GeneratedRegex(@"^\[offset:([+-]?\d+)\]$", RegexOptions.IgnoreCase)]
    private static partial Regex Offset();

    public static LyricsLine[] Parse(string lrc)
    {
        if (string.IsNullOrWhiteSpace(lrc))
            return [];

        var lines = new List<LyricsLine>();
        int offset = 0;
        foreach (string raw in lrc.Split('\n'))
        {
            string line = raw.Trim().TrimStart('\uFEFF');
            var offsetMatch = Offset().Match(line);
            if (offsetMatch.Success)
            {
                if (int.TryParse(offsetMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                    offset = value;
                continue;
            }

            var stamps = Timestamp().Matches(line);
            if (stamps.Count == 0)
                continue;

            var last = stamps[^1];
            string text = line[(last.Index + last.Length)..].Trim();
            foreach (Match stamp in stamps)
            {
                long minutes = long.Parse(stamp.Groups[1].Value, CultureInfo.InvariantCulture);
                int seconds = int.Parse(stamp.Groups[2].Value, CultureInfo.InvariantCulture);
                int fraction = int.Parse(stamp.Groups[3].Value.PadRight(3, '0'), CultureInfo.InvariantCulture);
                lines.Add(new((minutes * 60 + seconds) * 1000 + fraction, text));
            }
        }

        // LRC positive offset advances the timestamps. Keep empty cues to clear the current line.
        return lines.Select(line => line with { Milliseconds = line.Milliseconds - offset })
            .OrderBy(line => line.Milliseconds).ToArray();
    }
}

public static class LyricsSync
{
    public static int FindActive(IReadOnlyList<LyricsLine> lines, TimeSpan position)
    {
        double elapsed = position.TotalMilliseconds;
        int low = 0;
        int high = lines.Count;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (lines[middle].Milliseconds <= elapsed)
                low = middle + 1;
            else
                high = middle;
        }
        return low - 1;
    }
}
