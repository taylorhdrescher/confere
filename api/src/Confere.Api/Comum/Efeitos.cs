using Microsoft.EntityFrameworkCore;
using Confere.Dominio.Alertas;

namespace Confere.Api.Comum;

/// <summary>
/// Avisos para as telas que só podem sair DEPOIS que a mudança foi gravada
/// (senão a tela mostraria algo que talvez seja desfeito).
/// </summary>
public sealed class Efeitos
{
    private readonly List<Func<Task>> _pendentes = [];

    public void Depois(Func<Task> efeito) => _pendentes.Add(efeito);

    public void Descartar() => _pendentes.Clear();

    public async Task RodarAsync()
    {
        var lista = _pendentes.ToList();
        _pendentes.Clear();
        foreach (var efeito in lista)
        {
            try
            {
                await efeito();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Tela que caiu não pode desfazer o que já foi gravado.
            }
        }
    }
}

public sealed record AlertaSaida(long Id, CodigoAlerta Codigo, Gravidade Gravidade, string Mensagem, long? RecebimentoId, DateTimeOffset CriadoEm, DateTimeOffset? ResolvidoEm, string? Nota)
{
    public static AlertaSaida De(Alerta a) => new(a.Id, a.Codigo, a.Gravidade, a.Mensagem, a.RecebimentoId, a.CriadoEm, a.ResolvidoEm, a.Nota);
}

public sealed class AlertasServico(AppDb db, Notificador notificador, Efeitos efeitos, TimeProvider relogio)
{
    public void Criar(long lojaId, IEnumerable<NovoAlerta> novos, long? recebimentoId)
    {
        ArgumentNullException.ThrowIfNull(novos);
        foreach (var n in novos)
        {
            var a = new Alerta
            {
                LojaId = lojaId, Codigo = n.Codigo, Gravidade = n.Gravidade, Mensagem = n.Mensagem,
                RecebimentoId = recebimentoId, CriadoEm = relogio.GetUtcNow(),
            };
            db.Alertas.Add(a);
            efeitos.Depois(() => notificador.ParaDono(lojaId, "alerta", AlertaSaida.De(a)));
        }
    }
}

public static class Releitura
{
    /// <summary>
    /// Se outra pessoa (ou o aviso do banco) mudou o mesmo Pix no meio do
    /// caminho, relê tudo e tenta de novo: as regras do domínio conferem outra
    /// vez com os valores novos (ex.: quanto ainda dá para devolver).
    /// </summary>
    public static async Task<T> ComReleituraAsync<T>(this AppDb db, Efeitos efeitos, Func<Task<T>> acao)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(efeitos);
        ArgumentNullException.ThrowIfNull(acao);
        for (var vez = 1; ; vez++)
        {
            try
            {
                return await acao();
            }
            catch (DbUpdateConcurrencyException) when (vez < 3)
            {
                efeitos.Descartar();
                db.ChangeTracker.Clear();
                await Task.Delay(15 * vez);
            }
        }
    }
}
