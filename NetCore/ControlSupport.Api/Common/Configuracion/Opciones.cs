namespace ControlSupport.Api.Common.Configuracion;

// Cada clase se enlaza a una sección de appsettings / variables de entorno y se valida al arrancar
// (RegistroConfiguracion). Los valores por defecto viven en appsettings.json, no aquí.

public sealed class OpcionesBaseDatos
{
    public const string Seccion = "ConnectionStrings";
    public string Default { get; set; } = "";
}

public sealed class OpcionesCors
{
    public const string Seccion = "Cors";
    public string[] OrigenesPermitidos { get; set; } = [];
}

public sealed class OpcionesRateLimiting
{
    public const string Seccion = "RateLimiting";
    public OpcionesLimiteGeneral General { get; set; } = new();

    /// <summary>Límite propio, por IP y más estricto, de los endpoints públicos de /auth (design D11).</summary>
    public OpcionesLimiteGeneral Autenticacion { get; set; } = new();
}

public sealed class OpcionesLimiteGeneral
{
    public int LimitePeticiones { get; set; }
    public int VentanaSegundos { get; set; }
}

public sealed class OpcionesPaginacion
{
    public const string Seccion = "Paginacion";
    public int TamanoPorDefecto { get; set; }
    public int TamanoMaximo { get; set; }
}

public sealed class OpcionesIdempotencia
{
    public const string Seccion = "Idempotencia";
    public int RetencionHoras { get; set; }
}

public sealed class OpcionesDocumentacion
{
    public const string Seccion = "Documentacion";
    public bool HabilitarInterfaz { get; set; }
}

public sealed class OpcionesProxyConfiable
{
    public const string Seccion = "ProxyConfiable";

    /// <summary>Redes CIDR desde las que se aceptan los headers X-Forwarded-* (por ejemplo la red de Docker).</summary>
    public string[] Redes { get; set; } = [];

    /// <summary>Direcciones IP individuales de proxies de confianza.</summary>
    public string[] Proxies { get; set; } = [];
}

public sealed class OpcionesPoliticaContrasena
{
    public int LongitudMinima { get; set; }
    public int LongitudMaxima { get; set; }
    public bool RequiereMayuscula { get; set; }
    public bool RequiereMinuscula { get; set; }
    public bool RequiereDigito { get; set; }
}

public sealed class OpcionesJwt
{
    public const string Seccion = "Jwt";
    public const int BytesMinimosClave = 32;

    public string Emisor { get; set; } = "";
    public string Audiencia { get; set; } = "";

    /// <summary>Secreto HS256 (al menos 32 bytes). Solo desde variable de entorno o archivo local.</summary>
    public string ClaveFirma { get; set; } = "";

    public int MinutosAccessToken { get; set; }
    public int DiasRefreshToken { get; set; }
}

public sealed class OpcionesAutenticacion
{
    public const string Seccion = "Autenticacion";

    // TODO(F0-7): INTENTOS_LOGIN_MAX y MINUTOS_BLOQUEO_LOGIN pasan a la tabla parametro.
    public int IntentosLoginMax { get; set; }
    public int MinutosBloqueoLogin { get; set; }

    public int MinutosTokenRecuperacion { get; set; }

    /// <summary>Segundos en que un refresh token recién rotado se rechaza sin revocar su familia (design D5). 0 la desactiva.</summary>
    public int SegundosGraciaRotacion { get; set; }

    public OpcionesPoliticaContrasena PoliticaContrasena { get; set; } = new();
}

public sealed class OpcionesSmtp
{
    public const string Seccion = "Smtp";
    public static readonly string[] SeguridadesValidas = ["Ninguna", "StartTls", "SslTls"];

    /// <summary>Vacío = no se envían correos (se registra una advertencia). TODO(D-04): SMTP interno.</summary>
    public string Host { get; set; } = "";

    public int Puerto { get; set; }
    public string Usuario { get; set; } = "";
    public string Contrasena { get; set; } = "";
    public string Seguridad { get; set; } = "StartTls";
    public string Remitente { get; set; } = "";
}

public sealed class OpcionesWeb
{
    public const string Seccion = "Web";

    /// <summary>URL pública de la web, para los enlaces de los correos (sin barra final).</summary>
    public string UrlBase { get; set; } = "";
}

public sealed class OpcionesSemilla
{
    public const string Seccion = "Semilla";

    public bool Habilitada { get; set; }
    public OpcionesSemillaEmpresa Empresa { get; set; } = new();
    public OpcionesSemillaSede Sede { get; set; } = new();
    public OpcionesSemillaAdmin Admin { get; set; } = new();
}

public sealed class OpcionesSemillaEmpresa
{
    public string Ruc { get; set; } = "";
    public string RazonSocial { get; set; } = "";
    public string NombreCorto { get; set; } = "";
}

public sealed class OpcionesSemillaSede
{
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string TipoSede { get; set; } = "";
}

public sealed class OpcionesSemillaAdmin
{
    public string Email { get; set; } = "";
    public string NombreCompleto { get; set; } = "";
    public string Contrasena { get; set; } = "";
}
