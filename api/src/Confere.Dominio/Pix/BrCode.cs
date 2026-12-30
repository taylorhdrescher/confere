using System.Globalization;
using System.Text;

namespace Confere.Dominio.Pix;

/// <summary>
/// O "Pix copia e cola" (BR Code): o texto que vira QR Code.
///
/// É o padrão EMV de QR Code de pagamento, com os campos do Pix definidos no
/// Manual de Padrões para Iniciação do Pix do Banco Central. Cada campo é
/// "ID (2 dígitos) + tamanho (2 dígitos) + valor", e o código termina com um
/// CRC16 de 4 dígitos hexadecimais que o app do banco confere antes de pagar.
///
/// Aqui geramos o QR "estático com valor e txid": a chave Pix da loja, o valor
/// exato e um identificador (txid) que volta no aviso do banco. É o txid que
/// permite saber de qual venda é cada Pix que caiu.
/// </summary>
public static class BrCode
{
    public const string GuiPix = "br.gov.bcb.pix";

    /// <summary>Monta o código. Nome até 25 e cidade até 15 caracteres, sem acento.</summary>
    public static string Gerar(string chave, string nomeRecebedor, string cidade, long valorCentavos, string txid)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chave);
        if (valorCentavos <= 0) throw new ArgumentOutOfRangeException(nameof(valorCentavos), "O valor precisa ser maior que zero.");
        if (!Identificadores.TxidValido(txid)) throw new ArgumentException("txid inválido.", nameof(txid));

        var conta = Campo("00", GuiPix) + Campo("01", chave.Trim());
        var sb = new StringBuilder()
            .Append(Campo("00", "01"))                       // versão do payload
            .Append(Campo("26", conta))                      // conta Pix do recebedor
            .Append(Campo("52", "0000"))                     // categoria (não informada)
            .Append(Campo("53", "986"))                      // moeda: real
            .Append(Campo("54", Valor(valorCentavos)))        // valor
            .Append(Campo("58", "BR"))
            .Append(Campo("59", Limpar(nomeRecebedor, 25)))
            .Append(Campo("60", Limpar(cidade, 15)))
            .Append(Campo("62", Campo("05", txid)))          // dados adicionais: txid
            .Append("6304");                                 // o CRC entra no próprio cálculo
        return sb.Append(Crc16(sb.ToString()).ToString("X4", CultureInfo.InvariantCulture)).ToString();
    }

    /// <summary>
    /// Lê um código e confere o CRC. Devolve null se o texto estiver
    /// quebrado, adulterado ou não for um Pix.
    /// </summary>
    public static DadosBrCode? Ler(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo)) return null;
        var texto = codigo.Trim();
        if (texto.Length < 8 || !texto[^8..^4].Equals("6304", StringComparison.Ordinal)) return null;

        var corpo = texto[..^4];
        if (!string.Equals(Crc16(corpo).ToString("X4", CultureInfo.InvariantCulture), texto[^4..], StringComparison.OrdinalIgnoreCase)) return null;

        var campos = Campos(texto[..^8]);
        if (campos is null || !campos.TryGetValue("26", out var contaBruta)) return null;
        var conta = Campos(contaBruta);
        if (conta is null || conta.GetValueOrDefault("00") is not { } gui || !gui.Equals(GuiPix, StringComparison.OrdinalIgnoreCase)) return null;
        if (conta.GetValueOrDefault("01") is not { Length: > 0 } chave) return null;

        long? valor = null;
        if (campos.TryGetValue("54", out var v))
        {
            if (!decimal.TryParse(v, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var reais) || reais <= 0) return null;
            valor = (long)Math.Round(reais * 100m, MidpointRounding.AwayFromZero);
        }
        string? txid = null;
        if (campos.TryGetValue("62", out var adicionais) && Campos(adicionais) is { } extra)
        {
            txid = extra.GetValueOrDefault("05");
        }
        return new DadosBrCode(chave, campos.GetValueOrDefault("59") ?? "", campos.GetValueOrDefault("60") ?? "", valor, txid);
    }

    /// <summary>
    /// CRC-16/CCITT-FALSE (polinômio 0x1021, valor inicial 0xFFFF), o que o
    /// Banco Central pede no BR Code.
    /// </summary>
    public static ushort Crc16(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.UTF8.GetBytes(texto))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
            }
        }
        return crc;
    }

    private static string Campo(string id, string valor)
    {
        if (valor.Length > 99) throw new ArgumentException($"Campo {id} passou de 99 caracteres.", nameof(valor));
        return id + valor.Length.ToString("00", CultureInfo.InvariantCulture) + valor;
    }

    private static string Valor(long centavos) => (centavos / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Sem acento e em maiúsculas: alguns apps de banco recusam o resto.</summary>
    internal static string Limpar(string texto, int maximo)
    {
        var semAcento = new StringBuilder();
        foreach (var c in (texto ?? "").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            semAcento.Append(char.IsLetterOrDigit(c) || c == ' ' ? c : ' ');
        }
        var limpo = string.Join(' ', semAcento.ToString().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (limpo.Length == 0) limpo = "LOJA";
        return limpo.Length <= maximo ? limpo : limpo[..maximo].TrimEnd();
    }

    private static Dictionary<string, string>? Campos(string texto)
    {
        var campos = new Dictionary<string, string>(StringComparer.Ordinal);
        var i = 0;
        while (i < texto.Length)
        {
            if (i + 4 > texto.Length) return null;
            var id = texto.Substring(i, 2);
            if (!int.TryParse(texto.AsSpan(i + 2, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var tamanho)) return null;
            if (i + 4 + tamanho > texto.Length) return null;
            campos[id] = texto.Substring(i + 4, tamanho);
            i += 4 + tamanho;
        }
        return campos;
    }
}

public sealed record DadosBrCode(string Chave, string NomeRecebedor, string Cidade, long? ValorCentavos, string? Txid);
