using Confere.Dominio.Recebimentos;

namespace Confere.Dominio.Med;

/// <summary>
/// Quanto tempo a loja tem para contestar uma devolução feita pelo MED.
/// Quando a regra mudar de novo, entra uma linha aqui (e no teste).
/// </summary>
public static class PrazosMed
{
    public sealed record Regra(DateOnly Desde, int Dias, string Fonte);

    public static readonly IReadOnlyList<Regra> Regras =
    [
        new(new DateOnly(2021, 11, 16), 30, "Regulamento do Pix (MED), prazo anterior de 30 dias"),
        new(new DateOnly(2026, 9, 1), 80, "Instrução Normativa BCB 766/2026: 80 dias a partir da devolução"),
    ];

    /// <summary>A regra que valia no dia da devolução.</summary>
    public static Regra Para(DateTimeOffset devolvidoEm)
    {
        var dia = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(devolvidoEm, Expediente.Fuso).DateTime);
        return Regras.Last(r => r.Desde <= dia);
    }

    /// <summary>Último instante para contestar: fim do último dia, no horário de Brasília.</summary>
    public static DateTimeOffset Limite(DateTimeOffset devolvidoEm)
    {
        var local = TimeZoneInfo.ConvertTime(devolvidoEm, Expediente.Fuso);
        var ultimoDia = local.Date.AddDays(Para(devolvidoEm).Dias);
        var fim = ultimoDia.AddDays(1).AddTicks(-1);
        return new DateTimeOffset(fim, Expediente.Fuso.GetUtcOffset(fim));
    }
}

public enum StatusMed
{
    /// <summary>O banco recebeu uma notificação de infração e está analisando (o valor pode estar bloqueado).</summary>
    EmAnalise = 1,
    /// <summary>O banco devolveu o dinheiro a quem disse que foi golpe. O prazo para contestar está correndo.</summary>
    Devolvido = 2,
    /// <summary>A loja contestou com as provas e espera a resposta.</summary>
    Contestado = 3,
    Encerrado = 4,
}

public enum ResultadoMed
{
    /// <summary>A notificação foi rejeitada ou a contestação aceita: o dinheiro fica (ou volta) com a loja.</summary>
    Favoravel = 1,
    /// <summary>A contestação foi negada.</summary>
    Desfavoravel = 2,
    /// <summary>O prazo para contestar passou sem contestação.</summary>
    PrazoEsgotado = 3,
}

public enum TipoEvidencia
{
    /// <summary>O que foi vendido: pedido, nota, cupom.</summary>
    Venda = 1,
    /// <summary>Como e quando o cliente levou: retirada no balcão, entrega com assinatura.</summary>
    Entrega = 2,
    /// <summary>Quem atendeu, câmera, horário.</summary>
    Atendimento = 3,
    /// <summary>Mensagens com o cliente.</summary>
    Conversa = 4,
    Outro = 5,
}

public sealed class EvidenciaMed
{
    private EvidenciaMed() { }

    public long Id { get; private set; }
    public long CasoMedId { get; private set; }
    public TipoEvidencia Tipo { get; private set; }
    public string Descricao { get; private set; } = "";
    public long CriadaPorId { get; private set; }
    public DateTimeOffset CriadaEm { get; private set; }

    internal static EvidenciaMed Nova(TipoEvidencia tipo, string descricao, long usuarioId, DateTimeOffset agora) =>
        new() { Tipo = tipo, Descricao = descricao, CriadaPorId = usuarioId, CriadaEm = agora };
}

/// <summary>
/// Um caso de MED (Mecanismo Especial de Devolução): alguém disse ao banco
/// que o Pix pago à loja foi golpe. Se o banco devolver o dinheiro, a loja
/// tem um prazo para contestar com provas de que a venda foi de verdade.
///
/// O golpe contra o lojista: o "cliente" paga, leva a mercadoria e depois
/// abre o MED dizendo que foi enganado.
/// </summary>
public sealed class CasoMed
{
    public const int EvidenciaMaxima = 1000;
    private readonly List<EvidenciaMed> _evidencias = [];

    private CasoMed() { }

    public long Id { get; private set; }
    public long LojaId { get; private set; }
    public long RecebimentoId { get; private set; }
    public string IdNotificacao { get; private set; } = "";
    public string Motivo { get; private set; } = "";
    public DateTimeOffset AbertoEm { get; private set; }
    public StatusMed Status { get; private set; }
    public ResultadoMed? Resultado { get; private set; }
    public long BloqueadoCentavos { get; private set; }
    public long DevolvidoCentavos { get; private set; }
    public DateTimeOffset? DevolvidoEm { get; private set; }
    public DateTimeOffset? PrazoContestacao { get; private set; }
    public DateTimeOffset? ContestadoEm { get; private set; }
    public long? ContestadoPorId { get; private set; }
    public DateTimeOffset? EncerradoEm { get; private set; }
    public IReadOnlyList<EvidenciaMed> Evidencias => _evidencias;

    public static CasoMed Abrir(Recebimento recebimento, string idNotificacao, string motivo, DateTimeOffset em)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        return new CasoMed
        {
            LojaId = recebimento.LojaId,
            RecebimentoId = recebimento.Id,
            IdNotificacao = idNotificacao,
            Motivo = string.IsNullOrWhiteSpace(motivo) ? "Suspeita de fraude" : motivo.Trim(),
            AbertoEm = em,
            Status = StatusMed.EmAnalise,
        };
    }

    public bool Aberto => Status != StatusMed.Encerrado;

    /// <summary>Contestado ou devolvido e com o prazo ainda correndo.</summary>
    public bool PodeContestar(DateTimeOffset agora) => Status == StatusMed.Devolvido && PrazoContestacao is { } p && agora <= p;

    public int? DiasParaContestar(DateTimeOffset agora)
    {
        if (Status != StatusMed.Devolvido || PrazoContestacao is not { } limite) return null;
        var hoje = TimeZoneInfo.ConvertTime(agora, Expediente.Fuso).Date;
        var fim = TimeZoneInfo.ConvertTime(limite, Expediente.Fuso).Date;
        return Math.Max(0, (fim - hoje).Days);
    }

    /// <summary>As provas mínimas para contestar: o que foi vendido e como foi entregue.</summary>
    public IReadOnlyList<TipoEvidencia> Faltando() =>
        new[] { TipoEvidencia.Venda, TipoEvidencia.Entrega }.Where(t => _evidencias.All(e => e.Tipo != t)).ToList();

    public void RegistrarBloqueio(Recebimento recebimento, long valorCentavos)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        if (Status != StatusMed.EmAnalise || BloqueadoCentavos > 0) return; // aviso repetido
        BloqueadoCentavos = recebimento.Bloquear(valorCentavos);
    }

    /// <summary>O banco rejeitou a notificação: desbloqueia e encerra a favor da loja.</summary>
    public void Rejeitar(Recebimento recebimento, DateTimeOffset em)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        if (Status != StatusMed.EmAnalise) return;
        recebimento.Desbloquear();
        BloqueadoCentavos = 0;
        Encerrar(ResultadoMed.Favoravel, em);
    }

    /// <summary>O banco devolveu ao pagador. Começa o prazo de contestação.</summary>
    public void RegistrarDevolucao(Recebimento recebimento, long valorCentavos, DateTimeOffset em)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        if (Status != StatusMed.EmAnalise) return;
        DevolvidoCentavos = recebimento.DevolverPorMed(valorCentavos);
        BloqueadoCentavos = 0;
        DevolvidoEm = em;
        PrazoContestacao = PrazosMed.Limite(em);
        Status = StatusMed.Devolvido;
    }

    public EvidenciaMed AdicionarEvidencia(TipoEvidencia tipo, string descricao, long usuarioId, DateTimeOffset agora)
    {
        if (!Aberto || Status == StatusMed.Contestado) throw new RegraException("O caso já foi contestado ou encerrado.");
        if (string.IsNullOrWhiteSpace(descricao) || descricao.Trim().Length > EvidenciaMaxima) throw new RegraException($"Descreva a prova em até {EvidenciaMaxima} caracteres.");
        var e = EvidenciaMed.Nova(tipo, descricao.Trim(), usuarioId, agora);
        _evidencias.Add(e);
        return e;
    }

    public void Contestar(long usuarioId, DateTimeOffset agora)
    {
        if (Status == StatusMed.EmAnalise) throw new RegraException("Ainda não houve devolução: espere a análise do banco.");
        if (Status != StatusMed.Devolvido) throw new RegraException("Esse caso já foi contestado ou encerrado.");
        if (!PodeContestar(agora)) throw new RegraException("O prazo para contestar já passou.");
        var faltando = Faltando();
        if (faltando.Count > 0) throw new RegraException("Junte as provas que faltam: " + string.Join(" e ", faltando.Select(Nome)) + ".");
        Status = StatusMed.Contestado;
        ContestadoEm = agora;
        ContestadoPorId = usuarioId;
    }

    /// <summary>Resposta do banco à contestação.</summary>
    public void RegistrarResultado(Recebimento recebimento, bool favoravel, DateTimeOffset em)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        if (Status != StatusMed.Contestado) return;
        if (favoravel) recebimento.EstornarMed(DevolvidoCentavos);
        Encerrar(favoravel ? ResultadoMed.Favoravel : ResultadoMed.Desfavoravel, em);
    }

    /// <summary>Fecha os casos devolvidos cujo prazo passou sem contestação.</summary>
    public bool EncerrarSePrazoPassou(DateTimeOffset agora)
    {
        if (Status != StatusMed.Devolvido || PrazoContestacao is not { } p || agora <= p) return false;
        Encerrar(ResultadoMed.PrazoEsgotado, agora);
        return true;
    }

    private void Encerrar(ResultadoMed resultado, DateTimeOffset em)
    {
        Status = StatusMed.Encerrado;
        Resultado = resultado;
        EncerradoEm = em;
    }

    public static string Nome(TipoEvidencia t) => t switch
    {
        TipoEvidencia.Venda => "o que foi vendido",
        TipoEvidencia.Entrega => "como foi entregue",
        TipoEvidencia.Atendimento => "quem atendeu",
        TipoEvidencia.Conversa => "a conversa com o cliente",
        _ => "outra prova",
    };
}
