using Confere.Dominio.Pix;

namespace Confere.Dominio.Recebimentos;

public enum ResultadoConferencia
{
    /// <summary>Esse Pix entrou na conta e o valor bate.</summary>
    Confirmado = 1,
    /// <summary>O Pix existe, mas com outro valor: comprovante editado.</summary>
    ValorNaoConfere = 2,
    /// <summary>Nenhum Pix com esse código entrou: não entregue.</summary>
    NaoEncontrado = 3,
    /// <summary>Entrou, mas já foi devolvido ou está bloqueado.</summary>
    Indisponivel = 4,
    /// <summary>O texto digitado não parece um código de comprovante.</summary>
    CodigoInvalido = 5,
}

/// <summary>
/// "Conferir comprovante": o cliente mostra a tela do celular, o caixa digita
/// o código (ID da transação, o EndToEndId) e o Confere procura nos Pix que o
/// BANCO avisou. O comprovante em si nunca é prova; o aviso do banco é.
/// </summary>
public static class Conferencia
{
    /// <summary>Mínimo de caracteres do final do código: menos que isso daria falso positivo.</summary>
    public const int FinalMinimo = 8;

    public static bool CodigoAceitavel(string normalizado) =>
        normalizado.Length == 32 ? Identificadores.EndToEndValido(normalizado) : normalizado.Length is >= FinalMinimo and < 32;

    public static ResultadoConferencia Avaliar(string normalizado, long? valorDoComprovante, Recebimento? achado)
    {
        if (!CodigoAceitavel(normalizado)) return ResultadoConferencia.CodigoInvalido;
        if (achado is null) return ResultadoConferencia.NaoEncontrado;
        if (valorDoComprovante is { } v && v != achado.ValorCentavos) return ResultadoConferencia.ValorNaoConfere;
        if (achado.Situacao is SituacaoDinheiro.Devolvido or SituacaoDinheiro.Bloqueado) return ResultadoConferencia.Indisponivel;
        return ResultadoConferencia.Confirmado;
    }
}
