using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ControlSupport.Api.Infrastructure.Persistencia.Identidad;

// Esquema de identidad (MODELO_DATOS §1-§2 con las precisiones de design D2).

internal sealed class EmpresaConfiguracion : IEntityTypeConfiguration<Empresa>
{
    public void Configure(EntityTypeBuilder<Empresa> builder)
    {
        builder.ToTable("empresa", tabla => tabla.HasCheckConstraint(
            "ck_empresa_estado", Restricciones.EnLista("estado", [EstadoRegistro.Activo, EstadoRegistro.Inactivo])));
        builder.HasKey(empresa => empresa.Id);
        builder.Property(empresa => empresa.Id).ValueGeneratedNever();
        builder.Property(empresa => empresa.Ruc).HasMaxLength(11);
        builder.Property(empresa => empresa.RazonSocial).HasMaxLength(200);
        builder.Property(empresa => empresa.NombreCorto).HasMaxLength(60);
        builder.Property(empresa => empresa.Estado).HasMaxLength(20);
        builder.HasIndex(empresa => empresa.Ruc).IsUnique();
    }
}

internal sealed class LocationConfiguracion : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> builder)
    {
        builder.ToTable("location", tabla =>
        {
            tabla.HasCheckConstraint("ck_location_estado", Restricciones.EnLista("estado", [EstadoRegistro.Activo, EstadoRegistro.Inactivo]));
            tabla.HasCheckConstraint("ck_location_tipo_sede", Restricciones.EnLista("tipo_sede", TiposSede.Todos));
        });
        builder.HasKey(location => location.Id);
        builder.Property(location => location.Id).ValueGeneratedNever();
        builder.Property(location => location.Codigo).HasMaxLength(20);
        builder.Property(location => location.Nombre).HasMaxLength(120);
        builder.Property(location => location.TipoSede).HasMaxLength(20);
        builder.Property(location => location.Direccion).HasMaxLength(250);
        builder.Property(location => location.Estado).HasMaxLength(20);
        builder.HasIndex(location => new { location.EmpresaId, location.Codigo }).IsUnique();
        // Destino de la FK compuesta de usuario_empresa_rol: la sede por defecto es de la misma empresa.
        builder.HasAlternateKey(location => new { location.Id, location.EmpresaId });
        builder.HasOne(location => location.Empresa).WithMany().HasForeignKey(location => location.EmpresaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuario", tabla =>
        {
            tabla.HasCheckConstraint("ck_usuario_estado", Restricciones.EnLista("estado", [EstadoRegistro.Activo, EstadoRegistro.Inactivo]));
            tabla.HasCheckConstraint("ck_usuario_email_minusculas", "email = lower(email)");
            tabla.HasCheckConstraint("ck_usuario_intentos_fallidos", "intentos_fallidos >= 0");
        });
        builder.HasKey(usuario => usuario.Id);
        builder.Property(usuario => usuario.Id).ValueGeneratedNever();
        builder.Property(usuario => usuario.Email).HasMaxLength(254);
        builder.Property(usuario => usuario.PasswordHash).HasMaxLength(200);
        builder.Property(usuario => usuario.NombreCompleto).HasMaxLength(150);
        builder.Property(usuario => usuario.Estado).HasMaxLength(20);
        builder.HasIndex(usuario => usuario.Email).IsUnique();
        builder.HasMany(usuario => usuario.Roles).WithOne().HasForeignKey(rol => rol.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UsuarioEmpresaRolConfiguracion : IEntityTypeConfiguration<UsuarioEmpresaRol>
{
    public void Configure(EntityTypeBuilder<UsuarioEmpresaRol> builder)
    {
        builder.ToTable("usuario_empresa_rol", tabla =>
            tabla.HasCheckConstraint("ck_usuario_empresa_rol_rol", Restricciones.EnLista("rol", Roles.Todos)));
        builder.HasKey(rol => rol.Id);
        builder.Property(rol => rol.Id).ValueGeneratedNever();
        builder.Property(rol => rol.Rol).HasMaxLength(30);
        builder.HasIndex(rol => new { rol.UsuarioId, rol.EmpresaId, rol.Rol }).IsUnique();
        builder.HasOne(rol => rol.Empresa).WithMany().HasForeignKey(rol => rol.EmpresaId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Location>().WithMany()
            .HasForeignKey(rol => new { rol.LocationDefaultId, rol.EmpresaId })
            .HasPrincipalKey(location => new { location.Id, location.EmpresaId })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_usuario_empresa_rol_location_default");
    }
}

internal sealed class RefreshTokenConfiguracion : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_token", tabla =>
        {
            tabla.HasCheckConstraint("ck_refresh_token_cliente", Restricciones.EnLista("cliente", [ClientesToken.Web, ClientesToken.Movil]));
            tabla.HasCheckConstraint("ck_refresh_token_motivo_revocacion", Restricciones.EnLista("motivo_revocacion", MotivosRevocacion.Todos));
        });
        builder.HasKey(token => token.Id);
        builder.Property(token => token.Id).ValueGeneratedNever();
        builder.Property(token => token.TokenHash).HasMaxLength(64).IsFixedLength();
        builder.Property(token => token.MotivoRevocacion).HasMaxLength(20);
        builder.Property(token => token.Ip).HasMaxLength(45);
        builder.Property(token => token.UserAgent).HasMaxLength(500);
        builder.Property(token => token.Cliente).HasMaxLength(10);
        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasIndex(token => token.UsuarioId);
        builder.HasIndex(token => token.FamiliaId);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(token => token.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Empresa>().WithMany().HasForeignKey(token => token.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Location>().WithMany().HasForeignKey(token => token.LocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<RefreshToken>().WithMany().HasForeignKey(token => token.ReemplazadoPorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class TokenRecuperacionConfiguracion : IEntityTypeConfiguration<TokenRecuperacion>
{
    public void Configure(EntityTypeBuilder<TokenRecuperacion> builder)
    {
        builder.ToTable("token_recuperacion");
        builder.HasKey(token => token.Id);
        builder.Property(token => token.Id).ValueGeneratedNever();
        builder.Property(token => token.TokenHash).HasMaxLength(64).IsFixedLength();
        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasIndex(token => token.UsuarioId);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(token => token.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UsuarioPreferenciaConfiguracion : IEntityTypeConfiguration<UsuarioPreferencia>
{
    public void Configure(EntityTypeBuilder<UsuarioPreferencia> builder)
    {
        builder.ToTable("usuario_preferencia", tabla =>
        {
            tabla.HasCheckConstraint("ck_usuario_preferencia_idioma", Restricciones.EnLista("idioma", Idiomas.Todos));
            tabla.HasCheckConstraint("ck_usuario_preferencia_tema", Restricciones.EnLista("tema", Temas.Todos));
        });
        builder.HasKey(preferencia => preferencia.UsuarioId);
        builder.Property(preferencia => preferencia.Idioma).HasMaxLength(5).HasDefaultValue(Idiomas.Espanol);
        builder.Property(preferencia => preferencia.Tema).HasMaxLength(10).HasDefaultValue(Temas.Sistema);
        builder.HasOne<Usuario>().WithOne().HasForeignKey<UsuarioPreferencia>(preferencia => preferencia.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
