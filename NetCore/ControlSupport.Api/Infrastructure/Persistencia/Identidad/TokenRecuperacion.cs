namespace ControlSupport.Api.Infrastructure.Persistencia.Identidad;

/// <summary>Token de un solo uso para restablecer la contraseña (solo se guarda su hash).</summary>
public sealed class TokenRecuperacion
{
    public Guid Id { get; set; }
    public Guid UsuarioId { get; set; }
    public required string TokenHash { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset ExpiraEn { get; set; }
    public DateTimeOffset? UsadoEn { get; set; }
}
