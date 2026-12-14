using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ControlSupport.IntegrationTests.Persistencia;

public class MigracionInicialTests(BaseDatosFixture baseDatos)
{
    [Fact]
    public async Task Crea_la_tabla_de_idempotencia_con_su_indice_unico()
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaMigraciones);

        var indices = await contexto.Database
            .SqlQuery<string>($"SELECT indexdef AS \"Value\" FROM pg_indexes WHERE tablename = 'idempotencia_registro'")
            .ToListAsync(TestContext.Current.CancellationToken);

        indices.ShouldContain(indice =>
            indice.StartsWith("CREATE UNIQUE INDEX ux_idempotencia_registro_ambito_metodo_ruta_clave", StringComparison.Ordinal)
            && indice.Contains("(ambito, metodo, ruta, clave)", StringComparison.Ordinal));
        indices.ShouldContain(indice => indice.Contains("ix_idempotencia_registro_expira_en", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rechaza_un_estado_fuera_del_check()
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);

        var error = await Should.ThrowAsync<PostgresException>(() => contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO idempotencia_registro (id, ambito, metodo, ruta, clave, hash_peticion, estado, creado_en, expira_en)
            VALUES ({Guid.CreateVersion7()}, 'anonimo', 'POST', '/x', 'k', {new string('a', 64)}, 'OTRO', now(), now())
            """, TestContext.Current.CancellationToken));

        error.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }
}
