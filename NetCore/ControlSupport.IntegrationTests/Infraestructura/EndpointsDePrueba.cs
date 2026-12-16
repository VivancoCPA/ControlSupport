using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Endpoints;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Idempotencia;
using ControlSupport.Api.Common.Paginacion;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Validacion;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ControlSupport.IntegrationTests.Infraestructura;

/// <summary>Endpoints que solo existen en las pruebas, para ejercitar los contratos transversales (design D8).</summary>
internal sealed class EndpointsDePrueba : IEndpointsAdicionales
{
    public const string MensajeSecreto = "Fallo interno con Host=db;Password=super-secreta";

    public void Mapear(RouteGroupBuilder v1)
    {
        // Contratos de la plataforma sin sesión (como en F0-1); los escenarios por usuario usan /pruebas-protegidas.
        var pruebas = v1.MapGroup("/pruebas").AllowAnonymous();
        MapearProtegidos(v1.MapGroup("/pruebas-protegidas"));

        pruebas.MapGet("/error", IResult () => throw new InvalidOperationException(MensajeSecreto));

        pruebas.MapPost("/validacion", (PruebaValidacionRequest request, ContadorEjecuciones contador) =>
            {
                contador.Incrementar();
                return TypedResults.Ok(request);
            })
            .ConValidacion<PruebaValidacionRequest>();

        pruebas.MapGet("/elementos", async (
            [AsParameters] PaginacionRequest request,
            PruebasDbContext baseDatos,
            IOptions<OpcionesPaginacion> opciones,
            CancellationToken cancellationToken) =>
        {
            var ordenamientos = new Ordenamientos<PruebaElemento>
            {
                ["id_asc"] = consulta => consulta.OrderBy(elemento => elemento.Id),
                ["nombre_desc"] = consulta => consulta.OrderByDescending(elemento => elemento.Nombre),
            };
            var validacion = new ValidadorPaginacion(opciones.Value, ordenamientos.Keys).Validate(request);
            if (!validacion.IsValid)
            {
                return Problemas.Validacion(validacion.ToDictionary());
            }

            return TypedResults.Ok(await baseDatos.Elementos.PaginarAsync(request, ordenamientos, opciones.Value, cancellationToken));
        });

        pruebas.MapPost("/operaciones", async (
                PruebaOperacionRequest request,
                ContadorEjecuciones contador,
                [FromQuery] int? demoraMs,
                [FromQuery] bool? fallar) =>
            {
                var ejecucion = contador.Incrementar();
                await Task.Delay(demoraMs ?? 0);
                return fallar == true
                    ? Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Fallo de negocio simulado")
                    : TypedResults.Created($"/api/v1/pruebas/operaciones/{ejecucion}", new PruebaOperacionResponse(ejecucion, request.Valor));
            })
            .ConIdempotencia();
    }

    private static void MapearProtegidos(RouteGroupBuilder protegidos)
    {
        protegidos.MapGet("/yo", (UsuarioActual usuario) =>
            TypedResults.Ok(new PruebaUsuarioResponse(usuario.Id, usuario.Email, usuario.EmpresaId, usuario.LocationId, usuario.Roles)));

        protegidos.MapGet("/solo-admin", () => TypedResults.NoContent())
            .RequierePermiso(Permisos.SesionesRevocar);

        // Un endpoint por permiso de prueba: el contador confirma si llegó a ejecutarse (spec control-acceso).
        foreach (var permiso in new[] { Permisos.IncidenciasGestionar, Permisos.AjustesAprobar, Permisos.AuditoriaLeer })
        {
            protegidos.MapPost($"/permisos/{permiso}", (ContadorEjecuciones contador) =>
                {
                    contador.Incrementar();
                    return TypedResults.NoContent();
                })
                .RequierePermiso(permiso);
        }

        MapearAislamiento(protegidos.MapGroup("/aislamiento"));

        protegidos.MapPost("/operaciones", (PruebaOperacionRequest request, ContadorEjecuciones contador) =>
            {
                var ejecucion = contador.Incrementar();
                return TypedResults.Created($"/api/v1/pruebas-protegidas/operaciones/{ejecucion}", new PruebaOperacionResponse(ejecucion, request.Valor));
            })
            .ConIdempotencia();
    }
    /// <summary>Operaciones sobre sedes para probar el aislamiento por empresa (spec control-acceso; design D4).</summary>
    private static void MapearAislamiento(RouteGroupBuilder aislamiento)
    {
        aislamiento.MapGet("/sedes", async (ControlSupportDbContext baseDatos, CancellationToken cancellationToken) =>
            TypedResults.Ok(await baseDatos.Locations.Select(sede => sede.Id).ToListAsync(cancellationToken)));

        aislamiento.MapGet("/sedes/{id:guid}", async Task<Results<Ok<string>, ProblemHttpResult>> (
            Guid id, ControlSupportDbContext baseDatos, CancellationToken cancellationToken) =>
        {
            var sede = await baseDatos.Locations.SingleOrDefaultAsync(fila => fila.Id == id, cancellationToken);
            return sede is null ? SedeNoEncontrada() : TypedResults.Ok(sede.Nombre);
        });

        aislamiento.MapPut("/sedes/{id:guid}", async Task<Results<NoContent, ProblemHttpResult>> (
            Guid id, PruebaSedeRequest request, ControlSupportDbContext baseDatos, CancellationToken cancellationToken) =>
        {
            var sede = await baseDatos.Locations.SingleOrDefaultAsync(fila => fila.Id == id, cancellationToken);
            if (sede is null)
            {
                return SedeNoEncontrada();
            }

            sede.Nombre = request.Nombre;
            await baseDatos.SaveChangesAsync(cancellationToken);
            return TypedResults.NoContent();
        });

        // Cuerpo que referencia una sede: 403 si es de otra empresa, 404 si no existe.
        aislamiento.MapPost("/movimientos", async Task<Results<NoContent, ProblemHttpResult>> (
            PruebaMovimientoRequest request, ControlSupportDbContext baseDatos, ContextoEmpresa contexto,
            ContadorEjecuciones contador, CancellationToken cancellationToken) =>
        {
            switch (await baseDatos.Locations.ResolverReferenciaAsync(request.LocationId, contexto, cancellationToken))
            {
                case ResultadoReferencia.OtraEmpresa:
                    return Problemas.Error(StatusCodes.Status403Forbidden, CodigosError.AccesoDenegado, "La sede es de otra empresa.");
                case ResultadoReferencia.NoExiste:
                    return SedeNoEncontrada();
            }

            contador.Incrementar();
            return TypedResults.NoContent();
        });

        // Ruta que nombra una empresa.
        aislamiento.MapPost("/empresas/{empresaId:guid}/operaciones", Results<NoContent, ProblemHttpResult> (
            Guid empresaId, ContextoEmpresa contexto, ContadorEjecuciones contador) =>
        {
            if (!contexto.EsEmpresaActiva(empresaId))
            {
                return Problemas.Error(StatusCodes.Status403Forbidden, CodigosError.AccesoDenegado, "La empresa no es la del contexto.");
            }

            contador.Incrementar();
            return TypedResults.NoContent();
        });

        // Simula un handler con un error: guarda una sede en la empresa que llega en el cuerpo sin verificarla.
        aislamiento.MapPost("/sedes-sin-verificar", async (
            PruebaSedeSinVerificarRequest request, ControlSupportDbContext baseDatos, CancellationToken cancellationToken) =>
        {
            baseDatos.Locations.Add(new Location
            {
                Id = Guid.CreateVersion7(),
                EmpresaId = request.EmpresaId,
                Codigo = $"X{Random.Shared.Next(100_000)}",
                Nombre = request.Nombre,
                TipoSede = "PLANTA",
            });
            await baseDatos.SaveChangesAsync(cancellationToken);
            return TypedResults.NoContent();
        });
    }

    private static ProblemHttpResult SedeNoEncontrada() =>
        Problemas.Error(StatusCodes.Status404NotFound, CodigosError.RecursoNoEncontrado, "La sede no existe.");
}

public sealed record PruebaSedeRequest(string Nombre);

public sealed record PruebaMovimientoRequest(Guid LocationId);

public sealed record PruebaSedeSinVerificarRequest(Guid EmpresaId, string Nombre);

public sealed record PruebaUsuarioResponse(Guid Id, string Email, Guid EmpresaId, Guid LocationId, IReadOnlyList<string> Roles);

public sealed record PruebaValidacionRequest(string? Nombre, int Cantidad);

public sealed class PruebaValidacionValidator : AbstractValidator<PruebaValidacionRequest>
{
    public PruebaValidacionValidator()
    {
        RuleFor(request => request.Nombre).NotEmpty();
        RuleFor(request => request.Cantidad).GreaterThan(0);
    }
}

public sealed record PruebaOperacionRequest(string Valor);

public sealed record PruebaOperacionResponse(int Ejecucion, string Valor);

/// <summary>Cuenta cuántas veces se ejecutó realmente un endpoint de prueba.</summary>
public sealed class ContadorEjecuciones
{
    private int _total;

    public int Total => Volatile.Read(ref _total);

    public int Incrementar() => Interlocked.Increment(ref _total);
}
