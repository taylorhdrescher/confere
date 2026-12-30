using Confere.Dominio.Pix;
using Confere.Dominio.Recebimentos;

namespace Confere.Testes.Dominio;

/// <summary>Monta objetos de domínio para os testes, com um relógio fixo.</summary>
internal static class Fabrica
{
    public static readonly DateTimeOffset Agora = new(2027, 1, 15, 14, 30, 0, TimeSpan.FromHours(-3));

    public static Recebimento Pix(long centavos, DateTimeOffset? em = null, string pagador = "Maria Souza", string chave = "pagador-1", string? txid = null, long loja = 1)
    {
        var quando = em ?? Agora;
        return Recebimento.Novo(loja, Identificadores.NovoEndToEnd("12345678", quando), txid, centavos, pagador, "***.456.789-**", chave, "Banco Exemplo", quando, quando);
    }
}
