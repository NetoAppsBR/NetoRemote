using NetoRemote.Core.Config;
using NetoRemote.Core.Input;

namespace NetoRemote.Core.Macros;

/// <summary>
/// Executa exclusivamente macros pré-cadastradas no painel (teclas, combos, esperas e apps cadastrados).
/// Nunca aceita comandos arbitrários vindos do celular.
/// </summary>
public sealed class MacroEngine
{
    public const int MaxStepsPerMacro = 20;
    public const int MaxStepDelayMs = 10_000;

    private readonly IInputInjector _input;
    private readonly IAppLauncher _launcher;

    public MacroEngine(IInputInjector input, IAppLauncher launcher)
    {
        _input = input;
        _launcher = launcher;
    }

    public async Task<(bool Ok, string Message)> RunRegisteredAsync(
        string macroId,
        AppConfig config,
        CancellationToken ct = default)
    {
        var macro = config.Macros.FirstOrDefault(m => string.Equals(m.Id, macroId, StringComparison.Ordinal));
        if (macro is null)
            return (false, "Macro não encontrada (somente macros cadastradas no painel podem ser executadas).");

        var steps = macro.Steps.Take(MaxStepsPerMacro).ToList();
        if (steps.Count == 0)
            return (false, $"Macro '{macro.Name}' não possui passos configurados.");

        foreach (var step in steps)
        {
            ct.ThrowIfCancellationRequested();
            var kind = (step.Type ?? "").Trim().ToLowerInvariant();
            switch (kind)
            {
                case "key":
                    if (!string.IsNullOrWhiteSpace(step.Value))
                        _input.KeyPress(step.Value.Trim());
                    break;

                case "combo":
                {
                    var keys = (step.Value ?? "")
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Take(5)
                        .ToList();
                    if (keys.Count > 0)
                        _input.KeyCombo(keys);
                    break;
                }

                case "delay":
                {
                    var ms = Math.Clamp(step.DelayMs > 0 ? step.DelayMs : ParseIntOrDefault(step.Value, 300), 10, MaxStepDelayMs);
                    await Task.Delay(ms, ct);
                    break;
                }

                case "app":
                    if (!string.IsNullOrWhiteSpace(step.Value))
                    {
                        var launchRes = _launcher.LaunchRegistered(step.Value.Trim(), config);
                        if (!launchRes.Ok)
                            return (false, $"Macro '{macro.Name}' parou: {launchRes.Message}");
                    }
                    break;
            }
        }

        return (true, $"Macro '{macro.Name}' executada.");
    }

    private static int ParseIntOrDefault(string? value, int fallback) =>
        int.TryParse(value, out var n) ? n : fallback;
}
