using ControlSupport.Api.Common.Correo;
using ControlSupport.Api.Features.Autenticacion.CambiarContexto;
using ControlSupport.Api.Features.Autenticacion.CerrarSesion;
using ControlSupport.Api.Features.Autenticacion.Comun;
using ControlSupport.Api.Features.Autenticacion.IniciarSesion;
using ControlSupport.Api.Features.Autenticacion.ObtenerPoliticaContrasena;
using ControlSupport.Api.Features.Autenticacion.RenovarSesion;
using ControlSupport.Api.Features.Autenticacion.RestablecerContrasena;
using ControlSupport.Api.Features.Autenticacion.RevocarSesionesUsuario;
using ControlSupport.Api.Features.Autenticacion.SolicitarRecuperacion;

namespace ControlSupport.Api.Features.Autenticacion;

/// <summary>Grupo /api/v1/auth (spec autenticacion; design D13).</summary>
public static class AutenticacionEndpoints
{
    public const string Etiqueta = "Autenticación";

    public static IServiceCollection AddAutenticacion(this IServiceCollection services) =>
        services.AddScoped<ServicioSesion>().AddCorreo().AddHostedService<SemillaInicial>();

    public static void Mapear(RouteGroupBuilder v1)
    {
        var auth = v1.MapGroup("/auth").WithTags(Etiqueta);
        IniciarSesionEndpoint.Mapear(auth);
        RenovarSesionEndpoint.Mapear(auth);
        CerrarSesionEndpoint.Mapear(auth);
        CambiarContextoEndpoint.Mapear(auth);
        SolicitarRecuperacionEndpoint.Mapear(auth);
        RestablecerContrasenaEndpoint.Mapear(auth);
        ObtenerPoliticaContrasenaEndpoint.Mapear(auth);
        RevocarSesionesUsuarioEndpoint.Mapear(auth);
    }
}
