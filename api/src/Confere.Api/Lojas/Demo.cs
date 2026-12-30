using System.Security.Cryptography;
using Confere.Api.Banco;
using Confere.Api.Comum;
using Confere.Api.Integracao;
using Confere.Dominio;
using Confere.Dominio.Alertas;
using Confere.Dominio.Cobrancas;
using Confere.Dominio.Devolucoes;
using Confere.Dominio.Med;
using Confere.Dominio.Pix;
using Confere.Dominio.Recebimentos;
using Microsoft.AspNetCore.Identity;

namespace Confere.Api.Lojas;

public sealed record DemoEntrada(Papel? Papel);

/// <summary>
/// Monta uma loja de mentira, o "Empório Boa Vista", com 30 dias de
/// movimento, para quem visita o portfólio ver tudo funcionando. Todos os
/// nomes e documentos são inventados. A loja some sozinha em 48 horas.
/// </summary>
public sealed class Demo(AppDb db, ContextoLoja contexto, IPasswordHasher<Usuario> hasher, Protecao protecao, OpcoesSimulador opcoes, TimeProvider relogio)
{
    public static readonly TimeSpan Duracao = TimeSpan.FromHours(48);

    // Para a classe do histórico (aninhada) alcançar as dependências.
    private readonly AppDb _db = db;
    private readonly Protecao _protecao = protecao;
    private readonly OpcoesSimulador _opcoes = opcoes;

    private static readonly string[] Clientes =
    [
        "Ana Paula Ferreira", "Bruno Tavares", "Carla Menezes", "Diego Amaral", "Elaine Rocha", "Fábio Lacerda", "Gabriela Pires",
        "Henrique Couto", "Isabela Moura", "João Vitor Prado", "Karina Leme", "Lucas Barreto", "Mariana Assis", "Nelson Fagundes",
        "Otávio Rezende", "Patrícia Vilela", "Rafael Quintana", "Sabrina Teles", "Tiago Montanari", "Vanessa Duarte Lins",
        "Wagner Siqueira", "Yasmin Coelho", "Rita de Cássia Moraes", "Sérgio Bastos", "Luana Peixoto", "Marcelo Arantes",
        "Débora Sampaio", "Felipe Antunes", "Juliana Brito", "Paulo Henrique Dias",
    ];

    private static readonly (string Item, long Min, long Max)[] Produtos =
    [
        ("Pão de fermentação natural", 1800, 3200), ("Queijo canastra meia cura", 6500, 14000), ("Café especial 250 g", 3900, 6900),
        ("Cesta de café da manhã", 12000, 26000), ("Azeite português 500 ml", 4500, 8900), ("Vinho tinto", 5900, 18900),
        ("Frios fatiados", 2200, 5800), ("Doces da casa", 900, 3400), ("Mercearia", 1500, 9800), ("Kit presente", 15000, 32000),
    ];

    public async Task<Usuario> CriarAsync(Papel papel, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var marca = RandomNumberGenerator.GetHexString(8, lowercase: true);
        var loja = new Loja
        {
            Nome = "Empório Boa Vista", Cidade = "Campinas", ChavePix = Guid.NewGuid().ToString(),
            Abre = new TimeOnly(8, 0), Fecha = new TimeOnly(20, 0), LimiteDevolucaoCaixaCentavos = 50_00,
            SegredoWebhookCifrado = _protecao.Cifrar(Protecao.NovoSegredo()), SegredoTrocadoEm = agora,
            Demo = true, CriadaEm = agora, ExpiraEm = agora + Duracao,
        };
        _db.Lojas.Add(loja);
        await _db.SaveChangesAsync(ct);
        contexto.LojaId = loja.Id;

        var marina = Pessoa(loja, "Marina Duarte", $"marina.{marca}@demo.confere", Papel.Dono, agora);
        var caio = Pessoa(loja, "Caio Ribeiro", $"caio.{marca}@demo.confere", Papel.Caixa, agora);
        var bianca = Pessoa(loja, "Bianca Nogueira", $"bianca.{marca}@demo.confere", Papel.Caixa, agora);
        _db.Usuarios.AddRange(marina, caio, bianca);
        await _db.SaveChangesAsync(ct);

        var h = new Historico(this, loja, [caio, bianca], marina, agora);
        await h.MontarAsync(ct);

        return papel == Papel.Caixa ? caio : marina;
    }

    private Usuario Pessoa(Loja loja, string nome, string email, Papel papel, DateTimeOffset agora)
    {
        var u = new Usuario { LojaId = loja.Id, Nome = nome, Email = email, Papel = papel, CriadoEm = agora.AddDays(-60), UltimoAcesso = agora };
        // Ninguém entra na demo por senha: só pelo botão. A senha é aleatória e descartada.
        u.SenhaHash = hasher.HashPassword(u, RandomNumberGenerator.GetHexString(32));
        return u;
    }

    /// <summary>O movimento inventado. Semente fixa: toda demo conta a mesma história.</summary>
    private sealed class Historico(Demo demo, Loja loja, Usuario[] caixas, Usuario dono, DateTimeOffset agora)
    {
        private readonly Random _rnd = new(2027);
        private readonly AppDb _db = demo._db;
        private readonly List<(Recebimento Pix, Cobranca? Cobranca, string Venda)> _pix = [];
        private int _regulares;

        public async Task MontarAsync(CancellationToken ct)
        {
            var hoje = Recebimentos.RecebimentosApi.InicioDoDia(agora);
            for (var dia = 30; dia >= 0; dia--)
            {
                var data = hoje.AddDays(-dia);
                var fimDeSemana = data.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                var quantos = _rnd.Next(12, 20) + (fimDeSemana ? 8 : 0);
                for (var i = 0; i < quantos; i++)
                {
                    var minuto = _rnd.Next(8 * 60 + 5, 19 * 60 + 50);
                    var quando = data.AddMinutes(minuto);
                    if (quando > agora.AddMinutes(-3)) continue;
                    Venda(quando, Clientes[_rnd.Next(Clientes.Length)]);
                }
            }
            await _db.SaveChangesAsync(ct);
            Conciliar();
            await _db.SaveChangesAsync(ct);

            _regulares = _pix.Count;
            await GolpesAsync(hoje, ct);
            Devolucoes(hoje);
            Conferencias(hoje);
            Eventos();
            await _db.SaveChangesAsync(ct);
        }

        private Recebimento Venda(DateTimeOffset quando, string cliente, long? valor = null, bool? porChave = null, string? item = null, Usuario? caixa = null, long? valorCobranca = null)
        {
            var p = Produtos[_rnd.Next(Produtos.Length)];
            var v = valor ?? (_rnd.NextInt64(p.Min, p.Max) / 10 * 10);
            var venda = item ?? p.Item;
            var quem = caixa ?? caixas[_rnd.Next(caixas.Length)];
            var chave = porChave ?? _rnd.NextDouble() < 0.22;
            Cobranca? cobranca = null;
            if (!chave)
            {
                cobranca = Cobranca.Nova(loja.Id, valorCobranca ?? v, venda, quem.Id, quando.AddSeconds(-_rnd.Next(25, 140)));
                _db.Cobrancas.Add(cobranca);
            }
            var doc = BancoSimulado.CpfFicticio(cliente);
            var r = Recebimento.Novo(loja.Id, Identificadores.NovoEndToEnd(Bancos[_rnd.Next(Bancos.Length)].Ispb, quando), cobranca?.Txid, v, cliente,
                Protecao.Mascarar(doc), demo._protecao.ChavePagador(doc), Bancos[_rnd.Next(Bancos.Length)].Nome, quando, quando.AddSeconds(2));
            _db.Recebimentos.Add(r);
            _pix.Add((r, cobranca, venda));
            return r;
        }

        private static readonly (string Ispb, string Nome)[] Bancos =
        [
            ("99999999", SimuladorApi.NomeBanco), ("99999998", "Banco Horizonte"), ("99999997", "Cooperativa Serra Azul"), ("99999996", "Conta Digital Aurora"),
        ];

        private void Conciliar()
        {
            foreach (var (pix, cobranca, venda) in _pix)
            {
                if (pix.Id == 0) continue;
                if (cobranca is not null)
                {
                    cobranca.Conciliar(pix);
                    pix.LigarCobranca(cobranca.Id);
                }
                else if (agora - pix.RecebidoEm > TimeSpan.FromDays(2) || _rnd.NextDouble() < 0.4)
                {
                    pix.Associar(venda, caixas[_rnd.Next(caixas.Length)].Id, pix.RecebidoEm.AddMinutes(_rnd.Next(1, 40)));
                }
            }
        }

        private async Task GolpesAsync(DateTimeOffset hoje, CancellationToken ct)
        {
            // 1) Pix de teste: R$ 0,01 e, minutos depois, um valor alto do mesmo pagador.
            var quando = Antes(hoje.AddHours(11).AddMinutes(12));
            var teste = Venda(quando, "Rogério Antunes Pacheco", 1, porChave: true, item: "—");
            var alto = Venda(quando.AddMinutes(7), "Rogério Antunes Pacheco", 1_250_00, porChave: false, item: "Kit presente corporativo (5 cestas)", caixa: caixas[0]);
            await _db.SaveChangesAsync(ct);
            alto.LigarCobranca(_pix.First(x => x.Pix == alto).Cobranca!.Id);
            _pix.First(x => x.Pix == alto).Cobranca!.Conciliar(alto);
            Alertas(DetectorAlertas.AoReceber(alto, [teste], false, Conciliacao.Confere, null, loja.Expediente), alto, resolvido: false);

            // 2) MED aberto com prazo correndo: o mesmo golpe, 12 dias atrás, já devolvido pelo banco.
            var ancora = _pix.Where(x => x.Pix.RecebidoEm < hoje.AddDays(-12) && x.Pix.RecebidoEm > hoje.AddDays(-13) && x.Cobranca is not null).Select(x => x.Pix).First();
            var antigo = Venda(ancora.RecebidoEm.AddMinutes(-9), "Alexandre Gusmão Pereira", 1, porChave: true, item: "—");
            var med = Venda(ancora.RecebidoEm.AddMinutes(-2), "Alexandre Gusmão Pereira", 980_00, porChave: false, item: "Vinhos e kits presente (encomenda)", caixa: caixas[1]);
            await _db.SaveChangesAsync(ct);
            var cobMed = _pix.First(x => x.Pix == med).Cobranca!;
            cobMed.Conciliar(med);
            med.LigarCobranca(cobMed.Id);
            Alertas(DetectorAlertas.AoReceber(med, [antigo], false, Conciliacao.Confere, null, loja.Expediente), med, resolvido: false);
            var aberto = CasoMed.Abrir(med, "MED" + Identificadores.NovoTxid()[..17], "Pagador diz que a conta foi invadida (fraude)", med.RecebidoEm.AddDays(2));
            aberto.RegistrarBloqueio(med, med.ValorCentavos);
            aberto.RegistrarDevolucao(med, med.ValorCentavos, med.RecebidoEm.AddDays(5));
            aberto.AdicionarEvidencia(TipoEvidencia.Venda, "Nota fiscal 4.812: 6 vinhos tintos e 2 kits presente, total R$ 980,00. Venda feita no balcão pela Bianca.", dono.Id, med.RecebidoEm.AddDays(5).AddHours(3));
            _db.CasosMed.Add(aberto);
            await _db.SaveChangesAsync(ct);
            Alertas([DetectorAlertas.MedAberto(med)], med, resolvido: false, em: med.RecebidoEm.AddDays(2));

            // 3) MED ainda em análise (só bloqueado), de ontem.
            var analise = _pix.Where(x => x.Pix.RecebidoEm > hoje.AddDays(-1) && x.Pix.RecebidoEm < hoje && x.Pix.ValorCentavos > 80_00).Select(x => x.Pix).FirstOrDefault()
                ?? _pix.Where(x => x.Pix.RecebidoEm < hoje).Select(x => x.Pix).Last();
            var emAnalise = CasoMed.Abrir(analise, "MED" + Identificadores.NovoTxid()[..17], "Pagador não reconhece a compra", Antes(hoje.AddHours(9).AddMinutes(40)));
            emAnalise.RegistrarBloqueio(analise, analise.ValorCentavos);
            _db.CasosMed.Add(emAnalise);
            Alertas([DetectorAlertas.MedAberto(analise)], analise, resolvido: false, em: emAnalise.AbertoEm);

            // 4) MED antigo, contestado com provas e ganho pela loja.
            var ganho = _pix.Where(x => x.Pix.RecebidoEm < hoje.AddDays(-25) && x.Cobranca is not null).Select(x => x.Pix).First();
            var vencido = CasoMed.Abrir(ganho, "MED" + Identificadores.NovoTxid()[..17], "Golpe da falsa central: pagador foi induzido", ganho.RecebidoEm.AddDays(1));
            vencido.RegistrarBloqueio(ganho, ganho.ValorCentavos);
            vencido.RegistrarDevolucao(ganho, ganho.ValorCentavos, ganho.RecebidoEm.AddDays(3));
            vencido.AdicionarEvidencia(TipoEvidencia.Venda, "Cupom fiscal da compra no caixa 1.", dono.Id, ganho.RecebidoEm.AddDays(3).AddHours(2));
            vencido.AdicionarEvidencia(TipoEvidencia.Entrega, "Cliente retirou no balcão; imagem da câmera do caixa às " + TimeZoneInfo.ConvertTime(ganho.RecebidoEm, Expediente.Fuso).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) + ".", dono.Id, ganho.RecebidoEm.AddDays(3).AddHours(2));
            vencido.AdicionarEvidencia(TipoEvidencia.Atendimento, "Caixa lembra do cliente: pediu embalagem para presente.", dono.Id, ganho.RecebidoEm.AddDays(3).AddHours(3));
            vencido.Contestar(dono.Id, ganho.RecebidoEm.AddDays(3).AddHours(4));
            vencido.RegistrarResultado(ganho, true, ganho.RecebidoEm.AddDays(9));
            _db.CasosMed.Add(vencido);

            // 5) Pix alto fora do horário, há dois dias.
            var noite = Venda(hoje.AddDays(-2).AddHours(21).AddMinutes(43), "Leandro Vasconcelos", 450_00, porChave: true, item: "—");

            // 6) Cobrança paga com valor diferente (o cliente digitou o valor à mão e pagou menos).
            var dif = Venda(Antes(hoje.AddHours(10).AddMinutes(5)), "Fernanda Queiroz", 89_00, porChave: false, item: "Queijo canastra e doces", caixa: caixas[1], valorCobranca: 98_00);
            await _db.SaveChangesAsync(ct);
            Alertas(DetectorAlertas.AoReceber(noite, [], false, null, null, loja.Expediente), noite, resolvido: true, nota: "Era encomenda combinada por telefone. Ok.");
            var cobDif = _pix.First(x => x.Pix == dif).Cobranca!;
            Alertas(DetectorAlertas.AoReceber(dif, [], false, cobDif.Conciliar(dif), cobDif, loja.Expediente), dif, resolvido: false);
            dif.LigarCobranca(cobDif.Id);
            await _db.SaveChangesAsync(ct);
        }

        private void Devolucoes(DateTimeOffset hoje)
        {
            var candidatos = _pix.Where(x => x.Pix.LivreCentavos == x.Pix.ValorCentavos && x.Pix.ValorCentavos > 2_00 && x.Pix.RecebidoEm < hoje)
                .OrderBy(_ => _rnd.Next()).Take(8).Select(x => x.Pix).ToList();
            string[] motivos = ["Cliente pagou duas vezes", "Produto em falta, cliente desistiu", "Troca: devolvemos a diferença", "Cobrança errada no caixa"];
            for (var i = 0; i < candidatos.Count - 1; i++)
            {
                var r = candidatos[i];
                var quem = i % 3 == 0 ? dono : caixas[i % 2];
                var valor = i % 2 == 0 ? r.ValorCentavos : Math.Max(1_00, r.ValorCentavos / 3 / 10 * 10);
                var papel = quem == dono ? Papel.Dono : Papel.Caixa;
                var quando = r.RecebidoEm.AddMinutes(_rnd.Next(40, 300));
                var d = Devolucao.Solicitar(r, valor, motivos[i % motivos.Length], quem.Id, papel, loja.LimiteDevolucaoCaixaCentavos, quando);
                if (d.Status == StatusDevolucao.AguardandoAprovacao)
                {
                    if (i == 1)
                    {
                        d.Recusar(r, dono.Id, "Cliente levou o produto; não há o que devolver.", quando.AddMinutes(30));
                        _db.Devolucoes.Add(d);
                        continue;
                    }
                    d.Aprovar(dono.Id, quando.AddMinutes(20));
                }
                d.RegistrarEnvio(Identificadores.NovoIdDevolucao(demo._opcoes.Ispb, quando));
                d.Concluir(r, quando.AddSeconds(4));
                _db.Devolucoes.Add(d);
            }

            // Uma pedida pelo caixa agora há pouco, acima do limite dele: espera a Marina.
            var ultimo = _pix.Take(_regulares).Where(x => x.Pix.RecebidoEm >= hoje && x.Pix.ValorCentavos > loja.LimiteDevolucaoCaixaCentavos && x.Pix.LivreCentavos == x.Pix.ValorCentavos)
                .Select(x => x.Pix).LastOrDefault() ?? candidatos[^1];
            var pendente = Devolucao.Solicitar(ultimo, ultimo.ValorCentavos, "Cliente pagou duas vezes", caixas[0].Id, Papel.Caixa,
                loja.LimiteDevolucaoCaixaCentavos, Antes(ultimo.RecebidoEm.AddMinutes(4)));
            _db.Devolucoes.Add(pendente);
        }

        private void Conferencias(DateTimeOffset hoje)
        {
            // Conferências normais (comprovantes de verdade)...
            foreach (var (pix, _, _) in _pix.Where(x => x.Pix.Origem == Origem.Chave).TakeLast(14))
            {
                _db.Conferencias.Add(new ConferenciaComprovante
                {
                    LojaId = loja.Id, UsuarioId = caixas[_rnd.Next(caixas.Length)].Id, Codigo = pix.EndToEndId[^10..],
                    Resultado = pix.LivreCentavos > 0 ? ResultadoConferencia.Confirmado : ResultadoConferencia.Indisponivel,
                    RecebimentoId = pix.Id, Em = pix.RecebidoEm.AddMinutes(1),
                });
            }

            // ...e os comprovantes falsos que o Confere barrou.
            (int Dias, int Hora, long Valor, Usuario Caixa)[] falsos = [(0, 15, 389_90, caixas[0]), (3, 18, 1_150_00, caixas[1]), (6, 12, 640_00, caixas[0]), (17, 16, 279_00, caixas[1])];
            foreach (var (dias, hora, valor, caixa) in falsos)
            {
                var em = Antes(hoje.AddDays(-dias).AddHours(hora).AddMinutes(_rnd.Next(0, 50)));
                var codigo = Identificadores.NovoEndToEnd("99999995", em);
                _db.Conferencias.Add(new ConferenciaComprovante
                {
                    LojaId = loja.Id, UsuarioId = caixa.Id, Codigo = codigo, ValorInformadoCentavos = valor, Resultado = ResultadoConferencia.NaoEncontrado, Em = em,
                });
                var alerta = DetectorAlertas.ComprovanteNaoEncontrado(codigo, caixa.Nome);
                Alertas([alerta with { Mensagem = alerta.Mensagem + $" Valor no comprovante: {Dinheiro.Formatar(valor)}." }], null, resolvido: dias > 0, em: em,
                    nota: dias > 0 ? "Cliente foi embora sem levar. Avisei a equipe." : null);
            }
        }

        private void Eventos()
        {
            // Os avisos do banco das últimas horas, como ficaram na caixa de entrada.
            foreach (var (pix, _, _) in _pix.OrderByDescending(x => x.Pix.RecebidoEm).Take(36))
            {
                var corpo = Envelope.Montar("evt_" + RandomNumberGenerator.GetHexString(24, lowercase: true), TiposEvento.PixRecebido, pix.RecebidoEm,
                    new PixRecebidoDados(pix.EndToEndId, pix.Txid, pix.ValorCentavos, new PagadorDados(pix.PagadorNome, pix.PagadorDocumento, pix.PagadorBanco, pix.PagadorChave), pix.RecebidoEm));
                var env = Envelope.Tentar(corpo)!;
                var duplicado = _rnd.NextDouble() < 0.25;
                _db.Eventos.Add(new EventoBanco
                {
                    LojaId = loja.Id, EventoId = env.Id, Tipo = env.Tipo, Corpo = corpo, OcorridoEm = pix.RecebidoEm, RecebidoEm = pix.RecebidoEm.AddSeconds(1),
                    Status = StatusEvento.Processado, Tentativas = 1, Duplicatas = duplicado ? 1 : 0, ProcessadoEm = pix.RecebidoEm.AddSeconds(1), EndToEndId = pix.EndToEndId,
                });
            }
        }

        private void Alertas(IEnumerable<NovoAlerta> alertas, Recebimento? pix, bool resolvido, DateTimeOffset? em = null, string? nota = null)
        {
            foreach (var a in alertas)
            {
                var criado = em ?? pix?.RecebidoEm ?? agora;
                _db.Alertas.Add(new Alerta
                {
                    LojaId = loja.Id, Codigo = a.Codigo, Gravidade = a.Gravidade, Mensagem = a.Mensagem, RecebimentoId = pix?.Id,
                    CriadoEm = criado, ResolvidoEm = resolvido ? criado.AddHours(1) : null, ResolvidoPorId = resolvido ? dono.Id : null, Nota = resolvido ? nota : null,
                });
            }
        }

        /// <summary>Nunca no futuro: se a demo é criada de manhã cedo, o "hoje" ainda não chegou lá.</summary>
        private DateTimeOffset Antes(DateTimeOffset quando) => quando < agora ? quando : agora.AddMinutes(-_rnd.Next(5, 50));
    }
}

public static class DemoApi
{
    public static void MapDemo(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/demo", async (DemoEntrada? e, HttpContext ctx, Demo demo, AppDb db, TimeProvider relogio, CancellationToken ct) =>
        {
            var u = await demo.CriarAsync(e?.Papel ?? Papel.Dono, ct);
            await Seguranca.EntrarAsync(ctx, u);
            var loja = await db.Lojas.FindAsync([u.LojaId], ct);
            return Results.Created("/api/eu", new EuSaida(UsuarioSaida.De(u), LojaSaida.De(loja!), relogio.GetUtcNow()));
        }).RequireRateLimiting(Seguranca.LimiteDemo).WithTags("Acesso").WithSummary("Cria uma loja de demonstração (some em 48 h) e entra nela");
    }
}
