using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ControlSupport.IntegrationTests.Persistencia;

/// <summary>Verifica deploy/db/init/01-roles.sh: la API usa un rol sin permisos de DDL.</summary>
public class RolesBaseDatosTests(BaseDatosFixture baseDatos)
{
    [Fact]
    public async Task El_rol_de_la_aplicacion_puede_escribir_datos()
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);
        var id = Guid.CreateVersion7();

        var filas = await contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO idempotencia_registro (id, ambito, metodo, ruta, clave, hash_peticion, estado, creado_en, expira_en)
            VALUES ({id}, 'prueba-roles', 'POST', '/x', {id.ToString()}, {new string('a', 64)}, 'EN_PROCESO', now(), now())
            """, TestContext.Current.CancellationToken);
        await contexto.Database.ExecuteSqlAsync(
            $"DELETE FROM idempotencia_registro WHERE id = {id}", TestContext.Current.CancellationToken);

        filas.ShouldBe(1);
    }

    [Fact]
    public async Task El_rol_de_la_aplicacion_no_puede_crear_tablas()
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);

        var error = await Should.ThrowAsync<PostgresException>(() => contexto.Database.ExecuteSqlAsync(
            $"CREATE TABLE tabla_no_permitida (id int)", TestContext.Current.CancellationToken));

        error.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
    }
}
