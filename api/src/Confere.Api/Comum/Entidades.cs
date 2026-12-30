using Confere.Dominio.Alertas;
using Confere.Dominio.Recebimentos;

namespace Confere.Api.Comum;

/// <summary>Um alerta de possível golpe para o dono olhar.</summary>
public sealed class Alerta
{
    public long Id { get; set; }
    public long LojaId { get; set; }
    public CodigoAlerta Codigo { get; set; }
    public Gravidade Gravidade { get; set; }
    public string Mensagem { get; set; } = "";
    public long? RecebimentoId { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset? ResolvidoEm { get; set; }
    public long? ResolvidoPorId { get; set; }
    public string? Nota { get; set; }
}

/// <summary>Cada vez que um caixa conferiu um comprovante: fica a trilha.</summary>
public sealed class ConferenciaComprovante
{
    public long Id { get; set; }
    public long LojaId { get; set; }
    public long UsuarioId { get; set; }
    public string Codigo { get; set; } = "";
    public long? ValorInformadoCentavos { get; set; }
    public ResultadoConferencia Resultado { get; set; }
    public long? RecebimentoId { get; set; }
    public DateTimeOffset Em { get; set; }
}

public enum StatusEvento
{
    /// <summary>Aplicado.</summary>
    Processado = 1,
    /// <summary>Chegou antes do que ele depende (ex.: bloqueio antes da notificação). Tenta de novo.</summary>
    Aguardando = 2,
    /// <summary>Não deu para aplicar (dado inválido ou esperou demais).</summary>
    Falhou = 3,
    /// <summary>Tipo que não usamos.</summary>
    Ignorado = 4,
}

/// <summary>
/// Caixa de entrada dos avisos do banco (padrão "inbox"). Cada aviso tem um id
/// único: se o banco mandar o mesmo aviso duas vezes, a segunda só soma em
/// <see cref="Duplicatas"/> e não muda mais nada.
/// </summary>
public sealed class EventoBanco
{
    public long Id { get; set; }
    public long LojaId { get; set; }
    public string EventoId { get; set; } = "";
    public string Tipo { get; set; } = "";
    public string Corpo { get; set; } = "";
    public DateTimeOffset OcorridoEm { get; set; }
    public DateTimeOffset RecebidoEm { get; set; }
    public StatusEvento Status { get; set; }
    public int Tentativas { get; set; }
    public int Duplicatas { get; set; }
    public string? Erro { get; set; }
    public DateTimeOffset? ProcessadoEm { get; set; }
    /// <summary>Para achar rápido os eventos que esperam por um Pix.</summary>
    public string? EndToEndId { get; set; }
}
