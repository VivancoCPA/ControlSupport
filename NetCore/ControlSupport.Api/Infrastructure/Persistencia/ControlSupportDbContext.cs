using System.Reflection;
using ControlSupport.Api.Common.Idempotencia;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.Api.Infrastructure.Persistencia;

/// <summary>Nombres de los filtros globales de consulta, para saltarlos de forma explícita con IgnoreQueryFilters.</summary>
public static class FiltrosConsulta
{
    public const string Empresa = "Empresa";
}

public sealed class ControlSupportDbContext(DbContextOptions<ControlSupportDbContext> options, ContextoEmpresa contextoEmpresa)
    : DbContext(options)
{
    public DbSet<RegistroIdempotencia> RegistrosIdempotencia => Set<RegistroIdempotencia>();
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<UsuarioEmpresaRol> UsuarioEmpresaRoles => Set<UsuarioEmpresaRol>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<TokenRecuperacion> TokensRecuperacion => Set<TokenRecuperacion>();
    public DbSet<UsuarioPreferencia> UsuarioPreferencias => Set<UsuarioPreferencia>();
    public DbSet<Auditoria> Auditorias => Set<Auditoria>();

    public ContextoEmpresa ContextoEmpresa => contextoEmpresa;

    // EF Core parametriza por instancia las propiedades del contexto que usan los filtros (design D3).
    private Guid? EmpresaIdActual => contextoEmpresa.EmpresaId;
    private bool EsSistema => contextoEmpresa.EsSistema;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ControlSupportDbContext).Assembly);

        var aplicarFiltro = typeof(ControlSupportDbContext)
            .GetMethod(nameof(AplicarFiltroEmpresa), BindingFlags.NonPublic | BindingFlags.Instance)!;
        foreach (var entidad in modelBuilder.Model.GetEntityTypes()
                     .Where(entidad => typeof(IPerteneceEmpresa).IsAssignableFrom(entidad.ClrType)))
        {
            aplicarFiltro.MakeGenericMethod(entidad.ClrType).Invoke(this, [modelBuilder]);
        }
    }

    /// <summary>
    /// Sin empresa en el contexto (petición anónima) la comparación nunca es verdadera: falla cerrado. Solo un
    /// proceso del sistema ve todas las empresas.
    /// </summary>
    private void AplicarFiltroEmpresa<TEntidad>(ModelBuilder modelBuilder)
        where TEntidad : class, IPerteneceEmpresa =>
        modelBuilder.Entity<TEntidad>().HasQueryFilter(
            FiltrosConsulta.Empresa, entidad => EsSistema || entidad.EmpresaId == EmpresaIdActual);
}
