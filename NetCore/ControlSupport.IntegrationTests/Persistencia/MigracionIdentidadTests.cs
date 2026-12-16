using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ControlSupport.IntegrationTests.Persistencia;

/// <summary>Restricciones del esquema de identidad (design D2), probadas con el rol de la aplicación.</summary>
public class MigracionIdentidadTests(BaseDatosFixture baseDatos)
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task El_rol_de_la_aplicacion_puede_insertar_en_las_tablas_nuevas()
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);
        var (empresaId, locationId) = await CrearEmpresaConSedeAsync(contexto);
        var usuarioId = await CrearUsuarioAsync(contexto, $"{Guid.NewGuid():N}@prueba.pe");
        var tokenId = Guid.CreateVersion7();

        await contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO usuario_empresa_rol (id, usuario_id, empresa_id, rol, location_default_id)
            VALUES ({Guid.CreateVersion7()}, {usuarioId}, {empresaId}, 'ANALISTA_IT', {locationId});
            INSERT INTO usuario_preferencia (usuario_id) VALUES ({usuarioId});
            INSERT INTO refresh_token (id, usuario_id, token_hash, familia_id, empresa_id, location_id, expira_en, creado_en, cliente)
            VALUES ({tokenId}, {usuarioId}, {new string('a', 64)}, {Guid.CreateVersion7()}, {empresaId}, {locationId}, now(), now(), 'WEB');
            INSERT INTO token_recuperacion (id, usuario_id, token_hash, creado_en, expira_en)
            VALUES ({Guid.CreateVersion7()}, {usuarioId}, {new string('b', 64)}, now(), now());
            """, Cancelacion);

        var preferencia = await contexto.UsuarioPreferencias.SingleAsync(fila => fila.UsuarioId == usuarioId, Cancelacion);
        preferencia.Idioma.ShouldBe("es");
        preferencia.Tema.ShouldBe("SYSTEM");
    }

    [Fact]
    public async Task Rechaza_un_correo_con_mayusculas()
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);

        var error = await Should.ThrowAsync<PostgresException>(() => CrearUsuarioAsync(contexto, "Ana.Perez@Prueba.pe"));

        error.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task Rechaza_un_correo_repetido()
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);
        var email = $"{Guid.NewGuid():N}@prueba.pe";
        await CrearUsuarioAsync(contexto, email);

        var error = await Should.ThrowAsync<PostgresException>(() => CrearUsuarioAsync(contexto, email));

        error.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Rechaza_intentos_fallidos_negativos()
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);
        var usuarioId = await CrearUsuarioAsync(contexto, $"{Guid.NewGuid():N}@prueba.pe");

        var error = await Should.ThrowAsync<PostgresException>(() => contexto.Database.ExecuteSqlAsync(
            $"UPDATE usuario SET intentos_fallidos = -1 WHERE id = {usuarioId}", Cancelacion));

        error.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Theory]
    [InlineData("rol")]
    [InlineData("tema")]
    [InlineData("motivo_revocacion")]
    public async Task Rechaza_valores_fuera_de_la_lista(string columna)
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);
        var (empresaId, locationId) = await CrearEmpresaConSedeAsync(contexto);
        var usuarioId = await CrearUsuarioAsync(contexto, $"{Guid.NewGuid():N}@prueba.pe");

        Func<Task> insertar = columna switch
        {
            "rol" => () => contexto.Database.ExecuteSqlAsync($"""
                INSERT INTO usuario_empresa_rol (id, usuario_id, empresa_id, rol)
                VALUES ({Guid.CreateVersion7()}, {usuarioId}, {empresaId}, 'SUPERUSUARIO')
                """, Cancelacion),
            "tema" => () => contexto.Database.ExecuteSqlAsync(
                $"INSERT INTO usuario_preferencia (usuario_id, tema) VALUES ({usuarioId}, 'AZUL')", Cancelacion),
            _ => () => contexto.Database.ExecuteSqlAsync($"""
                INSERT INTO refresh_token (id, usuario_id, token_hash, familia_id, empresa_id, location_id, expira_en, creado_en, cliente, motivo_revocacion)
                VALUES ({Guid.CreateVersion7()}, {usuarioId}, {new string('c', 64)}, {Guid.CreateVersion7()}, {empresaId}, {locationId}, now(), now(), 'WEB', 'CAPRICHO')
                """, Cancelacion),
        };

        var error = await Should.ThrowAsync<PostgresException>(insertar);

        error.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task Rechaza_una_sede_por_defecto_de_otra_empresa()
    {
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);
        var (empresaA, _) = await CrearEmpresaConSedeAsync(contexto);
        var (_, sedeDeB) = await CrearEmpresaConSedeAsync(contexto);
        var usuarioId = await CrearUsuarioAsync(contexto, $"{Guid.NewGuid():N}@prueba.pe");

        var error = await Should.ThrowAsync<PostgresException>(() => contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO usuario_empresa_rol (id, usuario_id, empresa_id, rol, location_default_id)
            VALUES ({Guid.CreateVersion7()}, {usuarioId}, {empresaA}, 'ANALISTA_IT', {sedeDeB})
            """, Cancelacion));

        error.SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
    }

    private static async Task<(Guid EmpresaId, Guid LocationId)> CrearEmpresaConSedeAsync(ControlSupportDbContext contexto)
    {
        var empresaId = Guid.CreateVersion7();
        var locationId = Guid.CreateVersion7();
        var ruc = Random.Shared.NextInt64(10_000_000_000, 99_999_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO empresa (id, ruc, razon_social, nombre_corto, estado, creado_en)
            VALUES ({empresaId}, {ruc}, 'Empresa de prueba', 'Prueba', 'ACTIVO', now());
            INSERT INTO location (id, empresa_id, codigo, nombre, tipo_sede, estado, creado_en)
            VALUES ({locationId}, {empresaId}, 'S1', 'Sede 1', 'PLANTA', 'ACTIVO', now());
            """, Cancelacion);
        return (empresaId, locationId);
    }

    private static async Task<Guid> CrearUsuarioAsync(ControlSupportDbContext contexto, string email)
    {
        var usuarioId = Guid.CreateVersion7();
        await contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO usuario (id, email, password_hash, nombre_completo, estado, intentos_fallidos, creado_en)
            VALUES ({usuarioId}, {email}, 'hash', 'Usuario de prueba', 'ACTIVO', 0, now())
            """, Cancelacion);
        return usuarioId;
    }
}
