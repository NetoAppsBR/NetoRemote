namespace NetoRemote.Core.Input;

/// <summary>
/// Rastreia botões do mouse e teclas mantidas pressionadas por sessão.
/// Ao desconectar (ou pausar o controle), solta automaticamente tudo para nunca deixar
/// botão ou tecla presos no Windows.
/// </summary>
public sealed class InputStateTracker
{
    private readonly object _lock = new();
    private readonly HashSet<MouseButtonKind> _heldButtons = [];
    private readonly HashSet<string> _heldKeys = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<MouseButtonKind> HeldButtons
    {
        get { lock (_lock) return _heldButtons.ToArray(); }
    }

    public IReadOnlyCollection<string> HeldKeys
    {
        get { lock (_lock) return _heldKeys.ToArray(); }
    }

    public void MouseDown(MouseButtonKind button, IInputInjector injector)
    {
        lock (_lock) _heldButtons.Add(button);
        injector.MouseDown(button);
    }

    public void MouseUp(MouseButtonKind button, IInputInjector injector)
    {
        lock (_lock) _heldButtons.Remove(button);
        injector.MouseUp(button);
    }

    public void KeyDown(string keyName, IInputInjector injector)
    {
        if (string.IsNullOrWhiteSpace(keyName)) return;
        lock (_lock) _heldKeys.Add(keyName);
        injector.KeyDown(keyName);
    }

    public void KeyUp(string keyName, IInputInjector injector)
    {
        if (string.IsNullOrWhiteSpace(keyName)) return;
        lock (_lock) _heldKeys.Remove(keyName);
        injector.KeyUp(keyName);
    }

    public void ReleaseAll(IInputInjector injector)
    {
        MouseButtonKind[] buttons;
        string[] keys;
        lock (_lock)
        {
            buttons = _heldButtons.ToArray();
            keys = _heldKeys.ToArray();
            _heldButtons.Clear();
            _heldKeys.Clear();
        }

        foreach (var btn in buttons)
        {
            try { injector.MouseUp(btn); } catch { }
        }

        foreach (var key in keys)
        {
            try { injector.KeyUp(key); } catch { }
        }
    }
}
