using System.Globalization;

namespace Confere.Dominio;

/// <summary>
/// Uma regra de negócio que não deixou a ação acontecer (vira 422 na API).
/// A mensagem é para a pessoa ler na tela.
/// </summary>
public sealed class RegraException : Exception
{
    public RegraException(string message) : base(message) { }
    public RegraException() { }
    public RegraException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Dinheiro é sempre em centavos (long): nada de float, nada de arredondar
/// errado R$ 0,10 + R$ 0,20.
/// </summary>
public static class Dinheiro
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static string Formatar(long centavos) => (centavos / 100m).ToString("C", PtBr);
}

/// <summary>Papéis de quem usa o sistema.</summary>
public enum Papel
{
    /// <summary>Vê tudo, aprova devoluções, cuida dos casos de MED.</summary>
    Dono = 1,
    /// <summary>Só a tela do caixa: cobrar, conferir, ver o que caiu hoje. Nunca vê saldo.</summary>
    Caixa = 2,
}

/// <summary>Horário da loja, para avisar de Pix alto fora do expediente.</summary>
public sealed record Expediente(TimeOnly Abre, TimeOnly Fecha)
{
    public static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public bool Aberto(DateTimeOffset instante)
    {
        var hora = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, Fuso).DateTime);
        // Loja que fecha depois da meia-noite (ex.: 18h às 2h).
        return Abre <= Fecha ? hora >= Abre && hora < Fecha : hora >= Abre || hora < Fecha;
    }
}
