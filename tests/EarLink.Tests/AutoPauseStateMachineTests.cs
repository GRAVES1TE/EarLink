using EarLink.Audio;
using EarLink.Core.Models;

namespace EarLink.Tests;

public sealed class AutoPauseStateMachineTests
{
    private static readonly EarDetectionState BothInEar = new(true, true, false, false);
    private static readonly EarDetectionState OneInEar = new(true, false, false, false);
    private static readonly EarDetectionState OutOfEar = new(false, false, false, false);

    [Fact]
    public void RemoveOneEarbudWhilePlaying_PausesAndResumesOnPutBack()
    {
        var sm = new AutoPauseStateMachine(TimeSpan.FromMinutes(5));
        var t0 = DateTimeOffset.UtcNow;

        Assert.Equal(MediaAction.None, sm.Process(BothInEar, isCurrentlyPlaying: true, t0));
        Assert.Equal(MediaAction.Pause, sm.Process(OneInEar, isCurrentlyPlaying: true, t0.AddSeconds(5)));
        Assert.Equal(MediaAction.Play, sm.Process(BothInEar, isCurrentlyPlaying: false, t0.AddSeconds(20)));
    }

    [Fact]
    public void RemoveBothWhilePlaying_PausesAndResumesOnPutBack()
    {
        var sm = new AutoPauseStateMachine(TimeSpan.FromMinutes(5));
        var t0 = DateTimeOffset.UtcNow;

        Assert.Equal(MediaAction.None, sm.Process(BothInEar, isCurrentlyPlaying: true, t0));
        Assert.Equal(MediaAction.Pause, sm.Process(OutOfEar, isCurrentlyPlaying: true, t0.AddSeconds(5)));
        Assert.Equal(MediaAction.Play, sm.Process(BothInEar, isCurrentlyPlaying: false, t0.AddSeconds(30)));
    }

    [Fact]
    public void RemoveWhileAlreadyPaused_DoesNotResumeOnPutBack()
    {
        var sm = new AutoPauseStateMachine();
        var t0 = DateTimeOffset.UtcNow;

        Assert.Equal(MediaAction.None, sm.Process(BothInEar, isCurrentlyPlaying: false, t0));
        Assert.Equal(MediaAction.None, sm.Process(OneInEar, isCurrentlyPlaying: false, t0.AddSeconds(5)));
        Assert.Equal(MediaAction.None, sm.Process(BothInEar, isCurrentlyPlaying: false, t0.AddSeconds(15)));
    }

    [Fact]
    public void PutBackAfterResumeWindowExpired_DoesNotAutoPlay()
    {
        var sm = new AutoPauseStateMachine(TimeSpan.FromMinutes(2));
        var t0 = DateTimeOffset.UtcNow;

        sm.Process(BothInEar, isCurrentlyPlaying: true, t0);
        Assert.Equal(MediaAction.Pause, sm.Process(OutOfEar, isCurrentlyPlaying: true, t0.AddSeconds(10)));
        Assert.Equal(MediaAction.None, sm.Process(BothInEar, isCurrentlyPlaying: false, t0.AddMinutes(5)));
    }
}
