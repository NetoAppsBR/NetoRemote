namespace NetoRemote.Core.Security;

public interface ISecretProtector
{
    string Protect(string plainText);
    string? Unprotect(string? protectedBase64);
}

/// <summary>
/// Implementação em memória para testes automatizados (nunca usada em produção).
/// </summary>
public sealed class InMemorySecretProtector : ISecretProtector
{
    public string Protect(string plainText) =>
        Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("MEM:" + plainText));

    public string? Unprotect(string? protectedBase64)
    {
        if (string.IsNullOrWhiteSpace(protectedBase64))
            return null;
        try
        {
            var decoded = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(protectedBase64));
            return decoded.StartsWith("MEM:", StringComparison.Ordinal) ? decoded[4..] : null;
        }
        catch
        {
            return null;
        }
    }
}
