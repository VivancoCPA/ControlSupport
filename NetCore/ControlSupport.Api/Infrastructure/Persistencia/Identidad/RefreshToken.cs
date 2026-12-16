namespace ControlSupport.Api.Infrastructure.Persistencia.Identidad;

/// <summary>
/// Sesión renovable: solo se guarda el hash del token. Los tokens nacidos del mismo login comparten
/// familia; la sesión recuerda su contexto (empresa y sede) para las renovaciones (design D2, D5).
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; }
    public Guid UsuarioId { get; set; }
    public required string TokenHash { get; set; }
    public Guid FamiliaId { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid LocationId { get; set; }
    public DateTimeOffset ExpiraEn { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset? RevocadoEn { get; set; }
    public string? MotivoRevocacion { get; set; }
    public Guid? ReemplazadoPorId { get; set; }
    public string? Ip { get; set; }
    public string? UserAgent { get; set; }
    public string Cliente { get; set; } = ClientesToken.Web;
}
