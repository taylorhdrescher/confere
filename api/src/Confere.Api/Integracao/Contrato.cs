using System.Text.Json;
using System.Text.Json.Nodes;

namespace Confere.Api.Integracao;

/// <summary>
/// O formato dos avisos que o banco manda para o webhook. Valores em
/// centavos, datas em ISO 8601. O banco de mentira da demonstração manda
/// exatamente isto; um banco de verdade entraria por um adaptador que
/// traduz o formato dele para este.
/// </summary>
public static class TiposEvento
{
    public const string PixRecebido = "pix.recebido";
    public const string DevolucaoConcluida = "devolucao.concluida";
    public const string DevolucaoFalhou = "devolucao.falhou";
    public const string MedNotificacao = "med.notificacao";
    public const string MedBloqueio = "med.bloqueio";
    public const string MedDevolucao = "med.devolucao";
    public const string MedRejeitada = "med.rejeitada";
    public const string MedResultado = "med.contestacao_resultado";

    public static readonly IReadOnlySet<string> Todos = new HashSet<string>(StringComparer.Ordinal)
    {
        PixRecebido, DevolucaoConcluida, DevolucaoFalhou, MedNotificacao, MedBloqueio, MedDevolucao, MedRejeitada, MedResultado,
    };
}

public sealed record Envelope(string Id, string Tipo, DateTimeOffset OcorridoEm, JsonObject Dados)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public T Ler<T>() => Dados.Deserialize<T>(Json) ?? throw new JsonException("Aviso sem dados.");

    public static Envelope? Tentar(string corpo)
    {
        try
        {
            var e = JsonSerializer.Deserialize<Envelope>(corpo, Json);
            return e is { Id.Length: > 0 and <= 64, Tipo.Length: > 0 } && e.Dados is not null ? e : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string Montar(string id, string tipo, DateTimeOffset ocorridoEm, object dados) =>
        JsonSerializer.Serialize(new { id, tipo, ocorridoEm, dados }, Json);
}

/// <summary>
/// Quem pagou. O banco manda o documento inteiro; antes de guardar o aviso, o
/// Confere troca por mascarado + <see cref="DocumentoChave"/> (HMAC).
/// </summary>
public sealed record PagadorDados(string Nome, string Documento, string? Banco, string? DocumentoChave = null);

public sealed record PixRecebidoDados(string EndToEndId, string? Txid, long Valor, PagadorDados Pagador, DateTimeOffset RecebidoEm);

public sealed record DevolucaoDados(string IdDevolucao, string EndToEndId, string? Motivo);

public sealed record MedDados(string IdNotificacao, string EndToEndId, long? Valor, string? Motivo, bool? Favoravel);
