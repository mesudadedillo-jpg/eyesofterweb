using EyesofterWeb.Data;
using EyesofterWeb.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EyesofterWeb.Tests
{
    /// <summary>
    /// La escuela de prueba (CUENTAS_PRUEBA_PASSWORD): cuentas para cada rol y casos en cada etapa.
    /// Se ejecuta dos veces seguidas, como dos arranques del portal: no debe duplicar nada.
    /// </summary>
    public class CuentasPruebaTests
    {
        private const string CorreoBase = "micorreo@gmail.com";
        private const string Clave = "Prueba123!";

        private static async Task<Entorno> SembrarDosVecesAsync()
        {
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
            var e = new Entorno();
            var roles = e.Get<RoleManager<IdentityRole>>();
            foreach (var rol in Roles.Todos) await roles.CreateAsync(new IdentityRole(rol));

            await CuentasPrueba.AsegurarAsync(e.Db, e.Usuarios, NullLogger.Instance, CorreoBase, Clave);
            await CuentasPrueba.AsegurarAsync(e.Db, e.Usuarios, NullLogger.Instance, CorreoBase, Clave);
            return e;
        }

        [Fact]
        public async Task Crea_una_cuenta_por_rol_y_un_segundo_tutor()
        {
            using var e = await SembrarDosVecesAsync();

            foreach (var (rol, sufijo) in new[]
            {
                (Roles.Administrador, "direccion"), (Roles.Enfermeria, "enfermeria"), (Roles.Tutor, "tutor"),
                (Roles.Tutor, "tutor2"), (Roles.Alumno, "alumno"), (Roles.Especialista, "especialista")
            })
            {
                var u = await e.Usuarios.FindByEmailAsync(CuentasPrueba.Correo(CorreoBase, sufijo));
                Assert.NotNull(u);
                Assert.True(await e.Usuarios.IsInRoleAsync(u!, rol), $"{sufijo} debería tener el rol {rol}");
            }

            var tutor2 = await e.Usuarios.FindByEmailAsync("micorreo+tutor2@gmail.com");
            var hijosTutor2 = await e.Db.Alumnos.Where(a => a.TutorId == tutor2!.TutorId).Select(a => a.Matricula).ToListAsync();
            Assert.Equal(new[] { "PRB0003", "PRB0004", "PRB0008" }, hijosTutor2.OrderBy(m => m));
        }

        [Fact]
        public async Task Crea_casos_en_cada_etapa_sin_duplicar()
        {
            using var e = await SembrarDosVecesAsync();
            var escuela = await e.Db.Planteles.SingleAsync(p => p.Clave == CuentasPrueba.ClaveEscuela);

            Assert.Equal(8, await e.Db.Alumnos.CountAsync(a => a.PlantelId == escuela.Id));
            Assert.Equal(3, await e.Db.Tutores.CountAsync(t => t.PlantelId == escuela.Id));
            Assert.Equal(8, await e.Db.Tamizajes.CountAsync());

            var casos = await e.Db.Casos.Include(c => c.Alumno).ToListAsync();
            Assert.Equal(6, casos.Count);
            Assert.Equal(2, casos.Count(c => c.Estado == EstadoCaso.Abierto));
            Assert.Equal(3, casos.Count(c => c.Estado == EstadoCaso.EnSeguimiento));
            Assert.Single(casos, c => c.Estado == EstadoCaso.Cerrado && c.FechaCierre != null);

            // Lo que cada rol tiene por hacer:
            Assert.Single(await e.Db.Comprobantes.Where(c => c.Estado == EstadoComprobante.Pendiente).ToListAsync());   // Enfermería
            Assert.Single(await e.Db.Citas.Where(c => c.Estado == EstadoCita.Solicitada).ToListAsync());                  // Enfermería
            // El pase del tutor se reemplazó por el QR que genera el especialista: ya no se siembran pases vigentes.
            Assert.Equal(0, await e.Db.Pases.CountAsync(p => p.Estado == EstadoPase.Vigente));
            // El especialista de prueba tiene casos asociados a su clínica (destino) para su panel.
            Assert.True(await e.Db.Casos.CountAsync(c => c.ClinicaId != null && c.Estado != EstadoCaso.Cerrado) >= 1);    // Especialista
            Assert.Single(await e.Db.Atenciones.ToListAsync());                                                          // Caso cerrado

            // El tutor sin cuenta no tiene correo: nunca se le envía nada.
            var tutor3 = await e.Db.Tutores.SingleAsync(t => t.Nombre == "Jorge" && t.Apellidos == "Prueba Salas");
            Assert.Null(tutor3.Correo);
        }

        [Fact]
        public async Task La_receta_ficticia_es_un_pdf_que_se_puede_descifrar()
        {
            using var e = await SembrarDosVecesAsync();
            var receta = await e.Db.Comprobantes.SingleAsync();

            Assert.Equal("application/pdf", receta.ContentType);
            Assert.Equal(receta.TamanoBytes, receta.Contenido.Length);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(receta.Contenido, 0, 4));
        }
    }
}
