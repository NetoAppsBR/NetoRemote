using NetoRemote.Core.Media;
using Xunit;

namespace NetoRemote.Tests;

public sealed class MediaRouterTests
{
    [Fact]
    public void Decide_PlayingBeatsPaused_AndDeduplicatesBrowserSmtcPreferringExtension()
    {
        var router = new MediaRouter();
        var candidates = new[]
        {
            new MediaTargetCandidate("ext:10", MediaTargetKind.Extension, "Netflix: Serie", "Netflix", IsPlaying: true, IsFocused: false, IsBrowser: true, AdSkipAvailable: false, ExtensionTabId: 10),
            new MediaTargetCandidate("smtc:brave", MediaTargetKind.Smtc, "Brave Netflix", "SMTC", IsPlaying: true, IsFocused: false, IsBrowser: true, AdSkipAvailable: false, SmtcAppId: "Brave.exe"),
            new MediaTargetCandidate("vlc:local", MediaTargetKind.Vlc, "VLC: Filme", "VLC", IsPlaying: false, IsFocused: true, IsBrowser: false, AdSkipAvailable: false)
        };

        var decision = router.Decide(candidates, "pause");

        Assert.False(decision.IsAmbiguous);
        Assert.Equal(MediaTargetKind.Extension, decision.ChosenKind);
        Assert.Equal(10, decision.Target!.ExtensionTabId);
    }

    [Fact]
    public void Decide_TwoPlaying_FocusedWins()
    {
        var router = new MediaRouter();
        var candidates = new[]
        {
            new MediaTargetCandidate("ext:10", MediaTargetKind.Extension, "YouTube", "YouTube", IsPlaying: true, IsFocused: false, IsBrowser: true, AdSkipAvailable: false, ExtensionTabId: 10),
            new MediaTargetCandidate("vlc:local", MediaTargetKind.Vlc, "VLC: Serie", "VLC", IsPlaying: true, IsFocused: true, IsBrowser: false, AdSkipAvailable: false)
        };

        var decision = router.Decide(candidates, "pause");

        Assert.False(decision.IsAmbiguous);
        Assert.Equal(MediaTargetKind.Vlc, decision.ChosenKind);
    }

    [Fact]
    public void Decide_TwoPlayingAndNoneFocused_ReportsAmbiguityAndRefusesToExecute()
    {
        var router = new MediaRouter();
        var candidates = new[]
        {
            new MediaTargetCandidate("ext:10", MediaTargetKind.Extension, "Netflix", "Netflix", IsPlaying: true, IsFocused: false, IsBrowser: true, AdSkipAvailable: false, ExtensionTabId: 10),
            new MediaTargetCandidate("vlc:local", MediaTargetKind.Vlc, "VLC", "VLC", IsPlaying: true, IsFocused: false, IsBrowser: false, AdSkipAvailable: false)
        };

        var decision = router.Decide(candidates, "pause");

        Assert.True(decision.IsAmbiguous);
        Assert.Equal(MediaTargetKind.None, decision.ChosenKind);
        Assert.Null(decision.Target);
    }

    [Fact]
    public void Decide_NonePlaying_FocusedPlayerWinsOverLastPlayed_AndLastPlayedWinsWhenNoneFocused()
    {
        var router = new MediaRouter();
        var t0 = DateTimeOffset.UtcNow;

        var vlcPlaying = new MediaTargetCandidate("vlc:local", MediaTargetKind.Vlc, "VLC", "VLC", IsPlaying: true, IsFocused: false, IsBrowser: false, AdSkipAvailable: false);
        var extPausedFocused = new MediaTargetCandidate("ext:1", MediaTargetKind.Extension, "Netflix", "Netflix", IsPlaying: false, IsFocused: true, IsBrowser: true, AdSkipAvailable: false, ExtensionTabId: 1);
        var extPausedUnfocused = extPausedFocused with { IsFocused = false };

        router.RecordPlayingTargets([vlcPlaying], t0);

        var vlcPaused = vlcPlaying with { IsPlaying = false };
        // Sem nenhum player em foco dentro de 4h: escolhe o último que tocou (VLC)
        var within = router.Decide([vlcPaused, extPausedUnfocused], "play", t0.AddHours(2));
        Assert.Equal(MediaTargetKind.Vlc, within.ChosenKind);

        // Depois de 4h sem ninguém em foco e com 2 candidatos: histórico expirou -> fallback tecla geral
        var expired = router.Decide([vlcPaused, extPausedUnfocused], "play", t0.AddHours(5));
        Assert.Equal(MediaTargetKind.WindowsMediaKey, expired.ChosenKind);

        // Com Netflix clicado/em foco: escolhe o player em foco (Netflix), mesmo com VLC no histórico
        var focusedChoice = router.Decide([vlcPaused, extPausedFocused], "play", t0.AddHours(2));
        Assert.Equal(MediaTargetKind.Extension, focusedChoice.ChosenKind);
    }

    [Fact]
    public void Decide_FocusedPausedVlcBeatsPlayingBrowserForPlayAndSeek()
    {
        var router = new MediaRouter();
        var candidates = new[]
        {
            new MediaTargetCandidate("smtc:brave", MediaTargetKind.Smtc, "Brave Kick", "SMTC", IsPlaying: true, IsFocused: false, IsBrowser: true, AdSkipAvailable: false, SmtcAppId: "Brave.exe"),
            new MediaTargetCandidate("vlc:local", MediaTargetKind.Vlc, "VLC: Filme", "VLC", IsPlaying: false, IsFocused: true, IsBrowser: false, AdSkipAvailable: false)
        };

        Assert.Equal(MediaTargetKind.Vlc, router.Decide(candidates, "play").ChosenKind);
        Assert.Equal(MediaTargetKind.Vlc, router.Decide(candidates, "seek_forward").ChosenKind);
        // Pause ainda pausa quem está tocando de verdade
        Assert.Equal(MediaTargetKind.Smtc, router.Decide(candidates, "pause").ChosenKind);
    }

    [Fact]
    public void Decide_NoTargets_SpecificActionsDoNotSilentlyDowngradeToWindowsKey()
    {
        var router = new MediaRouter();

        var playFallback = router.Decide([], "play");
        Assert.Equal(MediaTargetKind.WindowsMediaKey, playFallback.ChosenKind);
        Assert.True(playFallback.CanFallbackToGenericKey);

        var seekFallback = router.Decide([], "seek_forward");
        Assert.Equal(MediaTargetKind.WindowsMediaKey, seekFallback.ChosenKind);
        Assert.True(seekFallback.CanFallbackToGenericKey);

        var skipIntro = router.Decide([], "skip_intro");
        Assert.Equal(MediaTargetKind.None, skipIntro.ChosenKind);
        Assert.False(skipIntro.CanFallbackToGenericKey);

        var skipAd = router.Decide([], "skip_ad");
        Assert.Equal(MediaTargetKind.None, skipAd.ChosenKind);
        Assert.False(skipAd.CanFallbackToGenericKey);
    }
}
