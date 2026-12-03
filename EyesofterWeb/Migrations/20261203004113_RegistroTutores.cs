using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EyesofterWeb.Migrations
{
    /// <summary>
    /// Registro de tutores desde la app: marca correo_por_verificar en las cuentas, tabla de códigos
    /// de verificación de correo y tabla de solicitudes de alta de alumno (las aprueba Dirección).
    /// Generada con "dotnet ef migrations add RegistroTutores". El servidor Ktor usa estas tablas:
    /// ver docs/REGISTRO_TUTORES.md.
    /// </summary>
    public partial class RegistroTutores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "correo_por_verificar",
                table: "asp_net_users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "codigos_verificacion",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    usuario_id = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    codigo_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    vence_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    usado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_codigos_verificacion", x => x.id);
                    table.ForeignKey(
                        name: "fk_codigos_verificacion_users_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "asp_net_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "solicitudes_alumno",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tutor_id = table.Column<int>(type: "integer", nullable: false),
                    plantel_id = table.Column<int>(type: "integer", nullable: false),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    apellidos = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    fecha_nacimiento = table.Column<DateTime>(type: "date", nullable: false),
                    nivel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    grado = table.Column<int>(type: "integer", nullable: false),
                    grupo = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: false),
                    usa_lentes = table.Column<bool>(type: "boolean", nullable: false),
                    estado = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    creada_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    revisada_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revisada_por = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    motivo_rechazo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    alumno_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_solicitudes_alumno", x => x.id);
                    table.ForeignKey(
                        name: "fk_solicitudes_alumno_alumnos_alumno_id",
                        column: x => x.alumno_id,
                        principalTable: "alumnos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_solicitudes_alumno_planteles_plantel_id",
                        column: x => x.plantel_id,
                        principalTable: "planteles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_solicitudes_alumno_tutores_tutor_id",
                        column: x => x.tutor_id,
                        principalTable: "tutores",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_codigos_verificacion_usuario_id_creado_en",
                table: "codigos_verificacion",
                columns: new[] { "usuario_id", "creado_en" });

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_alumno_alumno_id",
                table: "solicitudes_alumno",
                column: "alumno_id");

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_alumno_plantel_id_estado",
                table: "solicitudes_alumno",
                columns: new[] { "plantel_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_alumno_tutor_id",
                table: "solicitudes_alumno",
                column: "tutor_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "codigos_verificacion");

            migrationBuilder.DropTable(
                name: "solicitudes_alumno");

            migrationBuilder.DropColumn(
                name: "correo_por_verificar",
                table: "asp_net_users");
        }
    }
}
