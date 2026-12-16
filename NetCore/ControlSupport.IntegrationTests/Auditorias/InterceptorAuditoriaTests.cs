using System.Text.Json;
using ControlSupport.Api.Common.Auditoria;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.IntegrationTests.Auditorias;

/// <summary>Spec auditoria: registro automático, campos de auditoría y transacción (design D4, D5, D7).</summary>
public class InterceptorAuditoriaTests(BaseDatosFixture baseDatos)
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;
    private readonly EscenarioIdentidad _escenario = new(baseDatos);
    private readonly RelojControlable _reloj = new();

    [Fact]
    public async Task Crear_y_modificar_una_sede_queda_auditado_con_solo_los_campos_cambiados()
    {
        var (empresa, usuario) = await CrearEmpresaYUsuarioAsync();
        var sede = NuevaSede(empresa.Id, "Planta 1");
        await using (var contexto = ContextosDePrueba.ConAuditoria(baseDatos.CadenaApp, empresa.Id, usuario.Id, _reloj))
        {
            contexto.Locations.Add(sede);
            await contexto.SaveChangesAsync(Cancelacion);
        }

        _reloj.Avanzar(TimeSpan.FromMinutes(5));
        await using (var contexto = ContextosDePrueba.ConAuditoria(baseDatos.CadenaApp, empresa.Id, usuario.Id, _reloj))
        {
            var guardada = await contexto.Locations.SingleAsync(fila => fila.Id == sede.Id, Cancelacion);
            guardada.Nombre = "Planta Norte";
            await contexto.SaveChangesAsync(Cancelacion);
        }

        var registros = await LeerRegistrosAsync(sede.Id);
        registros.Select(registro => registro.Accion).ShouldBe([AccionesAuditoria.Crear, AccionesAuditoria.Actualizar]);

        var creacion = registros[0];
        creacion.DatosAntes.ShouldBeNull();
        LeerDatos(creacion.DatosDespues)["nombre"].GetString().ShouldBe("Planta 1");

        var cambio = registros[1];
        cambio.EntidadTipo.ShouldBe("location");
        cambio.EmpresaId.ShouldBe(empresa.Id);
        cambio.UsuarioId.ShouldBe(usuario.Id);
        cambio.Ip.ShouldBe("10.0.0.5");
        cambio.Origen.ShouldBe(OrigenesAuditoria.Web);
        cambio.FechaHora.ShouldBe(_reloj.UtcNow, TimeSpan.FromMilliseconds(1));
        LeerDatos(cambio.DatosAntes).Keys.ShouldBe(["nombre"]);
        LeerDatos(cambio.DatosAntes)["nombre"].GetString().ShouldBe("Planta 1");
        LeerDatos(cambio.DatosDespues).Keys.ShouldBe(["nombre"]);
        LeerDatos(cambio.DatosDespues)["nombre"].GetString().ShouldBe("Planta Norte");
    }

    [Fact]
    public async Task Conserva_la_creacion_y_completa_la_ultima_modificacion()
    {
        var (empresa, creador) = await CrearEmpresaYUsuarioAsync();
        var editor = await _escenario.CrearUsuarioAsync();
        var sede = NuevaSede(empresa.Id, "Balanza");
        var creadoEn = _reloj.UtcNow;
        await using (var contexto = ContextosDePrueba.ConAuditoria(baseDatos.CadenaApp, empresa.Id, creador.Id, _reloj))
        {
            contexto.Locations.Add(sede);
            await contexto.SaveChangesAsync(Cancelacion);
        }

        _reloj.Avanzar(TimeSpan.FromHours(1));
        await using (var contexto = ContextosDePrueba.ConAuditoria(baseDatos.CadenaApp, empresa.Id, editor.Id, _reloj))
        {
            var guardada = await contexto.Locations.SingleAsync(fila => fila.Id == sede.Id, Cancelacion);
            guardada.Nombre = "Balanza 2";
            guardada.CreadoEn = DateTimeOffset.UnixEpoch;
            guardada.CreadoPor = editor.Id;
            await contexto.SaveChangesAsync(Cancelacion);
        }

        await using var lectura = _escenario.NuevoContexto();
        var final = await lectura.Locations.AsNoTracking().SingleAsync(fila => fila.Id == sede.Id, Cancelacion);
        final.CreadoEn.ShouldBe(creadoEn, TimeSpan.FromMilliseconds(1));
        final.CreadoPor.ShouldBe(creador.Id);
        final.ActualizadoEn!.Value.ShouldBe(_reloj.UtcNow, TimeSpan.FromMilliseconds(1));
        final.ActualizadoPor.ShouldBe(editor.Id);
    }

    [Fact]
    public async Task Una_operacion_deshecha_no_deja_registro_ni_cambio()
    {
        var (empresa, usuario) = await CrearEmpresaYUsuarioAsync();
        var sede = await _escenario.CrearSedeAsync(empresa, "S9", "Original");

        await using (var contexto = ContextosDePrueba.ConAuditoria(baseDatos.CadenaApp, empresa.Id, usuario.Id, _reloj))
        {
            await using var transaccion = await contexto.Database.BeginTransactionAsync(Cancelacion);
            var guardada = await contexto.Locations.SingleAsync(fila => fila.Id == sede.Id, Cancelacion);
            guardada.Nombre = "Cambiado";
            await contexto.SaveChangesAsync(Cancelacion);
            // La operación falla después de guardar y antes de confirmar.
            await transaccion.RollbackAsync(Cancelacion);
        }

        (await LeerRegistrosAsync(sede.Id)).ShouldBeEmpty();
        await using var lectura = _escenario.NuevoContexto();
        (await lectura.Locations.AsNoTracking().SingleAsync(fila => fila.Id == sede.Id, Cancelacion)).Nombre.ShouldBe("Original");
    }

    [Fact]
    public async Task Dos_cambios_en_una_operacion_tienen_la_misma_fecha()
    {
        var (empresa, usuario) = await CrearEmpresaYUsuarioAsync();
        var primera = NuevaSede(empresa.Id, "Uno");
        var segunda = NuevaSede(empresa.Id, "Dos");
        await using (var contexto = ContextosDePrueba.ConAuditoria(baseDatos.CadenaApp, empresa.Id, usuario.Id, _reloj))
        {
            contexto.Locations.AddRange(primera, segunda);
            await contexto.SaveChangesAsync(Cancelacion);
        }

        var registroPrimera = (await LeerRegistrosAsync(primera.Id)).ShouldHaveSingleItem();
        var registroSegunda = (await LeerRegistrosAsync(segunda.Id)).ShouldHaveSingleItem();
        registroPrimera.FechaHora.ShouldBe(registroSegunda.FechaHora);
    }

    [Fact]
    public async Task Guardar_un_dato_de_otra_empresa_se_rechaza_sin_guardar_nada()
    {
        var (empresaA, usuario) = await CrearEmpresaYUsuarioAsync();
        var empresaB = await _escenario.CrearEmpresaAsync("B");
        var sedeDeB = NuevaSede(empresaB.Id, "Ajena");

        await using (var contexto = ContextosDePrueba.ConAuditoria(baseDatos.CadenaApp, empresaA.Id, usuario.Id, _reloj))
        {
            contexto.Locations.Add(sedeDeB);
            await Should.ThrowAsync<AccesoOtraEmpresaException>(() => contexto.SaveChangesAsync(Cancelacion));
        }

        await using var lectura = _escenario.NuevoContexto();
        (await lectura.Locations.CountAsync(fila => fila.Id == sedeDeB.Id, Cancelacion)).ShouldBe(0);
        (await LeerRegistrosAsync(sedeDeB.Id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Mover_un_dato_a_otra_empresa_se_rechaza()
    {
        var (empresaA, usuario) = await CrearEmpresaYUsuarioAsync();
        var empresaB = await _escenario.CrearEmpresaAsync("B");
        var sede = await _escenario.CrearSedeAsync(empresaA, "M1");

        await using (var contexto = ContextosDePrueba.ConAuditoria(baseDatos.CadenaApp, empresaA.Id, usuario.Id, _reloj))
        {
            var guardada = await contexto.Locations.SingleAsync(fila => fila.Id == sede.Id, Cancelacion);
            guardada.EmpresaId = empresaB.Id;

            // En location empresa_id es parte de una clave alternativa y EF ya lo impide; en otras entidades lo
            // rechaza el interceptor con AccesoOtraEmpresaException (que también es InvalidOperationException).
            await Should.ThrowAsync<InvalidOperationException>(() => contexto.SaveChangesAsync(Cancelacion));
        }

        await using var lectura = _escenario.NuevoContexto();
        (await lectura.Locations.AsNoTracking().SingleAsync(fila => fila.Id == sede.Id, Cancelacion)).EmpresaId.ShouldBe(empresaA.Id);
    }

    private async Task<(Empresa Empresa, Usuario Usuario)> CrearEmpresaYUsuarioAsync()
    {
        var empresa = await _escenario.CrearEmpresaAsync("A");
        var usuario = await _escenario.CrearUsuarioAsync();
        return (empresa, usuario);
    }

    private static Location NuevaSede(Guid empresaId, string nombre) => new()
    {
        Id = Guid.CreateVersion7(),
        EmpresaId = empresaId,
        Codigo = $"C{Random.Shared.Next(100_000)}",
        Nombre = nombre,
        TipoSede = "PLANTA",
    };

    private async Task<List<Api.Infrastructure.Persistencia.Transversales.Auditoria>> LeerRegistrosAsync(Guid entidadId)
    {
        await using var contexto = _escenario.NuevoContexto();
        return await contexto.Auditorias.AsNoTracking()
            .Where(registro => registro.EntidadId == entidadId)
            .OrderBy(registro => registro.FechaHora).ThenBy(registro => registro.Id)
            .ToListAsync(Cancelacion);
    }

    private static Dictionary<string, JsonElement> LeerDatos(string? json) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json!)!;
}
