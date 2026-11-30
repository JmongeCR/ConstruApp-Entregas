using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstruApp.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Sprint4Mensajeria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EstadosConversacionUsuario",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    ProyectoId = table.Column<int>(type: "int", nullable: false),
                    Archivada = table.Column<bool>(type: "bit", nullable: false),
                    Prioritaria = table.Column<bool>(type: "bit", nullable: false),
                    FechaActualizacion = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstadosConversacionUsuario", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EstadosConversacionUsuario_Proyectos_ProyectoId",
                        column: x => x.ProyectoId,
                        principalTable: "Proyectos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EstadosConversacionUsuario_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EstadosConversacionUsuario_ProyectoId",
                table: "EstadosConversacionUsuario",
                column: "ProyectoId");

            migrationBuilder.CreateIndex(
                name: "IX_EstadosConversacionUsuario_UsuarioId_Archivada_Prioritaria",
                table: "EstadosConversacionUsuario",
                columns: new[] { "UsuarioId", "Archivada", "Prioritaria" });

            migrationBuilder.CreateIndex(
                name: "IX_EstadosConversacionUsuario_UsuarioId_ProyectoId",
                table: "EstadosConversacionUsuario",
                columns: new[] { "UsuarioId", "ProyectoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EstadosConversacionUsuario");
        }
    }
}
