using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ControlSupport.Api.Infrastructure.Persistencia.Transversales;

/// <summary>
/// Registro inmutable de auditoría (MODELO_DATOS §8; RNF-01; design D8). La base de datos rechaza UPDATE,
/// DELETE y TRUNCATE (trigger y privilegios), así que solo se inserta.
/// </summary>
public sealed class Auditoria
{
    public Guid Id { get; set; }
    public Guid? EmpresaId { get; set; }
    public Guid? UsuarioId { get; set; }
    public required string Accion { get; set; }
    public required string EntidadTipo { get; set; }
    public Guid? EntidadId { get; set; }

    /// <summary>Objeto JSON con los valores anteriores de los campos cambiados (columna jsonb).</summary>
    public string? DatosAntes { get; set; }

    /// <summary>Objeto JSON con los valores nuevos de los campos cambiados o los datos del evento (columna jsonb).</summary>
    public string? DatosDespues { get; set; }

    public string? Ip { get; set; }
    public required string Origen { get; set; }
    public DateTimeOffset FechaHora { get; set; }
}

/// <summary>Valores de auditoria.accion: cambios automáticos y eventos de seguridad (design D5, D6).</summary>
public static class AccionesAuditoria
{
    public const string Crear = "CREAR";
    public const string Actualizar = "ACTUALIZAR";
    public const string Eliminar = "ELIMINAR";
    public const string LoginExitoso = "LOGIN_EXITOSO";
    public const string LoginFallido = "LOGIN_FALLIDO";
    public const string CuentaBloqueada = "CUENTA_BLOQUEADA";
    public const string ReutilizacionRefreshToken = "REUTILIZACION_REFRESH_TOKEN";
    public const string SesionCerrada = "SESION_CERRADA";
    public const string SesionesRevocadas = "SESIONES_REVOCADAS";
    public const string ContrasenaRestablecida = "CONTRASENA_RESTABLECIDA";
    public const string ContextoCambiado = "CONTEXTO_CAMBIADO";

    public static readonly string[] Todas =
    [
        Crear, Actualizar, Eliminar, LoginExitoso, LoginFallido, CuentaBloqueada, ReutilizacionRefreshToken,
        SesionCerrada, SesionesRevocadas, ContrasenaRestablecida, ContextoCambiado,
    ];
}

/// <summary>
/// Valores de auditoria.origen (design D7). F4-4 agrega SINCRONIZACION, la V2 MOVIL y F5-1 API_TERCERO.
/// </summary>
public static class OrigenesAuditoria
{
    public const string Web = "WEB";
    public const string Sistema = "SISTEMA";

    public static readonly string[] Todos = [Web, Sistema];
}

internal sealed class AuditoriaConfiguracion : IEntityTypeConfiguration<Auditoria>
{
    public void Configure(EntityTypeBuilder<Auditoria> builder)
    {
        builder.ToTable("auditoria", tabla =>
        {
            tabla.HasCheckConstraint("ck_auditoria_accion", Restricciones.EnLista("accion", AccionesAuditoria.Todas));
            tabla.HasCheckConstraint("ck_auditoria_origen", Restricciones.EnLista("origen", OrigenesAuditoria.Todos));
        });
        builder.HasKey(auditoria => auditoria.Id);
        builder.Property(auditoria => auditoria.Id).ValueGeneratedNever();
        builder.Property(auditoria => auditoria.Accion).HasMaxLength(40);
        builder.Property(auditoria => auditoria.EntidadTipo).HasMaxLength(100);
        builder.Property(auditoria => auditoria.DatosAntes).HasColumnType("jsonb");
        builder.Property(auditoria => auditoria.DatosDespues).HasColumnType("jsonb");
        builder.Property(auditoria => auditoria.Ip).HasMaxLength(45);
        builder.Property(auditoria => auditoria.Origen).HasMaxLength(20);
        builder.HasOne<Empresa>().WithMany().HasForeignKey(auditoria => auditoria.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Usuario>().WithMany().HasForeignKey(auditoria => auditoria.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(auditoria => new { auditoria.EmpresaId, auditoria.FechaHora }).IsDescending(false, true);
        builder.HasIndex(auditoria => new { auditoria.UsuarioId, auditoria.FechaHora }).IsDescending(false, true);
        builder.HasIndex(auditoria => new { auditoria.EntidadTipo, auditoria.EntidadId });
        builder.HasIndex(auditoria => auditoria.Accion);
    }
}
