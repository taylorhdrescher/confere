using Confere.Dominio.Cobrancas;
using Confere.Dominio.Recebimentos;

namespace Confere.Dominio.Alertas;

public enum CodigoAlerta
{
    /// <summary>Pix de centavos e, logo depois, um valor alto do mesmo pagador: teste de conta roubada.</summary>
    PixDeTeste = 1,
    /// <summary>Esse pagador já teve um caso de MED nesta loja.</summary>
    PagadorComMed = 2,
    /// <summary>Pediram devolução minutos depois de pagar: roteiro do falso estorno.</summary>
    EstornoRapido = 3,
    /// <summary>Entrou um valor diferente do cobrado.</summary>
    ValorDiferente = 4,
    /// <summary>Pix alto fora do horário da loja.</summary>
    ForaDoHorario = 5,
    /// <summary>O caixa conferiu um comprovante que não existe: quase certamente comprovante falso.</summary>
    ComprovanteFalso = 6,
    /// <summary>Segundo Pix para a mesma cobrança.</summary>
    PixRepetido = 7,
    /// <summary>Pago depois de cancelada ou vencida.</summary>
    PagoForaDoPrazo = 8,
    /// <summary>O banco abriu um MED.</summary>
    MedAberto = 9,
}

public enum Gravidade
{
    Informacao = 1,
    Atencao = 2,
    Perigo = 3,
}

public sealed record NovoAlerta(CodigoAlerta Codigo, Gravidade Gravidade, string Mensagem);

/// <summary>
/// Os padrões de golpe que o Confere reconhece. São funções puras: recebem o
/// que aconteceu e devolvem os alertas, sem banco de dados no meio.
/// </summary>
public static class DetectorAlertas
{
    public const long ValorDeTesteMaximo = 1_00;          // até R$ 1,00
    public const long ValorAltoDepoisDoTeste = 100_00;    // a partir de R$ 100,00
    public static readonly TimeSpan JanelaDoTeste = TimeSpan.FromHours(1);
    public const long ValorAltoForaDoHorario = 300_00;
    public static readonly TimeSpan EstornoRapidoAte = TimeSpan.FromMinutes(30);

    /// <param name="anterioresDoPagador">Pix do mesmo pagador nesta loja nas últimas horas (sem o novo).</param>
    public static IReadOnlyList<NovoAlerta> AoReceber(
        Recebimento novo, IReadOnlyCollection<Recebimento> anterioresDoPagador, bool pagadorTeveMed,
        Conciliacao? conciliacao, Cobranca? cobranca, Expediente? expediente)
    {
        ArgumentNullException.ThrowIfNull(novo);
        ArgumentNullException.ThrowIfNull(anterioresDoPagador);
        var alertas = new List<NovoAlerta>();
        var valor = Dinheiro.Formatar(novo.ValorCentavos);

        if (novo.ValorCentavos >= ValorAltoDepoisDoTeste &&
            anterioresDoPagador.FirstOrDefault(a => a.ValorCentavos <= ValorDeTesteMaximo && novo.RecebidoEm - a.RecebidoEm is var d && d >= TimeSpan.Zero && d <= JanelaDoTeste) is { } teste)
        {
            alertas.Add(new(CodigoAlerta.PixDeTeste, Gravidade.Perigo,
                $"{novo.PagadorNome} mandou {Dinheiro.Formatar(teste.ValorCentavos)} e, minutos depois, {valor}. Pix de teste antes de um valor alto é o jeito de quem confere se uma conta roubada funciona. Segure a entrega e confirme a identidade."));
        }

        if (pagadorTeveMed)
        {
            alertas.Add(new(CodigoAlerta.PagadorComMed, Gravidade.Perigo,
                $"{novo.PagadorNome} já teve um Pix contestado (MED) nesta loja. Antes de entregar, junte as provas da venda."));
        }

        switch (conciliacao)
        {
            case Conciliacao.ValorDiferente when cobranca is not null:
                alertas.Add(new(CodigoAlerta.ValorDiferente, Gravidade.Atencao,
                    $"A cobrança era de {Dinheiro.Formatar(cobranca.ValorCentavos)} e entrou {valor}. Confira antes de liberar."));
                break;
            case Conciliacao.Repetido:
                alertas.Add(new(CodigoAlerta.PixRepetido, Gravidade.Atencao,
                    $"Entrou um segundo Pix de {valor} para uma cobrança que já estava paga. Se foi engano do cliente, devolva pela própria transação."));
                break;
            case Conciliacao.ForaDoPrazo:
                alertas.Add(new(CodigoAlerta.PagoForaDoPrazo, Gravidade.Informacao,
                    $"Entrou {valor} numa cobrança que já tinha vencido ou sido cancelada. O dinheiro está na conta; veja se a venda aconteceu."));
                break;
            case null:
            case Conciliacao.Confere:
            default:
                break;
        }

        if (expediente is not null && novo.ValorCentavos >= ValorAltoForaDoHorario && !expediente.Aberto(novo.RecebidoEm))
        {
            alertas.Add(new(CodigoAlerta.ForaDoHorario, Gravidade.Atencao,
                $"Pix de {valor} fora do horário da loja. Se ninguém vendeu nada agora, desconfie."));
        }
        return alertas;
    }

    public static NovoAlerta? AoPedirDevolucao(Recebimento recebimento, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(recebimento);
        if (agora - recebimento.RecebidoEm > EstornoRapidoAte) return null;
        return new(CodigoAlerta.EstornoRapido, Gravidade.Atencao,
            $"Pediram para devolver {Dinheiro.Formatar(recebimento.ValorCentavos)} poucos minutos depois de pagar. O golpe do falso estorno começa assim: devolva só pela própria transação, nunca para outra chave.");
    }

    public static NovoAlerta ComprovanteNaoEncontrado(string codigo, string caixa) =>
        new(CodigoAlerta.ComprovanteFalso, Gravidade.Perigo,
            $"{caixa} conferiu um comprovante com o código {Resumir(codigo)} e esse Pix não entrou na conta. Pode ser comprovante falso.");

    public static NovoAlerta MedAberto(Recebimento recebimento) =>
        new(CodigoAlerta.MedAberto, Gravidade.Perigo,
            $"O banco abriu um MED para o Pix de {Dinheiro.Formatar(recebimento.ValorCentavos)} de {recebimento.PagadorNome}. Junte as provas da venda.");

    private static string Resumir(string codigo) => codigo.Length <= 12 ? codigo : "…" + codigo[^10..];
}
