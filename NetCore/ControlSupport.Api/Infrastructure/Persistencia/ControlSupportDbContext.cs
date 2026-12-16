using ControlSupport.Api.Common.Idempotencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.Api.Infrastructure.Persistencia;

public sealed class ControlSupportDbContext(DbContextOptions<ControlSupportDbContext> options) : DbContext(options)
{
    public DbSet<RegistroIdempotencia> RegistrosIdempotencia => Set<RegistroIdempotencia>();
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<UsuarioEmpresaRol> UsuarioEmpresaRoles => Set<UsuarioEmpresaRol>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<TokenRecuperacion> TokensRecuperacion => Set<TokenRecuperacion>();
    public DbSet<UsuarioPreferencia> UsuarioPreferencias => Set<UsuarioPreferencia>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ControlSupportDbContext).Assembly);
    }
}
