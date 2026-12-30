using Confere.Dominio;

namespace Confere.Api.Lojas;

/// <summary>A loja (o "inquilino"): tudo no sistema pertence a uma.</summary>
public sealed class Loja
{
    public long Id { get; set; }
    /// <summary>Vai na URL do webhook. Não é segredo, mas não é sequencial.</summary>
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public string Nome { get; set; } = "";
    public string Cidade { get; set; } = "";
    public string ChavePix { get; set; } = "";
    public TimeOnly Abre { get; set; } = new(8, 0);
    public TimeOnly Fecha { get; set; } = new(20, 0);
    /// <summary>Até quanto o caixa devolve sem pedir ao dono. Zero: sempre pede.</summary>
    public long LimiteDevolucaoCaixaCentavos { get; set; }
    /// <summary>Segredo do webhook, cifrado (Data Protection). Nunca em texto puro no banco.</summary>
    public string SegredoWebhookCifrado { get; set; } = "";
    public DateTimeOffset SegredoTrocadoEm { get; set; }
    public bool Demo { get; set; }
    public DateTimeOffset CriadaEm { get; set; }
    public DateTimeOffset? ExpiraEm { get; set; }

    public Expediente Expediente => new(Abre, Fecha);
}

public sealed class Usuario
{
    public long Id { get; set; }
    public long LojaId { get; set; }
    public string Nome { get; set; } = "";
    public string Email { get; set; } = "";
    public string SenhaHash { get; set; } = "";
    public Papel Papel { get; set; }
    public bool Ativo { get; set; } = true;
    /// <summary>Muda ao trocar senha ou desligar: derruba as sessões antigas na hora.</summary>
    public int VersaoSessao { get; set; } = 1;
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset? UltimoAcesso { get; set; }
}
