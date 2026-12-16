using System.Text.Json;
using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Paginacion;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Features.Auditoria.Comun;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ControlSupport.Api.Features.Auditoria.ListarAuditoria;

/// <summary>Filtros del listado. Las fechas son instantes UTC: desde inclusivo, hasta exclusivo.</summary>
public sealed record ListarAuditoriaRequest(
    int? Pagina,
    int? Tamano,
    string? Orden,
    DateTimeOffset? Desde,
    DateTimeOffset? Hasta,
    string? Usuario,
    string? Accion,
    string? EntidadTipo,
    Guid? EntidadId);

public sealed record AuditoriaItem(
    Guid Id,
    DateTimeOffset FechaHora,
    Guid? UsuarioId,
    string? UsuarioNombre,
    string? UsuarioEmail,
    string Accion,
    string EntidadTipo,
    Guid? EntidadId,
    string? Ip,
    string Origen);

public sealed class ListarAuditoriaValidator : AbstractValidator<ListarAuditoriaRequest>
{
    public const int LargoMaximoTexto = 100;

    public ListarAuditoriaValidator()
    {
        RuleFor(request => request.Accion)
            .Must(accion => accion is null || AccionesAuditoria.Todas.Contains(accion))
            .WithMessage($"Debe ser una de: {string.Join(", ", AccionesAuditoria.Todas)}.");
        RuleFor(request => request.Usuario).MaximumLength(LargoMaximoTexto);
        RuleFor(request => request.EntidadTipo).MaximumLength(LargoMaximoTexto);
        RuleFor(request => request.Desde)
            .Must((request, desde) => desde is null || request.Hasta is null || desde <= request.Hasta)
            .WithMessage("'desde' no puede ser posterior a 'hasta'.");
    }
}

/// <summary>GET /api/v1/auditoria: listado paginado y filtrado (permiso AUDITORIA_LEER; design D9).</summary>
public static class ListarAuditoriaEndpoint
{
    private static readonly Ordenamientos<FilaAuditoria> OrdenesPermitidos = new()
    {
        ["fecha_desc"] = consulta => consulta.OrderByDescending(fila => fila.FechaHora).ThenByDescending(fila => fila.Id),
        ["fecha_asc"] = consulta => consulta.OrderBy(fila => fila.FechaHora).ThenBy(fila => fila.Id),
    };

    public static void Mapear(RouteGroupBuilder auditoria) =>
        auditoria.MapGet("/", ManejarAsync)
            .WithName("ListarAuditoria")
            .WithSummary("Lista la auditoría visible en la empresa del contexto, con filtros.")
            .RequierePermiso(Permisos.AuditoriaLeer)
            .Produces<PaginaResponse<AuditoriaItem>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden);

    private static async Task<IResult> ManejarAsync(
        [AsParameters] ListarAuditoriaRequest request,
        ControlSupportDbContext baseDatos,
        ContextoEmpresa contexto,
        IOptions<OpcionesPaginacion> opcionesPaginacion,
        CancellationToken cancellationToken)
    {
        var paginacion = new PaginacionRequest(request.Pagina, request.Tamano, request.Orden);
        var errores = new ValidadorPaginacion(opcionesPaginacion.Value, OrdenesPermitidos.Keys).Validate(paginacion).Errors
            .Concat(new ListarAuditoriaValidator().Validate(request).Errors)
            .ToList();
        if (errores.Count > 0)
        {
            return Problemas.Validacion(errores
                .GroupBy(error => error.PropertyName)
                .ToDictionary(grupo => grupo.Key, grupo => grupo.Select(error => error.ErrorMessage).ToArray()));
        }

        var consulta = VisibilidadAuditoria.Visibles(baseDatos, contexto.EmpresaId!.Value).AsNoTracking();
        if (request.Desde is { } desde)
        {
            consulta = consulta.Where(registro => registro.FechaHora >= desde);
        }

        if (request.Hasta is { } hasta)
        {
            consulta = consulta.Where(registro => registro.FechaHora < hasta);
        }

        if (request.Accion is { } accion)
        {
            consulta = consulta.Where(registro => registro.Accion == accion);
        }

        if (!string.IsNullOrWhiteSpace(request.EntidadTipo))
        {
            var entidadTipo = request.EntidadTipo.Trim();
            consulta = consulta.Where(registro => registro.EntidadTipo == entidadTipo);
        }

        if (request.EntidadId is { } entidadId)
        {
            consulta = consulta.Where(registro => registro.EntidadId == entidadId);
        }

        if (!string.IsNullOrWhiteSpace(request.Usuario))
        {
            // ILike parametrizado; se escapan los comodines para buscar el texto tal cual (ARQUITECTURA §4.3).
            var patron = $"%{EscaparComodines(request.Usuario.Trim())}%";
            consulta = consulta.Where(registro => baseDatos.Usuarios.Any(usuario => usuario.Id == registro.UsuarioId
                && (EF.Functions.ILike(usuario.NombreCompleto, patron) || EF.Functions.ILike(usuario.Email, patron))));
        }

        // Inicializador de miembros (no constructor): EF traduce el orden por fila.FechaHora a SQL.
        var filas = consulta.Select(registro => new FilaAuditoria
        {
            Id = registro.Id,
            FechaHora = registro.FechaHora,
            UsuarioId = registro.UsuarioId,
            UsuarioNombre = baseDatos.Usuarios.Where(usuario => usuario.Id == registro.UsuarioId).Select(usuario => usuario.NombreCompleto).FirstOrDefault(),
            UsuarioEmail = baseDatos.Usuarios.Where(usuario => usuario.Id == registro.UsuarioId).Select(usuario => usuario.Email).FirstOrDefault(),
            DatosEventoSinUsuario = registro.UsuarioId == null ? registro.DatosDespues : null,
            Accion = registro.Accion,
            EntidadTipo = registro.EntidadTipo,
            EntidadId = registro.EntidadId,
            Ip = registro.Ip,
            Origen = registro.Origen,
        });

        var pagina = await filas.PaginarAsync(paginacion, OrdenesPermitidos, opcionesPaginacion.Value, cancellationToken);
        return TypedResults.Ok(new PaginaResponse<AuditoriaItem>(
            pagina.Items.Select(ConvertirItem).ToList(), pagina.Total, pagina.Pagina, pagina.Tamano));
    }

    private static string EscaparComodines(string texto) =>
        texto.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);

    /// <summary>Sin usuario conocido (correo inexistente), se muestra el correo que quedó en el evento.</summary>
    private static AuditoriaItem ConvertirItem(FilaAuditoria fila) => new(
        fila.Id,
        fila.FechaHora,
        fila.UsuarioId,
        fila.UsuarioNombre,
        fila.UsuarioEmail ?? LeerEmailDelEvento(fila.DatosEventoSinUsuario),
        fila.Accion,
        fila.EntidadTipo,
        fila.EntidadId,
        fila.Ip,
        fila.Origen);

    private static string? LeerEmailDelEvento(string? datos)
    {
        if (datos is null)
        {
            return null;
        }

        using var documento = JsonDocument.Parse(datos);
        return documento.RootElement.TryGetProperty("email", out var email) && email.ValueKind == JsonValueKind.String
            ? email.GetString()
            : null;
    }

    private sealed class FilaAuditoria
    {
        public Guid Id { get; init; }
        public DateTimeOffset FechaHora { get; init; }
        public Guid? UsuarioId { get; init; }
        public string? UsuarioNombre { get; init; }
        public string? UsuarioEmail { get; init; }
        public string? DatosEventoSinUsuario { get; init; }
        public required string Accion { get; init; }
        public required string EntidadTipo { get; init; }
        public Guid? EntidadId { get; init; }
        public string? Ip { get; init; }
        public required string Origen { get; init; }
    }
}
