using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstruApp.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Sprint4Cesar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Calificaciones_ProyectoId",
                table: "Calificaciones");

            migrationBuilder.AddColumn<DateTime>(
                name: "AprobadoUtc",
                table: "Proyectos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CategoriaObraId",
                table: "Proyectos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EntregadoUtc",
                table: "Proyectos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                table: "Proyectos",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "EstadoRevision",
                table: "PortafolioItems",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "Pendiente");

            migrationBuilder.AddColumn<string>(
                name: "HistorialJson",
                table: "PortafolioItems",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "MotivoRevision",
                table: "PortafolioItems",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RevisadoUtc",
                table: "PortafolioItems",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RevisorId",
                table: "PortafolioItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                table: "PortafolioItems",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "ValorOriginal",
                table: "Configuraciones",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                table: "Configuraciones",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "DocumentoTexto",
                table: "CartasAceptacion",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EditadaUtc",
                table: "Calificaciones",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EsEvaluacionCliente",
                table: "Calificaciones",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                table: "Calificaciones",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "CategoriasObra",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NombreNormalizado = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Descripcion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TipoAnterior = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    Activa = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoriasObra", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ContenidosInformativos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Slug = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Titulo = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Texto = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Activo = table.Column<bool>(type: "bit", nullable: false),
                    HistorialJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContenidosInformativos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CustodiasPago",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProyectoId = table.Column<int>(type: "int", nullable: false),
                    ClienteId = table.Column<int>(type: "int", nullable: false),
                    ConstructorUsuarioId = table.Column<int>(type: "int", nullable: false),
                    Referencia = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ComisionPorcentaje = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Moneda = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Simulado = table.Column<bool>(type: "bit", nullable: false),
                    RecibidoUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LiberadoUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AvisadoUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustodiasPago", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustodiasPago_Proyectos_ProyectoId",
                        column: x => x.ProyectoId,
                        principalTable: "Proyectos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PreferenciasUsuarios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    NotificacionesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OcultarDatosPersonales = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PreferenciasUsuarios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PreferenciasUsuarios_Usuarios_Id",
                        column: x => x.Id,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Reclamos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProyectoId = table.Column<int>(type: "int", nullable: false),
                    AutorId = table.Column<int>(type: "int", nullable: false),
                    ContraparteId = table.Column<int>(type: "int", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Descripcion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Evidencia = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Resolucion = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AccionTomada = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreadoUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    VenceUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResueltoUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    HistorialJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reclamos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reclamos_Proyectos_ProyectoId",
                        column: x => x.ProyectoId,
                        principalTable: "Proyectos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reclamos_Usuarios_AutorId",
                        column: x => x.AutorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reclamos_Usuarios_ContraparteId",
                        column: x => x.ContraparteId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RevisionesEntrega",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProyectoId = table.Column<int>(type: "int", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    Accion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Comentario = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RevisionesEntrega", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RevisionesEntrega_Proyectos_ProyectoId",
                        column: x => x.ProyectoId,
                        principalTable: "Proyectos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RevisionesEntrega_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EspecialidadesCategoria",
                columns: table => new
                {
                    PerfilConstructorId = table.Column<int>(type: "int", nullable: false),
                    CategoriaObraId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EspecialidadesCategoria", x => new { x.PerfilConstructorId, x.CategoriaObraId });
                    table.ForeignKey(
                        name: "FK_EspecialidadesCategoria_CategoriasObra_CategoriaObraId",
                        column: x => x.CategoriaObraId,
                        principalTable: "CategoriasObra",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EspecialidadesCategoria_PerfilesConstructor_PerfilConstructorId",
                        column: x => x.PerfilConstructorId,
                        principalTable: "PerfilesConstructor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MovimientosCustodia",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustodiaId = table.Column<int>(type: "int", nullable: false),
                    Accion = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimientosCustodia", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MovimientosCustodia_CustodiasPago_CustodiaId",
                        column: x => x.CustodiaId,
                        principalTable: "CustodiasPago",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Proyectos_CategoriaObraId",
                table: "Proyectos",
                column: "CategoriaObraId");

            migrationBuilder.CreateIndex(
                name: "IX_Calificaciones_ProyectoId_EvaluadorId_EvaluadoId",
                table: "Calificaciones",
                columns: new[] { "ProyectoId", "EvaluadorId", "EvaluadoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CategoriasObra_NombreNormalizado",
                table: "CategoriasObra",
                column: "NombreNormalizado",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CategoriasObra_TipoAnterior",
                table: "CategoriasObra",
                column: "TipoAnterior",
                unique: true,
                filter: "[TipoAnterior] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ContenidosInformativos_Slug",
                table: "ContenidosInformativos",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustodiasPago_ProyectoId",
                table: "CustodiasPago",
                column: "ProyectoId");

            migrationBuilder.CreateIndex(
                name: "IX_CustodiasPago_Referencia",
                table: "CustodiasPago",
                column: "Referencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EspecialidadesCategoria_CategoriaObraId",
                table: "EspecialidadesCategoria",
                column: "CategoriaObraId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosCustodia_CustodiaId_Accion",
                table: "MovimientosCustodia",
                columns: new[] { "CustodiaId", "Accion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reclamos_AutorId",
                table: "Reclamos",
                column: "AutorId");

            migrationBuilder.CreateIndex(
                name: "IX_Reclamos_ContraparteId",
                table: "Reclamos",
                column: "ContraparteId");

            migrationBuilder.CreateIndex(
                name: "IX_Reclamos_Estado_VenceUtc",
                table: "Reclamos",
                columns: new[] { "Estado", "VenceUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Reclamos_ProyectoId",
                table: "Reclamos",
                column: "ProyectoId");

            migrationBuilder.CreateIndex(
                name: "IX_RevisionesEntrega_ProyectoId",
                table: "RevisionesEntrega",
                column: "ProyectoId");

            migrationBuilder.CreateIndex(
                name: "IX_RevisionesEntrega_UsuarioId",
                table: "RevisionesEntrega",
                column: "UsuarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_Proyectos_CategoriasObra_CategoriaObraId",
                table: "Proyectos",
                column: "CategoriaObraId",
                principalTable: "CategoriasObra",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            // Preserve recorded approvals and protect historical evaluations of clients.
            migrationBuilder.Sql("UPDATE p SET p.AprobadoUtc = c.FechaAceptacion FROM Proyectos p JOIN CartasAceptacion c ON c.ProyectoId = p.Id WHERE p.Estado = 'Completado' AND c.Aceptado = 1 AND c.FechaAceptacion IS NOT NULL");
            migrationBuilder.Sql("UPDATE c SET c.EsEvaluacionCliente = 1 FROM Calificaciones c JOIN Usuarios u ON u.Id = c.EvaluadoId WHERE u.Rol = 'Cliente'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Proyectos_CategoriasObra_CategoriaObraId",
                table: "Proyectos");

            migrationBuilder.DropTable(
                name: "ContenidosInformativos");

            migrationBuilder.DropTable(
                name: "EspecialidadesCategoria");

            migrationBuilder.DropTable(
                name: "MovimientosCustodia");

            migrationBuilder.DropTable(
                name: "PreferenciasUsuarios");

            migrationBuilder.DropTable(
                name: "Reclamos");

            migrationBuilder.DropTable(
                name: "RevisionesEntrega");

            migrationBuilder.DropTable(
                name: "CategoriasObra");

            migrationBuilder.DropTable(
                name: "CustodiasPago");

            migrationBuilder.DropIndex(
                name: "IX_Proyectos_CategoriaObraId",
                table: "Proyectos");

            migrationBuilder.DropIndex(
                name: "IX_Calificaciones_ProyectoId_EvaluadorId_EvaluadoId",
                table: "Calificaciones");

            migrationBuilder.DropColumn(
                name: "AprobadoUtc",
                table: "Proyectos");

            migrationBuilder.DropColumn(
                name: "CategoriaObraId",
                table: "Proyectos");

            migrationBuilder.DropColumn(
                name: "EntregadoUtc",
                table: "Proyectos");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Proyectos");

            migrationBuilder.DropColumn(
                name: "EstadoRevision",
                table: "PortafolioItems");

            migrationBuilder.DropColumn(
                name: "HistorialJson",
                table: "PortafolioItems");

            migrationBuilder.DropColumn(
                name: "MotivoRevision",
                table: "PortafolioItems");

            migrationBuilder.DropColumn(
                name: "RevisadoUtc",
                table: "PortafolioItems");

            migrationBuilder.DropColumn(
                name: "RevisorId",
                table: "PortafolioItems");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "PortafolioItems");

            migrationBuilder.DropColumn(
                name: "ValorOriginal",
                table: "Configuraciones");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Configuraciones");

            migrationBuilder.DropColumn(
                name: "DocumentoTexto",
                table: "CartasAceptacion");

            migrationBuilder.DropColumn(
                name: "EditadaUtc",
                table: "Calificaciones");

            migrationBuilder.DropColumn(
                name: "EsEvaluacionCliente",
                table: "Calificaciones");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Calificaciones");

            migrationBuilder.CreateIndex(
                name: "IX_Calificaciones_ProyectoId",
                table: "Calificaciones",
                column: "ProyectoId");
        }
    }
}
