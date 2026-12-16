namespace ControlSupport.Api.Infrastructure.Persistencia.Identidad;

/// <summary>Usuario (global, sin empresa_id). El correo se guarda en minúsculas (design D2).</summary>
public sealed class Usuario
{
    public Guid Id { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public required string NombreCompleto { get; set; }
    public string Estado { get; set; } = EstadoRegistro.Activo;
    public int IntentosFallidos { get; set; }
    public DateTimeOffset? BloqueadoHasta { get; set; }
    public DateTimeOffset? UltimoAcceso { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
    public Guid? CreadoPor { get; set; }
    public DateTimeOffset? ActualizadoEn { get; set; }
    public Guid? ActualizadoPor { get; set; }

    public List<UsuarioEmpresaRol> Roles { get; set; } = [];

    /// <summary>Forma única de comparar y guardar correos: sin espacios y en minúsculas.</summary>
    public static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();
}
