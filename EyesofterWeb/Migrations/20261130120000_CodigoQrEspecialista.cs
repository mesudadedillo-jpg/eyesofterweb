using System;
using EyesofterWeb.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EyesofterWeb.Migrations
{
    /// <summary>
    /// Código QR que genera el especialista (tabla "solicitudes_resultados").
    ///
    /// SUPOSICIÓN: esta migración se escribió a mano porque en este equipo Windows bloquea que
    /// "dotnet ef" cargue la DLL recién compilada. Sigue el mismo formato que generaría la
    /// herramienta (nombres snake_case, índices y llaves foráneas). Los atributos [DbContext] y
    /// [Migration] van aquí mismo en lugar de en un archivo .Designer.cs: EF solo los necesita
    /// para encontrar la migración y ordenarla por su nombre (fecha).
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261130120000_CodigoQrEspecialista")]
    public partial class CodigoQrEspecialista : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "solicitudes_resultados",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    codigo = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    especialista_id = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    clinica_id = table.Column<int>(type: "integer", nullable: false),
                    creada_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expira_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    estado = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    caso_id = table.Column<int>(type: "integer", nullable: true),
                    tutor_id = table.Column<int>(type: "integer", nullable: true),
                    compartida_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_solicitudes_resultados", x => x.id);
                    table.ForeignKey(
                        name: "fk_solicitudes_resultados_casos_caso_id",
                        column: x => x.caso_id,
                        principalTable: "casos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_solicitudes_resultados_clinicas_clinica_id",
                        column: x => x.clinica_id,
                        principalTable: "clinicas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_solicitudes_resultados_users_especialista_id",
                        column: x => x.especialista_id,
                        principalTable: "asp_net_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_resultados_caso_id",
                table: "solicitudes_resultados",
                column: "caso_id");

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_resultados_clinica_id_estado",
                table: "solicitudes_resultados",
                columns: new[] { "clinica_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_resultados_codigo",
                table: "solicitudes_resultados",
                column: "codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_resultados_especialista_id",
                table: "solicitudes_resultados",
                column: "especialista_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "solicitudes_resultados");
        }
    }
}
