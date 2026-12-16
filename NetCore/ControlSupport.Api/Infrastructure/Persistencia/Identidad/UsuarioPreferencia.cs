namespace ControlSupport.Api.Infrastructure.Persistencia.Identidad;

/// <summary>Preferencias de interfaz del usuario (tema e idioma), una fila por usuario.</summary>
public sealed class UsuarioPreferencia
{
    public Guid UsuarioId { get; set; }
    public string Idioma { get; set; } = Idiomas.Espanol;
    public string Tema { get; set; } = Temas.Sistema;
}
