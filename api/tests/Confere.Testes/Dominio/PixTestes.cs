using Confere.Dominio;
using Confere.Dominio.Pix;

namespace Confere.Testes.Dominio;

public class PixTestes
{
    [Fact]
    public void Crc16_bate_com_o_valor_de_referencia_do_CCITT_FALSE()
    {
        // Vetor clássico do CRC-16/CCITT-FALSE.
        Assert.Equal(0x29B1, BrCode.Crc16("123456789"));
    }

    [Fact]
    public void Exemplo_do_manual_do_Banco_Central_passa_na_leitura()
    {
        // Exemplo de BR Code estático do Manual de Padrões para Iniciação do Pix.
        const string exemplo = "00020126580014br.gov.bcb.pix0136123e4567-e12b-12d1-a456-4266554400005204000053039865802BR5913Fulano de Tal6008BRASILIA62070503***63041D3D";
        var dados = BrCode.Ler(exemplo);
        Assert.NotNull(dados);
        Assert.Equal("123e4567-e12b-12d1-a456-426655440000", dados.Chave);
        Assert.Equal("Fulano de Tal", dados.NomeRecebedor);
        Assert.Null(dados.ValorCentavos);
        Assert.Equal("***", dados.Txid);
    }

    [Fact]
    public void Gera_e_le_de_volta_o_mesmo_pagamento()
    {
        var txid = Identificadores.NovoTxid();
        var codigo = BrCode.Gerar("12345678000195", "Empório Boa Vista Comércio de Alimentos", "São José dos Campos", 12_50, txid);

        Assert.StartsWith("000201", codigo, StringComparison.Ordinal);
        Assert.Contains("540512.50", codigo, StringComparison.Ordinal);
        Assert.Contains("5925EMPORIO BOA VISTA COMERCI", codigo, StringComparison.Ordinal); // sem acento e cortado em 25
        Assert.Contains("6015SAO JOSE DOS CA", codigo, StringComparison.Ordinal);

        var dados = BrCode.Ler(codigo);
        Assert.NotNull(dados);
        Assert.Equal("12345678000195", dados.Chave);
        Assert.Equal(12_50, dados.ValorCentavos);
        Assert.Equal(txid, dados.Txid);
    }

    [Fact]
    public void Codigo_adulterado_nao_passa_no_CRC()
    {
        var codigo = BrCode.Gerar("loja@exemplo.com", "Loja", "Recife", 10_00, Identificadores.NovoTxid());
        var maisBarato = codigo.Replace("540510.00", "540501.00", StringComparison.Ordinal);

        Assert.NotEqual(codigo, maisBarato);
        Assert.Null(BrCode.Ler(maisBarato));
        Assert.Null(BrCode.Ler("qualquer coisa"));
        Assert.Null(BrCode.Ler(null));
    }

    [Fact]
    public void Valor_e_txid_invalidos_sao_recusados()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BrCode.Gerar("chave", "Loja", "Recife", 0, "abc"));
        Assert.Throws<ArgumentException>(() => BrCode.Gerar("chave", "Loja", "Recife", 100, "com espaço"));
        Assert.Throws<ArgumentException>(() => BrCode.Gerar("chave", "Loja", "Recife", 100, new string('a', 26)));
    }

    [Fact]
    public void Identificadores_seguem_o_formato_do_Pix()
    {
        var instante = new DateTimeOffset(2027, 1, 15, 13, 45, 0, TimeSpan.FromHours(-3));
        var e2e = Identificadores.NovoEndToEnd("12345678", instante);

        Assert.Equal(32, e2e.Length);
        Assert.StartsWith("E12345678202701151645", e2e, StringComparison.Ordinal); // hora em UTC
        Assert.True(Identificadores.EndToEndValido(e2e));
        Assert.False(Identificadores.EndToEndValido(e2e[..31]));
        Assert.True(Identificadores.IdDevolucaoValido(Identificadores.NovoIdDevolucao("12345678", instante)));
        Assert.Equal(25, Identificadores.NovoTxid().Length);
        Assert.NotEqual(Identificadores.NovoTxid(), Identificadores.NovoTxid());
        Assert.Throws<ArgumentException>(() => Identificadores.NovoEndToEnd("123", instante));
    }

    [Fact]
    public void Normaliza_o_que_o_caixa_digita()
    {
        Assert.Equal("E1234ABCD", Identificadores.Normalizar(" e1234 abcd\n"));
        Assert.Equal("", Identificadores.Normalizar(null));
    }

    [Fact]
    public void Dinheiro_em_reais()
    {
        Assert.Equal("R$ 1.234,56", Dinheiro.Formatar(1_234_56).Replace('\u00a0', ' '));
    }

    [Theory]
    [InlineData(8, 0, 18, 0, 12, true)]
    [InlineData(8, 0, 18, 0, 19, false)]
    [InlineData(18, 0, 2, 0, 23, true)]   // fecha depois da meia-noite
    [InlineData(18, 0, 2, 0, 1, true)]
    [InlineData(18, 0, 2, 0, 3, false)]
    public void Expediente_entende_loja_que_vira_a_noite(int abreH, int abreM, int fechaH, int fechaM, int horaLocal, bool aberto)
    {
        var exp = new Expediente(new TimeOnly(abreH, abreM), new TimeOnly(fechaH, fechaM));
        var instante = new DateTimeOffset(2027, 1, 15, horaLocal, 0, 0, TimeSpan.FromHours(-3));
        Assert.Equal(aberto, exp.Aberto(instante));
    }
}
