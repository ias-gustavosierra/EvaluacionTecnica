using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NaturalAndina.Api.Application;
using NaturalAndina.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default"), s => s.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));
// Solo para demos/desarrollo: congela el reloj dentro de la ventana de la campaña 2027-03 (ver appsettings.Development.json).
builder.Services.AddSingleton<TimeProvider>(builder.Configuration["Reloj:FechaFija"] is { } f
    ? new RelojFijo(DateTimeOffset.Parse(f)) : TimeProvider.System);
builder.Services.AddSingleton<ICatalogo, CatalogoEnMemoria>();
builder.Services.AddScoped<ICommandHandler<RegistrarPedidoCommand, ResultadoRegistro>, RegistrarPedidoHandler>();
builder.Services.AddScoped<IQueryHandler<ObtenerAsesoraQuery, AsesoraDto?>, ObtenerAsesoraHandler>();

builder.Services.Configure<OpcionesJwt>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton<EmisorTokens>();
var jwt = builder.Configuration.GetSection("Jwt").Get<OpcionesJwt>() ?? new();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Emisor, ValidAudience = jwt.Emisor, IssuerSigningKey = EmisorTokens.Llave(jwt),
        ClockSkew = TimeSpan.Zero,
    };
});
builder.Services.AddAuthorization();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origenes").Get<string[]>() ?? [])
    .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")
    .WithMethods("GET", "POST")
    .WithExposedHeaders("X-Token")));

var app = builder.Build();

// Solo demo/contenedor: aplica las migraciones al iniciar. En producción se ejecutan como paso de despliegue.
if (app.Configuration.GetValue<bool>("Migraciones:AplicarAlIniciar"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// Sesión deslizante: cada petición autenticada devuelve un token renovado por otros 5 min (sin endpoint extra).
app.Use(async (ctx, next) =>
{
    ctx.Response.OnStarting(() =>
    {
        if (ctx.User.FindFirstValue(EmisorTokens.ClaimCodigo) is { } codigo && ctx.Response.StatusCode < 400)
            ctx.Response.Headers["X-Token"] = ctx.RequestServices.GetRequiredService<EmisorTokens>().Emitir(codigo);
        return Task.CompletedTask;
    });
    await next();
});

app.MapGet("/asesoras/{codigo}", async (string codigo, ClaimsPrincipal user,
    IQueryHandler<ObtenerAsesoraQuery, AsesoraDto?> handler, CancellationToken ct) =>
{
    if (user.FindFirstValue(EmisorTokens.ClaimCodigo) != codigo) return Results.Forbid(); // antes del 404: no se enumeran asesoras
    var dto = await handler.Handle(new(codigo, Seed.CampanaActual), ct);
    return dto is null ? Results.NotFound() : Results.Ok(dto);
}).RequireAuthorization();

app.MapPost("/campanas/{campana}/pedidos", async (string campana, SolicitudPedido body, ClaimsPrincipal user,
    [FromHeader(Name = "Idempotency-Key")] string? clave,
    ICommandHandler<RegistrarPedidoCommand, ResultadoRegistro> handler, CancellationToken ct) =>
{
    var codigo = user.FindFirstValue(EmisorTokens.ClaimCodigo)!; // la asesora sale del token, nunca del cuerpo
    if (clave is { Length: > 64 }) clave = null;
    var r = await handler.Handle(new(codigo, campana, body.Lineas, body.DireccionEntrega, body.CelularContacto, clave), ct);
    return r switch
    {
        ResultadoRegistro.Creado c => Results.Json(c.Pedido, statusCode: 201),
        ResultadoRegistro.Invalido i => Results.Json(new { errores = i.Errores.Select(e => new { campo = e.Campo, codigo = e.Codigo, mensaje = e.Mensaje }) }, statusCode: 422),
        ResultadoRegistro.Rechazado x => Results.Json(new { codigo = x.Codigo, mensaje = x.Mensaje }, statusCode: 409),
        _ => Results.NotFound(),
    };
}).RequireAuthorization();

if (app.Environment.IsDevelopment())
{
    // Solo desarrollo: emite el token de prueba. No forma parte del contrato.
    app.MapPost("/dev/token/{codigo}", (string codigo, EmisorTokens t) => Results.Ok(new { token = t.Emitir(codigo) }));
}

app.Run();

public sealed record SolicitudPedido(IReadOnlyList<LineaEntrada>? Lineas, string? DireccionEntrega, string? CelularContacto);
public partial class Program;

public sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider { public override DateTimeOffset GetUtcNow() => ahora.ToUniversalTime(); }
