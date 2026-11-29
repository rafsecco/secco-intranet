using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Secco.Intranet.Migrations.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class Votacoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tb_setor_do_publico",
                columns: table => new
                {
                    id_pk_setor_do_publico = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_fk_publicacao = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_fk_setor = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_setor_do_publico", x => x.id_pk_setor_do_publico);
                    table.ForeignKey(
                        name: "fk_setor_do_publico_publicacao",
                        column: x => x.id_fk_publicacao,
                        principalTable: "tb_publicacoes",
                        principalColumn: "id_pk_publicacao",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_setor_do_publico_setor",
                        column: x => x.id_fk_setor,
                        principalTable: "tb_setores",
                        principalColumn: "id_pk_setor",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tb_votacoes",
                columns: table => new
                {
                    id_pk_votacao = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_fk_publicacao = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    fl_secreta = table.Column<bool>(type: "bit", nullable: false),
                    fl_multipla_escolha = table.Column<bool>(type: "bit", nullable: false),
                    dt_encerra_em = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    dt_encerrada_em = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    nr_participantes = table.Column<int>(type: "int", nullable: false),
                    nr_versao = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_votacoes", x => x.id_pk_votacao);
                    table.ForeignKey(
                        name: "fk_votacoes_publicacao",
                        column: x => x.id_fk_publicacao,
                        principalTable: "tb_publicacoes",
                        principalColumn: "id_pk_publicacao",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tb_opcoes_das_votacoes",
                columns: table => new
                {
                    id_pk_opcao_da_votacao = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_fk_votacao = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    nr_ordem = table.Column<int>(type: "int", nullable: false),
                    ds_texto = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    nr_votos = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_opcoes_das_votacoes", x => x.id_pk_opcao_da_votacao);
                    table.ForeignKey(
                        name: "fk_opcoes_das_votacoes_votacao",
                        column: x => x.id_fk_votacao,
                        principalTable: "tb_votacoes",
                        principalColumn: "id_pk_votacao",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tb_participacoes_nas_votacoes",
                columns: table => new
                {
                    id_pk_participacao_na_votacao = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_fk_votacao = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    dt_em = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_participacoes_nas_votacoes", x => x.id_pk_participacao_na_votacao);
                    table.ForeignKey(
                        name: "fk_participacoes_nas_votacoes_votacao",
                        column: x => x.id_fk_votacao,
                        principalTable: "tb_votacoes",
                        principalColumn: "id_pk_votacao",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tb_votos_abertos",
                columns: table => new
                {
                    id_pk_voto_aberto = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    id_fk_votacao = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ds_nome = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ds_opcoes = table.Column<string>(type: "nvarchar(370)", maxLength: 370, nullable: false),
                    dt_em = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_votos_abertos", x => x.id_pk_voto_aberto);
                    table.ForeignKey(
                        name: "fk_votos_abertos_votacao",
                        column: x => x.id_fk_votacao,
                        principalTable: "tb_votacoes",
                        principalColumn: "id_pk_votacao",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "idx_opcoes_das_votacoes_id_fk_votacao",
                table: "tb_opcoes_das_votacoes",
                column: "id_fk_votacao");

            migrationBuilder.CreateIndex(
                name: "uk_participacoes_nas_votacoes_id_fk_votacao_usuario_id",
                table: "tb_participacoes_nas_votacoes",
                columns: new[] { "id_fk_votacao", "usuario_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_setor_do_publico_id_fk_setor",
                table: "tb_setor_do_publico",
                column: "id_fk_setor");

            migrationBuilder.CreateIndex(
                name: "uk_setor_do_publico_id_fk_publicacao_id_fk_setor",
                table: "tb_setor_do_publico",
                columns: new[] { "id_fk_publicacao", "id_fk_setor" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uk_votacoes_id_fk_publicacao",
                table: "tb_votacoes",
                column: "id_fk_publicacao",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uk_votos_abertos_id_fk_votacao_usuario_id",
                table: "tb_votos_abertos",
                columns: new[] { "id_fk_votacao", "usuario_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tb_opcoes_das_votacoes");

            migrationBuilder.DropTable(
                name: "tb_participacoes_nas_votacoes");

            migrationBuilder.DropTable(
                name: "tb_setor_do_publico");

            migrationBuilder.DropTable(
                name: "tb_votos_abertos");

            migrationBuilder.DropTable(
                name: "tb_votacoes");
        }
    }
}
