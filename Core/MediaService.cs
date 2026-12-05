using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;

namespace MacWin.Core;

public class MediaSnapshot
{
    public bool HasMedia { get; set; }
    public string Title { get; set; } = "Nothing Playing";
    public string Artist { get; set; } = "Play music or video";
    public bool IsPlaying { get; set; }
    public ImageSource? Thumbnail { get; set; }
}

public class MediaService
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;

    public async Task<MediaSnapshot> GetCurrentMediaAsync()
    {
        var snap = new MediaSnapshot();
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = _manager?.GetCurrentSession();
            if (session == null) return snap;

            var info = await session.TryGetMediaPropertiesAsync();
            var playback = session.GetPlaybackInfo();

            snap.HasMedia = !string.IsNullOrWhiteSpace(info?.Title);
            snap.Title = string.IsNullOrWhiteSpace(info?.Title) ? "Nothing Playing" : info.Title;
            snap.Artist = string.IsNullOrWhiteSpace(info?.Artist) ? "Unknown Artist" : info.Artist;
            snap.IsPlaying = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            if (info?.Thumbnail != null)
            {
                using var stream = await info.Thumbnail.OpenReadAsync();
                using var netStream = stream.AsStreamForRead();
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 128;
                bmp.StreamSource = netStream;
                bmp.EndInit();
                bmp.Freeze();
                snap.Thumbnail = bmp;
            }
        }
        catch { }
        return snap;
    }

    public async Task TogglePlayPauseAsync()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = _manager?.GetCurrentSession();
            if (session != null) await session.TryTogglePlayPauseAsync();
        }
        catch { }
    }

    public async Task NextAsync()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = _manager?.GetCurrentSession();
            if (session != null) await session.TrySkipNextAsync();
        }
        catch { }
    }

    public async Task PreviousAsync()
    {
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = _manager?.GetCurrentSession();
            if (session != null) await session.TrySkipPreviousAsync();
        }
        catch { }
    }
}
