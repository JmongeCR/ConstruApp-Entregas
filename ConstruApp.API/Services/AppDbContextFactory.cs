using ConstruApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ConstruApp.API.Services;

// Design-time tools do not require JWT, email or payment credentials and never seed application data.
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("CONSTRUAPP_DESIGN_CONNECTION")
            ?? "Server=localhost;Database=ConstruApp_DesignTimeOnly;Integrated Security=true;TrustServerCertificate=true";
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options);
    }
}
