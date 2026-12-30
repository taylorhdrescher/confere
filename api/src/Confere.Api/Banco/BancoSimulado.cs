using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using Confere.Api.Comum;
using Confere.Api.Integracao;
using Confere.Api.Lojas;
using Confere.Dominio.Devolucoes;
using Confere.Dominio.Med;
using Confere.Dominio.Pix;
using Confere.Dominio.Recebimentos;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Banco;

public sealed class OpcoesSimulador
{
    /// <summary>Onde o banco de mentira entrega os avisos (a própria API).</summary>
    public string UrlWebhook { get; set; } = "http://localhost:8092";
    /// <summary>Atraso base dos avisos, para a demo parecer um banco de verdade.</summary>
    public int AtrasoMs { get; set; } = 1200;
    /// <summary>Chance de mandar o mesmo aviso duas vezes (bancos fazem isso).</summary>
    public double ChanceDuplicata { get; set; } = 0.3;
    /// <summary>ISPB fictício do "Banco Exemplo".</summary>
    public string Ispb { get; set; } = "99999999";
}

public sealed record EntregaAgendada(long LojaId, string Corpo, TimeSpan Atraso);

/// <summary>Fila dos avisos que o banco de mentira vai entregar.</summary>
public sealed class FilaWebhooks(OpcoesSimulador opcoes, TimeProvider relogio)
{
    private readonly Channel<EntregaAgendada> _fila = Channel.CreateUnbounded<EntregaAgendada>();

    public ChannelReader<EntregaAgendada> Leitor => _fila.Reader;

    public string Agendar(long lojaId, string tipo, object dados, double fatorAtraso = 1)
    {
        var id = "evt_" + RandomNumberGenerator.GetHexString(24, lowercase: true);
        var corpo = Envelope.Montar(id, tipo, relogio.GetUtcNow(), dados);
        _fila.Writer.TryWrite(new EntregaAgendada(lojaId, corpo, TimeSpan.FromMilliseconds(opcoes.AtrasoMs * fatorAtraso)));
        return id;
    }
}

/// <summary>
/// Entrega os avisos por HTTP de verdade, assinados com o segredo da loja,
/// tentando de novo se falhar (1 s, 2 s, 4 s...). De propósito, às vezes
/// entrega o mesmo aviso duas vezes: o webhook precisa aguentar.
/// </summary>
public sealed partial class EntregadorWebhooks(
    FilaWebhooks fila, IServiceScopeFactory escopos, IHttpClientFactory http, OpcoesSimulador opcoes, TimeProvider relogio, ILogger<EntregadorWebhooks> log)
    : BackgroundService
{
    public const int TentativasMaximas = 5;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var entrega in fila.Leitor.ReadAllAsync(stoppingToken))
        {
            // Cada aviso no seu tempo, sem segurar os outros.
            _ = Task.Run(() => EntregarAsync(entrega, stoppingToken), stoppingToken);
        }
    }

    private async Task EntregarAsync(EntregaAgendada e, CancellationToken ct)
    {
        try
        {
            if (e.Atraso > TimeSpan.Zero) await Task.Delay(e.Atraso, ct);
            for (var tentativa = 1; tentativa <= TentativasMaximas; tentativa++)
            {
                if (await EnviarAsync(e, ct))
                {
                    if (Random.Shared.NextDouble() < opcoes.ChanceDuplicata) await EnviarAsync(e, ct);
                    return;
                }
                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, tentativa - 1)), ct);
            }
            Desistiu(log, e.LojaId);
        }
        catch (OperationCanceledException)
        {
            // desligando
        }
    }

    private async Task<bool> EnviarAsync(EntregaAgendada e, CancellationToken ct)
    {
        try
        {
            string segredo;
            Guid publicId;
            using (var escopo = escopos.CreateScope())
            {
                var db = escopo.ServiceProvider.GetRequiredService<AppDb>();
                var loja = await db.Lojas.AsNoTracking().FirstOrDefaultAsync(l => l.Id == e.LojaId, ct);
                if (loja is null) return true; // loja apagada (demo vencida): nada a entregar
                segredo = escopo.ServiceProvider.GetRequiredService<Protecao>().Decifrar(loja.SegredoWebhookCifrado);
                publicId = loja.PublicId;
            }
            using var pedido = new HttpRequestMessage(HttpMethod.Post, $"{opcoes.UrlWebhook.TrimEnd('/')}/api/webhooks/banco/{publicId}")
            {
                Content = new StringContent(e.Corpo, Encoding.UTF8, "application/json"),
            };
            pedido.Headers.Add("Confere-Assinatura", Protecao.Assinar(segredo, relogio.GetUtcNow().ToUnixTimeSeconds(), e.Corpo));
            using var resposta = await http.CreateClient("banco").SendAsync(pedido, ct);
            return resposta.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Banco de mentira desistiu de entregar um aviso para a loja {Loja}")]
    private static partial void Desistiu(ILogger logger, long loja);
}

/// <summary>
/// O "Banco Exemplo": um banco de mentira para a demonstração e os testes.
/// Responde aos pedidos da loja com avisos pelo webhook, como um banco de
/// verdade faria.
/// </summary>
public sealed class BancoSimulado(FilaWebhooks fila, OpcoesSimulador opcoes, TimeProvider relogio) : IBancoPix
{
    public Task<string> SolicitarDevolucaoAsync(Loja loja, Recebimento recebimento, Devolucao devolucao, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loja);
        ArgumentNullException.ThrowIfNull(recebimento);
        var id = Identificadores.NovoIdDevolucao(opcoes.Ispb, relogio.GetUtcNow());
        fila.Agendar(loja.Id, TiposEvento.DevolucaoConcluida, new DevolucaoDados(id, recebimento.EndToEndId, null), 1.5);
        return Task.FromResult(id);
    }

    public Task<string> ContestarMedAsync(Loja loja, CasoMed caso, Recebimento recebimento, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(loja);
        ArgumentNullException.ThrowIfNull(caso);
        ArgumentNullException.ThrowIfNull(recebimento);
        // Regra da brincadeira: com 3 tipos de prova ou mais, o banco aceita.
        var favoravel = caso.Evidencias.Select(e => e.Tipo).Distinct().Count() >= 3;
        fila.Agendar(loja.Id, TiposEvento.MedResultado, new MedDados(caso.IdNotificacao, recebimento.EndToEndId, null, null, favoravel), 4);
        return Task.FromResult("PROT-" + caso.IdNotificacao);
    }

    /// <summary>
    /// Um CPF fictício (com dígitos verificadores válidos) sempre igual para o
    /// mesmo nome: o "mesmo pagador" volta com o mesmo documento.
    /// </summary>
    public static string CpfFicticio(string nome)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes((nome ?? "").Trim().ToUpperInvariant()));
        var d = hash.Take(9).Select(b => b % 10).ToList();
        for (var k = 0; k < 2; k++)
        {
            var soma = d.Select((v, i) => v * (d.Count + 1 - i)).Sum();
            var resto = soma * 10 % 11;
            d.Add(resto == 10 ? 0 : resto);
        }
        return string.Concat(d);
    }
}
