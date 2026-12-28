namespace NetoRemote.Core.Input;

public enum MouseButtonKind
{
    Left,
    Right,
    Middle
}

public sealed record WindowInfo(nint Handle, string Title, string ProcessName, int ProcessId, bool IsElevated);

public interface IInputInjector
{
    void MoveMouseRelative(int dx, int dy);
    void MouseDown(MouseButtonKind button);
    void MouseUp(MouseButtonKind button);
    void MouseClick(MouseButtonKind button);
    void MouseScroll(int deltaY, int deltaX = 0);

    void SendUnicodeText(string text);
    void KeyDown(string keyName);
    void KeyUp(string keyName);
    void KeyPress(string keyName);
    void KeyCombo(IReadOnlyList<string> keys);

    WindowInfo? GetForegroundWindowInfo();
    WindowInfo? GetWindowUnderCursorInfo();
    bool IsForegroundWindowElevated();
    IReadOnlyList<WindowInfo> ListVisibleWindows();
    bool TryFocusWindowAndVerify(nint hwnd, int timeoutMs = 400);
}
