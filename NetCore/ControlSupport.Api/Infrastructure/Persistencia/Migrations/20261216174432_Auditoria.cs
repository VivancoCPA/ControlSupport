using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControlSupport.Api.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Auditoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "auditoria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    accion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    entidad_tipo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    entidad_id = table.Column<Guid>(type: "uuid", nullable: true),
                    datos_antes = table.Column<string>(type: "jsonb", nullable: true),
                    datos_despues = table.Column<string>(type: "jsonb", nullable: true),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    origen = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fecha_hora = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auditoria", x => x.id);
                    table.CheckConstraint("ck_auditoria_accion", "accion IN ('CREAR', 'ACTUALIZAR', 'ELIMINAR', 'LOGIN_EXITOSO', 'LOGIN_FALLIDO', 'CUENTA_BLOQUEADA', 'REUTILIZACION_REFRESH_TOKEN', 'SESION_CERRADA', 'SESIONES_REVOCADAS', 'CONTRASENA_RESTABLECIDA', 'CONTEXTO_CAMBIADO')");
                    table.CheckConstraint("ck_auditoria_origen", "origen IN ('WEB', 'SISTEMA')");
                    table.ForeignKey(
                        name: "fk_auditoria_empresa_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_auditoria_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_accion",
                table: "auditoria",
                column: "accion");

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_empresa_id_fecha_hora",
                table: "auditoria",
                columns: new[] { "empresa_id", "fecha_hora" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_entidad_tipo_entidad_id",
                table: "auditoria",
                columns: new[] { "entidad_tipo", "entidad_id" });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_usuario_id_fecha_hora",
                table: "auditoria",
                columns: new[] { "usuario_id", "fecha_hora" },
                descending: new[] { false, true });

            // Inmutabilidad (design D8): el trigger rechaza UPDATE, DELETE y TRUNCATE para cualquier rol, y además
            // el rol de la aplicación pierde esos privilegios. La función se reutiliza en kardex_movimiento y acta.
            migrationBuilder.Sql("""
                CREATE FUNCTION impedir_modificacion() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'La tabla % es inmutable: no admite %', TG_TABLE_NAME, TG_OP
                        USING ERRCODE = 'restrict_violation';
                END;
                $$;

                CREATE TRIGGER tr_auditoria_inmutable
                    BEFORE UPDATE OR DELETE ON auditoria
                    FOR EACH ROW EXECUTE FUNCTION impedir_modificacion();

                CREATE TRIGGER tr_auditoria_sin_truncate
                    BEFORE TRUNCATE ON auditoria
                    FOR EACH STATEMENT EXECUTE FUNCTION impedir_modificacion();

                REVOKE UPDATE, DELETE, TRUNCATE ON auditoria FROM controlsupport_app;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auditoria");

            migrationBuilder.Sql("DROP FUNCTION impedir_modificacion();");
        }
    }
}
