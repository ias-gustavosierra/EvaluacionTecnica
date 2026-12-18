# Guía de extensión: anular un pedido antes del cierre (devuelve el cupo)

Para quien se incorpora al proyecto. Sigue los pasos en orden; cada uno termina con algo que puedes ejecutar. Tiempo estimado: 2–3 horas.

## 0. Entiende cómo está organizado el corte
```
src/Api/Domain/          Reglas de negocio sin dependencias (Pedido, Asesora, CalculadoraPedido)
src/Api/Application/     Un handler por caso de uso (sin librería mediator): RegistrarPedidoHandler, ObtenerAsesoraHandler
src/Api/Infrastructure/  EF Core, migraciones, semilla (AppDbContext.cs, Seed.cs)
src/Api/Program.cs       Endpoints, autenticación, DI
tests/Api.Tests/         Pruebas contra SQL Server real (Docker). Copia el estilo de PedidosApiTests.cs
web/                     Cliente Angular
```
Puesta en marcha: `docker compose up -d`, `dotnet ef database update --project src/Api`, `./test.sh` (todo debe estar en verde **antes** de tocar nada).

## 1. Decide las reglas (ya están decididas; no las cambies sin consultar)
- Solo la **dueña** del pedido puede anularlo (el código sale del token, nunca del cuerpo). Si el pedido no existe o es de otra asesora → **404** (no se revela que existe).
- Solo **antes del cierre** de su campaña; si no → `409 CAMPANA_CERRADA`.
- Al anular se **devuelve el cupo** (`valor a pagar` del pedido) y la asesora puede registrar un pedido nuevo en la campaña.
- Es **idempotente**: anular un pedido ya anulado responde `204` y **no** devuelve el cupo otra vez.
- Contrato: `POST /campanas/{campana}/pedidos/{id}/anulacion` → `204 No Content`; `id` con el formato que devuelve la API (`P-123`).

## 2. Dominio: `Pedido.Anular()`
En `Domain/Pedido.cs` agrega al agregado un método que cambia el estado (no hay columnas nuevas ni migración: el estado `Anulado` ya existe y la columna calculada `SlotVigente` libera el índice único cuando el pedido se anula):
```csharp
public bool Anular()
{
    if (Estado == EstadoPedido.Anulado) return false; // ya estaba anulado
    Estado = EstadoPedido.Anulado;
    return true;
}
```
Prueba unitaria sugerida en `tests/Api.Tests`: anular dos veces devuelve `true` y luego `false`.

## 3. Aplicación: comando y handler
Crea `Application/AnularPedidoHandler.cs`, siguiendo el patrón de `RegistrarPedidoHandler`:
```csharp
public sealed record AnularPedidoCommand(string AsesoraCodigo, string Campana, long PedidoId);
public abstract record ResultadoAnulacion
{
    public sealed record Anulado : ResultadoAnulacion;
    public sealed record Rechazado(string Codigo, string Mensaje) : ResultadoAnulacion;
    public sealed record NoEncontrado : ResultadoAnulacion;
}

public sealed class AnularPedidoHandler(AppDbContext db, ICatalogo catalogo, TimeProvider reloj)
    : ICommandHandler<AnularPedidoCommand, ResultadoAnulacion>
{
    public async Task<ResultadoAnulacion> Handle(AnularPedidoCommand cmd, CancellationToken ct)
    {
        var cat = await catalogo.Obtener(cmd.Campana, ct);
        if (cat is null) return new ResultadoAnulacion.NoEncontrado();

        var pedido = await db.Pedidos.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == cmd.PedidoId && p.AsesoraCodigo == cmd.AsesoraCodigo && p.Campana == cmd.Campana, ct);
        if (pedido is null) return new ResultadoAnulacion.NoEncontrado();                // ajeno o inexistente
        if (!cat.Campana.AceptaPedidos(reloj.GetUtcNow()))
            return new ResultadoAnulacion.Rechazado(CodigosNegocio.CampanaCerrada, "La campaña ya cerró.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // El UPDATE condicional decide quién "gana": solo una anulación concurrente ve filas = 1 y devuelve el cupo.
        var filas = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Pedido SET Estado = 'Anulado' WHERE Id = {pedido.Id} AND Estado <> 'Anulado'", ct);
        if (filas == 1)
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Asesora SET CupoUtilizado = CupoUtilizado - {pedido.ValorAPagar} WHERE Codigo = {cmd.AsesoraCodigo}", ct);
        await tx.CommitAsync(ct);
        return new ResultadoAnulacion.Anulado();                                          // idempotente: filas = 0 también es 204
    }
}
```
Por qué así (no lo "simplifiques"): leer el pedido, cambiar el estado y sumar el cupo en memoria permitiría que dos anulaciones simultáneas devuelvan el cupo **dos veces** (el mismo tipo de error del incidente 2026-17). Y no uses `SUM` sobre pedidos para recalcular el cupo.

## 4. Endpoint y registro
En `Program.cs`, junto a los demás servicios:
```csharp
builder.Services.AddScoped<ICommandHandler<AnularPedidoCommand, ResultadoAnulacion>, AnularPedidoHandler>();
```
Y junto a los demás endpoints (mira cómo `POST /campanas/{campana}/pedidos` toma el código de la asesora del token):
```csharp
app.MapPost("/campanas/{campana}/pedidos/{id}/anulacion", async (string campana, string id, ClaimsPrincipal user,
    ICommandHandler<AnularPedidoCommand, ResultadoAnulacion> handler, CancellationToken ct) =>
{
    if (!id.StartsWith("P-") || !long.TryParse(id[2..], out var pedidoId)) return Results.NotFound();
    var codigo = user.FindFirstValue(EmisorTokens.ClaimCodigo)!;
    return await handler.Handle(new(codigo, campana, pedidoId), ct) switch
    {
        ResultadoAnulacion.Anulado => Results.NoContent(),
        ResultadoAnulacion.Rechazado x => Results.Json(new { codigo = x.Codigo, mensaje = x.Mensaje }, statusCode: 409),
        _ => Results.NotFound(),
    };
}).RequireAuthorization();
```

## 5. Pruebas (obligatorias antes de abrir el PR)
Agrega a `tests/Api.Tests/PedidosApiTests.cs` (usa `F.ClienteDe(...)`, `Post(...)` y `F.ReiniciarAsync()` que ya existen):
1. Registrar el pedido 1 de `A-118230`, anularlo → `204`; `GET /asesoras/A-118230` muestra `cupoDisponible = 450000` y `pedidoCampanaActual = null`.
2. Anular dos veces → `204` las dos; el cupo sigue en 450000 (no 633725).
3. Anular el pedido de otra asesora → `404`; el cupo de la dueña no cambia.
4. Campaña cerrada (`F.Reloj.Ahora = ...2027-03-02`) → `409 CAMPANA_CERRADA`.
5. Después de anular se puede registrar un pedido nuevo (`201`) — comprueba que el índice único no lo bloquea.
6. Concurrencia: 20 anulaciones en paralelo del mismo pedido → todas `204`, cupo devuelto **una** vez (copia `Concurrencia_misma_asesora…`).
7. Sin token → `401`.

## 6. Lista de verificación del PR
- [ ] `./test.sh` en verde (servidor + cliente).
- [ ] No hay datos personales en logs ni respuestas nuevas (la anulación no devuelve cuerpo).
- [ ] No agregaste `SUM` ni lecturas por `AsesoraCodigo` sin índice. Para cualquier consulta nueva sobre `Pedido`, revisa las lecturas con `SET STATISTICS IO ON`.
- [ ] Registraste la decisión (qué alternativas viste) en `DECISIONES.md` y los riesgos nuevos en `RIESGOS.md`.
- [ ] Commits pequeños (dominio, handler, endpoint, pruebas).

## 7. Opcional: cliente Angular
En `web/src/app/core/api.service.ts` agrega `anularPedido(id)` (POST sin cuerpo) y en `pedido-page.html` un botón «Anular pedido» cuando `asesora.pedidoCampanaActual` exista. Pide confirmación (acción destructiva), mueve el foco al mensaje de resultado y vuelve a pedir `GET /asesoras/{codigo}` para refrescar el cupo. Añade su prueba en `pedido-page.spec.ts` y revisa axe.

## Errores frecuentes
- Tomar el código de asesora del cuerpo o de la ruta: **siempre** del token.
- Devolver `403` por pedido ajeno: usa `404` para no confirmar su existencia.
- Cambiar `Estado` con EF y sumar el cupo por separado fuera de la transacción.
- Olvidar que el índice único depende de `Estado` (por la columna calculada `SlotVigente`): si agregas estados nuevos, decide si cuentan como «vigentes».
