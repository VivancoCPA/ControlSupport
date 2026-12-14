using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControlSupport.Api.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "idempotencia_registro",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ambito = table.Column<string>(type: "text", nullable: false),
                    metodo = table.Column<string>(type: "text", nullable: false),
                    ruta = table.Column<string>(type: "text", nullable: false),
                    clave = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    hash_peticion = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    estado = table.Column<string>(type: "text", nullable: false),
                    codigo_estado = table.Column<int>(type: "integer", nullable: true),
                    tipo_contenido = table.Column<string>(type: "text", nullable: true),
                    cuerpo_respuesta = table.Column<byte[]>(type: "bytea", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_idempotencia_registro", x => x.id);
                    table.CheckConstraint("ck_idempotencia_registro_estado", "estado IN ('EN_PROCESO', 'COMPLETADA')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_idempotencia_registro_expira_en",
                table: "idempotencia_registro",
                column: "expira_en");

            migrationBuilder.CreateIndex(
                name: "ux_idempotencia_registro_ambito_metodo_ruta_clave",
                table: "idempotencia_registro",
                columns: new[] { "ambito", "metodo", "ruta", "clave" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "idempotencia_registro");
        }
    }
}
