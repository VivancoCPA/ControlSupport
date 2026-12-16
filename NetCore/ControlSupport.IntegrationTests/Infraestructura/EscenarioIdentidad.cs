using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.IntegrationTests.Infraestructura;

/// <summary>
/// Crea empresas, sedes y usuarios directamente en la base (rol de la aplicación) para las pruebas de
/// autenticación. Cada llamada usa datos únicos: la base se comparte entre todas las pruebas.
/// </summary>
public sealed class EscenarioIdentidad(BaseDatosFixture baseDatos)
{
    public const string ContrasenaValida = "ClaveSegura2026";

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async Task<Empresa> CrearEmpresaAsync(string nombreCorto = "Empresa", string estado = EstadoRegistro.Activo)
    {
        var empresa = new Empresa
        {
            Id = Guid.CreateVersion7(),
            Ruc = Random.Shared.NextInt64(10_000_000_000, 99_999_999_999).ToString(CultureInfo.InvariantCulture),
            RazonSocial = $"{nombreCorto} S.A.C.",
            NombreCorto = nombreCorto,
            Estado = estado,
            CreadoEn = DateTimeOffset.UtcNow,
        };
        await GuardarAsync(contexto => contexto.Empresas.Add(empresa));
        return empresa;
    }

    public async Task<Location> CrearSedeAsync(Empresa empresa, string codigo, string nombre = "Sede", string estado = EstadoRegistro.Activo)
    {
        var sede = new Location
        {
            Id = Guid.CreateVersion7(),
            EmpresaId = empresa.Id,
            Codigo = codigo,
            Nombre = nombre,
            TipoSede = "PLANTA",
            Estado = estado,
            CreadoEn = DateTimeOffset.UtcNow,
        };
        await GuardarAsync(contexto => contexto.Locations.Add(sede));
        return sede;
    }

    /// <summary>Usuario con un correo único y la contraseña válida por defecto.</summary>
    public async Task<Usuario> CrearUsuarioAsync(
        string estado = EstadoRegistro.Activo, string contrasena = ContrasenaValida, string? email = null)
    {
        var usuario = new Usuario
        {
            Id = Guid.CreateVersion7(),
            Email = email ?? $"u{Guid.NewGuid():N}@prueba.pe",
            PasswordHash = HashContrasena.Calcular(contrasena),
            NombreCompleto = "Usuario de prueba",
            Estado = estado,
            CreadoEn = DateTimeOffset.UtcNow,
        };
        await GuardarAsync(contexto => contexto.Usuarios.Add(usuario));
        return usuario;
    }

    public Task AsignarRolAsync(Usuario usuario, Empresa empresa, string rol, Location? sedePorDefecto = null) =>
        GuardarAsync(contexto => contexto.UsuarioEmpresaRoles.Add(new UsuarioEmpresaRol
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = usuario.Id,
            EmpresaId = empresa.Id,
            Rol = rol,
            LocationDefaultId = sedePorDefecto?.Id,
        }));

    /// <summary>Usuario activo con un rol en una empresa nueva que tiene una sola sede.</summary>
    public async Task<(Usuario Usuario, Empresa Empresa, Location Sede)> CrearUsuarioConUnContextoAsync(string rol = Roles.AnalistaIt)
    {
        var empresa = await CrearEmpresaAsync();
        var sede = await CrearSedeAsync(empresa, "S1");
        var usuario = await CrearUsuarioAsync();
        await AsignarRolAsync(usuario, empresa, rol, sede);
        return (usuario, empresa, sede);
    }

    public ControlSupportDbContext NuevoContexto() => BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);

    /// <summary>Registros de auditoría de un usuario (afectado o autor), en orden de inserción.</summary>
    public async Task<List<Auditoria>> LeerAuditoriaAsync(Guid usuarioId)
    {
        await using var contexto = NuevoContexto();
        return await contexto.Auditorias.AsNoTracking()
            .Where(registro => registro.UsuarioId == usuarioId || registro.EntidadId == usuarioId)
            .OrderBy(registro => registro.Id)
            .ToListAsync(Cancelacion);
    }

    private async Task GuardarAsync(Action<ControlSupportDbContext> agregar)
    {
        await using var contexto = NuevoContexto();
        agregar(contexto);
        await contexto.SaveChangesAsync(Cancelacion);
    }
}

/// <summary>Llamadas de autenticación desde las pruebas. La cookie Secure no viaja sola por http: se maneja a mano.</summary>
public static class ClienteAutenticacion
{
    public static Task<HttpResponseMessage> LoginAsync(this HttpClient cliente, string email, string contrasena = EscenarioIdentidad.ContrasenaValida) =>
        cliente.PostAsJsonAsync("/api/v1/auth/login", new { email, contrasena }, TestContext.Current.CancellationToken);

    /// <summary>Valor de la cookie de refresh en Set-Cookie, o null si no la hay.</summary>
    public static string? LeerCookieRefresh(this HttpResponseMessage respuesta) =>
        LeerSetCookieRefresh(respuesta) is { } encabezado ? encabezado.Split(';')[0][(CookieRefresh.Nombre.Length + 1)..] : null;

    /// <summary>El encabezado Set-Cookie completo de la cookie de refresh (con sus atributos).</summary>
    public static string? LeerSetCookieRefresh(this HttpResponseMessage respuesta) =>
        respuesta.Headers.TryGetValues("Set-Cookie", out var valores)
            ? valores.FirstOrDefault(valor => valor.StartsWith($"{CookieRefresh.Nombre}=", StringComparison.Ordinal))
            : null;

    public static Task<HttpResponseMessage> PostConCookieAsync(this HttpClient cliente, string ruta, string? cookieRefresh, object? cuerpo = null, string? accessToken = null)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, ruta)
        {
            Content = cuerpo is null ? null : JsonContent.Create(cuerpo),
        };
        if (cookieRefresh is not null)
        {
            peticion.Headers.Add("Cookie", $"{CookieRefresh.Nombre}={cookieRefresh}");
        }

        if (accessToken is not null)
        {
            peticion.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        }

        return cliente.SendAsync(peticion, TestContext.Current.CancellationToken);
    }

    /// <summary>Claims del cuerpo de un JWT (sin validar la firma).</summary>
    public static JsonElement LeerClaims(string accessToken) =>
        JsonDocument.Parse(Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Decode(accessToken.Split('.')[1])).RootElement;
}
