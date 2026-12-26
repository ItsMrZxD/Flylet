using Flylet.Core.Media.Lyrics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Flylet.Controls;

internal sealed record LyricsTrack(string Title, string Artist, int Duration);

internal static class LrcLibLookup
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(8) };
    // The flyout cards access the cache on the UI thread.
    private static readonly Dictionary<LyricsTrack, (LyricsLine[] Lines, DateTimeOffset Expires)> Cache = new();

    static LrcLibLookup() =>
        Client.DefaultRequestHeaders.UserAgent.ParseAdd("Flylet (+https://github.com/ItsMrZxD/Flylet)");

    internal static bool TryGetCached(LyricsTrack track, out LyricsLine[] lines)
    {
        if (Cache.TryGetValue(track, out var item) && item.Expires > DateTimeOffset.UtcNow)
        {
            lines = item.Lines;
            return true;
        }

        Cache.Remove(track);
        lines = [];
        return false;
    }

    internal static void Remember(LyricsTrack track, LyricsLine[] lines)
    {
        if (Cache.Count >= 64)
            Cache.Remove(Cache.First().Key);

        Cache[track] = (lines, DateTimeOffset.UtcNow.AddMinutes(lines.Length == 0 ? 2 : 30));
    }

    internal static async Task<LyricsLine[]> FindAsync(LyricsTrack track, CancellationToken token)
    {
        string title = Uri.EscapeDataString(track.Title);
        string artist = Uri.EscapeDataString(track.Artist);
        using var response = await Client.GetAsync(
            $"https://lrclib.net/api/search?track_name={title}&artist_name={artist}", token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var results = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
        if (results.RootElement.ValueKind != JsonValueKind.Array)
            return [];

        var matches = results.RootElement.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.Object
                && Matches(item, "trackName", track.Title) && Matches(item, "artistName", track.Artist)
                && item.TryGetProperty("syncedLyrics", out var lyrics) && lyrics.ValueKind == JsonValueKind.String
                && item.TryGetProperty("duration", out var duration) && duration.ValueKind == JsonValueKind.Number)
            .Select(item => (Lyrics: item.GetProperty("syncedLyrics").GetString(),
                Difference: Math.Abs(item.GetProperty("duration").GetDouble() - track.Duration)))
            .Where(item => item.Difference <= 2)
            .OrderBy(item => item.Difference);

        foreach (var item in matches)
        {
            var lines = LrcParser.Parse(item.Lyrics);
            if (lines.Any(line => line.Text.Length != 0))
                return lines;
        }

        return [];
    }

    private static bool Matches(JsonElement item, string key, string expected) =>
        item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
        && string.Equals(value.GetString()?.Trim().Normalize(), expected.Normalize(), StringComparison.OrdinalIgnoreCase);
}
