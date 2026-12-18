using System.Text.Json;

namespace NaturalAndina.Api.Application;

public interface ICommandHandler<in TCommand, TResult> { Task<TResult> Handle(TCommand command, CancellationToken ct); }
public interface IQueryHandler<in TQuery, TResult> { Task<TResult> Handle(TQuery query, CancellationToken ct); }

public sealed record ErrorCampo(string Campo, string Codigo, string Mensaje);

/// <summary>Línea tal como llega por HTTP (laxa a propósito para poder responder 422 por campo y no un 400 genérico).</summary>
public sealed record LineaEntrada(string? Codigo, JsonElement? Cantidad);

public sealed record RegistrarPedidoCommand(string AsesoraCodigo, string Campana, IReadOnlyList<LineaEntrada>? Lineas,
    string? DireccionEntrega, string? CelularContacto, string? ClaveIdempotencia);

public sealed record PedidoCreado(string Id, string Campana, long ValorCatalogo, long Ganancia, long AyudasVentas,
    long ValorAPagar, long CupoDisponible);

public abstract record ResultadoRegistro
{
    public sealed record Creado(PedidoCreado Pedido) : ResultadoRegistro;
    public sealed record Invalido(IReadOnlyList<ErrorCampo> Errores) : ResultadoRegistro;
    public sealed record Rechazado(string Codigo, string Mensaje) : ResultadoRegistro;
    public sealed record NoEncontrado : ResultadoRegistro;
}

public static class CodigosNegocio
{
    public const string PedidoMinimo = "PEDIDO_MINIMO";
    public const string CupoInsuficiente = "CUPO_INSUFICIENTE";
    public const string CampanaCerrada = "CAMPANA_CERRADA";
    public const string AsesoraSuspendida = "ASESORA_SUSPENDIDA";
    /// <summary>Extensión al contrato (ver DECISIONES.md): ya existe un pedido vigente de la asesora en la campaña.</summary>
    public const string PedidoDuplicado = "PEDIDO_DUPLICADO";
}
