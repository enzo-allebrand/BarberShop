using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace App.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLogErroELogOperacoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LogErro",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Codigo = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    DataHora = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: true),
                    Ip = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Metodo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    Rota = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    TipoExcecao = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Mensagem = table.Column<string>(type: "text", nullable: false),
                    StackTrace = table.Column<string>(type: "text", nullable: true),
                    Parametros = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogErro", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LogOperacoes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DataHora = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: true),
                    UsuarioAlvoId = table.Column<int>(type: "integer", nullable: true),
                    Descricao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Ip = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Antes = table.Column<string>(type: "text", nullable: true),
                    Depois = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogOperacoes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LogErro_Codigo",
                table: "LogErro",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogErro_DataHora",
                table: "LogErro",
                column: "DataHora");

            migrationBuilder.CreateIndex(
                name: "IX_LogOperacoes_DataHora",
                table: "LogOperacoes",
                column: "DataHora");

            migrationBuilder.CreateIndex(
                name: "IX_LogOperacoes_UsuarioId",
                table: "LogOperacoes",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LogErro");

            migrationBuilder.DropTable(
                name: "LogOperacoes");
        }
    }
}
