using System.Text.Json;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Registro = ControlSupport.Api.Infrastructure.Persistencia.Transversales.Auditoria;

namespace ControlSupport.Api.Common.Auditoria;

/// <summary>Se intentó guardar un dato de una empresa distinta de la del contexto: la API responde 403 (design D4).</summary>
public sealed class AccesoOtraEmpresaException(string entidad)
    : InvalidOperationException($"Se intentó guardar '{entidad}' de una empresa distinta de la del contexto.");

/// <summary>
/// Auditoría automática y última defensa del aislamiento por empresa en cada SaveChanges (design D4, D5, D7):
/// <list type="number">
/// <item>rechaza guardar datos de otra empresa;</item>
/// <item>completa creado_en/por y actualizado_en/por;</item>
/// <item>agrega un registro de auditoría por dato creado, modificado o eliminado, que se inserta en el mismo
/// SaveChanges y por lo tanto en la misma transacción.</item>
/// </list>
/// Las operaciones masivas (ExecuteUpdate/ExecuteDelete) no pasan por aquí: deben registrar un evento explícito
/// en la misma transacción (ver RevocarSesionesUsuario).
/// </summary>
public sealed class InterceptorAuditoria(IHttpContextAccessor accesoContexto, IClock reloj) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Procesar(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Procesar(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Procesar(DbContext? contexto)
    {
        if (contexto is not ControlSupportDbContext baseDatos)
        {
            return;
        }

        baseDatos.ChangeTracker.DetectChanges();
        var contextoEmpresa = baseDatos.ContextoEmpresa;
        var origen = OrigenAuditoria.Resolver(accesoContexto.HttpContext, contextoEmpresa);
        var ahora = reloj.UtcNow;

        var entradas = baseDatos.ChangeTracker.Entries()
            .Where(entrada => entrada.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(entrada => !ReglasAuditoria.EntidadesNoAuditadas.Contains(entrada.Metadata.ClrType))
            .ToList();

        var registros = new List<Registro>();
        foreach (var entrada in entradas)
        {
            VerificarEmpresa(entrada, contextoEmpresa);
            CompletarCamposAuditoria(entrada, origen.UsuarioId, ahora);
            var registro = CrearRegistro(entrada, contextoEmpresa, origen, ahora);
            if (registro is not null)
            {
                registros.Add(registro);
            }
        }

        baseDatos.Auditorias.AddRange(registros);
    }

    private static void VerificarEmpresa(EntityEntry entrada, ContextoEmpresa contextoEmpresa)
    {
        if (entrada.Entity is not IPerteneceEmpresa dato || contextoEmpresa.EsSistema)
        {
            return;
        }

        var propiedadEmpresa = entrada.Property(nameof(IPerteneceEmpresa.EmpresaId));
        var empresaCambiada = entrada.State == EntityState.Modified
            && !Equals(propiedadEmpresa.OriginalValue, propiedadEmpresa.CurrentValue);
        if (contextoEmpresa.EmpresaId is null || dato.EmpresaId != contextoEmpresa.EmpresaId || empresaCambiada)
        {
            throw new AccesoOtraEmpresaException(entrada.Metadata.GetTableName() ?? entrada.Metadata.ClrType.Name);
        }
    }

    private static void CompletarCamposAuditoria(EntityEntry entrada, Guid? usuarioId, DateTimeOffset ahora)
    {
        if (entrada.Entity is not IConCamposAuditoria dato)
        {
            return;
        }

        if (entrada.State == EntityState.Added)
        {
            dato.CreadoEn = ahora;
            dato.CreadoPor = usuarioId;
            return;
        }

        if (entrada.State == EntityState.Modified)
        {
            // La creación no se puede alterar: se restauran los valores leídos de la base.
            entrada.Property(nameof(IConCamposAuditoria.CreadoEn)).IsModified = false;
            entrada.Property(nameof(IConCamposAuditoria.CreadoPor)).IsModified = false;
            dato.ActualizadoEn = ahora;
            dato.ActualizadoPor = usuarioId;
        }
    }

    private static Registro? CrearRegistro(EntityEntry entrada, ContextoEmpresa contextoEmpresa, OrigenRegistro origen, DateTimeOffset ahora)
    {
        var antes = new Dictionary<string, object?>();
        var despues = new Dictionary<string, object?>();
        foreach (var propiedad in entrada.Properties)
        {
            var columna = propiedad.Metadata.GetColumnName();
            if (ReglasAuditoria.CamposIgnorados.Contains(columna))
            {
                continue;
            }

            switch (entrada.State)
            {
                case EntityState.Added:
                    despues[columna] = Valor(columna, propiedad.CurrentValue);
                    break;
                case EntityState.Deleted:
                    antes[columna] = Valor(columna, propiedad.OriginalValue);
                    break;
                case EntityState.Modified when propiedad.IsModified && !Equals(propiedad.OriginalValue, propiedad.CurrentValue):
                    antes[columna] = Valor(columna, propiedad.OriginalValue);
                    despues[columna] = Valor(columna, propiedad.CurrentValue);
                    break;
            }
        }

        if (antes.Count == 0 && despues.Count == 0)
        {
            return null;
        }

        var clave = entrada.Metadata.FindPrimaryKey()?.Properties;
        var entidadId = clave is { Count: 1 } ? entrada.Property(clave[0].Name).CurrentValue as Guid? : null;
        return new Registro
        {
            Id = Guid.CreateVersion7(),
            EmpresaId = entrada.Entity is IPerteneceEmpresa dato ? dato.EmpresaId : contextoEmpresa.EmpresaId,
            UsuarioId = origen.UsuarioId,
            Accion = entrada.State switch
            {
                EntityState.Added => AccionesAuditoria.Crear,
                EntityState.Deleted => AccionesAuditoria.Eliminar,
                _ => AccionesAuditoria.Actualizar,
            },
            EntidadTipo = entrada.Metadata.GetTableName() ?? entrada.Metadata.ClrType.Name,
            EntidadId = entidadId,
            DatosAntes = antes.Count == 0 ? null : JsonSerializer.Serialize(antes),
            DatosDespues = despues.Count == 0 ? null : JsonSerializer.Serialize(despues),
            Ip = origen.Ip,
            Origen = origen.Origen,
            FechaHora = ahora,
        };
    }

    private static object? Valor(string columna, object? valor) =>
        ReglasAuditoria.EsCampoSensible(columna) && valor is not null ? ReglasAuditoria.ValorSensible : valor;
}
