namespace ControlSupport.Api.Common.Seguridad;

/// <summary>
/// Cookie del refresh token: HttpOnly, Secure, SameSite=Strict y limitada a /api/v1/auth, que es donde la
/// necesitan refresh, logout y contexto (design D4). El token nunca viaja en el cuerpo.
/// </summary>
public static class CookieRefresh
{
    public const string Nombre = "cs_refresh";
    public const string Ruta = "/api/v1/auth";

    public static string? Leer(HttpRequest peticion) =>
        peticion.Cookies.TryGetValue(Nombre, out var valor) && !string.IsNullOrWhiteSpace(valor) ? valor : null;

    public static void Escribir(HttpResponse respuesta, string token, DateTimeOffset expiraEn) =>
        respuesta.Cookies.Append(Nombre, token, Opciones(expiraEn));

    public static void Borrar(HttpResponse respuesta) => respuesta.Cookies.Delete(Nombre, Opciones(expiraEn: null));

    private static CookieOptions Opciones(DateTimeOffset? expiraEn) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Ruta,
        Expires = expiraEn,
        IsEssential = true,
    };
}
