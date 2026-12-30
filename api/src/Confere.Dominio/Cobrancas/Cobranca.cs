using Confere.Dominio.Pix;
using Confere.Dominio.Recebimentos;

namespace Confere.Dominio.Cobrancas;

public enum StatusCobranca
{
    /// <summary>QR na tela, esperando o banco avisar.</summary>
    Aguardando = 1,
    /// <summary>O banco avisou que o valor certo entrou.</summary>
    Paga = 2,
    /// <summary>Entrou dinheiro com o txid, mas num valor diferente do cobrado.</summary>
    Divergente = 3,
    /// <summary>Passou do prazo sem pagamento.</summary>
    Expirada = 4,
    /// <summary>O caixa desistiu (cliente foi embora, valor errado).</summary>
    Cancelada = 5,
}

/// <summary>O resultado de casar um Pix recebido com a cobrança dele.</summary>
public enum Conciliacao
{
    /// <summary>Valor certo, cobrança em aberto.</summary>
    Confere = 1,
    /// <summary>Valor diferente do cobrado.</summary>
    ValorDiferente = 2,
    /// <summary>Pago depois do prazo ou depois de cancelada: o dinheiro entrou, mas é bom olhar.</summary>
    ForaDoPrazo = 3,
    /// <summary>A cobrança já tinha sido paga: este é um segundo Pix com o mesmo txid.</summary>
    Repetido = 4,
}

/// <summary>
/// Uma cobrança feita no caixa: valor, txid e o QR Code que o cliente paga.
/// A cobrança só vira "paga" quando o BANCO avisa; nada que o cliente mostre
/// na tela muda esse status.
/// </summary>
public sealed class Cobranca
{
    public static readonly TimeSpan ValidadePadrao = TimeSpan.FromMinutes(15);
    public const long ValorMaximoCentavos = 50_000_00; // R$ 50 mil por cobrança no caixa

    private Cobranca() { }

    public long Id { get; private set; }
    public long LojaId { get; private set; }
    public string Txid { get; private set; } = "";
    public long ValorCentavos { get; private set; }
    public string? Descricao { get; private set; }
    public long CriadaPorId { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }
    public DateTimeOffset ExpiraEm { get; private set; }
    public StatusCobranca Status { get; private set; }
    public long? RecebimentoId { get; private set; }
    public long? ValorRecebidoCentavos { get; private set; }
    public DateTimeOffset? PagaEm { get; private set; }
    public DateTimeOffset? CanceladaEm { get; private set; }

    public static Cobranca Nova(long lojaId, long valorCentavos, string? descricao, long usuarioId, DateTimeOffset agora, TimeSpan? validade = null)
    {
        if (valorCentavos <= 0) throw new RegraException("O valor precisa ser maior que zero.");
        if (valorCentavos > ValorMaximoCentavos) throw new RegraException($"O caixa cobra até {Dinheiro.Formatar(ValorMaximoCentavos)} por vez.");
        var prazo = validade ?? ValidadePadrao;
        if (prazo < TimeSpan.FromMinutes(1) || prazo > TimeSpan.FromHours(24)) throw new RegraException("A validade vai de 1 minuto a 24 horas.");
        return new Cobranca
        {
            LojaId = lojaId,
            Txid = Identificadores.NovoTxid(),
            ValorCentavos = valorCentavos,
            Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim(),
            CriadaPorId = usuarioId,
            CriadaEm = agora,
            ExpiraEm = agora + prazo,
            Status = StatusCobranca.Aguardando,
        };
    }

    /// <summary>Aguardando, mas o prazo já passou (o serviço de limpeza marca depois).</summary>
    public bool Vencida(DateTimeOffset agora) => Status == StatusCobranca.Aguardando && agora >= ExpiraEm;

    /// <summary>O status que a tela deve mostrar agora.</summary>
    public StatusCobranca StatusEm(DateTimeOffset agora) => Vencida(agora) ? StatusCobranca.Expirada : Status;

    public void Expirar(DateTimeOffset agora)
    {
        if (Vencida(agora)) Status = StatusCobranca.Expirada;
    }

    public void Cancelar(DateTimeOffset agora)
    {
        if (StatusEm(agora) != StatusCobranca.Aguardando) throw new RegraException("Só dá para cancelar cobrança que ainda está esperando o pagamento.");
        Status = StatusCobranca.Cancelada;
        CanceladaEm = agora;
    }

    /// <summary>
    /// Casa o Pix que o banco avisou com esta cobrança. Um segundo Pix com o
    /// mesmo txid não muda a cobrança: vira "repetido" e a loja decide se devolve.
    /// </summary>
    public Conciliacao Conciliar(Recebimento recebimento)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        if (recebimento.LojaId != LojaId || recebimento.Txid != Txid) throw new InvalidOperationException("Esse Pix não é desta cobrança.");
        if (RecebimentoId is not null || Status is StatusCobranca.Paga or StatusCobranca.Divergente) return Conciliacao.Repetido;

        var foraDoPrazo = Status == StatusCobranca.Cancelada || recebimento.RecebidoEm >= ExpiraEm;
        RecebimentoId = recebimento.Id;
        ValorRecebidoCentavos = recebimento.ValorCentavos;
        PagaEm = recebimento.RecebidoEm;
        if (recebimento.ValorCentavos != ValorCentavos)
        {
            Status = StatusCobranca.Divergente;
            return Conciliacao.ValorDiferente;
        }
        Status = StatusCobranca.Paga;
        return foraDoPrazo ? Conciliacao.ForaDoPrazo : Conciliacao.Confere;
    }
}
