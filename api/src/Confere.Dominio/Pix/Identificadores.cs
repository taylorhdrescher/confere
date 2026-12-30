using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Confere.Dominio.Pix;

/// <summary>
/// Os identificadores do Pix.
///
/// - txid: criado pela loja, vai no QR Code e volta no aviso do banco. No QR
///   estático são até 25 letras e números.
/// - EndToEndId (E2E): criado pelo banco de quem paga, único no Pix inteiro,
///   aparece no comprovante. Formato: "E" + ISPB do banco (8 dígitos) +
///   data e hora UTC (aaaaMMddHHmm) + 11 letras ou números = 32 caracteres.
/// - Id da devolução: mesmo formato, começando com "D".
/// </summary>
public static partial class Identificadores
{
    private const string Alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    public static string NovoTxid() => Aleatorio(25);

    public static bool TxidValido(string? txid) => txid is not null && TxidRegex().IsMatch(txid);

    public static string NovoEndToEnd(string ispb, DateTimeOffset instante) => Novo('E', ispb, instante);

    public static string NovoIdDevolucao(string ispb, DateTimeOffset instante) => Novo('D', ispb, instante);

    public static bool EndToEndValido(string? e2e) => e2e is not null && E2ERegex().IsMatch(e2e);

    public static bool IdDevolucaoValido(string? id) => id is not null && DevolucaoRegex().IsMatch(id);

    /// <summary>
    /// O caixa digita o código do comprovante do jeito que der: com espaço,
    /// minúscula, só o final. Deixa só letras e números, em maiúsculas.
    /// </summary>
    public static string Normalizar(string? digitado) =>
        new((digitado ?? "").Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private static string Novo(char prefixo, string ispb, DateTimeOffset instante)
    {
        if (ispb is not { Length: 8 } || !ispb.All(char.IsAsciiDigit)) throw new ArgumentException("ISPB tem 8 dígitos.", nameof(ispb));
        return prefixo + ispb + instante.UtcDateTime.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture) + Aleatorio(11);
    }

    private static string Aleatorio(int tamanho) => RandomNumberGenerator.GetString(Alfabeto, tamanho);

    [GeneratedRegex("^[A-Za-z0-9]{1,25}$")]
    private static partial Regex TxidRegex();

    [GeneratedRegex("^E[0-9]{8}[0-9]{12}[A-Za-z0-9]{11}$")]
    private static partial Regex E2ERegex();

    [GeneratedRegex("^D[0-9]{8}[0-9]{12}[A-Za-z0-9]{11}$")]
    private static partial Regex DevolucaoRegex();
}
