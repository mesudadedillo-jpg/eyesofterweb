using EyesofterWeb.Models;
using EyesofterWeb.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EyesofterWeb.Tests
{
    /// <summary>
    /// Reglas del código para confirmar el correo de un tutor que se registró en la app
    /// (Servicios/VerificacionCorreo.cs).
    ///
    /// Nota: la base en memoria de las pruebas no soporta ExecuteUpdate, así que aquí se prueba el
    /// envío, el límite de 1 por minuto y a quién se le manda. Comprobar el código (VerificarAsync)
    /// se prueba a mano contra PostgreSQL (ver docs/REGISTRO_TUTORES.md).
    /// </summary>
    public class VerificacionCorreoTests
    {
        private static VerificacionCorreo Servicio(Entorno e) => new(
            e.Db, e.Usuarios, e.Get<EyesofterWeb.Seguridad.CifradoDatos>(), e.Correo, e.Get<Auditoria>(),
            NullLogger<VerificacionCorreo>.Instance);

        private static async Task<ApplicationUser> TutorSinVerificarAsync(Entorno e, string correo = "tutor@ejemplo.mx")
        {
            var u = await e.CrearUsuarioAsync(correo, nombre: "Rosa <b>Pérez</b>");
            u.CorreoPorVerificar = true;
            await e.Usuarios.UpdateAsync(u);
            return u;
        }

        [Fact]
        public async Task Manda_un_codigo_de_6_digitos_y_guarda_solo_su_huella()
        {
            using var e = new Entorno();
            var tutor = await TutorSinVerificarAsync(e);

            Assert.True(await Servicio(e).EnviarAsync(tutor, "10.0.0.1"));

            var correo = Assert.Single(e.Correo.Enviados);
            Assert.Equal("tutor@ejemplo.mx", correo.Destino);
            var codigo = System.Text.RegularExpressions.Regex.Match(correo.Html, @">(\d{6})<").Groups[1].Value;
            Assert.Equal(6, codigo.Length);

            var guardado = Assert.Single(await e.Db.CodigosVerificacion.AsNoTracking().ToListAsync());
            Assert.Equal(tutor.Id, guardado.UsuarioId);
            Assert.DoesNotContain(codigo, guardado.CodigoHash);   // nunca el código en claro
            Assert.Equal(64, guardado.CodigoHash.Length);          // HMAC-SHA256 en hex
            Assert.Null(guardado.UsadoEn);
            Assert.True(guardado.VenceEn > DateTime.UtcNow.AddMinutes(VerificacionCorreo.MinutosVigencia - 1));
        }

        [Fact]
        public async Task No_deja_pedir_otro_codigo_antes_de_un_minuto()
        {
            using var e = new Entorno();
            var tutor = await TutorSinVerificarAsync(e);
            var s = Servicio(e);

            Assert.True(await s.EnviarAsync(tutor, null));
            Assert.False(await s.EnviarAsync(tutor, null));

            Assert.Single(e.Correo.Enviados);
            var faltan = await s.SegundosParaReenviarAsync(tutor);
            Assert.InRange(faltan, 1, VerificacionCorreo.SegundosEntreCodigos);
        }

        [Fact]
        public async Task Sin_codigos_previos_se_puede_pedir_de_inmediato()
        {
            using var e = new Entorno();
            var tutor = await TutorSinVerificarAsync(e);

            Assert.Equal(0, await Servicio(e).SegundosParaReenviarAsync(tutor));
        }

        [Fact]
        public async Task No_manda_codigo_a_cuentas_verificadas_ni_desactivadas()
        {
            using var e = new Entorno();
            var verificada = await e.CrearUsuarioAsync("personal@ejemplo.mx");          // la creó Dirección
            var desactivada = await TutorSinVerificarAsync(e, "baja@ejemplo.mx");
            desactivada.Activo = false;
            await e.Usuarios.UpdateAsync(desactivada);
            var s = Servicio(e);

            Assert.False(await s.EnviarAsync(verificada, null));
            Assert.False(await s.EnviarAsync(desactivada, null));
            Assert.Empty(e.Correo.Enviados);
        }

        [Fact]
        public async Task Solo_encuentra_cuentas_activas_con_el_correo_por_verificar()
        {
            using var e = new Entorno();
            await e.CrearUsuarioAsync("personal@ejemplo.mx");
            var tutor = await TutorSinVerificarAsync(e);
            var s = Servicio(e);

            Assert.Equal(tutor.Id, (await s.BuscarPendienteAsync("  TUTOR@ejemplo.mx "))?.Id);
            Assert.Null(await s.BuscarPendienteAsync("personal@ejemplo.mx"));
            Assert.Null(await s.BuscarPendienteAsync("nadie@ejemplo.mx"));
            Assert.Null(await s.BuscarPendienteAsync(""));
        }

        [Fact]
        public void El_correo_no_deja_pasar_HTML_en_el_nombre()
        {
            var html = VerificacionCorreo.HtmlCorreo("Rosa <script>alert(1)</script>", "123456");

            Assert.DoesNotContain("<script>", html);
            Assert.Contains("123456", html);
        }
    }
}
