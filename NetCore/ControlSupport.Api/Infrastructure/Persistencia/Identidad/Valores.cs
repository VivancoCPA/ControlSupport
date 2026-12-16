namespace ControlSupport.Api.Infrastructure.Persistencia.Identidad;

// Valores permitidos de las columnas de texto con CHECK (MODELO_DATOS §1-§2; design D2).

public static class EstadoRegistro
{
    public const string Activo = "ACTIVO";
    public const string Inactivo = "INACTIVO";
}

public static class Roles
{
    public const string AdminSistema = "ADMIN_SISTEMA";
    public const string JefaturaIt = "JEFATURA_IT";
    public const string AnalistaIt = "ANALISTA_IT";
    public const string AprobadorGerencial = "APROBADOR_GERENCIAL";
    public const string Solicitante = "SOLICITANTE";

    public static readonly string[] Todos = [AdminSistema, JefaturaIt, AnalistaIt, AprobadorGerencial, Solicitante];
}

public static class TiposSede
{
    public static readonly string[] Todos = ["PLANTA", "ALMACEN", "BALANZA", "LABORATORIO", "OFICINA"];
}

public static class MotivosRevocacion
{
    public const string Rotado = "ROTADO";
    public const string Logout = "LOGOUT";
    public const string Reutilizacion = "REUTILIZACION";
    public const string RevocacionAdmin = "REVOCACION_ADMIN";
    public const string Restablecimiento = "RESTABLECIMIENTO";

    public static readonly string[] Todos = [Rotado, Logout, Reutilizacion, RevocacionAdmin, Restablecimiento];
}

public static class ClientesToken
{
    public const string Web = "WEB";
    public const string Movil = "MOVIL";
}

public static class Temas
{
    public const string Sistema = "SYSTEM";
    public static readonly string[] Todos = [Sistema, "LIGHT", "DARK"];
}

public static class Idiomas
{
    public const string Espanol = "es";
    public static readonly string[] Todos = [Espanol, "en"];
}

internal static class Restricciones
{
    /// <summary>"col IN ('A', 'B')" para un CHECK a partir de una lista de valores fijos del código.</summary>
    public static string EnLista(string columna, IEnumerable<string> valores) =>
        $"{columna} IN ({string.Join(", ", valores.Select(valor => $"'{valor}'"))})";
}
