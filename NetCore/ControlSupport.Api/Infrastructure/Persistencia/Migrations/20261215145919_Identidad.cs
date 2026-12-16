using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControlSupport.Api.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Identidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "empresa",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ruc = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    razon_social = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    nombre_corto = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    creado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    actualizado_por = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_empresa", x => x.id);
                    table.CheckConstraint("ck_empresa_estado", "estado IN ('ACTIVO', 'INACTIVO')");
                });

            migrationBuilder.CreateTable(
                name: "usuario",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    nombre_completo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    intentos_fallidos = table.Column<int>(type: "integer", nullable: false),
                    bloqueado_hasta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ultimo_acceso = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    creado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    actualizado_por = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuario", x => x.id);
                    table.CheckConstraint("ck_usuario_email_minusculas", "email = lower(email)");
                    table.CheckConstraint("ck_usuario_estado", "estado IN ('ACTIVO', 'INACTIVO')");
                    table.CheckConstraint("ck_usuario_intentos_fallidos", "intentos_fallidos >= 0");
                });

            migrationBuilder.CreateTable(
                name: "location",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    tipo_sede = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    direccion = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    creado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    actualizado_por = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_location", x => x.id);
                    table.UniqueConstraint("ak_location_id_empresa_id", x => new { x.id, x.empresa_id });
                    table.CheckConstraint("ck_location_estado", "estado IN ('ACTIVO', 'INACTIVO')");
                    table.CheckConstraint("ck_location_tipo_sede", "tipo_sede IN ('PLANTA', 'ALMACEN', 'BALANZA', 'LABORATORIO', 'OFICINA')");
                    table.ForeignKey(
                        name: "fk_location_empresa_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "token_recuperacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_token_recuperacion", x => x.id);
                    table.ForeignKey(
                        name: "fk_token_recuperacion_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "usuario_preferencia",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    idioma = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, defaultValue: "es"),
                    tema = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "SYSTEM")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuario_preferencia", x => x.usuario_id);
                    table.CheckConstraint("ck_usuario_preferencia_idioma", "idioma IN ('es', 'en')");
                    table.CheckConstraint("ck_usuario_preferencia_tema", "tema IN ('SYSTEM', 'LIGHT', 'DARK')");
                    table.ForeignKey(
                        name: "fk_usuario_preferencia_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "refresh_token",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    familia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revocado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    motivo_revocacion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    reemplazado_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    user_agent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    cliente = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_refresh_token", x => x.id);
                    table.CheckConstraint("ck_refresh_token_cliente", "cliente IN ('WEB', 'MOVIL')");
                    table.CheckConstraint("ck_refresh_token_motivo_revocacion", "motivo_revocacion IN ('ROTADO', 'LOGOUT', 'REUTILIZACION', 'REVOCACION_ADMIN', 'RESTABLECIMIENTO')");
                    table.ForeignKey(
                        name: "fk_refresh_token_empresa_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_refresh_token_location_location_id",
                        column: x => x.location_id,
                        principalTable: "location",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_refresh_token_refresh_token_reemplazado_por_id",
                        column: x => x.reemplazado_por_id,
                        principalTable: "refresh_token",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_refresh_token_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "usuario_empresa_rol",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rol = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    location_default_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuario_empresa_rol", x => x.id);
                    table.CheckConstraint("ck_usuario_empresa_rol_rol", "rol IN ('ADMIN_SISTEMA', 'JEFATURA_IT', 'ANALISTA_IT', 'APROBADOR_GERENCIAL', 'SOLICITANTE')");
                    table.ForeignKey(
                        name: "fk_usuario_empresa_rol_empresa_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_usuario_empresa_rol_location_default",
                        columns: x => new { x.location_default_id, x.empresa_id },
                        principalTable: "location",
                        principalColumns: new[] { "id", "empresa_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_usuario_empresa_rol_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_empresa_ruc",
                table: "empresa",
                column: "ruc",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_location_empresa_id_codigo",
                table: "location",
                columns: new[] { "empresa_id", "codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_empresa_id",
                table: "refresh_token",
                column: "empresa_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_familia_id",
                table: "refresh_token",
                column: "familia_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_location_id",
                table: "refresh_token",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_reemplazado_por_id",
                table: "refresh_token",
                column: "reemplazado_por_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_token_hash",
                table: "refresh_token",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_usuario_id",
                table: "refresh_token",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_token_recuperacion_token_hash",
                table: "token_recuperacion",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_token_recuperacion_usuario_id",
                table: "token_recuperacion",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_usuario_email",
                table: "usuario",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_usuario_empresa_rol_empresa_id",
                table: "usuario_empresa_rol",
                column: "empresa_id");

            migrationBuilder.CreateIndex(
                name: "ix_usuario_empresa_rol_location_default_id_empresa_id",
                table: "usuario_empresa_rol",
                columns: new[] { "location_default_id", "empresa_id" });

            migrationBuilder.CreateIndex(
                name: "ix_usuario_empresa_rol_usuario_id_empresa_id_rol",
                table: "usuario_empresa_rol",
                columns: new[] { "usuario_id", "empresa_id", "rol" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "refresh_token");

            migrationBuilder.DropTable(
                name: "token_recuperacion");

            migrationBuilder.DropTable(
                name: "usuario_empresa_rol");

            migrationBuilder.DropTable(
                name: "usuario_preferencia");

            migrationBuilder.DropTable(
                name: "location");

            migrationBuilder.DropTable(
                name: "usuario");

            migrationBuilder.DropTable(
                name: "empresa");
        }
    }
}
