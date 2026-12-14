using ControlSupport.Api.Common.Idempotencia;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.Api.Infrastructure.Persistencia;

public sealed class ControlSupportDbContext(DbContextOptions<ControlSupportDbContext> options) : DbContext(options)
{
    public DbSet<RegistroIdempotencia> RegistrosIdempotencia => Set<RegistroIdempotencia>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ControlSupportDbContext).Assembly);
    }
}
