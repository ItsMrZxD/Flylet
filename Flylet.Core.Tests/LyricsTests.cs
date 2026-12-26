using System;
using Flylet.Core.Media.Lyrics;
using Xunit;

namespace Flylet.Core.Tests;

public class LyricsTests
{
    [Fact]
    public void ParseSortsRepeatedTimestampsAndPreservesEmptyCues()
    {
        var lines = LrcParser.Parse("[offset:+100]\n[00:04.25][00:01.5]Example\n[00:02.013]\n[ar:Artist]");
        Assert.Equal(new[]
        {
            new LyricsLine(1400, "Example"),
            new LyricsLine(1913, ""),
            new LyricsLine(4150, "Example"),
        }, lines);
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(1000, 0)]
    [InlineData(1600, 1)]
    [InlineData(3500, 2)]
    public void FindActiveUsesPlaybackPosition(int milliseconds, int expected)
    {
        var lines = LrcParser.Parse("[00:01]First\n[00:01.5]Second\n[00:03]Third");
        Assert.Equal(expected, LyricsSync.FindActive(lines, TimeSpan.FromMilliseconds(milliseconds)));
    }
}
