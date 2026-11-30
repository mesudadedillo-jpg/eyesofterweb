using System;
using EyesofterWeb.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EyesofterWeb.Migrations
{
    /// <summary>
    /// Dispositivos de confianza de la verificación en dos pasos (tabla "dispositivos_confianza").
    ///
    /// SUPOSICIÓN: escrita a mano, igual que 20261130120000_CodigoQrEspecialista, porque en este
    /// equipo Windows bloquea que "dotnet ef" cargue la DLL recién compilada. Mismo formato que la
    /// herramienta (snake_case, índices, llave foránea a asp_net_users con borrado en cascada).
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261201090000_DispositivosConfianza")]
    public partial class DispositivosConfianza : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "dispositivos_confianza",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    usuario_id = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    sello_seguridad = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    creado_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ultimo_uso_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expira_en = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dispositivos_confianza", x => x.id);
                    table.ForeignKey(
                        name: "fk_dispositivos_confianza_users_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "asp_net_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_dispositivos_confianza_token_hash",
                table: "dispositivos_confianza",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_dispositivos_confianza_usuario_id",
                table: "dispositivos_confianza",
                column: "usuario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "dispositivos_confianza");
        }
    }
}
