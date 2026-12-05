using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EyesofterWeb.Migrations
{
    /// <inheritdoc />
    public partial class CurpYTutorOpcional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "curp",
                table: "solicitudes_alumno",
                type: "character varying(18)",
                maxLength: 18,
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "tutor_id",
                table: "alumnos",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<string>(
                name: "curp",
                table: "alumnos",
                type: "character varying(18)",
                maxLength: 18,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_alumnos_curp",
                table: "alumnos",
                column: "curp",
                unique: true,
                filter: "curp is not null");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_alumnos_curp",
                table: "alumnos");

            migrationBuilder.DropColumn(
                name: "curp",
                table: "solicitudes_alumno");

            migrationBuilder.DropColumn(
                name: "curp",
                table: "alumnos");

            migrationBuilder.AlterColumn<int>(
                name: "tutor_id",
                table: "alumnos",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }
    }
}
