using System.Net;
using Microsoft.Extensions.Configuration.Json;

namespace ControlSupport.Api.Common.Configuracion;

internal static class RegistroConfiguracion
{
    /// <summary>
    /// Agrega appsettings.{Entorno}.local.json (opcional, ignorado por git) justo después de los demás
    /// archivos JSON: sobrescribe a appsettings.json, pero las variables de entorno siguen mandando.
    /// </summary>
    public static void AgregarArchivoLocal(ConfigurationManager configuracion, IHostEnvironment entorno)
    {
        var archivoLocal = new JsonConfigurationSource
        {
            Path = $"appsettings.{entorno.EnvironmentName}.local.json",
            Optional = true,
            ReloadOnChange = false,
            FileProvider = entorno.ContentRootFileProvider,
        };
        var ultimoJson = configuracion.Sources.ToList().FindLastIndex(fuente => fuente is JsonConfigurationSource);
        configuracion.Sources.Insert(ultimoJson + 1, archivoLocal);
    }

    /// <summary>Enlaza cada sección y la valida al arrancar: si algo falta o es inválido, la API no inicia.</summary>
    public static IServiceCollection AddConfiguracionValidada(this IServiceCollection services, IHostEnvironment entorno)
    {
        services.AddOptions<OpcionesBaseDatos>()
            .BindConfiguration(OpcionesBaseDatos.Seccion)
            .Validate(o => !string.IsNullOrWhiteSpace(o.Default), Falta("ConnectionStrings:Default"))
            .ValidateOnStart();

        services.AddOptions<OpcionesCors>()
            .BindConfiguration(OpcionesCors.Seccion)
            .Validate(o => entorno.IsDevelopment() || o.OrigenesPermitidos.Length > 0,
                "La configuración 'Cors:OrigenesPermitidos' no puede estar vacía fuera de Development.")
            .Validate(o => o.OrigenesPermitidos.All(EsOrigenValido),
                "La configuración 'Cors:OrigenesPermitidos' solo admite orígenes http(s) absolutos, sin ruta.")
            .ValidateOnStart();

        services.AddOptions<OpcionesRateLimiting>()
            .BindConfiguration(OpcionesRateLimiting.Seccion)
            .Validate(o => o.General.LimitePeticiones > 0, MayorQueCero("RateLimiting:General:LimitePeticiones"))
            .Validate(o => o.General.VentanaSegundos > 0, MayorQueCero("RateLimiting:General:VentanaSegundos"))
            .ValidateOnStart();

        services.AddOptions<OpcionesPaginacion>()
            .BindConfiguration(OpcionesPaginacion.Seccion)
            .Validate(o => o.TamanoMaximo > 0, MayorQueCero("Paginacion:TamanoMaximo"))
            .Validate(o => o.TamanoPorDefecto > 0 && o.TamanoPorDefecto <= o.TamanoMaximo,
                "La configuración 'Paginacion:TamanoPorDefecto' debe estar entre 1 y 'Paginacion:TamanoMaximo'.")
            .ValidateOnStart();

        services.AddOptions<OpcionesIdempotencia>()
            .BindConfiguration(OpcionesIdempotencia.Seccion)
            .Validate(o => o.RetencionHoras > 0, MayorQueCero("Idempotencia:RetencionHoras"))
            .ValidateOnStart();

        services.AddOptions<OpcionesDocumentacion>()
            .BindConfiguration(OpcionesDocumentacion.Seccion)
            .ValidateOnStart();

        services.AddOptions<OpcionesProxyConfiable>()
            .BindConfiguration(OpcionesProxyConfiable.Seccion)
            .Validate(o => o.Redes.All(red => IPNetwork.TryParse(red, out _)),
                "La configuración 'ProxyConfiable:Redes' solo admite redes CIDR válidas (por ejemplo 172.16.0.0/12).")
            .Validate(o => o.Proxies.All(ip => IPAddress.TryParse(ip, out _)),
                "La configuración 'ProxyConfiable:Proxies' solo admite direcciones IP válidas.")
            .ValidateOnStart();

        return services;
    }

    private static string Falta(string clave) => $"Falta la configuración obligatoria '{clave}'.";

    private static string MayorQueCero(string clave) => $"La configuración '{clave}' debe ser mayor que cero.";

    private static bool EsOrigenValido(string origen) =>
        Uri.TryCreate(origen, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && uri.AbsolutePath == "/"
        && !origen.EndsWith('/');
}
