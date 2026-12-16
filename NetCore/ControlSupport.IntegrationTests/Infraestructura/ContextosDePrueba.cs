using System.Net;
using System.Security.Claims;
using ControlSupport.Api.Common.Auditoria;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.IntegrationTests.Infraestructura;

/// <summary>Contextos de EF con el contexto de empresa de una petición simulada (design D3).</summary>
public static class ContextosDePrueba
{
    /// <summary>Como una petición autenticada con el contexto activo en la empresa dada.</summary>
    public static ControlSupportDbContext ConEmpresa(string cadenaConexion, Guid empresaId, Guid? usuarioId = null) =>
        Crear(cadenaConexion, new ContextoEmpresa(AccesoConUsuario(empresaId, usuarioId ?? Guid.CreateVersion7())));

    /// <summary>Como una petición autenticada, con el interceptor de auditoría y aislamiento de la API.</summary>
    public static ControlSupportDbContext ConAuditoria(
        string cadenaConexion, Guid empresaId, Guid usuarioId, IClock reloj, string ip = "10.0.0.5")
    {
        var acceso = AccesoConUsuario(empresaId, usuarioId);
        acceso.HttpContext!.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        return Crear(cadenaConexion, new ContextoEmpresa(acceso), new InterceptorAuditoria(acceso, reloj));
    }

    /// <summary>Como una petición anónima: sin empresa en el contexto.</summary>
    public static ControlSupportDbContext SinEmpresa(string cadenaConexion) =>
        Crear(cadenaConexion, new ContextoEmpresa(new HttpContextAccessor { HttpContext = new DefaultHttpContext() }));

    public static HttpContextAccessor AccesoConUsuario(Guid empresaId, Guid usuarioId)
    {
        var identidad = new ClaimsIdentity(
            [new Claim(ClaimsSesion.UsuarioId, usuarioId.ToString()), new Claim(ClaimsSesion.EmpresaId, empresaId.ToString())],
            authenticationType: "Prueba");
        return new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identidad) } };
    }

    private static ControlSupportDbContext Crear(
        string cadenaConexion, ContextoEmpresa contextoEmpresa, InterceptorAuditoria? interceptor = null)
    {
        var opciones = new DbContextOptionsBuilder<ControlSupportDbContext>();
        ControlSupportDbContextFactory.ConfigurarNpgsql(opciones, cadenaConexion);
        if (interceptor is not null)
        {
            opciones.AddInterceptors(interceptor);
        }

        return new ControlSupportDbContext(opciones.Options, contextoEmpresa);
    }
}
