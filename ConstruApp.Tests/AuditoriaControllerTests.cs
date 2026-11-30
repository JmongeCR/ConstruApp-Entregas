using System.Text;
using ConstruApp.API.Controllers;
using ConstruApp.Core.Entities;
using ConstruApp.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ConstruApp.Tests;

public sealed class AuditoriaControllerTests
{
    [Fact]
    public async Task LogsFiltraPorAccionYPaginaEnOrdenDescendente()
    {
        await using var db = CrearDb();
        db.AuditoriaLogs.AddRange(
            Log(1, "Login", "Auth", "primero"),
            Log(2, "CambiarRol", "Admin", "segundo"),
            Log(3, "CambiarRol", "Admin", "tercero"));
        await db.SaveChangesAsync();

        var ok = Assert.IsType<OkObjectResult>(await new AuditoriaController(db)
            .Logs(new(Accion: "CambiarRol", Page: 1, Limit: 1), default));
        var json = System.Text.Json.JsonSerializer.SerializeToElement(ok.Value,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        Assert.Equal(2, json.GetProperty("total").GetInt32());
        Assert.Equal(3, json.GetProperty("data")[0].GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task ExportarUsaLosMismosFiltrosYNeutralizaFormulasCsv()
    {
        await using var db = CrearDb();
        db.AuditoriaLogs.AddRange(
            Log(1, "Login", "Auth", "normal"),
            Log(2, "CambiarRol", "Admin", "=HYPERLINK(\"malicioso\")"));
        await db.SaveChangesAsync();

        var archivo = Assert.IsType<FileContentResult>(await new AuditoriaController(db)
            .Exportar(new(Accion: "CambiarRol"), default));
        var csv = Encoding.UTF8.GetString(archivo.FileContents).TrimStart('\uFEFF');
        Assert.Contains("CambiarRol", csv);
        Assert.DoesNotContain(",Login,", csv);
        Assert.Contains("\"'=HYPERLINK(\"\"malicioso\"\")\"", csv);
        Assert.Equal("text/csv; charset=utf-8", archivo.ContentType);
    }

    private static AppDbContext CrearDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static AuditoriaLog Log(int id, string accion, string modulo, string detalle) => new()
    {
        Id = id, UsuarioNombre = "Admin", Accion = accion, Modulo = modulo,
        Detalle = detalle, Fecha = new DateTime(2026, 11, 1, 0, id, 0, DateTimeKind.Utc)
    };
}
