using ControlSupport.Api.Common.Idempotencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ControlSupport.Api.Infrastructure.Persistencia;

internal sealed class RegistroIdempotenciaConfiguracion : IEntityTypeConfiguration<RegistroIdempotencia>
{
    public void Configure(EntityTypeBuilder<RegistroIdempotencia> builder)
    {
        builder.ToTable("idempotencia_registro", tabla => tabla.HasCheckConstraint(
            "ck_idempotencia_registro_estado",
            $"estado IN ('{EstadoRegistroIdempotencia.EnProceso}', '{EstadoRegistroIdempotencia.Completada}')"));

        builder.HasKey(registro => registro.Id);
        builder.Property(registro => registro.Id).ValueGeneratedNever();
        builder.Property(registro => registro.Ambito).IsRequired();
        builder.Property(registro => registro.Metodo).IsRequired();
        builder.Property(registro => registro.Ruta).IsRequired();
        builder.Property(registro => registro.Clave).HasMaxLength(100).IsRequired();
        builder.Property(registro => registro.HashPeticion).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(registro => registro.Estado).IsRequired();

        builder.HasIndex(registro => new { registro.Ambito, registro.Metodo, registro.Ruta, registro.Clave })
            .IsUnique()
            .HasDatabaseName("ux_idempotencia_registro_ambito_metodo_ruta_clave");
        builder.HasIndex(registro => registro.ExpiraEn);
    }
}
