using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Secco.Intranet.Migrations.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class PreVisualizacoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tb_pre_visualizacoes",
                columns: table => new
                {
                    id_pk_pre_visualizacao = table.Column<Guid>(type: "uuid", nullable: false),
                    ds_quem_ve = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    alvo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ds_rotulo_do_alvo = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ds_perfis = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    ds_aviso_da_conta = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    dt_iniciada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    dt_expira_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pre_visualizacoes", x => x.id_pk_pre_visualizacao);
                });

            migrationBuilder.CreateIndex(
                name: "uk_pre_visualizacoes_ds_quem_ve",
                table: "tb_pre_visualizacoes",
                column: "ds_quem_ve",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tb_pre_visualizacoes");
        }
    }
}
