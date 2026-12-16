using System.Security.Claims;
using System.Text;
using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Tiempo;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ControlSupport.Api.Common.Seguridad;

/// <summary>Datos que van en el access token: el usuario y el contexto activo con sus roles.</summary>
public sealed record DatosAccessToken(Guid UsuarioId, string Email, Guid EmpresaId, Guid LocationId, IReadOnlyCollection<string> Roles);

public sealed record AccessTokenEmitido(string Token, DateTimeOffset ExpiraEn);

/// <summary>Firma el access token JWT (HS256) con la hora de <see cref="IClock"/> (design D3).</summary>
public sealed class EmisorAccessToken(IOptions<OpcionesJwt> opciones, IClock reloj)
{
    private static readonly JsonWebTokenHandler Manejador = new();

    public static SymmetricSecurityKey CrearClave(string claveFirma) => new(Encoding.UTF8.GetBytes(claveFirma));

    public AccessTokenEmitido Emitir(DatosAccessToken datos)
    {
        var jwt = opciones.Value;
        var ahora = reloj.UtcNow;
        var expiraEn = ahora.AddMinutes(jwt.MinutosAccessToken);

        var identidad = new ClaimsIdentity(
        [
            new Claim(ClaimsSesion.UsuarioId, datos.UsuarioId.ToString()),
            new Claim(ClaimsSesion.Email, datos.Email),
            new Claim(ClaimsSesion.EmpresaId, datos.EmpresaId.ToString()),
            new Claim(ClaimsSesion.LocationId, datos.LocationId.ToString()),
            new Claim(ClaimsSesion.IdToken, Guid.CreateVersion7().ToString()),
            .. datos.Roles.Select(rol => new Claim(ClaimsSesion.Roles, rol)),
        ]);

        var token = Manejador.CreateToken(new SecurityTokenDescriptor
        {
            Subject = identidad,
            Issuer = jwt.Emisor,
            Audience = jwt.Audiencia,
            IssuedAt = ahora.UtcDateTime,
            NotBefore = ahora.UtcDateTime,
            Expires = expiraEn.UtcDateTime,
            SigningCredentials = new SigningCredentials(CrearClave(jwt.ClaveFirma), SecurityAlgorithms.HmacSha256),
        });
        return new AccessTokenEmitido(token, expiraEn);
    }
}
