using System.Security.Cryptography;
using System.Text;
using EyesofterWeb.Data;
using EyesofterWeb.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EyesofterWeb.Seguridad
{
    /// <summary>
    /// SignInManager de Identity con "dispositivos de confianza" para la verificación en dos pasos.
    ///
    /// Identity ya trae la idea de "recordar este navegador" (rememberClient). Para eso llama a
    /// tres métodos que se pueden sobrescribir (virtual):
    ///   - IsTwoFactorClientRememberedAsync: ¿este navegador ya es de confianza? Lo usan
    ///     PasswordSignInAsync y el inicio con Google: si responde true, NO piden el código.
    ///   - RememberTwoFactorClientAsync: marca este navegador como de confianza.
    ///   - ForgetTwoFactorClientAsync: lo olvida.
    /// La versión original solo guarda una cookie. Esta además lleva un REGISTRO en la tabla
    /// dispositivos_confianza, para que la persona vea en qué dispositivos confía y pueda quitarlos.
    ///
    /// Se registra en Program.cs con .AddSignInManager&lt;SignInManagerEyesofter&gt;(): así, todo el que
    /// pide SignInManager&lt;ApplicationUser&gt; (por ejemplo CuentaController) recibe esta clase.
    /// </summary>
    public class SignInManagerEyesofter : SignInManager<ApplicationUser>
    {
        /// <summary>Nombre de la cookie que guarda el token del dispositivo.</summary>
        public const string Cookie = "Eyesofter.DispositivoConfianza";
        public const int DiasConfianza = 30;

        private readonly ApplicationDbContext _db;

        public SignInManagerEyesofter(
            UserManager<ApplicationUser> userManager,
            IHttpContextAccessor contextAccessor,
            IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
            IOptions<IdentityOptions> optionsAccessor,
            ILogger<SignInManager<ApplicationUser>> logger,
            IAuthenticationSchemeProvider schemes,
            IUserConfirmation<ApplicationUser> confirmation,
            ApplicationDbContext db)
            : base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
        {
            _db = db;
        }

        /// <summary>
        /// Una cuenta con el correo sin confirmar (tutor que se registró en la app y no escribió el
        /// código) no puede iniciar sesión por NINGÚN camino: contraseña, Google o dos pasos.
        /// CuentaController ya la desvía a "Confirma tu correo" antes de llegar aquí; esto es la red
        /// de seguridad por si otra ruta intenta iniciar sesión.
        /// </summary>
        public override async Task<bool> CanSignInAsync(ApplicationUser user)
        {
            if (user.CorreoPorVerificar) return false;
            return await base.CanSignInAsync(user);
        }

        /// <summary>true si la cookie de este navegador corresponde a un dispositivo vigente de esa cuenta.</summary>
        public override async Task<bool> IsTwoFactorClientRememberedAsync(ApplicationUser user)
        {
            var token = Context.Request.Cookies[Cookie];
            if (string.IsNullOrEmpty(token)) return false;

            var hash = Huella(token);
            var ahora = DateTime.UtcNow;
            var dispositivo = await _db.DispositivosConfianza
                .FirstOrDefaultAsync(d => d.UsuarioId == user.Id && d.TokenHash == hash && d.ExpiraEn > ahora);
            if (dispositivo is null) return false;

            // Si cambió el sello de seguridad (contraseña nueva, 2 pasos reiniciado...), ya no vale.
            if (dispositivo.SelloSeguridad != await UserManager.GetSecurityStampAsync(user))
            {
                _db.DispositivosConfianza.Remove(dispositivo);
                await _db.SaveChangesAsync();
                return false;
            }

            dispositivo.UltimoUsoEn = ahora;
            await _db.SaveChangesAsync();
            return true;
        }

        /// <summary>Registra este navegador como de confianza por 30 días y le deja la cookie.</summary>
        public override async Task RememberTwoFactorClientAsync(ApplicationUser user)
        {
            // 32 bytes aleatorios: imposible de adivinar. Solo el navegador lo conoce.
            var token = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            var expira = DateTime.UtcNow.AddDays(DiasConfianza);

            // Limpieza: los vencidos de esta cuenta ya no sirven.
            var vencidos = await _db.DispositivosConfianza.Where(d => d.UsuarioId == user.Id && d.ExpiraEn <= DateTime.UtcNow).ToListAsync();
            _db.DispositivosConfianza.RemoveRange(vencidos);

            _db.DispositivosConfianza.Add(new DispositivoConfianza
            {
                UsuarioId = user.Id,
                TokenHash = Huella(token),
                Nombre = NombreDispositivo(Context.Request.Headers.UserAgent.ToString()),
                SelloSeguridad = await UserManager.GetSecurityStampAsync(user),
                ExpiraEn = expira
            });
            await _db.SaveChangesAsync();

            Context.Response.Cookies.Append(Cookie, token, new CookieOptions
            {
                HttpOnly = true,                       // JavaScript no puede leerla
                Secure = Context.Request.IsHttps,      // en producción solo viaja por HTTPS
                SameSite = SameSiteMode.Lax,
                Expires = expira,
                IsEssential = true,                    // es de seguridad, no de publicidad
                Path = "/"
            });
        }

        /// <summary>Olvida ESTE navegador: borra su registro y su cookie.</summary>
        public override async Task ForgetTwoFactorClientAsync()
        {
            var token = Context.Request.Cookies[Cookie];
            if (!string.IsNullOrEmpty(token))
            {
                var hash = Huella(token);
                var registro = await _db.DispositivosConfianza.Where(d => d.TokenHash == hash).ToListAsync();
                _db.DispositivosConfianza.RemoveRange(registro);
                await _db.SaveChangesAsync();
            }
            Context.Response.Cookies.Delete(Cookie);
        }

        /// <summary>true si el navegador de esta petición es el dispositivo indicado (para marcar "este dispositivo").</summary>
        public bool EsEsteDispositivo(DispositivoConfianza d)
        {
            var token = Context.Request.Cookies[Cookie];
            return !string.IsNullOrEmpty(token) && Huella(token) == d.TokenHash;
        }

        public static string Huella(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

        private static string Base64UrlEncode(byte[] bytes) =>
            Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        /// <summary>
        /// "Chrome en Windows", "Safari en iPhone"... a partir del User-Agent del navegador.
        /// Es solo para que la persona reconozca el dispositivo en la lista; no se usa para seguridad.
        /// </summary>
        public static string NombreDispositivo(string? userAgent)
        {
            var ua = userAgent ?? "";
            string navegador =
                ua.Contains("Edg/") ? "Edge" :
                ua.Contains("OPR/") || ua.Contains("Opera") ? "Opera" :
                ua.Contains("SamsungBrowser") ? "Samsung Internet" :
                ua.Contains("Firefox/") ? "Firefox" :
                ua.Contains("Chrome/") ? "Chrome" :
                ua.Contains("Safari/") ? "Safari" : "Navegador";
            string sistema =
                ua.Contains("Android") ? "Android" :
                ua.Contains("iPhone") ? "iPhone" :
                ua.Contains("iPad") ? "iPad" :
                ua.Contains("Windows") ? "Windows" :
                ua.Contains("Mac OS X") ? "Mac" :
                ua.Contains("Linux") ? "Linux" : "otro sistema";
            return $"{navegador} en {sistema}";
        }
    }
}
