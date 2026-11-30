using System.Reflection;
using ConstruApp.API.Controllers;
using Microsoft.AspNetCore.Authorization;

namespace ConstruApp.Tests;

public sealed class RetiroControllerTests
{
    [Fact]
    public void AutorizacionSeparaOperacionesDeConstructorYAdministrador()
    {
        var autorizacionClase = typeof(RetiroController).GetCustomAttributes<AuthorizeAttribute>().Single();
        Assert.Null(autorizacionClase.Roles);

        Assert.Equal("Constructor", Roles(nameof(RetiroController.GetBalance)));
        Assert.Equal("Constructor", Roles(nameof(RetiroController.GetHistorial)));
        Assert.Equal("Constructor", Roles(nameof(RetiroController.Solicitar)));
        Assert.Equal("Admin", Roles(nameof(RetiroController.GetAdmin)));
        Assert.Equal("Admin", Roles(nameof(RetiroController.CambiarEstado)));
    }

    private static string? Roles(string metodo) => typeof(RetiroController)
        .GetMethod(metodo)!
        .GetCustomAttribute<AuthorizeAttribute>()?
        .Roles;
}
