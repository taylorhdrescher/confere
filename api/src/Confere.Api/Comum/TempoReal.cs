using Confere.Dominio;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Confere.Api.Comum;

/// <summary>
/// Canal em tempo real (SignalR) entre a API e as telas abertas da loja. O
/// caixa entra no grupo da loja; o dono entra também no grupo do dono, que
/// recebe alertas e casos de MED. Ninguém manda nada por aqui: só escuta.
/// </summary>
[Authorize(Policy = Seguranca.Logado)]
public sealed class LojaHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var u = UsuarioAtual.De(Context.User!);
        await Groups.AddToGroupAsync(Context.ConnectionId, Notificador.GrupoLoja(u.LojaId));
        if (u.Papel == Papel.Dono) await Groups.AddToGroupAsync(Context.ConnectionId, Notificador.GrupoDono(u.LojaId));
        await base.OnConnectedAsync();
    }
}

/// <summary>Manda os acontecimentos para as telas. Se ninguém estiver ouvindo, tudo bem.</summary>
public sealed class Notificador(IHubContext<LojaHub> hub)
{
    public static string GrupoLoja(long loja) => $"loja-{loja}";
    public static string GrupoDono(long loja) => $"dono-{loja}";

    public Task ParaLoja(long loja, string evento, object dados) => hub.Clients.Group(GrupoLoja(loja)).SendAsync(evento, dados);

    public Task ParaDono(long loja, string evento, object dados) => hub.Clients.Group(GrupoDono(loja)).SendAsync(evento, dados);
}
