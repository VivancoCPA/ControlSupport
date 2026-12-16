using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace ControlSupport.IntegrationTests.Persistencia;

/// <summary>Tabla auditoria inmutable (design D8): privilegios del rol de la aplicación y trigger.</summary>
public class MigracionAuditoriaTests(BaseDatosFixture baseDatos)
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task El_rol_de_la_aplicacion_puede_insertar()
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);

        var id = await InsertarAsync(contexto);

        (await contexto.Auditorias.CountAsync(fila => fila.Id == id, Cancelacion)).ShouldBe(1);
    }

    [Theory]
    [InlineData("UPDATE")]
    [InlineData("DELETE")]
    [InlineData("TRUNCATE")]
    public async Task El_rol_de_la_aplicacion_no_puede_modificar_ni_borrar(string operacion)
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);
        var id = await InsertarAsync(contexto);

        var error = await Should.ThrowAsync<PostgresException>(() => EjecutarAsync(contexto, operacion, id));

        error.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
        (await contexto.Auditorias.AsNoTracking().SingleAsync(fila => fila.Id == id, Cancelacion)).EntidadTipo.ShouldBe("prueba");
    }

    [Theory]
    [InlineData("UPDATE")]
    [InlineData("DELETE")]
    [InlineData("TRUNCATE")]
    public async Task El_trigger_rechaza_la_modificacion_incluso_al_duenio(string operacion)
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaMigraciones);
        var id = await InsertarAsync(contexto);

        var error = await Should.ThrowAsync<PostgresException>(() => EjecutarAsync(contexto, operacion, id));

        error.SqlState.ShouldBe(PostgresErrorCodes.RestrictViolation);
        (await contexto.Auditorias.AsNoTracking().CountAsync(fila => fila.Id == id, Cancelacion)).ShouldBe(1);
    }

    [Theory]
    [InlineData("accion")]
    [InlineData("origen")]
    public async Task Rechaza_valores_fuera_de_la_lista(string columna)
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);
        var accion = columna == "accion" ? "INVENTADA" : "CREAR";
        var origen = columna == "origen" ? "PALOMA" : "WEB";

        var error = await Should.ThrowAsync<PostgresException>(() => contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO auditoria (id, accion, entidad_tipo, origen, fecha_hora)
            VALUES ({Guid.CreateVersion7()}, {accion}, 'prueba', {origen}, now())
            """, Cancelacion));

        error.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task La_migracion_Down_quita_la_tabla_y_la_funcion()
    {
        var cadenaApp = await baseDatos.CrearBaseMigradaAsync();
        var cadenaMigraciones = new NpgsqlConnectionStringBuilder(baseDatos.CadenaMigraciones)
        {
            Database = new NpgsqlConnectionStringBuilder(cadenaApp).Database,
        }.ConnectionString;
        await using var contexto = BaseDatosFixture.CrearContexto(cadenaMigraciones);

        await contexto.GetService<IMigrator>().MigrateAsync("Identidad", Cancelacion);

        var tablas = await contexto.Database
            .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_name = 'auditoria'")
            .SingleAsync(Cancelacion);
        var funciones = await contexto.Database
            .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_proc WHERE proname = 'impedir_modificacion'")
            .SingleAsync(Cancelacion);
        tablas.ShouldBe(0);
        funciones.ShouldBe(0);
    }

    private static async Task<Guid> InsertarAsync(ControlSupportDbContext contexto)
    {
        var id = Guid.CreateVersion7();
        await contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO auditoria (id, accion, entidad_tipo, origen, fecha_hora)
            VALUES ({id}, 'CREAR', 'prueba', 'SISTEMA', now())
            """, Cancelacion);
        return id;
    }

    // Las sentencias son fijas; solo el id va como parámetro.
    private static Task<int> EjecutarAsync(ControlSupportDbContext contexto, string operacion, Guid id) => operacion switch
    {
        "UPDATE" => contexto.Database.ExecuteSqlAsync($"UPDATE auditoria SET entidad_tipo = 'alterada' WHERE id = {id}", Cancelacion),
        "DELETE" => contexto.Database.ExecuteSqlAsync($"DELETE FROM auditoria WHERE id = {id}", Cancelacion),
        _ => contexto.Database.ExecuteSqlAsync($"TRUNCATE auditoria", Cancelacion),
    };
}
