using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AberturaAgendaFuncionario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AgendaDiaAbertura",
                table: "Funcionarios",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AgendaDiasJanela",
                table: "Funcionarios",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "AgendaHoraAbertura",
                table: "Funcionarios",
                type: "interval",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AgendaModo",
                table: "Funcionarios",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "AgendaUltimoDia",
                table: "Funcionarios",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AgendaDiaAbertura",
                table: "Funcionarios");

            migrationBuilder.DropColumn(
                name: "AgendaDiasJanela",
                table: "Funcionarios");

            migrationBuilder.DropColumn(
                name: "AgendaHoraAbertura",
                table: "Funcionarios");

            migrationBuilder.DropColumn(
                name: "AgendaModo",
                table: "Funcionarios");

            migrationBuilder.DropColumn(
                name: "AgendaUltimoDia",
                table: "Funcionarios");
        }
    }
}
