using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace NaturalAndina.Api.Infrastructure;

public sealed class OpcionesJwt
{
    public string Clave { get; set; } = "";
    public string Emisor { get; set; } = "natural-andina-pruebas";
    public int MinutosVigencia { get; set; } = 5; // política: sesión expira tras 5 min de inactividad
}

/// <summary>Emite tokens de prueba (sin proveedor real de autenticación). El claim "codigo" identifica a la asesora.</summary>
public sealed class EmisorTokens(Microsoft.Extensions.Options.IOptions<OpcionesJwt> opciones)
{
    public const string ClaimCodigo = "codigo";
    private readonly OpcionesJwt _o = opciones.Value;

    public static SymmetricSecurityKey Llave(OpcionesJwt o) => new(Encoding.UTF8.GetBytes(o.Clave));

    public string Emitir(string codigoAsesora)
    {
        var token = new JwtSecurityToken(_o.Emisor, _o.Emisor, [new Claim(ClaimCodigo, codigoAsesora)],
            expires: DateTime.UtcNow.AddMinutes(_o.MinutosVigencia),
            signingCredentials: new SigningCredentials(Llave(_o), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
