using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Secco.Intranet.Migrations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class MotorDeProcessos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tb_modelos_de_processo",
                columns: table => new
                {
                    id_pk_modelo_de_processo = table.Column<Guid>(type: "uuid", nullable: false),
                    id_fk_setor = table.Column<Guid>(type: "uuid", nullable: false),
                    ds_nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ds_descricao = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ie_quem_pode_abrir = table.Column<int>(type: "integer", nullable: false),
                    fl_ativo = table.Column<bool>(type: "boolean", nullable: false),
                    dt_created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_modelos_de_processo", x => x.id_pk_modelo_de_processo);
                    table.ForeignKey(
                        name: "fk_modelos_de_processo_setor",
                        column: x => x.id_fk_setor,
                        principalTable: "tb_setores",
                        principalColumn: "id_pk_setor",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tb_casos_de_processo",
                columns: table => new
                {
                    id_pk_caso_de_processo = table.Column<Guid>(type: "uuid", nullable: false),
                    id_fk_modelo = table.Column<Guid>(type: "uuid", nullable: false),
                    setor_dono_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ds_nome_do_modelo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ds_titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ds_descricao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    aberto_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ds_aberto_por_nome = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    dt_aberto_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ie_estado = table.Column<int>(type: "integer", nullable: false),
                    dt_terminado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ds_motivo_do_cancelamento = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    nr_versao = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_casos_de_processo", x => x.id_pk_caso_de_processo);
                    table.ForeignKey(
                        name: "fk_casos_de_processo_modelo_de_processo",
                        column: x => x.id_fk_modelo,
                        principalTable: "tb_modelos_de_processo",
                        principalColumn: "id_pk_modelo_de_processo",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tb_etapas_do_modelo",
                columns: table => new
                {
                    id_pk_etapa_do_modelo = table.Column<Guid>(type: "uuid", nullable: false),
                    id_fk_modelo = table.Column<Guid>(type: "uuid", nullable: false),
                    nr_ordem = table.Column<int>(type: "integer", nullable: false),
                    ds_nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    setor_responsavel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nr_prazo_em_dias = table.Column<int>(type: "integer", nullable: false),
                    ds_instrucoes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ds_itens = table.Column<string>(type: "character varying(24062)", maxLength: 24062, nullable: false),
                    ds_dependencias = table.Column<string>(type: "character varying(1110)", maxLength: 1110, nullable: false),
                    dt_created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_etapas_do_modelo", x => x.id_pk_etapa_do_modelo);
                    table.ForeignKey(
                        name: "fk_etapas_do_modelo_modelo_de_processo",
                        column: x => x.id_fk_modelo,
                        principalTable: "tb_modelos_de_processo",
                        principalColumn: "id_pk_modelo_de_processo",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tb_anexos_dos_casos",
                columns: table => new
                {
                    id_pk_anexo_do_caso = table.Column<Guid>(type: "uuid", nullable: false),
                    id_fk_caso = table.Column<Guid>(type: "uuid", nullable: false),
                    etapa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ds_nome_do_arquivo = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    ds_tipo_de_conteudo = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    nr_tamanho = table.Column<long>(type: "bigint", nullable: false),
                    ds_caminho_relativo = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ds_chave_embrulhada = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    dt_enviado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ds_enviado_por_nome = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    enviado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_anexos_dos_casos", x => x.id_pk_anexo_do_caso);
                    table.ForeignKey(
                        name: "fk_anexos_dos_casos_caso_de_processo",
                        column: x => x.id_fk_caso,
                        principalTable: "tb_casos_de_processo",
                        principalColumn: "id_pk_caso_de_processo",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tb_comentarios_dos_casos",
                columns: table => new
                {
                    id_pk_comentario_do_caso = table.Column<Guid>(type: "uuid", nullable: false),
                    id_fk_caso = table.Column<Guid>(type: "uuid", nullable: false),
                    ds_texto = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    dt_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ds_autor_nome = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    autor_usuario_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_comentarios_dos_casos", x => x.id_pk_comentario_do_caso);
                    table.ForeignKey(
                        name: "fk_comentarios_dos_casos_caso_de_processo",
                        column: x => x.id_fk_caso,
                        principalTable: "tb_casos_de_processo",
                        principalColumn: "id_pk_caso_de_processo",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tb_etapas_do_caso",
                columns: table => new
                {
                    id_pk_etapa_do_caso = table.Column<Guid>(type: "uuid", nullable: false),
                    id_fk_caso = table.Column<Guid>(type: "uuid", nullable: false),
                    nr_ordem = table.Column<int>(type: "integer", nullable: false),
                    ds_nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    setor_responsavel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ds_nome_do_setor = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    nr_prazo_em_dias = table.Column<int>(type: "integer", nullable: false),
                    ds_instrucoes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ds_dependencias = table.Column<string>(type: "character varying(1110)", maxLength: 1110, nullable: false),
                    ie_estado = table.Column<int>(type: "integer", nullable: false),
                    dt_aberta_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    dt_vence_em = table.Column<DateOnly>(type: "date", nullable: true),
                    dt_concluida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ds_comentario_da_conclusao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    fl_aviso_de_atraso_enviado = table.Column<bool>(type: "boolean", nullable: false),
                    ds_concluida_por_nome = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    concluida_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_etapas_do_caso", x => x.id_pk_etapa_do_caso);
                    table.ForeignKey(
                        name: "fk_etapas_do_caso_caso_de_processo",
                        column: x => x.id_fk_caso,
                        principalTable: "tb_casos_de_processo",
                        principalColumn: "id_pk_caso_de_processo",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tb_itens_das_etapas",
                columns: table => new
                {
                    id_pk_item_da_etapa = table.Column<Guid>(type: "uuid", nullable: false),
                    id_fk_etapa = table.Column<Guid>(type: "uuid", nullable: false),
                    nr_indice = table.Column<int>(type: "integer", nullable: false),
                    ds_texto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    fl_marcado = table.Column<bool>(type: "boolean", nullable: false),
                    dt_marcado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ds_marcado_por_nome = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    marcado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_itens_das_etapas", x => x.id_pk_item_da_etapa);
                    table.ForeignKey(
                        name: "fk_itens_das_etapas_etapa_do_caso",
                        column: x => x.id_fk_etapa,
                        principalTable: "tb_etapas_do_caso",
                        principalColumn: "id_pk_etapa_do_caso",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "idx_anexos_dos_casos_id_fk_caso",
                table: "tb_anexos_dos_casos",
                column: "id_fk_caso");

            migrationBuilder.CreateIndex(
                name: "idx_casos_de_processo_aberto_por_usuario_id",
                table: "tb_casos_de_processo",
                column: "aberto_por_usuario_id");

            migrationBuilder.CreateIndex(
                name: "idx_casos_de_processo_id_fk_modelo",
                table: "tb_casos_de_processo",
                column: "id_fk_modelo");

            migrationBuilder.CreateIndex(
                name: "idx_casos_de_processo_ie_estado_dt_terminado_em",
                table: "tb_casos_de_processo",
                columns: new[] { "ie_estado", "dt_terminado_em" });

            migrationBuilder.CreateIndex(
                name: "idx_comentarios_dos_casos_id_fk_caso",
                table: "tb_comentarios_dos_casos",
                column: "id_fk_caso");

            migrationBuilder.CreateIndex(
                name: "idx_etapas_do_caso_id_fk_caso",
                table: "tb_etapas_do_caso",
                column: "id_fk_caso");

            migrationBuilder.CreateIndex(
                name: "idx_etapas_do_caso_setor_responsavel_id_ie_estado",
                table: "tb_etapas_do_caso",
                columns: new[] { "setor_responsavel_id", "ie_estado" });

            migrationBuilder.CreateIndex(
                name: "idx_etapas_do_modelo_id_fk_modelo_nr_ordem",
                table: "tb_etapas_do_modelo",
                columns: new[] { "id_fk_modelo", "nr_ordem" });

            migrationBuilder.CreateIndex(
                name: "uk_itens_das_etapas_id_fk_etapa_nr_indice",
                table: "tb_itens_das_etapas",
                columns: new[] { "id_fk_etapa", "nr_indice" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uk_modelos_de_processo_id_fk_setor_ds_nome",
                table: "tb_modelos_de_processo",
                columns: new[] { "id_fk_setor", "ds_nome" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tb_anexos_dos_casos");

            migrationBuilder.DropTable(
                name: "tb_comentarios_dos_casos");

            migrationBuilder.DropTable(
                name: "tb_etapas_do_modelo");

            migrationBuilder.DropTable(
                name: "tb_itens_das_etapas");

            migrationBuilder.DropTable(
                name: "tb_etapas_do_caso");

            migrationBuilder.DropTable(
                name: "tb_casos_de_processo");

            migrationBuilder.DropTable(
                name: "tb_modelos_de_processo");
        }
    }
}
