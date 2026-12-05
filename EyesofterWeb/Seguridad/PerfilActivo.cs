using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;

namespace EyesofterWeb.Seguridad
{
    /// <summary>
    /// Perfil elegido al iniciar sesión con una cuenta de tutor que comparte con sus hijos
    /// ("Entrar como tutor" o "Entrar como {alumno}"). Se guarda en una cookie de sesión cifrada
    /// (no se puede falsificar) ligada a la cuenta; FabricaClaimsEyesofter la lee en cada petición
    /// y, si es un alumno, la sesión pasa a tener SOLO el rol Alumno. Para volver al perfil de
    /// tutor hay que cerrar sesión y escribir de nuevo la contraseña.
    /// </summary>
    public class PerfilActivo
    {
        public const string Cookie = "eyesofter.perfil";
        /// <summary>Claim con el Id del alumno cuando se entró con la cuenta del tutor.</summary>
        public const string ClaimAlumno = "eyesofter:perfil_alumno";

        private readonly IDataProtector _protector;
        private readonly IHttpContextAccessor _http;

        public PerfilActivo(IDataProtectionProvider proveedor, IHttpContextAccessor http)
        {
            _protector = proveedor.CreateProtector("EyesofterWeb.PerfilActivo");
            _http = http;
        }

        /// <summary>Perfil guardado para esa cuenta: 0 = tutor, &gt;0 = Id del alumno, null = aún no elige.</summary>
        public int? Leer(string usuarioId)
        {
            var valor = _http.HttpContext?.Request.Cookies[Cookie];
            if (string.IsNullOrEmpty(valor)) return null;
            try
            {
                var partes = _protector.Unprotect(valor).Split('|');
                if (partes.Length == 2 && partes[0] == usuarioId && int.TryParse(partes[1], out var alumno)) return alumno;
            }
            catch (System.Security.Cryptography.CryptographicException) { }
            return null;
        }

        public void Guardar(string usuarioId, int alumnoId)
        {
            var ctx = _http.HttpContext;
            if (ctx is null) return;
            ctx.Response.Cookies.Append(Cookie, _protector.Protect($"{usuarioId}|{alumnoId}"), new CookieOptions
            {
                HttpOnly = true, Secure = ctx.Request.IsHttps, SameSite = SameSiteMode.Lax, IsEssential = true
                // Sin Expires: se borra al cerrar el navegador, igual que la sesión.
            });
        }

        public void Borrar() => _http.HttpContext?.Response.Cookies.Delete(Cookie);
    }
}
