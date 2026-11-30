using System.Security.Claims;
using EyesofterWeb.Seguridad;

namespace EyesofterWeb.Helpers
{
    /// <summary>Datos de la persona que inició sesión, listos para mostrarse en las vistas.</summary>
    public static class UsuarioActual
    {
        /// <summary>
        /// El nombre completo capturado al crear la cuenta (claim "eyesofter:nombre").
        /// Si la cuenta no tiene nombre, se usa el correo para que el saludo nunca quede vacío.
        /// Uso en Razor: @User.NombreVisible()
        /// </summary>
        public static string NombreVisible(this ClaimsPrincipal usuario)
        {
            var nombre = usuario.FindFirst(AlcanceEscuela.ClaimNombre)?.Value;
            return !string.IsNullOrWhiteSpace(nombre) ? nombre : usuario.Identity?.Name ?? string.Empty;
        }
    }
}
