using System.Security.Cryptography;
using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace ControlSupport.Api.Common.Idempotencia;

/// <summary>Marca de un endpoint POST que acepta Idempotency-Key.</summary>
public sealed class MetadataIdempotencia;

public static class IdempotenciaExtensiones
{
    public const string HeaderClave = "Idempotency-Key";
    public const string HeaderRepetida = "Idempotent-Replayed";

    public static RouteHandlerBuilder ConIdempotencia(this RouteHandlerBuilder endpoint) =>
        endpoint
            .WithMetadata(new MetadataIdempotencia())
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}

/// <summary>
/// Repetición segura de POST con Idempotency-Key (design D7). El registro vive en su propia transacción:
/// si el proceso cae entre la operación y el UPDATE a COMPLETADA, la clave queda EN_PROCESO hasta vencer
/// y los reintentos reciben 409 (nunca se duplica la operación).
/// </summary>
internal sealed class MiddlewareIdempotencia(RequestDelegate siguiente)
{
    // La misma clave de dos usuarios son dos operaciones distintas (design D11).
    private const string AmbitoAnonimo = "anonimo";
    private const int LongitudMaximaClave = 100;

    public async Task InvokeAsync(
        HttpContext contexto,
        IDbContextFactory<ControlSupportDbContext> fabricaContexto,
        IClock reloj,
        IOptions<OpcionesIdempotencia> opciones)
    {
        var esIdempotente = HttpMethods.IsPost(contexto.Request.Method)
            && contexto.GetEndpoint()?.Metadata.GetMetadata<MetadataIdempotencia>() is not null;
        if (!esIdempotente || !contexto.Request.Headers.TryGetValue(IdempotenciaExtensiones.HeaderClave, out var valores))
        {
            await siguiente(contexto);
            return;
        }

        var clave = valores.ToString();
        if (!EsClaveValida(clave))
        {
            await Problemas.Validacion(new Dictionary<string, string[]>
            {
                [IdempotenciaExtensiones.HeaderClave] = [$"Debe tener entre 1 y {LongitudMaximaClave} caracteres ASCII imprimibles."],
            }).ExecuteAsync(contexto);
            return;
        }

        await using var baseDatos = await fabricaContexto.CreateDbContextAsync(contexto.RequestAborted);
        var ahora = reloj.UtcNow;
        var registro = new RegistroIdempotencia
        {
            Id = Guid.CreateVersion7(),
            Ambito = contexto.User.FindFirst(ClaimsSesion.UsuarioId)?.Value is { } usuarioId ? $"usuario:{usuarioId}" : AmbitoAnonimo,
            Metodo = contexto.Request.Method,
            Ruta = contexto.Request.Path.Value ?? "",
            Clave = clave,
            HashPeticion = await CalcularHashCuerpoAsync(contexto.Request),
            Estado = EstadoRegistroIdempotencia.EnProceso,
            CreadoEn = ahora,
            ExpiraEn = ahora.AddHours(opciones.Value.RetencionHoras),
        };

        await BorrarSiVencioAsync(baseDatos, registro, ahora);
        if (!await ReservarClaveAsync(baseDatos, registro))
        {
            await ResponderConRegistroExistenteAsync(contexto, baseDatos, registro);
            return;
        }

        await EjecutarYGuardarRespuestaAsync(contexto, baseDatos, registro);
    }

    private async Task EjecutarYGuardarRespuestaAsync(HttpContext contexto, ControlSupportDbContext baseDatos, RegistroIdempotencia registro)
    {
        var cuerpoOriginal = contexto.Response.Body;
        await using var respuestaCapturada = new MemoryStream();
        contexto.Response.Body = respuestaCapturada;
        try
        {
            await siguiente(contexto);
        }
        catch
        {
            contexto.Response.Body = cuerpoOriginal;
            await LiberarClaveAsync(baseDatos, registro);
            throw;
        }

        contexto.Response.Body = cuerpoOriginal;
        if (contexto.Response.StatusCode is >= 200 and < 300)
        {
            registro.Estado = EstadoRegistroIdempotencia.Completada;
            registro.CodigoEstado = contexto.Response.StatusCode;
            registro.TipoContenido = contexto.Response.ContentType;
            registro.CuerpoRespuesta = respuestaCapturada.ToArray();
            await baseDatos.SaveChangesAsync(CancellationToken.None);
        }
        else
        {
            await LiberarClaveAsync(baseDatos, registro);
        }

        respuestaCapturada.Position = 0;
        await respuestaCapturada.CopyToAsync(cuerpoOriginal, contexto.RequestAborted);
    }

    private static async Task ResponderConRegistroExistenteAsync(HttpContext contexto, ControlSupportDbContext baseDatos, RegistroIdempotencia nuevo)
    {
        var existente = await Buscar(baseDatos, nuevo).AsNoTracking().SingleOrDefaultAsync(contexto.RequestAborted);

        if (existente is null || existente.Estado == EstadoRegistroIdempotencia.EnProceso)
        {
            await Problemas.EscribirAsync(contexto, StatusCodes.Status409Conflict, CodigosError.OperacionEnProceso,
                "Ya hay una operación en proceso con esta Idempotency-Key.");
            return;
        }

        if (existente.HashPeticion != nuevo.HashPeticion)
        {
            await Problemas.EscribirAsync(contexto, StatusCodes.Status422UnprocessableEntity, CodigosError.ClaveIdempotenciaReutilizada,
                "La Idempotency-Key ya se usó con otra petición.");
            return;
        }

        contexto.Response.StatusCode = existente.CodigoEstado ?? StatusCodes.Status200OK;
        contexto.Response.ContentType = existente.TipoContenido;
        contexto.Response.Headers[IdempotenciaExtensiones.HeaderRepetida] = "true";
        await contexto.Response.Body.WriteAsync(existente.CuerpoRespuesta ?? [], contexto.RequestAborted);
    }

    /// <summary>Inserta el registro EN_PROCESO. El índice único decide quién gana si llegan dos a la vez.</summary>
    private static async Task<bool> ReservarClaveAsync(ControlSupportDbContext baseDatos, RegistroIdempotencia registro)
    {
        baseDatos.RegistrosIdempotencia.Add(registro);
        try
        {
            await baseDatos.SaveChangesAsync(CancellationToken.None);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            baseDatos.ChangeTracker.Clear();
            return false;
        }
    }

    private static Task<int> BorrarSiVencioAsync(ControlSupportDbContext baseDatos, RegistroIdempotencia registro, DateTimeOffset ahora) =>
        Buscar(baseDatos, registro).Where(existente => existente.ExpiraEn <= ahora).ExecuteDeleteAsync();

    /// <summary>La operación falló: se borra el registro para que el consumidor pueda reintentar.</summary>
    private static async Task LiberarClaveAsync(ControlSupportDbContext baseDatos, RegistroIdempotencia registro)
    {
        await baseDatos.RegistrosIdempotencia.Where(existente => existente.Id == registro.Id).ExecuteDeleteAsync(CancellationToken.None);
    }

    private static IQueryable<RegistroIdempotencia> Buscar(ControlSupportDbContext baseDatos, RegistroIdempotencia registro) =>
        baseDatos.RegistrosIdempotencia.Where(existente =>
            existente.Ambito == registro.Ambito
            && existente.Metodo == registro.Metodo
            && existente.Ruta == registro.Ruta
            && existente.Clave == registro.Clave);

    private static bool EsClaveValida(string clave) =>
        clave.Length is >= 1 and <= LongitudMaximaClave && clave.All(caracter => caracter is >= '!' and <= '~');

    private static async Task<string> CalcularHashCuerpoAsync(HttpRequest request)
    {
        request.EnableBuffering();
        var hash = await SHA256.HashDataAsync(request.Body, request.HttpContext.RequestAborted);
        request.Body.Position = 0;
        return Convert.ToHexStringLower(hash);
    }
}
