using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IndicesAgendamentosPainel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Agendamentos_DataAgendamento_FuncionarioId",
                table: "Agendamentos",
                columns: new[] { "DataAgendamento", "FuncionarioId" });

            migrationBuilder.CreateIndex(
                name: "IX_Agendamentos_StatusAgendamento",
                table: "Agendamentos",
                column: "StatusAgendamento");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Agendamentos_DataAgendamento_FuncionarioId",
                table: "Agendamentos");

            migrationBuilder.DropIndex(
                name: "IX_Agendamentos_StatusAgendamento",
                table: "Agendamentos");
        }
    }
}
