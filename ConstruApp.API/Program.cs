using System.Text;
using System.Security.Claims;
using System.Threading.RateLimiting;
using ConstruApp.API.Services;
using ConstruApp.Core.Entities;
using ConstruApp.Core.Interfaces;
using ConstruApp.Infrastructure.Data;
using ConstruApp.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ── Secretos desde variables de entorno (override de appsettings.json) ────
var envVars = new Dictionary<string, string?>
{
    ["ConnectionStrings:DefaultConnection"] = Environment.GetEnvironmentVariable("CONNECTION_STRING"),
    ["JwtSettings:SecretKey"]              = Environment.GetEnvironmentVariable("JWT_SECRET_KEY"),
    ["Email:Password"]                     = Environment.GetEnvironmentVariable("EMAIL_PASSWORD"),
    ["Email:Usuario"]                      = Environment.GetEnvironmentVariable("EMAIL_USER"),
};
foreach (var (key, val) in envVars)
    if (!string.IsNullOrEmpty(val))
        builder.Configuration[key] = val;

// ── Base de datos (Azure SQL) ─────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.MigrationsAssembly("ConstruApp.Infrastructure")));

// ── Identity ───────────────────────────────────────────────────────────────
builder.Services.AddIdentity<Usuario, IdentityRole<int>>(options =>
{
    options.Password.RequireDigit           = true;
    options.Password.RequiredLength         = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase       = false;
    options.User.RequireUniqueEmail         = true;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// ── JWT ────────────────────────────────────────────────────────────────────
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey   = Encoding.UTF8.GetBytes(jwtSettings["SecretKey"]!);
var jwtIssuer   = jwtSettings["Issuer"] ?? "ConstruApp";
var jwtAudience = jwtSettings["Audience"] ?? "ConstruApp.Web";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme    = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer           = true,
        ValidateAudience         = true,
        ValidateLifetime         = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer              = jwtIssuer,
        ValidAudience            = jwtAudience,
        IssuerSigningKey         = new SymmetricSecurityKey(secretKey),
        ClockSkew                = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization();

// ── Rate Limiting ──────────────────────────────────────────────────────────────
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", cfg =>
    {
        cfg.Window            = TimeSpan.FromMinutes(1);
        cfg.PermitLimit       = 5;
        cfg.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        cfg.QueueLimit        = 0;
    });
    options.AddPolicy("entrevista-ia", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonimo",
        _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(1), PermitLimit = 6 }));
});

// ── Servicios ──────────────────────────────────────────────────────────────
builder.Services.AddScoped<IPermisosService,  PermisosService>();
builder.Services.AddScoped<IAuditoriaService, AuditoriaService>();
builder.Services.AddScoped<AccesoProyectoService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<Sprint4Service>();
builder.Services.AddScoped<OnvoCheckoutReconciler>();
builder.Services.AddSingleton<IProveedorCustodia, CustodiaPendienteOnvo>();
builder.Services.AddScoped<ConstruApp.API.Controllers.Sprint4ExceptionFilter>();
builder.Services.AddHostedService<Sprint4Worker>();
builder.Services.AddHttpClient();
builder.Services.Configure<OnvoMarketplaceOptions>(builder.Configuration.GetSection("Onvo:Marketplace"));
builder.Services.AddHttpClient<IOnvoMarketplaceClient, OnvoMarketplaceClient>((services, client) =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<OnvoMarketplaceOptions>>().Value;
    client.BaseAddress = Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var baseUri)
        ? baseUri : new Uri("https://api.onvopay.com/v1/");
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddHttpClient<ValidacionProyectoIa>(client => client.Timeout = TimeSpan.FromSeconds(45));
builder.Services.AddOptions<RangosPreciosOptions>()
    .Bind(builder.Configuration.GetSection(RangosPreciosOptions.SectionName))
    .Validate(options => options.EsValida(), "Los rangos de precios contienen tipos, límites o fuentes inválidos.")
    .ValidateOnStart();
var resendKey = builder.Configuration["Resend:ApiKey"];
if (!string.IsNullOrEmpty(resendKey))
    builder.Services.AddScoped<IEmailService, ResendEmailService>();
else
    builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IUnitOfWork,       UnitOfWork>();
builder.Services.AddOptions<CotizacionRequisitosOptions>()
    .Bind(builder.Configuration.GetSection(CotizacionRequisitosOptions.SectionName))
    .Validate(options => options.EsValida(), "Los requisitos de cotización contienen tipos o categorías inválidos.")
    .ValidateOnStart();

// ── Controllers + JSON ─────────────────────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(opt =>
    {
        opt.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

// ── Swagger ────────────────────────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title       = "ConstruApp API — Sprint 1",
        Version     = "v1",
        Description = "Autenticación y perfil de usuario"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name         = "Authorization",
        Type         = SecuritySchemeType.Http,
        Scheme       = "Bearer",
        BearerFormat = "JWT",
        In           = ParameterLocation.Header,
        Description  = "Ingresa el token JWT. Ejemplo: Bearer {token}"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// ── CORS ───────────────────────────────────────────────────────────────────
builder.Services.AddCors(options =>
{
    var devOrigins  = new[] {
        "http://localhost:5173", "https://localhost:5173",
        "http://localhost:5174", "https://localhost:5174",
        "http://localhost:5175", "https://localhost:5175",
        "http://127.0.0.1:5173", "https://127.0.0.1:5173",
        "http://127.0.0.1:5174", "https://127.0.0.1:5174",
        "http://127.0.0.1:5175", "https://127.0.0.1:5175",
    };
    var prodOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];

    options.AddPolicy("AppPolicy", policy =>
    {
        var origins = builder.Environment.IsDevelopment() ? devOrigins : prodOrigins;
        if (origins.Length > 0)
            policy.WithOrigins(origins).AllowAnyMethod().AllowAnyHeader().AllowCredentials();
        else
            policy.SetIsOriginAllowed(_ => true).AllowAnyMethod().AllowAnyHeader().AllowCredentials();
    });
});

var app = builder.Build();

// ── Migración automática + Seed ───────────────────────────────────────────
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    await DatabaseSeeder.SeedAsync(scope.ServiceProvider);
    await scope.ServiceProvider.GetRequiredService<Sprint4Service>().Inicializar();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"[Startup] ERROR: {ex.GetType().Name}: {ex.Message}");
    if (ex.InnerException != null)
        Console.Error.WriteLine($"[Startup] Inner: {ex.InnerException.GetType().Name}: {ex.InnerException.Message}");
    throw;
}

app.UseSwagger();
app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "ConstruApp Sprint 1 v1"));

app.MapGet("/api/health", async (AppDbContext db) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync();
        return Results.Ok(new { Status = "ok", Db = canConnect ? "connected" : "unreachable", Time = DateTime.UtcNow });
    }
    catch (Exception ex)
    {
        return Results.Ok(new { Status = "degraded", Db = "error", Error = ex.Message });
    }
});

app.UseCors("AppPolicy");
// Crear y configurar la misma raíz usada por los adjuntos, incluso en una instalación nueva.
var raizWeb = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
Directory.CreateDirectory(raizWeb);
var proveedorWeb = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(raizWeb);
app.Environment.WebRootPath = raizWeb;
app.Environment.WebRootFileProvider = proveedorWeb;
app.Lifetime.ApplicationStopped.Register(proveedorWeb.Dispose);
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (path.Equals("/sw.js", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/index.html", StringComparison.OrdinalIgnoreCase) ||
            !Path.HasExtension(path))
        {
            context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
            context.Response.Headers.Pragma = "no-cache";
            context.Response.Headers.Expires = "0";
        }
        else if (path.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        }
        return Task.CompletedTask;
    });
    await next();
});
app.UseStaticFiles();
if (app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
app.UseAuthentication();
app.UseMiddleware<ConstruApp.API.Middleware.EstadoAutorizacionMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program { }
