using Confere.Dominio;
using Confere.Dominio.Alertas;
using Confere.Dominio.Cobrancas;
using Confere.Dominio.Devolucoes;
using Confere.Dominio.Med;
using Confere.Dominio.Recebimentos;
using static Confere.Testes.Dominio.Fabrica;

namespace Confere.Testes.Dominio;

public class CobrancaTestes
{
    [Fact]
    public void Pix_com_o_valor_certo_paga_a_cobranca()
    {
        var c = Cobranca.Nova(1, 45_90, "Pão e café", 7, Agora);
        var pix = Pix(45_90, Agora.AddMinutes(2), txid: c.Txid);

        Assert.Equal(Conciliacao.Confere, c.Conciliar(pix));
        Assert.Equal(StatusCobranca.Paga, c.Status);
        Assert.Equal(Agora.AddMinutes(2), c.PagaEm);
    }

    [Fact]
    public void Valor_diferente_nao_vira_paga()
    {
        var c = Cobranca.Nova(1, 45_90, null, 7, Agora);
        Assert.Equal(Conciliacao.ValorDiferente, c.Conciliar(Pix(4_59, txid: c.Txid)));
        Assert.Equal(StatusCobranca.Divergente, c.Status);
    }

    [Fact]
    public void Segundo_pix_com_o_mesmo_txid_e_repetido_e_nao_mexe_na_cobranca()
    {
        var c = Cobranca.Nova(1, 10_00, null, 7, Agora);
        c.Conciliar(Pix(10_00, txid: c.Txid));
        var pagaEm = c.PagaEm;

        Assert.Equal(Conciliacao.Repetido, c.Conciliar(Pix(10_00, Agora.AddMinutes(1), txid: c.Txid)));
        Assert.Equal(StatusCobranca.Paga, c.Status);
        Assert.Equal(pagaEm, c.PagaEm);
    }

    [Fact]
    public void Pago_depois_de_vencer_ou_cancelar_entra_mas_avisa()
    {
        var vencida = Cobranca.Nova(1, 10_00, null, 7, Agora);
        Assert.Equal(StatusCobranca.Expirada, vencida.StatusEm(Agora.AddMinutes(16)));
        Assert.Equal(Conciliacao.ForaDoPrazo, vencida.Conciliar(Pix(10_00, Agora.AddMinutes(20), txid: vencida.Txid)));
        Assert.Equal(StatusCobranca.Paga, vencida.Status);

        var cancelada = Cobranca.Nova(1, 10_00, null, 7, Agora);
        cancelada.Cancelar(Agora.AddMinutes(1));
        Assert.Equal(Conciliacao.ForaDoPrazo, cancelada.Conciliar(Pix(10_00, Agora.AddMinutes(2), txid: cancelada.Txid)));
    }

    [Fact]
    public void Nao_cancela_o_que_ja_foi_pago_ou_venceu()
    {
        var paga = Cobranca.Nova(1, 10_00, null, 7, Agora);
        paga.Conciliar(Pix(10_00, txid: paga.Txid));
        Assert.Throws<RegraException>(() => paga.Cancelar(Agora));

        var vencida = Cobranca.Nova(1, 10_00, null, 7, Agora);
        Assert.Throws<RegraException>(() => vencida.Cancelar(Agora.AddHours(1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(50_000_01)]
    public void Valor_fora_do_limite_e_recusado(long centavos)
    {
        Assert.Throws<RegraException>(() => Cobranca.Nova(1, centavos, null, 7, Agora));
    }
}

public class DevolucaoTestes
{
    [Fact]
    public void Caixa_ate_o_limite_devolve_direto_e_acima_espera_o_dono()
    {
        var pix = Pix(200_00);
        var pequena = Devolucao.Solicitar(pix, 20_00, "Troco errado", 9, Papel.Caixa, limiteCaixaCentavos: 50_00, Agora);
        var grande = Devolucao.Solicitar(pix, 80_00, "Cliente desistiu", 9, Papel.Caixa, limiteCaixaCentavos: 50_00, Agora);

        Assert.Equal(StatusDevolucao.Enviada, pequena.Status);
        Assert.Equal(StatusDevolucao.AguardandoAprovacao, grande.Status);
        Assert.Equal(100_00, pix.ReservadoCentavos);
        Assert.Equal(100_00, pix.LivreCentavos);
    }

    [Fact]
    public void Nao_devolve_mais_do_que_entrou()
    {
        var pix = Pix(50_00);
        Devolucao.Solicitar(pix, 30_00, "Parte", 1, Papel.Dono, 0, Agora);
        var erro = Assert.Throws<RegraException>(() => Devolucao.Solicitar(pix, 30_00, "Mais", 1, Papel.Dono, 0, Agora));
        Assert.Contains("20,00", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Recusar_libera_o_valor_e_concluir_conta_como_devolvido()
    {
        var pix = Pix(100_00);
        var d = Devolucao.Solicitar(pix, 100_00, "Desistiu", 9, Papel.Caixa, 0, Agora);
        d.Recusar(pix, 1, "A venda foi entregue", Agora);
        Assert.Equal(StatusDevolucao.Recusada, d.Status);
        Assert.Equal(100_00, pix.LivreCentavos);

        var outra = Devolucao.Solicitar(pix, 40_00, "Item faltando", 1, Papel.Dono, 0, Agora);
        Assert.True(outra.Concluir(pix, Agora.AddMinutes(1)));
        Assert.False(outra.Concluir(pix, Agora.AddMinutes(2))); // aviso repetido do banco
        Assert.Equal(40_00, pix.DevolvidoCentavos);
        Assert.Equal(SituacaoDinheiro.ParcialmenteDevolvido, pix.Situacao);
    }

    [Fact]
    public void Falha_no_banco_devolve_o_valor_para_o_livre()
    {
        var pix = Pix(100_00);
        var d = Devolucao.Solicitar(pix, 100_00, "Desistiu", 1, Papel.Dono, 0, Agora);
        Assert.True(d.Falhar(pix, "Conta de destino encerrada"));
        Assert.False(d.Falhar(pix, "de novo"));
        Assert.Equal(100_00, pix.LivreCentavos);
    }

    [Fact]
    public void Depois_de_90_dias_ou_com_MED_nao_devolve()
    {
        var velho = Pix(10_00, Agora.AddDays(-91));
        Assert.Throws<RegraException>(() => Devolucao.Solicitar(velho, 10_00, "Tarde", 1, Papel.Dono, 0, Agora));

        var bloqueado = Pix(10_00);
        bloqueado.Bloquear(10_00);
        Assert.Throws<RegraException>(() => Devolucao.Solicitar(bloqueado, 5_00, "MED", 1, Papel.Dono, 0, Agora));
    }

    [Fact]
    public void Motivo_e_obrigatorio()
    {
        Assert.Throws<RegraException>(() => Devolucao.Solicitar(Pix(10_00), 10_00, "  ", 1, Papel.Dono, 0, Agora));
    }
}

public class MedTestes
{
    [Fact]
    public void Prazo_e_de_30_dias_antes_de_setembro_de_2026_e_80_depois()
    {
        Assert.Equal(30, PrazosMed.Para(new DateTimeOffset(2026, 8, 31, 12, 0, 0, TimeSpan.FromHours(-3))).Dias);
        Assert.Equal(80, PrazosMed.Para(new DateTimeOffset(2026, 9, 1, 0, 30, 0, TimeSpan.FromHours(-3))).Dias);
    }

    [Fact]
    public void Limite_e_o_fim_do_ultimo_dia_no_horario_de_Brasilia()
    {
        var devolvido = new DateTimeOffset(2027, 1, 10, 9, 0, 0, TimeSpan.FromHours(-3));
        var limite = PrazosMed.Limite(devolvido);
        Assert.Equal(new DateTime(2027, 3, 31, 23, 59, 59), new DateTime(limite.Year, limite.Month, limite.Day, limite.Hour, limite.Minute, limite.Second));
        Assert.Equal(TimeSpan.FromHours(-3), limite.Offset);
    }

    [Fact]
    public void Fluxo_completo_bloqueio_devolucao_contestacao_ganha()
    {
        var pix = Pix(350_00, Agora.AddDays(-3));
        var caso = CasoMed.Abrir(pix, "INF-1", "Cliente diz que foi golpe", Agora.AddDays(-2));
        caso.RegistrarBloqueio(pix, 350_00);
        Assert.Equal(SituacaoDinheiro.Bloqueado, pix.Situacao);
        Assert.Equal(0, pix.LivreCentavos);

        caso.RegistrarDevolucao(pix, 350_00, Agora.AddDays(-1));
        Assert.Equal(StatusMed.Devolvido, caso.Status);
        Assert.Equal(SituacaoDinheiro.Devolvido, pix.Situacao);
        Assert.Equal(79, caso.DiasParaContestar(Agora));

        // Sem provas não contesta.
        var erro = Assert.Throws<RegraException>(() => caso.Contestar(1, Agora));
        Assert.Contains("o que foi vendido", erro.Message, StringComparison.Ordinal);

        caso.AdicionarEvidencia(TipoEvidencia.Venda, "Cupom 1832: 2 fones de ouvido", 1, Agora);
        caso.AdicionarEvidencia(TipoEvidencia.Entrega, "Retirado no balcão às 15h10, câmera 2", 1, Agora);
        caso.Contestar(1, Agora);
        Assert.Equal(StatusMed.Contestado, caso.Status);
        Assert.Throws<RegraException>(() => caso.AdicionarEvidencia(TipoEvidencia.Outro, "depois", 1, Agora));

        caso.RegistrarResultado(pix, favoravel: true, Agora.AddDays(5));
        Assert.Equal(ResultadoMed.Favoravel, caso.Resultado);
        Assert.Equal(0, pix.DevolvidoCentavos);
        Assert.Equal(350_00, pix.LivreCentavos);
    }

    [Fact]
    public void Notificacao_rejeitada_desbloqueia()
    {
        var pix = Pix(80_00);
        var caso = CasoMed.Abrir(pix, "INF-2", "", Agora);
        caso.RegistrarBloqueio(pix, 80_00);
        caso.RegistrarBloqueio(pix, 80_00); // aviso repetido não bloqueia em dobro
        Assert.Equal(80_00, pix.BloqueadoCentavos);

        caso.Rejeitar(pix, Agora.AddDays(1));
        Assert.Equal(ResultadoMed.Favoravel, caso.Resultado);
        Assert.Equal(SituacaoDinheiro.Disponivel, pix.Situacao);
    }

    [Fact]
    public void Bloqueio_pega_so_o_que_esta_livre()
    {
        var pix = Pix(100_00);
        Devolucao.Solicitar(pix, 30_00, "Parte devolvida", 1, Papel.Dono, 0, Agora).Concluir(pix, Agora);
        var caso = CasoMed.Abrir(pix, "INF-3", "", Agora);
        caso.RegistrarBloqueio(pix, 100_00);
        Assert.Equal(70_00, caso.BloqueadoCentavos);
    }

    [Fact]
    public void Prazo_passou_nao_contesta_e_encerra()
    {
        var pix = Pix(50_00, Agora.AddDays(-100));
        var caso = CasoMed.Abrir(pix, "INF-4", "", Agora.AddDays(-99));
        caso.RegistrarDevolucao(pix, 50_00, Agora.AddDays(-90));
        caso.AdicionarEvidencia(TipoEvidencia.Venda, "x", 1, Agora);
        caso.AdicionarEvidencia(TipoEvidencia.Entrega, "y", 1, Agora);

        var erro = Assert.Throws<RegraException>(() => caso.Contestar(1, Agora));
        Assert.Contains("prazo", erro.Message, StringComparison.Ordinal);
        Assert.True(caso.EncerrarSePrazoPassou(Agora));
        Assert.Equal(ResultadoMed.PrazoEsgotado, caso.Resultado);
    }

    [Fact]
    public void Contestar_antes_da_devolucao_nao_faz_sentido()
    {
        var pix = Pix(50_00);
        var caso = CasoMed.Abrir(pix, "INF-5", "", Agora);
        Assert.Throws<RegraException>(() => caso.Contestar(1, Agora));
    }
}

public class AlertaTestes
{
    private static readonly Expediente Horario = new(new TimeOnly(8, 0), new TimeOnly(20, 0));

    [Fact]
    public void Pix_de_centavos_seguido_de_valor_alto_e_teste_de_conta_roubada()
    {
        var teste = Pix(1, Agora.AddMinutes(-10));
        var alto = Pix(890_00, Agora);
        var alertas = DetectorAlertas.AoReceber(alto, [teste], false, null, null, Horario);
        Assert.Contains(alertas, a => a.Codigo == CodigoAlerta.PixDeTeste && a.Gravidade == Gravidade.Perigo);

        // Duas horas depois já não conta.
        var antigo = Pix(1, Agora.AddHours(-2));
        Assert.DoesNotContain(DetectorAlertas.AoReceber(alto, [antigo], false, null, null, Horario), a => a.Codigo == CodigoAlerta.PixDeTeste);
        // Valor baixo depois do teste também não.
        Assert.Empty(DetectorAlertas.AoReceber(Pix(30_00), [teste], false, null, null, Horario));
    }

    [Fact]
    public void Avisa_pagador_com_MED_valor_diferente_repetido_e_fora_do_horario()
    {
        var c = Cobranca.Nova(1, 50_00, null, 7, Agora);
        var pix = Pix(5_00, txid: c.Txid);
        var conc = c.Conciliar(pix);
        var alertas = DetectorAlertas.AoReceber(pix, [], true, conc, c, Horario);
        Assert.Contains(alertas, a => a.Codigo == CodigoAlerta.PagadorComMed);
        Assert.Contains(alertas, a => a.Codigo == CodigoAlerta.ValorDiferente);

        Assert.Contains(DetectorAlertas.AoReceber(pix, [], false, Conciliacao.Repetido, c, Horario), a => a.Codigo == CodigoAlerta.PixRepetido);

        var madrugada = Pix(500_00, new DateTimeOffset(2027, 1, 15, 3, 0, 0, TimeSpan.FromHours(-3)));
        Assert.Contains(DetectorAlertas.AoReceber(madrugada, [], false, null, null, Horario), a => a.Codigo == CodigoAlerta.ForaDoHorario);
        Assert.Empty(DetectorAlertas.AoReceber(Pix(500_00), [], false, Conciliacao.Confere, null, Horario));
    }

    [Fact]
    public void Devolucao_pedida_minutos_depois_e_roteiro_de_falso_estorno()
    {
        var pix = Pix(200_00, Agora.AddMinutes(-5));
        Assert.Equal(CodigoAlerta.EstornoRapido, DetectorAlertas.AoPedirDevolucao(pix, Agora)?.Codigo);
        Assert.Null(DetectorAlertas.AoPedirDevolucao(Pix(200_00, Agora.AddHours(-3)), Agora));
    }
}

public class ConferenciaTestes
{
    [Fact]
    public void So_o_aviso_do_banco_confirma_o_comprovante()
    {
        var pix = Pix(45_90);
        var codigo = pix.EndToEndId;

        Assert.Equal(ResultadoConferencia.Confirmado, Conferencia.Avaliar(codigo, 45_90, pix));
        Assert.Equal(ResultadoConferencia.Confirmado, Conferencia.Avaliar(codigo[^10..], null, pix));
        Assert.Equal(ResultadoConferencia.ValorNaoConfere, Conferencia.Avaliar(codigo, 459_00, pix));
        Assert.Equal(ResultadoConferencia.NaoEncontrado, Conferencia.Avaliar(codigo, 45_90, null));
        Assert.Equal(ResultadoConferencia.CodigoInvalido, Conferencia.Avaliar("ABC", null, pix));
        Assert.Equal(ResultadoConferencia.CodigoInvalido, Conferencia.Avaliar("X" + codigo[1..], null, pix));

        pix.Bloquear(45_90);
        Assert.Equal(ResultadoConferencia.Indisponivel, Conferencia.Avaliar(codigo, null, pix));
    }
}
