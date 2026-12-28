using NetoRemote.Core.Config;
using NetoRemote.Core.Input;
using NetoRemote.Core.Macros;
using Xunit;

namespace NetoRemote.Tests;

public sealed class MacroAndLauncherTests
{
    private sealed class FakeInput : IInputInjector
    {
        public List<string> Log { get; } = [];
        public void MoveMouseRelative(int dx, int dy) { }
        public void MouseDown(MouseButtonKind button) { }
        public void MouseUp(MouseButtonKind button) { }
        public void MouseClick(MouseButtonKind button) { }
        public void MouseScroll(int deltaY, int deltaX = 0) { }
        public void SendUnicodeText(string text) { }
        public void KeyDown(string keyName) { }
        public void KeyUp(string keyName) { }
        public void KeyPress(string keyName) => Log.Add($"key:{keyName}");
        public void KeyCombo(IReadOnlyList<string> keys) => Log.Add($"combo:{string.Join('+', keys)}");
        public WindowInfo? GetForegroundWindowInfo() => null;
        public WindowInfo? GetWindowUnderCursorInfo() => null;
        public bool IsForegroundWindowElevated() => false;
        public IReadOnlyList<WindowInfo> ListVisibleWindows() => [];
        public bool TryFocusWindowAndVerify(nint hwnd, int timeoutMs = 400) => true;
    }

    private sealed class FakeLauncher : IAppLauncher
    {
        public List<string> LaunchedIds { get; } = [];
        public (bool Ok, string Message) LaunchRegistered(string shortcutId, AppConfig config)
        {
            var found = config.Apps.Any(a => a.Id == shortcutId);
            if (!found) return (false, "Não cadastrado");
            LaunchedIds.Add(shortcutId);
            return (true, "OK");
        }
        public (bool Ok, string Message) OpenSafeBrowserUrl(string urlOrQuery) => (true, "OK");
    }

    [Fact]
    public void AppLauncherPolicy_RejectsDangerousSchemesAndShellInterpreters()
    {
        Assert.True(AppLauncherPolicy.ValidateShortcutDefinition("url", "https://www.netflix.com").Valid);
        Assert.False(AppLauncherPolicy.ValidateShortcutDefinition("url", "javascript:alert(1)").Valid);
        Assert.False(AppLauncherPolicy.ValidateShortcutDefinition("url", "file:///C:/Windows/win.ini").Valid);
        Assert.False(AppLauncherPolicy.ValidateShortcutDefinition("app", @"C:\Windows\System32\cmd.exe").Valid);
        Assert.False(AppLauncherPolicy.ValidateShortcutDefinition("app", @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe").Valid);
        Assert.False(AppLauncherPolicy.ValidateShortcutDefinition("app", @"C:\Scripts\evil.bat").Valid);
        Assert.True(AppLauncherPolicy.ValidateShortcutDefinition("app", @"C:\Program Files\VideoLAN\VLC\vlc.exe").Valid);
    }

    [Fact]
    public void AppLauncherPolicy_NormalizesSafeBrowserUrlsAndSearchQueries()
    {
        var domain = AppLauncherPolicy.NormalizeBrowserNavigationTarget("youtube.com");
        Assert.True(domain.Valid);
        Assert.Equal("https://youtube.com/", domain.SafeUrl);

        var search = AppLauncherPolicy.NormalizeBrowserNavigationTarget("série nova 2026");
        Assert.True(search.Valid);
        Assert.StartsWith("https://www.google.com/search?q=", search.SafeUrl);

        var evil = AppLauncherPolicy.NormalizeBrowserNavigationTarget("javascript:void(0)");
        Assert.False(evil.Valid);
    }

    [Fact]
    public async Task MacroEngine_RunsRegisteredStepsOnly_AndRejectsUnknownId()
    {
        var input = new FakeInput();
        var launcher = new FakeLauncher();
        var engine = new MacroEngine(input, launcher);

        var cfg = new AppConfig
        {
            Apps = [new RegisteredAppShortcut { Id = "app-1", Name = "Netflix", Kind = "url", Target = "https://www.netflix.com" }],
            Macros =
            [
                new MacroDefinition
                {
                    Id = "macro-1",
                    Name = "Modo Cinema",
                    Steps =
                    [
                        new MacroStep { Type = "combo", Value = "win,d" },
                        new MacroStep { Type = "delay", DelayMs = 10 },
                        new MacroStep { Type = "app", Value = "app-1" },
                        new MacroStep { Type = "key", Value = "f11" }
                    ]
                }
            ]
        };

        var unknown = await engine.RunRegisteredAsync("nao-existe", cfg);
        Assert.False(unknown.Ok);

        var ok = await engine.RunRegisteredAsync("macro-1", cfg);
        Assert.True(ok.Ok);
        Assert.Equal(["combo:win+d", "key:f11"], input.Log);
        Assert.Equal(["app-1"], launcher.LaunchedIds);
    }

    [Fact]
    public async Task MacroEngine_CapsStepsAtMaxStepsPerMacro()
    {
        var input = new FakeInput();
        var launcher = new FakeLauncher();
        var engine = new MacroEngine(input, launcher);

        var cfg = new AppConfig
        {
            Macros =
            [
                new MacroDefinition
                {
                    Id = "m-big",
                    Name = "Grande",
                    Steps = Enumerable.Range(0, 25).Select(_ => new MacroStep { Type = "key", Value = "f5" }).ToList()
                }
            ]
        };

        var res = await engine.RunRegisteredAsync("m-big", cfg);
        Assert.True(res.Ok);
        Assert.Equal(MacroEngine.MaxStepsPerMacro, input.Log.Count);
    }
}
