using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace Confere.Api.Comum;

/// <summary>
/// Os segredos que a API guarda e os dados pessoais que ela evita guardar.
/// </summary>
public sealed class Protecao(IDataProtectionProvider provedor, IConfiguration config)
{
    private readonly IDataProtector _segredos = provedor.CreateProtector("Confere.SegredoWebhook.v1");
    private readonly byte[] _chavePagador = Encoding.UTF8.GetBytes(
        config["Confere:ChavePagador"] is { Length: >= 32 } c ? c : throw new InvalidOperationException("Configure Confere:ChavePagador com pelo menos 32 caracteres."));

    /// <summary>Um segredo novo de webhook: 32 bytes aleatórios.</summary>
    public static string NovoSegredo() => "whsec_" + Base64Url(RandomNumberGenerator.GetBytes(32));

    /// <summary>O segredo do webhook precisa voltar ao original (para conferir a assinatura), então é cifrado, não hash.</summary>
    public string Cifrar(string segredo) => _segredos.Protect(segredo);

    public string Decifrar(string cifrado) => _segredos.Unprotect(cifrado);

    /// <summary>
    /// "Impressão digital" do CPF/CNPJ de quem pagou: HMAC com uma chave da
    /// loja-servidor. Dá para saber se o mesmo pagador voltou, mas quem
    /// roubar o banco de dados não consegue recuperar o documento.
    /// </summary>
    public string ChavePagador(string documento)
    {
        var digitos = new string((documento ?? "").Where(char.IsAsciiDigit).ToArray());
        return Convert.ToHexStringLower(HMACSHA256.HashData(_chavePagador, Encoding.UTF8.GetBytes(digitos)));
    }

    /// <summary>CPF 123.456.789-09 vira ***.456.789-**; CNPJ mostra só o miolo.</summary>
    public static string Mascarar(string documento)
    {
        var d = new string((documento ?? "").Where(char.IsAsciiDigit).ToArray());
        return d.Length switch
        {
            11 => $"***.{d[3..6]}.{d[6..9]}-**",
            14 => $"**.***.{d[5..8]}/{d[8..12]}-**",
            _ => "***",
        };
    }

    /// <summary>Assinatura HMAC-SHA256 de um aviso: "t=&lt;unix&gt;,v1=&lt;hex&gt;" sobre "t.corpo".</summary>
    public static string Assinar(string segredo, long timestamp, string corpo)
    {
        ArgumentNullException.ThrowIfNull(segredo);
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(segredo), Encoding.UTF8.GetBytes($"{timestamp}.{corpo}"));
        return $"t={timestamp},v1={Convert.ToHexStringLower(mac)}";
    }

    /// <summary>
    /// Confere a assinatura em tempo constante (não dá para descobrir o
    /// segredo medindo quanto a comparação demora) e recusa aviso velho
    /// (proteção contra reenvio de um aviso capturado).
    /// </summary>
    public static bool AssinaturaValida(string segredo, string? cabecalho, string corpo, DateTimeOffset agora, TimeSpan tolerancia)
    {
        if (string.IsNullOrWhiteSpace(cabecalho)) return false;
        long? t = null;
        var assinaturas = new List<string>();
        foreach (var parte in cabecalho.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = parte.Split('=', 2);
            if (kv.Length != 2) continue;
            if (kv[0] == "t" && long.TryParse(kv[1], System.Globalization.CultureInfo.InvariantCulture, out var ts)) t = ts;
            if (kv[0] == "v1") assinaturas.Add(kv[1]);
        }
        if (t is null || assinaturas.Count == 0) return false;
        if ((agora - DateTimeOffset.FromUnixTimeSeconds(t.Value)).Duration() > tolerancia) return false;

        var esperado = Encoding.ASCII.GetBytes(Assinar(segredo, t.Value, corpo).Split("v1=")[1]);
        // Aceita mais de uma v1 (troca de segredo sem parar a integração).
        return assinaturas.Any(a => CryptographicOperations.FixedTimeEquals(esperado, Encoding.ASCII.GetBytes(a)));
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
