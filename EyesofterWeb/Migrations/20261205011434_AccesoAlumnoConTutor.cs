using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EyesofterWeb.Migrations
{
    /// <inheritdoc />
    public partial class AccesoAlumnoConTutor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "acceso_con_cuenta_tutor",
                table: "alumnos",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "acceso_con_cuenta_tutor",
                table: "alumnos");
        }
    }
}
