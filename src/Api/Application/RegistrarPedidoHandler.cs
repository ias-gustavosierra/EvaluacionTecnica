using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NaturalAndina.Api.Domain;
using NaturalAndina.Api.Infrastructure;

namespace NaturalAndina.Api.Application;

/// <summary>
/// Caso de uso de escritura. Camino caliente del cierre: solo búsquedas por índice (O(1) por asesora),
/// reserva de cupo atómica con UPDATE condicional y unicidad garantizada por la BD. Nunca se hace SUM sobre pedidos.
/// </summary>
public sealed class RegistrarPedidoHandler(AppDbContext db, ICatalogo catalogo, TimeProvider reloj,
    ILogger<RegistrarPedidoHandler> log) : ICommandHandler<RegistrarPedidoCommand, ResultadoRegistro>
{
    public async Task<ResultadoRegistro> Handle(RegistrarPedidoCommand cmd, CancellationToken ct)
    {
        var cat = await catalogo.Obtener(cmd.Campana, ct);
        if (cat is null) return new ResultadoRegistro.NoEncontrado();

        var asesora = await db.Asesoras.AsNoTracking().FirstOrDefaultAsync(a => a.Codigo == cmd.AsesoraCodigo, ct);
        if (asesora is null) return new ResultadoRegistro.NoEncontrado();

        var ahora = reloj.GetUtcNow();
        if (!cat.Campana.AceptaPedidos(ahora))
            return new ResultadoRegistro.Rechazado(CodigosNegocio.CampanaCerrada, "La campaña no está recibiendo pedidos.");
        if (!asesora.PuedeRegistrarPedidos)
            return new ResultadoRegistro.Rechazado(CodigosNegocio.AsesoraSuspendida, "La asesora está suspendida y no puede registrar pedidos.");

        var (errores, lineas) = ValidadorPedido.Validar(cmd, cat.Productos);
        if (errores.Count > 0) return new ResultadoRegistro.Invalido(errores);

        // Reintento o doble envío: se responde con el pedido ya registrado, sin tocar el cupo. (Búsqueda por índice único.)
        var existente = await BuscarVigente(cmd, ct);
        if (existente is not null) return Respuesta(existente, cmd.ClaveIdempotencia, asesora.CupoDisponible);

        var calculo = CalculadoraPedido.Calcular(lineas);
        if (calculo.ValorCatalogo < CalculadoraPedido.PedidoMinimo)
            return new ResultadoRegistro.Rechazado(CodigosNegocio.PedidoMinimo,
                $"El valor catálogo del pedido debe ser de al menos {CalculadoraPedido.PedidoMinimo.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.')} pesos.");
        if (!asesora.TieneCupoPara(calculo.ValorAPagar)) return SinCupo();

        var pedido = Pedido.Registrar(cmd.Campana, cmd.AsesoraCodigo, lineas, cmd.DireccionEntrega!.Trim(),
            cmd.CelularContacto!, ahora, cmd.ClaveIdempotencia);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // 1) INSERT primero: el índice único serializa los envíos de la misma asesora. Un reintento o doble envío
            //    falla aquí (2601/2627) y nunca llega a evaluar el cupo ya consumido por el primero (el 409 falso de 2026-17).
            db.Pedidos.Add(pedido);
            await db.SaveChangesAsync(ct);
            // 2) Reserva atómica: lee y escribe en una sola sentencia; dos pedidos simultáneos no pueden pasar ambos.
            // Parámetros tipados: con ExecuteSqlInterpolated el código viaja como nvarchar(4000), SQL Server convierte la
            // columna varchar(10) y recorre las 180.000 asesoras en cada pedido (medido: 4.210 lecturas, ~6 s bajo carga).
            var filas = await db.Database.ExecuteSqlRawAsync(
                "UPDATE Asesora SET CupoUtilizado = CupoUtilizado + @valor WHERE Codigo = @codigo AND CupoAsignado - CupoUtilizado >= @valor",
                [Infrastructure.Sql.BigInt("@valor", pedido.ValorAPagar), Infrastructure.Sql.Codigo("@codigo", cmd.AsesoraCodigo)], ct);
            if (filas == 0) { await tx.RollbackAsync(ct); return SinCupo(); }
            var cupo = await db.Asesoras.AsNoTracking().Where(a => a.Codigo == cmd.AsesoraCodigo)
                .Select(a => a.CupoAsignado - a.CupoUtilizado).SingleAsync(ct);
            await tx.CommitAsync(ct);
            return new ResultadoRegistro.Creado(ADto(pedido, cupo));
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Carrera perdida contra otro envío de la misma asesora: la transacción revierte la reserva de cupo.
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            var ganador = await BuscarVigente(cmd, ct);
            var cupo = await db.Asesoras.AsNoTracking().Where(a => a.Codigo == cmd.AsesoraCodigo)
                .Select(a => a.CupoAsignado - a.CupoUtilizado).SingleAsync(ct);
            log.LogInformation("Envío concurrente resuelto por restricción única (asesora {Asesora})", cmd.AsesoraCodigo);
            return ganador is null
                ? new ResultadoRegistro.Rechazado(CodigosNegocio.PedidoDuplicado, "La asesora ya tiene un pedido registrado en la campaña.")
                : Respuesta(ganador, cmd.ClaveIdempotencia, cupo);
        }
    }

    private Task<Pedido?> BuscarVigente(RegistrarPedidoCommand cmd, CancellationToken ct) =>
        db.Pedidos.AsNoTracking()
            .Where(p => p.AsesoraCodigo == cmd.AsesoraCodigo && p.Campana == cmd.Campana && p.Estado != EstadoPedido.Anulado)
            .FirstOrDefaultAsync(ct);

    private static ResultadoRegistro Respuesta(Pedido existente, string? clave, long cupo) =>
        clave is not null && existente.ClaveIdempotencia == clave
            ? new ResultadoRegistro.Creado(ADto(existente, cupo)) // mismo envío reintentado: misma respuesta
            : new ResultadoRegistro.Rechazado(CodigosNegocio.PedidoDuplicado, "La asesora ya tiene un pedido registrado en la campaña.");

    private static ResultadoRegistro SinCupo() =>
        new ResultadoRegistro.Rechazado(CodigosNegocio.CupoInsuficiente, "El valor a pagar supera el cupo disponible.");

    private static PedidoCreado ADto(Pedido p, long cupo) =>
        new(Pedido.FormatoId(p.Id), p.Campana, p.ValorCatalogo, p.Ganancia, p.AyudasVentas, p.ValorAPagar, cupo);
}
