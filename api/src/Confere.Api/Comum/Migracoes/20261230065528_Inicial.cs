using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Confere.Api.Comum.Migracoes
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "loja",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PublicId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Cidade = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ChavePix = table.Column<string>(type: "character varying(77)", maxLength: 77, nullable: false),
                    Abre = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    Fecha = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    LimiteDevolucaoCaixaCentavos = table.Column<long>(type: "bigint", nullable: false),
                    SegredoWebhookCifrado = table.Column<string>(type: "text", nullable: false),
                    SegredoTrocadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Demo = table.Column<bool>(type: "boolean", nullable: false),
                    CriadaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiraEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_loja", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "alerta",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LojaId = table.Column<long>(type: "bigint", nullable: false),
                    Codigo = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Gravidade = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Mensagem = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    RecebimentoId = table.Column<long>(type: "bigint", nullable: true),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ResolvidoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResolvidoPorId = table.Column<long>(type: "bigint", nullable: true),
                    Nota = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_alerta", x => x.Id);
                    table.ForeignKey(
                        name: "FK_alerta_loja_LojaId",
                        column: x => x.LojaId,
                        principalTable: "loja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cobranca",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LojaId = table.Column<long>(type: "bigint", nullable: false),
                    Txid = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    ValorCentavos = table.Column<long>(type: "bigint", nullable: false),
                    Descricao = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    CriadaPorId = table.Column<long>(type: "bigint", nullable: false),
                    CriadaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiraEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RecebimentoId = table.Column<long>(type: "bigint", nullable: true),
                    ValorRecebidoCentavos = table.Column<long>(type: "bigint", nullable: true),
                    PagaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CanceladaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cobranca", x => x.Id);
                    table.ForeignKey(
                        name: "FK_cobranca_loja_LojaId",
                        column: x => x.LojaId,
                        principalTable: "loja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "conferencia",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LojaId = table.Column<long>(type: "bigint", nullable: false),
                    UsuarioId = table.Column<long>(type: "bigint", nullable: false),
                    Codigo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ValorInformadoCentavos = table.Column<long>(type: "bigint", nullable: true),
                    Resultado = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RecebimentoId = table.Column<long>(type: "bigint", nullable: true),
                    Em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_conferencia", x => x.Id);
                    table.ForeignKey(
                        name: "FK_conferencia_loja_LojaId",
                        column: x => x.LojaId,
                        principalTable: "loja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "evento_banco",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LojaId = table.Column<long>(type: "bigint", nullable: false),
                    EventoId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Corpo = table.Column<string>(type: "text", nullable: false),
                    OcorridoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RecebidoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Tentativas = table.Column<int>(type: "integer", nullable: false),
                    Duplicatas = table.Column<int>(type: "integer", nullable: false),
                    Erro = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ProcessadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EndToEndId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evento_banco", x => x.Id);
                    table.ForeignKey(
                        name: "FK_evento_banco_loja_LojaId",
                        column: x => x.LojaId,
                        principalTable: "loja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "recebimento",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LojaId = table.Column<long>(type: "bigint", nullable: false),
                    EndToEndId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CodigoBusca = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Txid = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true),
                    ValorCentavos = table.Column<long>(type: "bigint", nullable: false),
                    PagadorNome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    PagadorDocumento = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PagadorChave = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PagadorBanco = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    RecebidoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RegistradoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Origem = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CobrancaId = table.Column<long>(type: "bigint", nullable: true),
                    Venda = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: true),
                    AssociadoPorId = table.Column<long>(type: "bigint", nullable: true),
                    AssociadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReservadoCentavos = table.Column<long>(type: "bigint", nullable: false),
                    BloqueadoCentavos = table.Column<long>(type: "bigint", nullable: false),
                    DevolvidoCentavos = table.Column<long>(type: "bigint", nullable: false),
                    Versao = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recebimento", x => x.Id);
                    table.ForeignKey(
                        name: "FK_recebimento_loja_LojaId",
                        column: x => x.LojaId,
                        principalTable: "loja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "usuario",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LojaId = table.Column<long>(type: "bigint", nullable: false),
                    Nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Email = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    SenhaHash = table.Column<string>(type: "text", nullable: false),
                    Papel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false),
                    VersaoSessao = table.Column<int>(type: "integer", nullable: false),
                    CriadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UltimoAcesso = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuario", x => x.Id);
                    table.ForeignKey(
                        name: "FK_usuario_loja_LojaId",
                        column: x => x.LojaId,
                        principalTable: "loja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "caso_med",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LojaId = table.Column<long>(type: "bigint", nullable: false),
                    RecebimentoId = table.Column<long>(type: "bigint", nullable: false),
                    IdNotificacao = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Motivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AbertoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Resultado = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    BloqueadoCentavos = table.Column<long>(type: "bigint", nullable: false),
                    DevolvidoCentavos = table.Column<long>(type: "bigint", nullable: false),
                    DevolvidoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PrazoContestacao = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ContestadoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ContestadoPorId = table.Column<long>(type: "bigint", nullable: true),
                    EncerradoEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_caso_med", x => x.Id);
                    table.ForeignKey(
                        name: "FK_caso_med_recebimento_RecebimentoId",
                        column: x => x.RecebimentoId,
                        principalTable: "recebimento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "devolucao",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LojaId = table.Column<long>(type: "bigint", nullable: false),
                    RecebimentoId = table.Column<long>(type: "bigint", nullable: false),
                    ValorCentavos = table.Column<long>(type: "bigint", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    SolicitadaPorId = table.Column<long>(type: "bigint", nullable: false),
                    SolicitadaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DecididaPorId = table.Column<long>(type: "bigint", nullable: true),
                    DecididaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    MotivoRecusa = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: true),
                    IdDevolucao = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    ConcluidaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Falha = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_devolucao", x => x.Id);
                    table.ForeignKey(
                        name: "FK_devolucao_recebimento_RecebimentoId",
                        column: x => x.RecebimentoId,
                        principalTable: "recebimento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "evidencia_med",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CasoMedId = table.Column<long>(type: "bigint", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Descricao = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    CriadaPorId = table.Column<long>(type: "bigint", nullable: false),
                    CriadaEm = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evidencia_med", x => x.Id);
                    table.ForeignKey(
                        name: "FK_evidencia_med_caso_med_CasoMedId",
                        column: x => x.CasoMedId,
                        principalTable: "caso_med",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_alerta_LojaId_CriadoEm",
                table: "alerta",
                columns: new[] { "LojaId", "CriadoEm" });

            migrationBuilder.CreateIndex(
                name: "IX_caso_med_LojaId_IdNotificacao",
                table: "caso_med",
                columns: new[] { "LojaId", "IdNotificacao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_caso_med_RecebimentoId",
                table: "caso_med",
                column: "RecebimentoId");

            migrationBuilder.CreateIndex(
                name: "IX_cobranca_LojaId_CriadaEm",
                table: "cobranca",
                columns: new[] { "LojaId", "CriadaEm" });

            migrationBuilder.CreateIndex(
                name: "IX_cobranca_LojaId_Txid",
                table: "cobranca",
                columns: new[] { "LojaId", "Txid" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_conferencia_LojaId_Em",
                table: "conferencia",
                columns: new[] { "LojaId", "Em" });

            migrationBuilder.CreateIndex(
                name: "IX_devolucao_LojaId_IdDevolucao",
                table: "devolucao",
                columns: new[] { "LojaId", "IdDevolucao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_devolucao_LojaId_Status",
                table: "devolucao",
                columns: new[] { "LojaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_devolucao_RecebimentoId",
                table: "devolucao",
                column: "RecebimentoId");

            migrationBuilder.CreateIndex(
                name: "IX_evento_banco_LojaId_EventoId",
                table: "evento_banco",
                columns: new[] { "LojaId", "EventoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_evento_banco_LojaId_Status",
                table: "evento_banco",
                columns: new[] { "LojaId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_evidencia_med_CasoMedId",
                table: "evidencia_med",
                column: "CasoMedId");

            migrationBuilder.CreateIndex(
                name: "IX_loja_ChavePix",
                table: "loja",
                column: "ChavePix",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_loja_PublicId",
                table: "loja",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_recebimento_LojaId_CodigoBusca",
                table: "recebimento",
                columns: new[] { "LojaId", "CodigoBusca" });

            migrationBuilder.CreateIndex(
                name: "IX_recebimento_LojaId_EndToEndId",
                table: "recebimento",
                columns: new[] { "LojaId", "EndToEndId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_recebimento_LojaId_PagadorChave",
                table: "recebimento",
                columns: new[] { "LojaId", "PagadorChave" });

            migrationBuilder.CreateIndex(
                name: "IX_recebimento_LojaId_RecebidoEm",
                table: "recebimento",
                columns: new[] { "LojaId", "RecebidoEm" });

            migrationBuilder.CreateIndex(
                name: "IX_usuario_Email",
                table: "usuario",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_usuario_LojaId",
                table: "usuario",
                column: "LojaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alerta");

            migrationBuilder.DropTable(
                name: "cobranca");

            migrationBuilder.DropTable(
                name: "conferencia");

            migrationBuilder.DropTable(
                name: "devolucao");

            migrationBuilder.DropTable(
                name: "evento_banco");

            migrationBuilder.DropTable(
                name: "evidencia_med");

            migrationBuilder.DropTable(
                name: "usuario");

            migrationBuilder.DropTable(
                name: "caso_med");

            migrationBuilder.DropTable(
                name: "recebimento");

            migrationBuilder.DropTable(
                name: "loja");
        }
    }
}
