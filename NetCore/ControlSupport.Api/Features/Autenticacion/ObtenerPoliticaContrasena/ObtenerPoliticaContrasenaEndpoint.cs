using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Plataforma;
using Microsoft.Extensions.Options;

namespace ControlSupport.Api.Features.Autenticacion.ObtenerPoliticaContrasena;

public sealed record PoliticaContrasenaResponse(
    int LongitudMinima, int LongitudMaxima, bool RequiereMayuscula, bool RequiereMinuscula, bool RequiereDigito);

/// <summary>GET /api/v1/auth/politica-contrasena (anónimo): la web valida con mensajes traducidos (design D8).</summary>
public static class ObtenerPoliticaContrasenaEndpoint
{
    public static void Mapear(RouteGroupBuilder auth) =>
        auth.MapGet("/politica-contrasena", (IOptions<OpcionesAutenticacion> opciones) =>
            {
                var politica = opciones.Value.PoliticaContrasena;
                return TypedResults.Ok(new PoliticaContrasenaResponse(
                    politica.LongitudMinima, politica.LongitudMaxima,
                    politica.RequiereMayuscula, politica.RequiereMinuscula, politica.RequiereDigito));
            })
            .WithName("ObtenerPoliticaContrasena")
            .WithSummary("Política de contraseña vigente.")
            .AllowAnonymous()
            .RequireRateLimiting(PlataformaApi.PoliticaLimiteAutenticacion);
}
