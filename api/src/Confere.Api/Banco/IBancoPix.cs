using Confere.Api.Lojas;
using Confere.Dominio.Devolucoes;
using Confere.Dominio.Med;
using Confere.Dominio.Recebimentos;

namespace Confere.Api.Banco;

/// <summary>
/// O que o Confere pede ao banco da loja. A resposta definitiva sempre
/// chega depois, pelo webhook (devolução concluída, resultado do MED).
/// Na demonstração quem responde é o <see cref="BancoSimulado"/>; um banco
/// de verdade seria outra implementação desta interface.
/// </summary>
public interface IBancoPix
{
    /// <summary>Pede a devolução pela própria transação. Devolve o id da devolução (começa com "D").</summary>
    Task<string> SolicitarDevolucaoAsync(Loja loja, Recebimento recebimento, Devolucao devolucao, CancellationToken ct);

    /// <summary>Envia a contestação de um MED com as provas. Devolve um protocolo.</summary>
    Task<string> ContestarMedAsync(Loja loja, CasoMed caso, Recebimento recebimento, CancellationToken ct);
}
