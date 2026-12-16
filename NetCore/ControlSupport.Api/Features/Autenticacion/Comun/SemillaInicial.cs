using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ControlSupport.Api.Features.Autenticacion.Comun;

/// <summary>
/// Primer arranque (design D12): si la semilla está habilitada y no hay usuarios, crea la empresa, la sede y
/// el ADMIN_SISTEMA con los datos de configuración, en una sola transacción. Con usuarios, no hace nada.
/// </summary>
internal sealed partial class SemillaInicial(
    IServiceScopeFactory fabricaScopes,
    IOptions<OpcionesSemilla> opciones,
    IClock reloj,
    ILogger<SemillaInicial> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var semilla = opciones.Value;
        if (!semilla.Habilitada)
        {
            return;
        }

        // El servicio es singleton y la fábrica de contextos es scoped: se usa un scope propio.
        await using var scope = fabricaScopes.CreateAsyncScope();
        // Proceso de confianza sin usuario: escribe la primera empresa sin contexto (design D3).
        scope.ServiceProvider.GetRequiredService<ContextoEmpresa>().EjecutarComoSistema();
        await using var baseDatos = await scope.ServiceProvider
            .GetRequiredService<IDbContextFactory<ControlSupportDbContext>>().CreateDbContextAsync(cancellationToken);
        if (await baseDatos.Usuarios.AnyAsync(cancellationToken))
        {
            return;
        }

        var ahora = reloj.UtcNow;
        var empresa = new Empresa
        {
            Id = Guid.CreateVersion7(),
            Ruc = semilla.Empresa.Ruc,
            RazonSocial = semilla.Empresa.RazonSocial,
            NombreCorto = semilla.Empresa.NombreCorto,
            Estado = EstadoRegistro.Activo,
            CreadoEn = ahora,
        };
        var sede = new Location
        {
            Id = Guid.CreateVersion7(),
            EmpresaId = empresa.Id,
            Codigo = semilla.Sede.Codigo,
            Nombre = semilla.Sede.Nombre,
            TipoSede = semilla.Sede.TipoSede,
            Estado = EstadoRegistro.Activo,
            CreadoEn = ahora,
        };
        var admin = new Usuario
        {
            Id = Guid.CreateVersion7(),
            Email = Usuario.NormalizarEmail(semilla.Admin.Email),
            PasswordHash = HashContrasena.Calcular(semilla.Admin.Contrasena),
            NombreCompleto = semilla.Admin.NombreCompleto,
            Estado = EstadoRegistro.Activo,
            CreadoEn = ahora,
        };
        baseDatos.Empresas.Add(empresa);
        baseDatos.Locations.Add(sede);
        baseDatos.Usuarios.Add(admin);
        baseDatos.UsuarioEmpresaRoles.Add(new UsuarioEmpresaRol
        {
            Id = Guid.CreateVersion7(),
            UsuarioId = admin.Id,
            EmpresaId = empresa.Id,
            Rol = Roles.AdminSistema,
            LocationDefaultId = sede.Id,
        });
        baseDatos.UsuarioPreferencias.Add(new UsuarioPreferencia { UsuarioId = admin.Id });

        try
        {
            // SaveChanges usa una sola transacción para todas las filas.
            await baseDatos.SaveChangesAsync(cancellationToken);
            SemillaCreada(logger, admin.Email, empresa.NombreCorto);
        }
        catch (DbUpdateException error)
        {
            // Otra instancia la creó a la vez: el UNIQUE (email) evita el duplicado.
            SemillaOmitida(logger, error);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Semilla inicial creada: administrador {Email} en {Empresa}.")]
    private static partial void SemillaCreada(ILogger logger, string email, string empresa);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se creó la semilla inicial: otra instancia ya la creó.")]
    private static partial void SemillaOmitida(ILogger logger, Exception error);
}
