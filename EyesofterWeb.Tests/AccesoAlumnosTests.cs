using EyesofterWeb.Models;
using EyesofterWeb.Servicios;
using Microsoft.AspNetCore.Identity;

namespace EyesofterWeb.Tests
{
    /// <summary>A un alumno no se le pide correo: entra con usuario propio o con la cuenta de su tutor.</summary>
    public class AccesoAlumnosTests
    {
        private static async Task<Alumno> AlumnoAsync(Entorno e, string nombre = "Ximena", string apellidos = "Olvera Islas")
        {
            var tutor = new Tutor { Nombre = "Lucía", Apellidos = "Islas Pérez", Parentesco = "Madre", PlantelId = 1 };
            e.Db.Tutores.Add(tutor);
            await e.Db.SaveChangesAsync();
            var a = new Alumno { Matricula = "MT" + Random.Shared.Next(100000, 999999), Nombre = nombre, Apellidos = apellidos, TutorId = tutor.Id, PlantelId = 1 };
            e.Db.Alumnos.Add(a);
            await e.Db.SaveChangesAsync();
            if (!await e.Get<RoleManager<IdentityRole>>().RoleExistsAsync(Roles.Alumno))
                await e.Get<RoleManager<IdentityRole>>().CreateAsync(new IdentityRole(Roles.Alumno));
            return a;
        }

        [Fact]
        public async Task CuentaPropiaSinCorreo()
        {
            using var e = new Entorno();
            var a = await AlumnoAsync(e);
            var error = await e.Get<AccesoAlumnos>().CrearCuentaPropiaAsync(a, "Ximena.Olvera27", "Ojos2026!a", "tutor");
            Assert.Null(error);
            var u = await e.Usuarios.FindByNameAsync("ximena.olvera27");
            Assert.NotNull(u);
            Assert.Null(u!.Email);
            Assert.Equal(a.Id, u.AlumnoId);
            Assert.True(await e.Usuarios.IsInRoleAsync(u, Roles.Alumno));
            Assert.True(await e.Usuarios.CheckPasswordAsync(u, "Ojos2026!a"));

            var estado = await e.Get<AccesoAlumnos>().EstadoAsync(a.Id);
            Assert.Equal("ximena.olvera27", estado.UsuarioPropio);
        }

        [Theory]
        [InlineData("xi")]                 // muy corto
        [InlineData("ximena@correo.com")]  // no es un correo
        [InlineData("Ximena Olvera")]      // espacios
        public async Task UsuarioInvalido(string usuario)
        {
            using var e = new Entorno();
            var a = await AlumnoAsync(e);
            Assert.NotNull(await e.Get<AccesoAlumnos>().CrearCuentaPropiaAsync(a, usuario, "Ojos2026!a", "tutor"));
        }

        [Fact]
        public async Task UnaSolaCuentaPorAlumnoYUsuarioUnico()
        {
            using var e = new Entorno();
            var a = await AlumnoAsync(e);
            var b = await AlumnoAsync(e, "Iker", "Olvera Islas");
            var acceso = e.Get<AccesoAlumnos>();
            Assert.Null(await acceso.CrearCuentaPropiaAsync(a, "ximena.o", "Ojos2026!a", "tutor"));
            Assert.NotNull(await acceso.CrearCuentaPropiaAsync(a, "ximena.otra", "Ojos2026!a", "tutor"));
            Assert.NotNull(await acceso.CrearCuentaPropiaAsync(b, "ximena.o", "Ojos2026!a", "tutor"));
        }

        [Fact]
        public async Task CambiarPasswordDelAlumno()
        {
            using var e = new Entorno();
            var a = await AlumnoAsync(e);
            var acceso = e.Get<AccesoAlumnos>();
            Assert.Null(await acceso.CrearCuentaPropiaAsync(a, "ximena.o", "Ojos2026!a", "tutor"));
            Assert.Null(await acceso.CambiarPasswordAsync(a, "Nueva2026!b", "tutor"));
            var u = await e.Usuarios.FindByNameAsync("ximena.o");
            Assert.True(await e.Usuarios.CheckPasswordAsync(u!, "Nueva2026!b"));
        }

        [Fact]
        public async Task ConCuentaDelTutor()
        {
            using var e = new Entorno();
            var a = await AlumnoAsync(e);
            await e.Get<AccesoAlumnos>().CambiarConCuentaTutorAsync(a, true, "tutor");
            var estado = await e.Get<AccesoAlumnos>().EstadoAsync(a.Id);
            Assert.True(estado.ConCuentaTutor);
            Assert.False(estado.TieneCuentaPropia);
        }

        [Fact]
        public async Task SoloElAlumnoPuedeNoTenerCorreo()
        {
            using var e = new Entorno();
            var sinCorreo = new ApplicationUser { UserName = "tutor.sin.correo", NombreCompleto = "Tutor X" };
            Assert.False((await e.Usuarios.CreateAsync(sinCorreo, "Ojos2026!a")).Succeeded);

            await e.CrearUsuarioAsync("lucia@ejemplo.mx");
            var repetido = new ApplicationUser { UserName = "otra", Email = "lucia@ejemplo.mx", NombreCompleto = "Otra" };
            Assert.False((await e.Usuarios.CreateAsync(repetido, "Ojos2026!a")).Succeeded);
        }
    }
}
