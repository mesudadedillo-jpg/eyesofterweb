using EyesofterWeb.Helpers;
using EyesofterWeb.Seguridad;
using Microsoft.Extensions.DependencyInjection;

namespace EyesofterWeb.Tests
{
    /// <summary>El saludo y el menú de la cuenta muestran el nombre, no el correo.</summary>
    public class SaludoNombreTests
    {
        private static FabricaClaimsEyesofter Fabrica(Entorno e) =>
            ActivatorUtilities.CreateInstance<FabricaClaimsEyesofter>(e.Get<IServiceProvider>());

        [Fact]
        public async Task La_sesion_trae_el_nombre_capturado_al_crear_la_cuenta()
        {
            using var e = new Entorno();
            var u = await e.CrearUsuarioAsync("laura@ejemplo.com", nombre: "Laura Méndez");

            var sesion = await Fabrica(e).CreateAsync(u);

            Assert.Equal("Laura Méndez", sesion.FindFirst(AlcanceEscuela.ClaimNombre)?.Value);
            Assert.Equal("Laura Méndez", sesion.NombreVisible());
        }

        [Fact]
        public async Task Sin_nombre_se_muestra_el_correo()
        {
            using var e = new Entorno();
            var u = await e.CrearUsuarioAsync("sin.nombre@ejemplo.com", nombre: "  ");

            var sesion = await Fabrica(e).CreateAsync(u);

            Assert.Null(sesion.FindFirst(AlcanceEscuela.ClaimNombre));
            Assert.Equal("sin.nombre@ejemplo.com", sesion.NombreVisible());
        }
    }
}
