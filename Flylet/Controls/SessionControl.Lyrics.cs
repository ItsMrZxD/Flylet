using Flylet.Core.Media.Control;
using Flylet.Core.Media.Lyrics;
using System;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Flylet.Controls;

public partial class SessionControl
{
    internal const double LyricsHeight = 72;
    private LyricsTrack lyricsTrack;
    private CancellationTokenSource lyricsRequest;
    private LyricsLine[] lyrics = [];
    private int displayedLyric = int.MinValue;

    private void LyricsSettingChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UI.UIManager.ShowSynchronizedLyrics))
            RefreshLyrics();
    }

    private void LyricsSessionChanged(object sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(MediaSession.PlaybackPosition) or nameof(MediaSession.TimelineEndTime)
            or nameof(MediaSession.IsTimelinePropertiesEnabled)))
            return;

        if (Dispatcher.CheckAccess())
            ApplyLyricsSessionChange(sender, e.PropertyName);
        else
            _ = Dispatcher.InvokeAsync(() => ApplyLyricsSessionChange(sender, e.PropertyName));
    }

    private void ApplyLyricsSessionChange(object sender, string property)
    {
        if (!ReferenceEquals(sender, _mediaSession) || !IsLoaded || !IsVisible ||
            !FlyoutHandler.Instance.UIManager.ShowSynchronizedLyrics)
            return;

        if (property == nameof(MediaSession.PlaybackPosition))
            RenderLyrics();
        else
            RefreshLyrics();
    }

    private void RefreshLyrics()
    {
        if (!IsLoaded || !IsVisible || !FlyoutHandler.Instance.UIManager.ShowSynchronizedLyrics)
        {
            ClearLyrics();
            return;
        }

        var session = _mediaSession;
        if (session is not { IsTimelinePropertiesEnabled: true }
            || string.IsNullOrWhiteSpace(session.Title) || string.IsNullOrWhiteSpace(session.Artist))
        {
            ClearLyrics();
            return;
        }

        int duration = (int)Math.Round((session.TimelineEndTime - session.TimelineStartTime).TotalSeconds);
        if (duration <= 0)
        {
            ClearLyrics();
            return;
        }

        var track = new LyricsTrack(session.Title.Trim(), session.Artist.Trim(), duration);
        if (track == lyricsTrack)
            return;

        ClearLyrics();
        lyricsTrack = track;
        if (LrcLibLookup.TryGetCached(track, out lyrics))
        {
            RenderLyrics();
            return;
        }

        lyricsRequest = new CancellationTokenSource();
        _ = LoadLyricsAsync(track, lyricsRequest);
    }

    private async Task LoadLyricsAsync(LyricsTrack track, CancellationTokenSource request)
    {
        try
        {
            var lines = await LrcLibLookup.FindAsync(track, request.Token);
            if (!ReferenceEquals(lyricsRequest, request))
                return;

            LrcLibLookup.Remember(track, lines);
            lyrics = lines;
            RenderLyrics();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or OperationCanceledException)
        {
            // The rest of the media card remains usable when the optional service is unavailable.
        }
        finally
        {
            if (ReferenceEquals(lyricsRequest, request))
                lyricsRequest = null;
            request.Dispose();
        }
    }

    private void ClearLyrics()
    {
        var request = lyricsRequest;
        lyricsRequest = null;
        request?.Cancel();
        lyricsTrack = null;
        lyrics = [];
        displayedLyric = int.MinValue;
        LyricsPanel.Visibility = Visibility.Collapsed;
    }

    private void RenderLyrics()
    {
        if (lyrics.Length == 0 || _mediaSession == null)
            return;

        int index = LyricsSync.FindActive(lyrics, _mediaSession.PlaybackPosition - _mediaSession.TimelineStartTime);
        if (index == displayedLyric)
            return;

        displayedLyric = index;
        PreviousLyric.Text = LyricAt(index - 1);
        CurrentLyric.Text = LyricAt(index);
        NextLyric.Text = LyricAt(index + 1);
        LyricsPanel.Visibility = Visibility.Visible;
    }

    private string LyricAt(int index) => index >= 0 && index < lyrics.Length ? lyrics[index].Text : "";
}
