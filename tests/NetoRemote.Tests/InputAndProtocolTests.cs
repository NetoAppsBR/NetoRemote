using NetoRemote.Core.Input;
using NetoRemote.Core.Protocol;
using Xunit;

namespace NetoRemote.Tests;

public sealed class InputAndProtocolTests
{
    private sealed class FakeInputInjector : IInputInjector
    {
        public List<string> Events { get; } = [];
        public void MoveMouseRelative(int dx, int dy) => Events.Add($"move:{dx},{dy}");
        public void MouseDown(MouseButtonKind button) => Events.Add($"mdown:{button}");
        public void MouseUp(MouseButtonKind button) => Events.Add($"mup:{button}");
        public void MouseClick(MouseButtonKind button) => Events.Add($"mclick:{button}");
        public void MouseScroll(int deltaY, int deltaX = 0) => Events.Add($"scroll:{deltaY},{deltaX}");
        public void SendUnicodeText(string text) => Events.Add($"text:{text}");
        public void KeyDown(string keyName) => Events.Add($"kdown:{keyName}");
        public void KeyUp(string keyName) => Events.Add($"kup:{keyName}");
        public void KeyPress(string keyName) => Events.Add($"kpress:{keyName}");
        public void KeyCombo(IReadOnlyList<string> keys) => Events.Add($"combo:{string.Join('+', keys)}");
        public WindowInfo? GetForegroundWindowInfo() => null;
        public WindowInfo? GetWindowUnderCursorInfo() => null;
        public bool IsForegroundWindowElevated() => false;
        public IReadOnlyList<WindowInfo> ListVisibleWindows() => [];
        public bool TryFocusWindowAndVerify(nint hwnd, int timeoutMs = 400) => true;
    }

    [Fact]
    public void InputStateTracker_ReleaseAll_ReleasesHeldButtonsAndKeysOnDisconnect()
    {
        var fake = new FakeInputInjector();
        var tracker = new InputStateTracker();

        tracker.MouseDown(MouseButtonKind.Left, fake);
        tracker.KeyDown("ctrl", fake);
        tracker.KeyDown("shift", fake);

        Assert.Single(tracker.HeldButtons);
        Assert.Equal(2, tracker.HeldKeys.Count);

        tracker.ReleaseAll(fake);

        Assert.Empty(tracker.HeldButtons);
        Assert.Empty(tracker.HeldKeys);
        Assert.Contains("mup:Left", fake.Events);
        Assert.Contains("kup:ctrl", fake.Events);
        Assert.Contains("kup:shift", fake.Events);
    }

    [Fact]
    public void TextDiffCalculator_HandlesAccentsEmojisAndAutocorrect()
    {
        var addEmoji = TextDiffCalculator.Compute("ação, você, é ", "ação, você, é 👍");
        Assert.Equal(0, addEmoji.Backspaces);
        Assert.Equal("👍", addEmoji.InsertText);

        var deleteEmoji = TextDiffCalculator.Compute("ação 👍", "ação ");
        Assert.Equal(1, deleteEmoji.Backspaces);
        Assert.Equal("", deleteEmoji.InsertText);

        var autocorrect = TextDiffCalculator.Compute("voce", "você");
        Assert.Equal(1, autocorrect.Backspaces);
        Assert.Equal("ê", autocorrect.InsertText);
    }

    [Fact]
    public void PhoneProtocol_ValidatesAllowedTypesAndRejectsOversizedOrUnknown()
    {
        var ok = PhoneProtocol.Parse("{\"type\":\"mouse_move\",\"dx\":10,\"dy\":-5}");
        Assert.True(ok.IsValid);
        Assert.Equal("mouse_move", ok.Type);
        Assert.Equal(10, ok.GetInt("dx"));
        Assert.Equal(-5, ok.GetInt("dy"));

        var unknown = PhoneProtocol.Parse("{\"type\":\"exec_shell\",\"cmd\":\"calc\"}");
        Assert.False(unknown.IsValid);

        var huge = "{\"type\":\"text_unicode\",\"text\":\"" + new string('a', 40_000) + "\"}";
        Assert.False(PhoneProtocol.Parse(huge).IsValid);
    }

    [Fact]
    public void ScrollAdapter_PassesThroughForBrowsersAndThrottlesForVlc()
    {
        var adapter = new ScrollAdapter();

        // Navegador recebe rolagem completa e imediata
        var browserScroll = adapter.Adapt(180, 0, "brave", 1000);
        Assert.Equal((180, 0), browserScroll);

        // No VLC, pequenos movimentos acumulam sem disparar ainda
        Assert.Equal((0, 0), adapter.Adapt(100, 0, "vlc", 1100));
        Assert.Equal((0, 0), adapter.Adapt(100, 0, "vlc", 1120));

        // Ao atingir o limiar (260), dispara exatamente 1 passo suave (+120)
        Assert.Equal((ScrollAdapter.WheelDelta, 0), adapter.Adapt(100, 0, "vlc", 1140));

        // Logo após (dentro do intervalo mínimo), não dispara novamente
        Assert.Equal((0, 0), adapter.Adapt(300, 0, "vlc", 1160));

        // Após o intervalo mínimo e invertendo direção, zera acumulador antigo e precisa atingir limiar negativo
        Assert.Equal((0, 0), adapter.Adapt(-150, 0, "vlc", 1300));
        Assert.Equal((-ScrollAdapter.WheelDelta, 0), adapter.Adapt(-150, 0, "vlc", 1320));
    }
}
