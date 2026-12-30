using Confere.Dominio.Pix;

namespace Confere.Dominio.Recebimentos;

/// <summary>Como o Pix chegou: por uma cobrança do caixa ou direto na chave.</summary>
public enum Origem
{
    Cobranca = 1,
    /// <summary>Pago na chave da loja, sem QR do caixa: alguém precisa dizer de qual venda é.</summary>
    Chave = 2,
}

public enum SituacaoDinheiro
{
    Disponivel = 1,
    /// <summary>O banco bloqueou parte ou tudo por suspeita de fraude (MED).</summary>
    Bloqueado = 2,
    ParcialmenteDevolvido = 3,
    Devolvido = 4,
}

/// <summary>
/// Um Pix que o BANCO avisou que entrou na conta da loja. É a única prova de
/// pagamento que o Confere aceita.
///
/// O dinheiro de um recebimento se divide em: livre, reservado para uma
/// devolução em andamento, bloqueado pelo MED e já devolvido. A soma nunca
/// passa do valor recebido.
/// </summary>
public sealed class Recebimento
{
    /// <summary>Pelas regras do Pix, a devolução pode ser pedida até 90 dias depois.</summary>
    public static readonly TimeSpan PrazoDevolucao = TimeSpan.FromDays(90);

    private Recebimento() { }

    public long Id { get; private set; }
    public long LojaId { get; private set; }
    public string EndToEndId { get; private set; } = "";
    /// <summary>O E2E em maiúsculas: o caixa digita do jeito que der, e a busca não pode depender de maiúscula/minúscula.</summary>
    public string CodigoBusca { get; private set; } = "";
    public string? Txid { get; private set; }
    public long ValorCentavos { get; private set; }
    public string PagadorNome { get; private set; } = "";
    /// <summary>CPF/CNPJ com o miolo escondido (***.456.789-**). O documento inteiro nunca é guardado.</summary>
    public string PagadorDocumento { get; private set; } = "";
    /// <summary>Impressão digital (HMAC) do documento do pagador: reconhece quem já pagou antes sem guardar o CPF.</summary>
    public string PagadorChave { get; private set; } = "";
    public string? PagadorBanco { get; private set; }
    public DateTimeOffset RecebidoEm { get; private set; }
    public DateTimeOffset RegistradoEm { get; private set; }
    public Origem Origem { get; private set; }
    public long? CobrancaId { get; private set; }
    public string? Venda { get; private set; }
    public long? AssociadoPorId { get; private set; }
    public DateTimeOffset? AssociadoEm { get; private set; }

    public long ReservadoCentavos { get; private set; }
    public long BloqueadoCentavos { get; private set; }
    public long DevolvidoCentavos { get; private set; }
    /// <summary>Controle de concorrência: duas devoluções ao mesmo tempo não passam juntas do valor.</summary>
    public int Versao { get; private set; }

    public long LivreCentavos => ValorCentavos - ReservadoCentavos - BloqueadoCentavos - DevolvidoCentavos;

    public SituacaoDinheiro Situacao => DevolvidoCentavos >= ValorCentavos ? SituacaoDinheiro.Devolvido
        : BloqueadoCentavos > 0 ? SituacaoDinheiro.Bloqueado
        : DevolvidoCentavos > 0 ? SituacaoDinheiro.ParcialmenteDevolvido
        : SituacaoDinheiro.Disponivel;

    /// <summary>Precisa de alguém dizer de qual venda é.</summary>
    public bool Solto => CobrancaId is null && Venda is null;

    public static Recebimento Novo(
        long lojaId, string endToEndId, string? txid, long valorCentavos, string pagadorNome, string pagadorDocumento,
        string pagadorChave, string? pagadorBanco, DateTimeOffset recebidoEm, DateTimeOffset agora)
    {
        if (!Identificadores.EndToEndValido(endToEndId)) throw new RegraException("EndToEndId inválido.");
        if (valorCentavos <= 0) throw new RegraException("Valor inválido.");
        return new Recebimento
        {
            LojaId = lojaId,
            EndToEndId = endToEndId,
            CodigoBusca = Identificadores.Normalizar(endToEndId),
            Txid = string.IsNullOrWhiteSpace(txid) ? null : txid,
            ValorCentavos = valorCentavos,
            PagadorNome = pagadorNome.Trim(),
            PagadorDocumento = pagadorDocumento,
            PagadorChave = pagadorChave,
            PagadorBanco = pagadorBanco,
            RecebidoEm = recebidoEm,
            RegistradoEm = agora,
            Origem = Origem.Chave,
        };
    }

    public void LigarCobranca(long cobrancaId)
    {
        CobrancaId = cobrancaId;
        Origem = Origem.Cobranca;
    }

    /// <summary>O caixa diz de qual venda é um Pix que caiu direto na chave.</summary>
    public void Associar(string venda, long usuarioId, DateTimeOffset agora)
    {
        if (CobrancaId is not null) throw new RegraException("Esse Pix já é de uma cobrança do caixa.");
        if (string.IsNullOrWhiteSpace(venda) || venda.Trim().Length > 140) throw new RegraException("Descreva a venda em até 140 caracteres.");
        Venda = venda.Trim();
        AssociadoPorId = usuarioId;
        AssociadoEm = agora;
    }

    /// <summary>Separa o valor de uma devolução que vai ser enviada ao banco.</summary>
    public void Reservar(long valorCentavos, DateTimeOffset agora)
    {
        if (valorCentavos <= 0) throw new RegraException("O valor da devolução precisa ser maior que zero.");
        if (agora - RecebidoEm > PrazoDevolucao) throw new RegraException("Passou de 90 dias: o Pix não aceita mais devolução por esta transação.");
        if (BloqueadoCentavos > 0) throw new RegraException("Esse Pix está bloqueado pelo MED. Resolva o caso antes de devolver.");
        if (valorCentavos > LivreCentavos) throw new RegraException($"Só dá para devolver até {Dinheiro.Formatar(LivreCentavos)} deste Pix.");
        ReservadoCentavos += valorCentavos;
        Versao++;
    }

    public void LiberarReserva(long valorCentavos)
    {
        ReservadoCentavos = Math.Max(0, ReservadoCentavos - valorCentavos);
        Versao++;
    }

    public void ConfirmarDevolucao(long valorCentavos)
    {
        ReservadoCentavos = Math.Max(0, ReservadoCentavos - valorCentavos);
        DevolvidoCentavos = Math.Min(ValorCentavos, DevolvidoCentavos + valorCentavos);
        Versao++;
    }

    /// <summary>Bloqueio cautelar do banco: bloqueia o que ainda estiver livre, no máximo o pedido.</summary>
    public long Bloquear(long valorCentavos)
    {
        var efetivo = Math.Clamp(valorCentavos, 0, LivreCentavos);
        BloqueadoCentavos += efetivo;
        Versao++;
        return efetivo;
    }

    public void Desbloquear()
    {
        BloqueadoCentavos = 0;
        Versao++;
    }

    /// <summary>O banco devolveu ao pagador pelo MED: sai do bloqueado (e, se faltar, do livre).</summary>
    public long DevolverPorMed(long valorCentavos)
    {
        var doBloqueado = Math.Min(valorCentavos, BloqueadoCentavos);
        var doLivre = Math.Min(valorCentavos - doBloqueado, LivreCentavos);
        BloqueadoCentavos -= doBloqueado;
        var total = doBloqueado + doLivre;
        DevolvidoCentavos += total;
        Versao++;
        return total;
    }

    /// <summary>Contestação ganha: o banco devolve à loja o que tinha saído pelo MED.</summary>
    public void EstornarMed(long valorCentavos)
    {
        DevolvidoCentavos = Math.Max(0, DevolvidoCentavos - valorCentavos);
        Versao++;
    }
}
