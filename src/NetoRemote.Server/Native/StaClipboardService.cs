namespace NetoRemote.Server.Native;

/// <summary>
/// Acesso seguro à área de transferência do Windows em thread STA dedicada,
/// sem nunca registrar o texto copiado em logs.
/// </summary>
public sealed class StaClipboardService
{
    public Task SetTextAsync(string text)
    {
        return RunInStaAsync(() =>
        {
            try
            {
                if (string.IsNullOrEmpty(text))
                    Clipboard.Clear();
                else
                    Clipboard.SetDataObject(text, true, 5, 50);
            }
            catch
            {
                // Outro programa pode estar travando a área de transferência temporariamente
            }
            return true;
        });
    }

    public Task<string> GetTextAsync()
    {
        return RunInStaAsync(() =>
        {
            try
            {
                if (!Clipboard.ContainsText()) return string.Empty;
                var txt = Clipboard.GetText();
                return txt.Length > 16_384 ? txt[..16_384] : txt;
            }
            catch
            {
                return string.Empty;
            }
        });
    }

    private static Task<T> RunInStaAsync<T>(Func<T> func)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                tcs.TrySetResult(func());
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return tcs.Task;
    }
}
