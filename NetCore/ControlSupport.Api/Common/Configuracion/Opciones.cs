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
