using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using NaturalAndina.Api.Infrastructure;

namespace Api.Tests;

public sealed class RelojPrueba(DateTimeOffset ahora) : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = ahora;
    public override DateTimeOffset GetUtcNow() => Ahora.ToUniversalTime();
}

public sealed class ProveedorLogsEnMemoria : ILoggerProvider
{
    public static readonly List<string> Mensajes = [];
    public ILogger CreateLogger(string categoryName) => new L();
    public void Dispose() { }
    private sealed class L : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> f)
        { lock (Mensajes) Mensajes.Add(f(state, ex) + ex); }
    }
}

/// <summary>API real contra SQL Server (Docker, ver README) en una base de datos propia por ejecución, migrada con EF.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public readonly RelojPrueba Reloj = new(new DateTimeOffset(2027, 2, 20, 10, 0, 0, TimeSpan.FromHours(-5)));
    private readonly string _cadena;
    private readonly string _bd = "NA_Test_" + Guid.NewGuid().ToString("N")[..8];

    public ApiFactory()
    {
        var master = Environment.GetEnvironmentVariable("TEST_SQL")
            ?? "Server=localhost,14333;User Id=sa;Password=Dev_Passw0rd!2027;TrustServerCertificate=True;Max Pool Size=200";
        _cadena = $"{master};Database={_bd}";
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _cadena);
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<TimeProvider>();
            s.AddSingleton<TimeProvider>(Reloj);
        });
        // Nivel Trace para todas las categorías: si algo (EF, ASP.NET, handlers) registrara PII, la prueba lo vería.
        builder.ConfigureLogging(l =>
        {
            l.ClearProviders();
            l.AddProvider(new ProveedorLogsEnMemoria());
            l.AddFilter<ProveedorLogsEnMemoria>(null, LogLevel.Trace);
        });
    }

    public async Task InicializarAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    /// <summary>Deja la BD como la semilla: sin pedidos y con el pendiente anterior de cada asesora.</summary>
    public async Task ReiniciarAsync()
    {
        Reloj.Ahora = new DateTimeOffset(2027, 2, 20, 10, 0, 0, TimeSpan.FromHours(-5));
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync("DELETE FROM LineaPedido; DELETE FROM Pedido;");
        foreach (var a in Seed.Asesoras)
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE Asesora SET CupoUtilizado = {a.CupoUtilizado} WHERE Codigo = {a.Codigo}");
    }

    public T Servicio<T>(Func<IServiceProvider, T> f) { using var s = Services.CreateScope(); return f(s.ServiceProvider); }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try
            {
                using var scope = Services.CreateScope();
                scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeleted();
            }
            catch { /* limpieza de mejor esfuerzo */ }
        }
        base.Dispose(disposing);
    }

    public HttpClient ClienteDe(string codigoAsesora)
    {
        var c = CreateClient();
        var token = Services.GetRequiredService<EmisorTokens>().Emitir(codigoAsesora);
        c.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return c;
    }
}
