using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using NetoRemote.Core.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace NetoRemote.Server.Native;

/// <summary>
/// Implementação real de entrada Win32 via CsWin32 (SendInput, foco e detecção de janela elevada).
/// Nunca chamada em testes automatizados (que usam IInputInjector falso).
/// </summary>
public sealed class Win32InputInjector : IInputInjector
{
    private static readonly bool CurrentProcessIsElevated = CheckCurrentProcessElevated();

    public static bool IsCurrentProcessElevated => CurrentProcessIsElevated;

    public unsafe void MoveMouseRelative(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return;

        var input = new INPUT
        {
            type = INPUT_TYPE.INPUT_MOUSE,
            Anonymous = new INPUT._Anonymous_e__Union
            {
                mi = new MOUSEINPUT
                {
                    dx = dx,
                    dy = dy,
                    dwFlags = MOUSE_EVENT_FLAGS.MOUSEEVENTF_MOVE
                }
            }
        };

        PInvoke.SendInput(new ReadOnlySpan<INPUT>(&input, 1), sizeof(INPUT));
    }

    public unsafe void MouseDown(MouseButtonKind button)
    {
        var flag = button switch
        {
            MouseButtonKind.Left => MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTDOWN,
            MouseButtonKind.Right => MOUSE_EVENT_FLAGS.MOUSEEVENTF_RIGHTDOWN,
            MouseButtonKind.Middle => MOUSE_EVENT_FLAGS.MOUSEEVENTF_MIDDLEDOWN,
            _ => MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTDOWN
        };
        SendMouseFlag(flag);
    }

    public unsafe void MouseUp(MouseButtonKind button)
    {
        var flag = button switch
        {
            MouseButtonKind.Left => MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTUP,
            MouseButtonKind.Right => MOUSE_EVENT_FLAGS.MOUSEEVENTF_RIGHTUP,
            MouseButtonKind.Middle => MOUSE_EVENT_FLAGS.MOUSEEVENTF_MIDDLEUP,
            _ => MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTUP
        };
        SendMouseFlag(flag);
    }

    public void MouseClick(MouseButtonKind button)
    {
        MouseDown(button);
        MouseUp(button);
    }

    public unsafe void MouseScroll(int deltaY, int deltaX = 0)
    {
        var inputs = new List<INPUT>(2);
        if (deltaY != 0)
        {
            inputs.Add(new INPUT
            {
                type = INPUT_TYPE.INPUT_MOUSE,
                Anonymous = new INPUT._Anonymous_e__Union
                {
                    mi = new MOUSEINPUT
                    {
                        mouseData = unchecked((uint)deltaY),
                        dwFlags = MOUSE_EVENT_FLAGS.MOUSEEVENTF_WHEEL
                    }
                }
            });
        }
        if (deltaX != 0)
        {
            inputs.Add(new INPUT
            {
                type = INPUT_TYPE.INPUT_MOUSE,
                Anonymous = new INPUT._Anonymous_e__Union
                {
                    mi = new MOUSEINPUT
                    {
                        mouseData = unchecked((uint)deltaX),
                        dwFlags = MOUSE_EVENT_FLAGS.MOUSEEVENTF_HWHEEL
                    }
                }
            });
        }

        if (inputs.Count > 0)
        {
            var span = CollectionsMarshal.AsSpan(inputs);
            PInvoke.SendInput(span, sizeof(INPUT));
        }
    }

    public unsafe void SendUnicodeText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        // C# string já é UTF-16: cada char (incluindo surrogate pairs de emojis como 👍)
        // enviado em sequência com KEYEVENTF_UNICODE é reconstruído corretamente pelo Windows.
        var inputs = new List<INPUT>(text.Length * 2);
        foreach (var ch in text)
        {
            if (ch == '\r') continue;
            if (ch == '\n')
            {
                AppendVk(inputs, VIRTUAL_KEY.VK_RETURN, false);
                AppendVk(inputs, VIRTUAL_KEY.VK_RETURN, true);
                continue;
            }

            inputs.Add(new INPUT
            {
                type = INPUT_TYPE.INPUT_KEYBOARD,
                Anonymous = new INPUT._Anonymous_e__Union
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = ch,
                        dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE
                    }
                }
            });
            inputs.Add(new INPUT
            {
                type = INPUT_TYPE.INPUT_KEYBOARD,
                Anonymous = new INPUT._Anonymous_e__Union
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = ch,
                        dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_UNICODE | KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP
                    }
                }
            });
        }

        if (inputs.Count > 0)
        {
            var span = CollectionsMarshal.AsSpan(inputs);
            PInvoke.SendInput(span, sizeof(INPUT));
        }
    }

    public unsafe void KeyDown(string keyName)
    {
        if (!TryMapKey(keyName, out var vk)) return;
        var inputs = new List<INPUT>(1);
        AppendVk(inputs, vk, keyUp: false);
        PInvoke.SendInput(CollectionsMarshal.AsSpan(inputs), sizeof(INPUT));
    }

    public unsafe void KeyUp(string keyName)
    {
        if (!TryMapKey(keyName, out var vk)) return;
        var inputs = new List<INPUT>(1);
        AppendVk(inputs, vk, keyUp: true);
        PInvoke.SendInput(CollectionsMarshal.AsSpan(inputs), sizeof(INPUT));
    }

    public unsafe void KeyPress(string keyName)
    {
        if (!TryMapKey(keyName, out var vk)) return;
        var inputs = new List<INPUT>(2);
        AppendVk(inputs, vk, keyUp: false);
        AppendVk(inputs, vk, keyUp: true);
        PInvoke.SendInput(CollectionsMarshal.AsSpan(inputs), sizeof(INPUT));
    }

    public unsafe void KeyCombo(IReadOnlyList<string> keys)
    {
        var vks = new List<VIRTUAL_KEY>();
        foreach (var k in keys)
        {
            if (TryMapKey(k, out var vk))
                vks.Add(vk);
        }

        if (vks.Count == 0) return;

        var inputs = new List<INPUT>(vks.Count * 2);
        foreach (var vk in vks)
            AppendVk(inputs, vk, keyUp: false);
        for (var i = vks.Count - 1; i >= 0; i--)
            AppendVk(inputs, vks[i], keyUp: true);

        PInvoke.SendInput(CollectionsMarshal.AsSpan(inputs), sizeof(INPUT));
    }

    public unsafe WindowInfo? GetForegroundWindowInfo()
    {
        var hwnd = PInvoke.GetForegroundWindow();
        if (hwnd.IsNull) return null;
        return ReadWindowInfo(hwnd);
    }

    public unsafe WindowInfo? GetWindowUnderCursorInfo()
    {
        if (!PInvoke.GetCursorPos(out var pt))
            return GetForegroundWindowInfo();

        var hwnd = PInvoke.WindowFromPoint(pt);
        if (hwnd.IsNull)
            return GetForegroundWindowInfo();

        var root = PInvoke.GetAncestor(hwnd, GET_ANCESTOR_FLAGS.GA_ROOT);
        if (!root.IsNull)
            hwnd = root;

        return ReadWindowInfo(hwnd) ?? GetForegroundWindowInfo();
    }

    public bool IsForegroundWindowElevated()
    {
        if (CurrentProcessIsElevated)
            return false; // Se já somos elevados, UIPI não nos bloqueia

        var info = GetForegroundWindowInfo();
        return info?.IsElevated ?? false;
    }

    public unsafe IReadOnlyList<WindowInfo> ListVisibleWindows()
    {
        var result = new List<WindowInfo>();
        PInvoke.EnumWindows((hwnd, _) =>
        {
            if (!PInvoke.IsWindowVisible(hwnd))
                return true;

            var title = ReadWindowTitle(hwnd);
            if (string.IsNullOrWhiteSpace(title))
                return true;

            var info = ReadWindowInfo(hwnd, title);
            if (info is not null && !string.Equals(info.ProcessName, "NetoRemote", StringComparison.OrdinalIgnoreCase))
            {
                result.Add(info);
            }
            return true;
        }, default);

        return result;
    }

    public unsafe bool TryFocusWindowAndVerify(nint hwnd, int timeoutMs = 400)
    {
        if (hwnd == 0) return false;
        var target = new HWND(hwnd);

        PInvoke.ShowWindow(target, SHOW_WINDOW_CMD.SW_RESTORE);
        PInvoke.SetForegroundWindow(target);

        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            var fg = PInvoke.GetForegroundWindow();
            if ((nint)fg.Value == hwnd)
                return true;
            Thread.Sleep(25);
        }

        return (nint)PInvoke.GetForegroundWindow().Value == hwnd;
    }

    private unsafe void SendMouseFlag(MOUSE_EVENT_FLAGS flag)
    {
        var input = new INPUT
        {
            type = INPUT_TYPE.INPUT_MOUSE,
            Anonymous = new INPUT._Anonymous_e__Union
            {
                mi = new MOUSEINPUT { dwFlags = flag }
            }
        };
        PInvoke.SendInput(new ReadOnlySpan<INPUT>(&input, 1), sizeof(INPUT));
    }

    private static void AppendVk(List<INPUT> inputs, VIRTUAL_KEY vk, bool keyUp)
    {
        var flags = keyUp ? KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP : default;
        if (IsExtendedKey(vk))
            flags |= KEYBD_EVENT_FLAGS.KEYEVENTF_EXTENDEDKEY;

        inputs.Add(new INPUT
        {
            type = INPUT_TYPE.INPUT_KEYBOARD,
            Anonymous = new INPUT._Anonymous_e__Union
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    dwFlags = flags
                }
            }
        });
    }

    private static bool IsExtendedKey(VIRTUAL_KEY vk) => vk is
        VIRTUAL_KEY.VK_LEFT or VIRTUAL_KEY.VK_RIGHT or VIRTUAL_KEY.VK_UP or VIRTUAL_KEY.VK_DOWN or
        VIRTUAL_KEY.VK_HOME or VIRTUAL_KEY.VK_END or VIRTUAL_KEY.VK_PRIOR or VIRTUAL_KEY.VK_NEXT or
        VIRTUAL_KEY.VK_INSERT or VIRTUAL_KEY.VK_DELETE or VIRTUAL_KEY.VK_LWIN or VIRTUAL_KEY.VK_RWIN or
        VIRTUAL_KEY.VK_RCONTROL or VIRTUAL_KEY.VK_RMENU;

    private static unsafe WindowInfo? ReadWindowInfo(HWND hwnd, string? cachedTitle = null)
    {
        uint pid = 0;
        PInvoke.GetWindowThreadProcessId(hwnd, &pid);
        if (pid == 0) return null;

        var title = cachedTitle ?? ReadWindowTitle(hwnd);
        var procName = "";
        try
        {
            using var p = Process.GetProcessById((int)pid);
            procName = p.ProcessName;
        }
        catch { }

        var elevated = CheckProcessElevated(pid);
        return new WindowInfo((nint)hwnd.Value, title, procName, (int)pid, elevated);
    }

    private static unsafe string ReadWindowTitle(HWND hwnd)
    {
        var len = PInvoke.GetWindowTextLength(hwnd);
        if (len <= 0) return string.Empty;
        Span<char> buf = len < 512 ? stackalloc char[len + 1] : new char[len + 1];
        fixed (char* ptr = buf)
        {
            var copied = PInvoke.GetWindowText(hwnd, ptr, buf.Length);
            return copied > 0 ? new string(ptr, 0, copied) : string.Empty;
        }
    }

    private static unsafe bool CheckProcessElevated(uint pid)
    {
        var hProcess = PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess.IsNull)
        {
            // Se não conseguimos abrir nem com QUERY_LIMITED_INFORMATION, costuma ser processo protegido/elevado
            return Marshal.GetLastWin32Error() == 5; // ERROR_ACCESS_DENIED
        }

        try
        {
            HANDLE hToken = default;
            if (!PInvoke.OpenProcessToken(hProcess, TOKEN_ACCESS_MASK.TOKEN_QUERY, &hToken))
                return Marshal.GetLastWin32Error() == 5;

            try
            {
                TOKEN_ELEVATION elevation = default;
                uint returnLength = 0;
                if (PInvoke.GetTokenInformation(hToken, TOKEN_INFORMATION_CLASS.TokenElevation, &elevation, (uint)sizeof(TOKEN_ELEVATION), &returnLength))
                {
                    return elevation.TokenIsElevated != 0;
                }
                return false;
            }
            finally
            {
                PInvoke.CloseHandle(hToken);
            }
        }
        finally
        {
            PInvoke.CloseHandle(hProcess);
        }
    }

    private static bool CheckCurrentProcessElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    internal static bool TryMapKey(string keyName, out VIRTUAL_KEY vk)
    {
        vk = default;
        if (string.IsNullOrWhiteSpace(keyName)) return false;

        var k = keyName.Trim().ToLowerInvariant();
        vk = k switch
        {
            "ctrl" or "control" => VIRTUAL_KEY.VK_CONTROL,
            "alt" or "menu" => VIRTUAL_KEY.VK_MENU,
            "shift" => VIRTUAL_KEY.VK_SHIFT,
            "win" or "meta" or "super" => VIRTUAL_KEY.VK_LWIN,
            "esc" or "escape" => VIRTUAL_KEY.VK_ESCAPE,
            "tab" => VIRTUAL_KEY.VK_TAB,
            "enter" or "return" => VIRTUAL_KEY.VK_RETURN,
            "backspace" or "back" => VIRTUAL_KEY.VK_BACK,
            "delete" or "del" => VIRTUAL_KEY.VK_DELETE,
            "space" or " " => VIRTUAL_KEY.VK_SPACE,
            "up" or "arrowup" => VIRTUAL_KEY.VK_UP,
            "down" or "arrowdown" => VIRTUAL_KEY.VK_DOWN,
            "left" or "arrowleft" => VIRTUAL_KEY.VK_LEFT,
            "right" or "arrowright" => VIRTUAL_KEY.VK_RIGHT,
            "home" => VIRTUAL_KEY.VK_HOME,
            "end" => VIRTUAL_KEY.VK_END,
            "pageup" or "pgup" => VIRTUAL_KEY.VK_PRIOR,
            "pagedown" or "pgdn" => VIRTUAL_KEY.VK_NEXT,
            "f1" => VIRTUAL_KEY.VK_F1,
            "f2" => VIRTUAL_KEY.VK_F2,
            "f3" => VIRTUAL_KEY.VK_F3,
            "f4" => VIRTUAL_KEY.VK_F4,
            "f5" => VIRTUAL_KEY.VK_F5,
            "f6" => VIRTUAL_KEY.VK_F6,
            "f7" => VIRTUAL_KEY.VK_F7,
            "f8" => VIRTUAL_KEY.VK_F8,
            "f9" => VIRTUAL_KEY.VK_F9,
            "f10" => VIRTUAL_KEY.VK_F10,
            "f11" => VIRTUAL_KEY.VK_F11,
            "f12" => VIRTUAL_KEY.VK_F12,
            "media_play_pause" => VIRTUAL_KEY.VK_MEDIA_PLAY_PAUSE,
            "media_next" => VIRTUAL_KEY.VK_MEDIA_NEXT_TRACK,
            "media_prev" => VIRTUAL_KEY.VK_MEDIA_PREV_TRACK,
            "media_stop" => VIRTUAL_KEY.VK_MEDIA_STOP,
            "volume_up" => VIRTUAL_KEY.VK_VOLUME_UP,
            "volume_down" => VIRTUAL_KEY.VK_VOLUME_DOWN,
            "volume_mute" => VIRTUAL_KEY.VK_VOLUME_MUTE,
            "browser_back" => VIRTUAL_KEY.VK_BROWSER_BACK,
            "browser_forward" => VIRTUAL_KEY.VK_BROWSER_FORWARD,
            "browser_refresh" => VIRTUAL_KEY.VK_BROWSER_REFRESH,
            "b" => VIRTUAL_KEY.VK_B,
            "c" => VIRTUAL_KEY.VK_C,
            "d" => VIRTUAL_KEY.VK_D,
            "f" => VIRTUAL_KEY.VK_F,
            "j" => VIRTUAL_KEY.VK_J,
            "k" => VIRTUAL_KEY.VK_K,
            "l" => VIRTUAL_KEY.VK_L,
            "m" => VIRTUAL_KEY.VK_M,
            "n" => VIRTUAL_KEY.VK_N,
            "p" => VIRTUAL_KEY.VK_P,
            "r" => VIRTUAL_KEY.VK_R,
            "s" => VIRTUAL_KEY.VK_S,
            "t" => VIRTUAL_KEY.VK_T,
            "v" => VIRTUAL_KEY.VK_V,
            "w" => VIRTUAL_KEY.VK_W,
            "x" => VIRTUAL_KEY.VK_X,
            "z" => VIRTUAL_KEY.VK_Z,
            _ => MapSingleAlphaNum(k)
        };

        return vk != default;
    }

    private static VIRTUAL_KEY MapSingleAlphaNum(string k)
    {
        if (k.Length == 1)
        {
            var ch = char.ToUpperInvariant(k[0]);
            if (ch >= 'A' && ch <= 'Z')
                return (VIRTUAL_KEY)ch;
            if (ch >= '0' && ch <= '9')
                return (VIRTUAL_KEY)ch;
        }
        return default;
    }
}
