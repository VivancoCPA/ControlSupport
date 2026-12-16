using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ControlSupport.Api.Features.Autenticacion.Comun;

/// <summary>Refresh token recién creado: el valor va a la cookie; la entidad (con su hash) a la base.</summary>
public sealed record RefreshTokenNuevo(string Valor, RefreshToken Entidad);

/// <summary>
/// Reglas compartidas por login, refresh y cambio de contexto (design D1, D7): qué contextos tiene el usuario,
/// cuál es el de por defecto, cómo se crea un refresh token y cómo se arma la respuesta de sesión.
/// </summary>
public sealed class ServicioSesion(
    ControlSupportDbContext baseDatos,
    EmisorAccessToken emisor,
    IClock reloj,
    IOptions<OpcionesJwt> opcionesJwt)
{
    /// <summary>Sedes activas de las empresas activas donde el usuario tiene rol, por empresa y código de sede.</summary>
    public async Task<IReadOnlyList<ContextoSesion>> ObtenerContextosAsync(Guid usuarioId, CancellationToken cancellationToken)
    {
        var roles = await baseDatos.UsuarioEmpresaRoles
            .Where(rol => rol.UsuarioId == usuarioId && rol.Empresa!.Estado == EstadoRegistro.Activo)
            .Select(rol => new { rol.EmpresaId, rol.Rol })
            .ToListAsync(cancellationToken);
        var empresaIds = roles.Select(rol => rol.EmpresaId).Distinct().ToList();

        // Excepción explícita al filtro por empresa: los contextos del usuario cruzan empresas y el login no
        // tiene contexto todavía. Solo se leen las sedes de las empresas donde el usuario tiene rol.
        var sedes = await baseDatos.Locations
            .IgnoreQueryFilters([FiltrosConsulta.Empresa])
            .Where(sede => empresaIds.Contains(sede.EmpresaId) && sede.Estado == EstadoRegistro.Activo)
            .OrderBy(sede => sede.Empresa!.NombreCorto)
            .ThenBy(sede => sede.Codigo)
            .Select(sede => new { sede.EmpresaId, EmpresaNombre = sede.Empresa!.NombreCorto, sede.Id, sede.Nombre })
            .ToListAsync(cancellationToken);

        return sedes
            .Select(sede => new ContextoSesion(
                sede.EmpresaId,
                sede.EmpresaNombre,
                sede.Id,
                sede.Nombre,
                roles.Where(rol => rol.EmpresaId == sede.EmpresaId).Select(rol => rol.Rol).Distinct().Order(StringComparer.Ordinal).ToList()))
            .ToList();
    }

    /// <summary>La sede por defecto de alguno de sus roles (en el orden de los contextos) o, si no hay, el primero.</summary>
    public async Task<ContextoSesion> ObtenerContextoPorDefectoAsync(
        Guid usuarioId, IReadOnlyList<ContextoSesion> contextos, CancellationToken cancellationToken)
    {
        var sedesPorDefecto = await baseDatos.UsuarioEmpresaRoles
            .Where(rol => rol.UsuarioId == usuarioId && rol.LocationDefaultId != null)
            .Select(rol => rol.LocationDefaultId!.Value)
            .ToListAsync(cancellationToken);
        return contextos.FirstOrDefault(contexto => sedesPorDefecto.Contains(contexto.LocationId)) ?? contextos[0];
    }

    public static ContextoSesion? Buscar(IReadOnlyList<ContextoSesion> contextos, Guid empresaId, Guid locationId) =>
        contextos.FirstOrDefault(contexto => contexto.EmpresaId == empresaId && contexto.LocationId == locationId);

    /// <summary>Agrega al contexto de EF un refresh token nuevo (sin guardar: lo guarda la transacción de quien llama).</summary>
    public RefreshTokenNuevo AgregarRefreshToken(Guid usuarioId, Guid familiaId, ContextoSesion contexto, HttpContext http)
    {
        var valor = TokensOpacos.Generar();
        var ahora = reloj.UtcNow;
        var userAgent = http.Request.Headers.UserAgent.ToString();
        var entidad = new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = usuarioId,
            TokenHash = TokensOpacos.Hash(valor),
            FamiliaId = familiaId,
            EmpresaId = contexto.EmpresaId,
            LocationId = contexto.LocationId,
            CreadoEn = ahora,
            ExpiraEn = ahora.AddDays(opcionesJwt.Value.DiasRefreshToken),
            Ip = http.Connection.RemoteIpAddress?.ToString(),
            UserAgent = userAgent.Length > 500 ? userAgent[..500] : userAgent,
            Cliente = ClientesToken.Web,
        };
        baseDatos.RefreshTokens.Add(entidad);
        return new RefreshTokenNuevo(valor, entidad);
    }

    /// <summary>Emite el access token del contexto y arma la respuesta con los contextos y las preferencias.</summary>
    public async Task<SesionResponse> ConstruirRespuestaAsync(
        Usuario usuario,
        ContextoSesion contexto,
        IReadOnlyList<ContextoSesion> contextos,
        bool requiereSeleccionContexto,
        CancellationToken cancellationToken)
    {
        var token = emisor.Emitir(new DatosAccessToken(usuario.Id, usuario.Email, contexto.EmpresaId, contexto.LocationId, contexto.Roles));
        var preferencia = await baseDatos.UsuarioPreferencias.AsNoTracking()
            .SingleOrDefaultAsync(fila => fila.UsuarioId == usuario.Id, cancellationToken);

        return new SesionResponse(
            token.Token,
            token.ExpiraEn,
            new UsuarioSesion(usuario.Id, usuario.NombreCompleto, usuario.Email),
            contexto,
            contextos,
            requiereSeleccionContexto,
            new PreferenciasSesion(preferencia?.Tema ?? Temas.Sistema, preferencia?.Idioma ?? Idiomas.Espanol));
    }
}
