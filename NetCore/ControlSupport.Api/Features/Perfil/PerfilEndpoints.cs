using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Validacion;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.Api.Features.Perfil;

/// <summary>Datos del usuario, sus preferencias y los permisos del contexto activo (design D2).</summary>
public sealed record PerfilResponse(Guid Id, string NombreCompleto, string Email, PreferenciasResponse Preferencias, IReadOnlyList<string> Permisos);

public sealed record PreferenciasResponse(string Tema, string Idioma);

public sealed record GuardarPreferenciasRequest(string? Tema, string? Idioma);

public sealed class GuardarPreferenciasValidator : AbstractValidator<GuardarPreferenciasRequest>
{
    public GuardarPreferenciasValidator()
    {
        RuleFor(request => request.Tema).NotEmpty().Must(tema => Temas.Todos.Contains(tema))
            .WithMessage($"Debe ser uno de: {string.Join(", ", Temas.Todos)}.");
        RuleFor(request => request.Idioma).NotEmpty().Must(idioma => Idiomas.Todos.Contains(idioma))
            .WithMessage($"Debe ser uno de: {string.Join(", ", Idiomas.Todos)}.");
    }
}

/// <summary>GET /api/v1/perfil y PUT /api/v1/perfil/preferencias: tema e idioma por usuario (RF-UX-01; design D14).</summary>
public static class PerfilEndpoints
{
    public static void Mapear(RouteGroupBuilder v1)
    {
        var perfil = v1.MapGroup("/perfil").WithTags("Perfil");

        perfil.MapGet("/", ObtenerAsync)
            .WithName("ObtenerPerfil")
            .WithSummary("Datos del usuario autenticado y sus preferencias.");

        perfil.MapPut("/preferencias", GuardarAsync)
            .WithName("GuardarPreferencias")
            .WithSummary("Guarda el tema y el idioma del usuario autenticado.")
            .ConValidacion<GuardarPreferenciasRequest>()
            .Produces(StatusCodes.Status204NoContent);
    }

    private static async Task<Ok<PerfilResponse>> ObtenerAsync(UsuarioActual usuarioActual, ControlSupportDbContext baseDatos, CancellationToken cancellationToken)
    {
        var usuarioId = usuarioActual.Id;
        var usuario = await baseDatos.Usuarios.AsNoTracking().SingleAsync(fila => fila.Id == usuarioId, cancellationToken);
        var preferencia = await baseDatos.UsuarioPreferencias.AsNoTracking()
            .SingleOrDefaultAsync(fila => fila.UsuarioId == usuarioId, cancellationToken);
        return TypedResults.Ok(new PerfilResponse(
            usuario.Id,
            usuario.NombreCompleto,
            usuario.Email,
            new PreferenciasResponse(preferencia?.Tema ?? Temas.Sistema, preferencia?.Idioma ?? Idiomas.Espanol),
            MatrizPermisos.PermisosDe(usuarioActual.Roles)));
    }

    private static async Task<NoContent> GuardarAsync(
        GuardarPreferenciasRequest request, UsuarioActual usuarioActual, ControlSupportDbContext baseDatos, CancellationToken cancellationToken)
    {
        var usuarioId = usuarioActual.Id;
        var preferencia = await baseDatos.UsuarioPreferencias.SingleOrDefaultAsync(fila => fila.UsuarioId == usuarioId, cancellationToken);
        if (preferencia is null)
        {
            preferencia = new UsuarioPreferencia { UsuarioId = usuarioId };
            baseDatos.UsuarioPreferencias.Add(preferencia);
        }

        preferencia.Tema = request.Tema!;
        preferencia.Idioma = request.Idioma!;
        await baseDatos.SaveChangesAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}
