using EarLink.Core.Models;
using Windows.Media.Control;

namespace EarLink.Audio;

public enum MediaAction
{
    None,
    Pause,
    Play
}

/// <summary>
/// Чистый конечный автомат автопаузы (поведение как на iOS/macOS):
/// - Вытащил ХОТЯ БЫ ОДИН наушник (2->1, 2->0, 1->0), пока играет медиа -> Pause.
/// - Вернул наушник обратно (1->2, 0->1, 0->2), если паузу поставил EarLink -> Play.
/// </summary>
public sealed class AutoPauseStateMachine
{
    private readonly TimeSpan _resumeWindow;
    private int _previousInEarCount;
    private bool _hasBaseline;
    private bool _pausedByEarLink;
    private DateTimeOffset _pausedAtUtc;

    public AutoPauseStateMachine(TimeSpan? resumeWindow = null)
    {
        _resumeWindow = resumeWindow ?? TimeSpan.FromMinutes(10);
    }

    public MediaAction Process(EarDetectionState earState, bool isCurrentlyPlaying, DateTimeOffset nowUtc)
    {
        int currentCount = (earState.LeftInEar ? 1 : 0) + (earState.RightInEar ? 1 : 0);

        if (!_hasBaseline)
        {
            _hasBaseline = true;
            _previousInEarCount = currentCount;
            return MediaAction.None;
        }

        // Если пользователь сам возобновил медиа вручную, пока наушник снят — сбрасываем наш флаг.
        if (currentCount == _previousInEarCount)
        {
            if (isCurrentlyPlaying && _pausedByEarLink)
                _pausedByEarLink = false;
            return MediaAction.None;
        }

        // Вытащили один или оба наушника.
        if (currentCount < _previousInEarCount)
        {
            _previousInEarCount = currentCount;
            if (isCurrentlyPlaying)
            {
                _pausedByEarLink = true;
                _pausedAtUtc = nowUtc;
                return MediaAction.Pause;
            }

            return MediaAction.None;
        }

        // Вставили наушник обратно.
        _previousInEarCount = currentCount;
        if (_pausedByEarLink && !isCurrentlyPlaying && (nowUtc - _pausedAtUtc) <= _resumeWindow)
        {
            _pausedByEarLink = false;
            return MediaAction.Play;
        }

        _pausedByEarLink = false;
        return MediaAction.None;
    }
}

/// <summary>
/// Интеграция автопаузы с Windows Global System Media Transport Controls (Spotify, YouTube, браузеры, плееры).
/// Ищет реально играющую сессию среди всех открытых SMTC-сессий Windows.
/// </summary>
public sealed class MediaAutoPauseService
{
    private readonly AutoPauseStateMachine _stateMachine = new();
    private readonly SemaphoreSlim _gate = new(1, 1);

    private GlobalSystemMediaTransportControlsSessionManager? _sessionManager;
    private string? _pausedSessionAppId;

    public bool IsEnabled { get; set; } = true;

    public async Task InitializeAsync()
    {
        _sessionManager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
    }

    public async Task<MediaAction> HandleEarStateAsync(EarDetectionState earState)
    {
        if (!IsEnabled)
            return MediaAction.None;

        await _gate.WaitAsync();
        try
        {
            _sessionManager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if (_sessionManager is null)
                return MediaAction.None;

            var sessions = _sessionManager.GetSessions();
            var playingSession = sessions.FirstOrDefault(s =>
                s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);

            bool isPlaying = playingSession is not null;
            var action = _stateMachine.Process(earState, isPlaying, DateTimeOffset.UtcNow);

            switch (action)
            {
                case MediaAction.Pause when playingSession is not null:
                    _pausedSessionAppId = playingSession.SourceAppUserModelId;
                    await playingSession.TryPauseAsync();
                    break;

                case MediaAction.Play:
                    var targetSession = sessions.FirstOrDefault(s =>
                        !string.IsNullOrEmpty(_pausedSessionAppId) &&
                        string.Equals(s.SourceAppUserModelId, _pausedSessionAppId, StringComparison.OrdinalIgnoreCase))
                        ?? _sessionManager.GetCurrentSession()
                        ?? sessions.FirstOrDefault();

                    if (targetSession is not null)
                        await targetSession.TryPlayAsync();
                    _pausedSessionAppId = null;
                    break;
            }

            return action;
        }
        catch
        {
            return MediaAction.None;
        }
        finally
        {
            _gate.Release();
        }
    }
}
