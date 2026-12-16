using System.Net;
using System.Net.Mail;
using System.Text;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using FluentValidation;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Options;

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
            .Validate(o => o.Autenticacion.LimitePeticiones > 0, MayorQueCero("RateLimiting:Autenticacion:LimitePeticiones"))
            .Validate(o => o.Autenticacion.VentanaSegundos > 0, MayorQueCero("RateLimiting:Autenticacion:VentanaSegundos"))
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

        AddConfiguracionAutenticacion(services);
        return services;
    }

    /// <summary>JWT, autenticación, correo, web y semilla (F0-3; design D15).</summary>
    private static void AddConfiguracionAutenticacion(IServiceCollection services)
    {
        services.AddOptions<OpcionesJwt>()
            .BindConfiguration(OpcionesJwt.Seccion)
            .Validate(o => !string.IsNullOrWhiteSpace(o.ClaveFirma), Falta("Jwt:ClaveFirma"))
            .Validate(o => Encoding.UTF8.GetByteCount(o.ClaveFirma) >= OpcionesJwt.BytesMinimosClave,
                $"La configuración 'Jwt:ClaveFirma' debe tener al menos {OpcionesJwt.BytesMinimosClave} bytes.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Emisor), Falta("Jwt:Emisor"))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Audiencia), Falta("Jwt:Audiencia"))
            .Validate(o => o.MinutosAccessToken > 0, MayorQueCero("Jwt:MinutosAccessToken"))
            .Validate(o => o.DiasRefreshToken > 0, MayorQueCero("Jwt:DiasRefreshToken"))
            .ValidateOnStart();

        services.AddOptions<OpcionesAutenticacion>()
            .BindConfiguration(OpcionesAutenticacion.Seccion)
            .Validate(o => o.IntentosLoginMax > 0, MayorQueCero("Autenticacion:IntentosLoginMax"))
            .Validate(o => o.MinutosBloqueoLogin > 0, MayorQueCero("Autenticacion:MinutosBloqueoLogin"))
            .Validate(o => o.MinutosTokenRecuperacion > 0, MayorQueCero("Autenticacion:MinutosTokenRecuperacion"))
            .Validate(o => o.SegundosGraciaRotacion >= 0,
                "La configuración 'Autenticacion:SegundosGraciaRotacion' no puede ser negativa.")
            .Validate(o => o.PoliticaContrasena.LongitudMinima > 0, MayorQueCero("Autenticacion:PoliticaContrasena:LongitudMinima"))
            .Validate(o => o.PoliticaContrasena.LongitudMaxima >= o.PoliticaContrasena.LongitudMinima,
                "La configuración 'Autenticacion:PoliticaContrasena:LongitudMaxima' debe ser mayor o igual que 'LongitudMinima'.")
            .ValidateOnStart();

        services.AddOptions<OpcionesSmtp>()
            .BindConfiguration(OpcionesSmtp.Seccion)
            .Validate(o => string.IsNullOrWhiteSpace(o.Host) || o.Puerto > 0, MayorQueCero("Smtp:Puerto"))
            .Validate(o => string.IsNullOrWhiteSpace(o.Host) || MailAddress.TryCreate(o.Remitente, out _),
                "La configuración 'Smtp:Remitente' debe ser un correo válido cuando 'Smtp:Host' está definido.")
            .Validate(o => OpcionesSmtp.SeguridadesValidas.Contains(o.Seguridad),
                $"La configuración 'Smtp:Seguridad' solo admite: {string.Join(", ", OpcionesSmtp.SeguridadesValidas)}.")
            .ValidateOnStart();

        services.AddOptions<OpcionesWeb>()
            .BindConfiguration(OpcionesWeb.Seccion)
            .Validate(o => Uri.TryCreate(o.UrlBase, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                    && !o.UrlBase.EndsWith('/'),
                "La configuración 'Web:UrlBase' debe ser una URL http(s) absoluta sin barra final.")
            .ValidateOnStart();

        // La semilla se valida solo si está habilitada, contra la política de contraseña configurada.
        services.AddOptions<OpcionesSemilla>()
            .BindConfiguration(OpcionesSemilla.Seccion)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<OpcionesSemilla>, ValidadorSemilla>();
    }

    /// <summary>Primer problema de la configuración de la semilla, nombrando la clave; null si es válida.</summary>
    internal static string? ValidarSemilla(OpcionesSemilla semilla, OpcionesPoliticaContrasena politica)
    {
        if (!MailAddress.TryCreate(semilla.Admin.Email, out _))
        {
            return "La configuración 'Semilla:Admin:Email' debe ser un correo válido.";
        }

        if (string.IsNullOrWhiteSpace(semilla.Admin.Contrasena))
        {
            return Falta("Semilla:Admin:Contrasena");
        }

        var validadorContrasena = new InlineValidator<string>();
        validadorContrasena.RuleFor(contrasena => contrasena).CumplePolitica(politica);
        var politicaCumplida = validadorContrasena.Validate(semilla.Admin.Contrasena);
        if (!politicaCumplida.IsValid)
        {
            return $"La configuración 'Semilla:Admin:Contrasena' no cumple la política de contraseña: {politicaCumplida.Errors[0].ErrorMessage}";
        }

        var faltantes = new (string Clave, string Valor)[]
        {
            ("Semilla:Admin:NombreCompleto", semilla.Admin.NombreCompleto),
            ("Semilla:Empresa:RazonSocial", semilla.Empresa.RazonSocial),
            ("Semilla:Empresa:NombreCorto", semilla.Empresa.NombreCorto),
            ("Semilla:Sede:Codigo", semilla.Sede.Codigo),
            ("Semilla:Sede:Nombre", semilla.Sede.Nombre),
        };
        foreach (var (clave, valor) in faltantes)
        {
            if (string.IsNullOrWhiteSpace(valor))
            {
                return Falta(clave);
            }
        }

        if (semilla.Empresa.Ruc.Length != 11 || !semilla.Empresa.Ruc.All(char.IsAsciiDigit))
        {
            return "La configuración 'Semilla:Empresa:Ruc' debe tener 11 dígitos.";
        }

        return TiposSede.Todos.Contains(semilla.Sede.TipoSede)
            ? null
            : $"La configuración 'Semilla:Sede:TipoSede' solo admite: {string.Join(", ", TiposSede.Todos)}.";
    }

    private sealed class ValidadorSemilla(IOptions<OpcionesAutenticacion> autenticacion) : IValidateOptions<OpcionesSemilla>
    {
        public ValidateOptionsResult Validate(string? name, OpcionesSemilla options)
        {
            if (!options.Habilitada)
            {
                return ValidateOptionsResult.Success;
            }

            var problema = ValidarSemilla(options, autenticacion.Value.PoliticaContrasena);
            return problema is null ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(problema);
        }
    }

    private static string Falta(string clave) => $"Falta la configuración obligatoria '{clave}'.";

    private static string MayorQueCero(string clave) => $"La configuración '{clave}' debe ser mayor que cero.";

    private static bool EsOrigenValido(string origen) =>
        Uri.TryCreate(origen, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && uri.AbsolutePath == "/"
        && !origen.EndsWith('/');
}
