using System.Data;
using Microsoft.Data.SqlClient;

namespace NaturalAndina.Api.Infrastructure;

/// <summary>Parámetros SQL con el tipo exacto de la columna (evita conversiones implícitas que impiden usar los índices).</summary>
public static class Sql
{
    public static SqlParameter BigInt(string nombre, long valor) => new(nombre, SqlDbType.BigInt) { Value = valor };
    /// <summary>Código de asesora: varchar(10), igual que Asesora.Codigo / Pedido.AsesoraCodigo.</summary>
    public static SqlParameter Codigo(string nombre, string valor) => new(nombre, SqlDbType.VarChar, 10) { Value = valor };
}
