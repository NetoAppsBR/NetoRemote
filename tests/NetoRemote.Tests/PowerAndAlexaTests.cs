using System.Text.Json;
using NetoRemote.Core.Audio;
using NetoRemote.Core.Power;
using NetoRemote.Core.Sinric;
using Xunit;

namespace NetoRemote.Tests;

public sealed class PowerAndAlexaTests
{
    private sealed class FakePowerExecutor : IPowerExecutor
    {
        public int LockCount { get; private set; }
        public int SuspendCount { get; private set; }
        public int ShutdownCount { get; private set; }
        public int RestartCount { get; private set; }

        public void LockWorkStation() => LockCount++;
        public void Suspend() => SuspendCount++;
        public void ShutdownNow() => ShutdownCount++;
        public void RestartNow() => RestartCount++;
    }

    private sealed class FakeVolumeService : IVolumeService
    {
        public int Level { get; private set; } = 50;
        public bool Muted { get; private set; }

        public VolumeState GetState() => new(Level, Muted);
        public VolumeState SetVolume(int percent) { Level = Math.Clamp(percent, 0, 100); return GetState(); }
        public VolumeState AdjustVolume(int deltaPercent) { Level = Math.Clamp(Level + deltaPercent, 0, 100); return GetState(); }
        public VolumeState SetMute(bool muted) { Muted = muted; return GetState(); }
        public VolumeState ToggleMute() { Muted = !Muted; return GetState(); }
    }

    private static SinricMappedCommand MakeCmd(SinricActionKind kind, string rawAction, string? control = null, int? vol = null, int? delta = null, bool? mute = null) =>
        new(kind, rawAction, control, vol, delta, mute, "dev-1", Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow.ToUnixTimeSeconds(), default(JsonElement));

    [Fact]
    public async Task PowerManager_CancelBeforeExpiry_NeverCallsShutdown()
    {
        var fake = new FakePowerExecutor();
        using var pm = new PowerManager(fake, countdownSeconds: 5, tickInterval: TimeSpan.FromMilliseconds(40));

        var scheduled = pm.ScheduleShutdown("iPhone");
        Assert.True(scheduled.Ok);
        Assert.True(pm.CurrentState.IsPending);

        await Task.Delay(70);
        var cancelled = pm.CancelPending("Botão Cancelar");
        Assert.True(cancelled.Ok);
        Assert.False(pm.CurrentState.IsPending);

        // Espera mais que o tempo total para garantir que nada dispara depois de cancelar
        await Task.Delay(250);
        Assert.Equal(0, fake.ShutdownCount);
        Assert.Equal(0, fake.RestartCount);
    }

    [Fact]
    public async Task PowerManager_UninterruptedCountdown_ExecutesFakeShutdown()
    {
        var fake = new FakePowerExecutor();
        using var pm = new PowerManager(fake, countdownSeconds: 2, tickInterval: TimeSpan.FromMilliseconds(30));

        var done = new TaskCompletionSource<PowerCountdownAction>();
        pm.ActionExecuted += (action, _) => done.TrySetResult(action);

        var res = pm.ScheduleShutdown("Alexa+");
        Assert.True(res.Ok);

        var executed = await done.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(PowerCountdownAction.Shutdown, executed);
        Assert.Equal(1, fake.ShutdownCount);
        Assert.Equal(0, fake.RestartCount);
    }

    [Fact]
    public void PowerManager_LockAndSuspend_CallFakeExecutorOnly()
    {
        var fake = new FakePowerExecutor();
        using var pm = new PowerManager(fake);

        Assert.True(pm.LockNow().Ok);
        Assert.True(pm.SuspendNow().Ok);
        Assert.Equal(1, fake.LockCount);
        Assert.Equal(1, fake.SuspendCount);
        Assert.Equal(0, fake.ShutdownCount);
    }

    [Fact]
    public void PowerManager_RejectsDuplicateConcurrentCountdown()
    {
        var fake = new FakePowerExecutor();
        using var pm = new PowerManager(fake, countdownSeconds: 30);

        Assert.True(pm.ScheduleShutdown("iPhone").Ok);
        var duplicate = pm.ScheduleRestart("Alexa+");
        Assert.False(duplicate.Ok);
        Assert.True(pm.CancelPending("Teste").Ok);
    }

    [Fact]
    public async Task SinricDispatcher_PowerOffStartsCountdown_AndPowerOnCancelsIt()
    {
        var fakePower = new FakePowerExecutor();
        var fakeVolume = new FakeVolumeService();
        using var pm = new PowerManager(fakePower, countdownSeconds: 10, tickInterval: TimeSpan.FromMilliseconds(50));

        var dispatcher = new SinricCommandDispatcher(
            fakeVolume,
            pm,
            (action, _) => Task.FromResult(new MediaDispatchResult(true, action)));

        var offRes = await dispatcher.HandleAsync(MakeCmd(SinricActionKind.PowerOff, "setPowerState", "Off"));
        Assert.True(offRes.Success);
        Assert.True(pm.CurrentState.IsPending);

        // Melhoria 1: PowerState On durante contagem cancela o desligamento!
        var onRes = await dispatcher.HandleAsync(MakeCmd(SinricActionKind.PowerOn, "setPowerState", "On"));
        Assert.True(onRes.Success);
        Assert.False(pm.CurrentState.IsPending);
        Assert.Contains("cancelado", onRes.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, fakePower.ShutdownCount);

        // PowerOn sem contagem ativa responde OK sem efeitos colaterais
        var idleOn = await dispatcher.HandleAsync(MakeCmd(SinricActionKind.PowerOn, "setPowerState", "On"));
        Assert.True(idleOn.Success);
        Assert.Equal("OK", idleOn.Message);
    }

    [Fact]
    public async Task SinricDispatcher_FastForwardSwitchesBetweenSkipAdAndSkipIntro()
    {
        var fakePower = new FakePowerExecutor();
        var fakeVolume = new FakeVolumeService();
        using var pm = new PowerManager(fakePower);

        var adVisible = false;
        var dispatched = new List<string>();
        var dispatcher = new SinricCommandDispatcher(
            fakeVolume,
            pm,
            (action, _) =>
            {
                dispatched.Add(action);
                return Task.FromResult(new MediaDispatchResult(true, action));
            },
            () => adVisible);

        await dispatcher.HandleAsync(MakeCmd(SinricActionKind.MediaFastForward, "mediaControl", "FastForward"));
        adVisible = true;
        await dispatcher.HandleAsync(MakeCmd(SinricActionKind.MediaFastForward, "mediaControl", "FastForward"));

        Assert.Equal(["skip_intro", "skip_ad"], dispatched);
        Assert.Equal(0, fakePower.ShutdownCount);
    }

    [Fact]
    public async Task SinricDispatcher_VolumeAndMediaNeverTriggerPower()
    {
        var fakePower = new FakePowerExecutor();
        var fakeVolume = new FakeVolumeService();
        using var pm = new PowerManager(fakePower);

        var mediaCalls = new List<string>();
        var dispatcher = new SinricCommandDispatcher(
            fakeVolume,
            pm,
            (action, _) =>
            {
                mediaCalls.Add(action);
                return Task.FromResult(new MediaDispatchResult(true, action));
            });

        await dispatcher.HandleAsync(MakeCmd(SinricActionKind.VolumeSet, "setVolume", vol: 35));
        Assert.Equal(35, fakeVolume.Level);

        await dispatcher.HandleAsync(MakeCmd(SinricActionKind.VolumeAdjust, "adjustVolume", delta: 10));
        Assert.Equal(45, fakeVolume.Level);

        await dispatcher.HandleAsync(MakeCmd(SinricActionKind.VolumeMute, "setMute", mute: true));
        Assert.True(fakeVolume.Muted);

        await dispatcher.HandleAsync(MakeCmd(SinricActionKind.MediaPlay, "mediaControl", "Play"));
        await dispatcher.HandleAsync(MakeCmd(SinricActionKind.MediaPause, "mediaControl", "Pause"));
        await dispatcher.HandleAsync(MakeCmd(SinricActionKind.MediaStop, "mediaControl", "Stop"));
        await dispatcher.HandleAsync(MakeCmd(SinricActionKind.MediaRewind, "mediaControl", "Rewind"));

        Assert.Equal(["play", "pause", "pause", "seek_back"], mediaCalls);
        Assert.False(pm.CurrentState.IsPending);
        Assert.Equal(0, fakePower.ShutdownCount);
    }
}
