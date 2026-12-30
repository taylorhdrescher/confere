using Confere.Dominio.Recebimentos;

namespace Confere.Dominio.Devolucoes;

public enum StatusDevolucao
{
    /// <summary>O caixa pediu e passou do limite dele: espera o dono.</summary>
    AguardandoAprovacao = 1,
    /// <summary>Aprovada, pedida ao banco.</summary>
    Enviada = 2,
    /// <summary>O banco confirmou que o dinheiro voltou para quem pagou.</summary>
    Concluida = 3,
    /// <summary>O banco não conseguiu devolver (conta do pagador encerrada, por exemplo).</summary>
    Falhou = 4,
    /// <summary>O dono não aprovou.</summary>
    Recusada = 5,
}

/// <summary>
/// Uma devolução de Pix feita PELA PRÓPRIA TRANSAÇÃO.
///
/// Repare que não existe campo de "chave de destino": o dinheiro só pode
/// voltar para a conta de quem pagou. É isso que derruba o golpe do falso
/// estorno ("paguei errado, devolve para esta outra chave aqui").
/// </summary>
public sealed class Devolucao
{
    public const int MotivoMaximo = 140;

    private Devolucao() { }

    public long Id { get; private set; }
    public long LojaId { get; private set; }
    public long RecebimentoId { get; private set; }
    public long ValorCentavos { get; private set; }
    public string Motivo { get; private set; } = "";
    public long SolicitadaPorId { get; private set; }
    public DateTimeOffset SolicitadaEm { get; private set; }
    public StatusDevolucao Status { get; private set; }
    public long? DecididaPorId { get; private set; }
    public DateTimeOffset? DecididaEm { get; private set; }
    public string? MotivoRecusa { get; private set; }
    public string? IdDevolucao { get; private set; }
    public DateTimeOffset? ConcluidaEm { get; private set; }
    public string? Falha { get; private set; }

    public bool EmAndamento => Status is StatusDevolucao.AguardandoAprovacao or StatusDevolucao.Enviada;

    /// <summary>
    /// Pede a devolução e já separa o valor no recebimento. O dono devolve
    /// direto; o caixa devolve direto só até o limite que o dono definiu.
    /// </summary>
    public static Devolucao Solicitar(
        Recebimento recebimento, long valorCentavos, string motivo, long usuarioId, Papel papel, long limiteCaixaCentavos, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length > MotivoMaximo) throw new RegraException($"Conte o motivo em até {MotivoMaximo} caracteres.");
        recebimento.Reservar(valorCentavos, agora);
        var precisaDono = papel == Papel.Caixa && valorCentavos > limiteCaixaCentavos;
        return new Devolucao
        {
            LojaId = recebimento.LojaId,
            RecebimentoId = recebimento.Id,
            ValorCentavos = valorCentavos,
            Motivo = motivo.Trim(),
            SolicitadaPorId = usuarioId,
            SolicitadaEm = agora,
            Status = precisaDono ? StatusDevolucao.AguardandoAprovacao : StatusDevolucao.Enviada,
            DecididaPorId = precisaDono ? null : usuarioId,
            DecididaEm = precisaDono ? null : agora,
        };
    }

    public void Aprovar(long donoId, DateTimeOffset agora)
    {
        if (Status != StatusDevolucao.AguardandoAprovacao) throw new RegraException("Essa devolução não está esperando aprovação.");
        Status = StatusDevolucao.Enviada;
        DecididaPorId = donoId;
        DecididaEm = agora;
    }

    public void Recusar(Recebimento recebimento, long donoId, string motivo, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        if (Status != StatusDevolucao.AguardandoAprovacao) throw new RegraException("Essa devolução não está esperando aprovação.");
        if (string.IsNullOrWhiteSpace(motivo)) throw new RegraException("Diga por que não vai devolver.");
        recebimento.LiberarReserva(ValorCentavos);
        Status = StatusDevolucao.Recusada;
        DecididaPorId = donoId;
        DecididaEm = agora;
        MotivoRecusa = motivo.Trim();
    }

    /// <summary>O banco aceitou o pedido e deu um id para a devolução.</summary>
    public void RegistrarEnvio(string idDevolucao)
    {
        if (Status != StatusDevolucao.Enviada) throw new RegraException("A devolução não foi aprovada.");
        IdDevolucao = idDevolucao;
    }

    /// <summary>Aviso do banco: devolução concluída. Repetir o aviso não muda nada.</summary>
    public bool Concluir(Recebimento recebimento, DateTimeOffset em)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        if (Status == StatusDevolucao.Concluida) return false;
        if (Status != StatusDevolucao.Enviada) throw new RegraException("A devolução não estava enviada.");
        recebimento.ConfirmarDevolucao(ValorCentavos);
        Status = StatusDevolucao.Concluida;
        ConcluidaEm = em;
        return true;
    }

    /// <summary>Aviso do banco: não deu para devolver. O valor volta a ficar livre.</summary>
    public bool Falhar(Recebimento recebimento, string motivo)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        if (Status == StatusDevolucao.Falhou) return false;
        if (Status != StatusDevolucao.Enviada) throw new RegraException("A devolução não estava enviada.");
        recebimento.LiberarReserva(ValorCentavos);
        Status = StatusDevolucao.Falhou;
        Falha = motivo;
        return true;
    }
}
