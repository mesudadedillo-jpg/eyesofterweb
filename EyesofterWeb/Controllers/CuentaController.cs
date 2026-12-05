using EyesofterWeb.Data;
using EyesofterWeb.Models;
using EyesofterWeb.Models.ViewModels;
using EyesofterWeb.Seguridad;
using EyesofterWeb.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EyesofterWeb.Controllers
{
    /// <summary>
    /// Inicio y cierre de sesión, recuperación y cambio de contraseña.
    /// No hay registro público: las cuentas las crea Dirección (datos de menores, C-RC-06).
    /// </summary>
    public class CuentaController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly Auditoria _auditoria;
        private readonly ILogger<CuentaController> _logger;
        private readonly Documentos _documentos;
        private readonly RecuperacionPassword _recuperacion;
        private readonly AccesoGoogle _google;
        private readonly IConfiguration _config;
        private readonly PerfilActivo _perfil;
        private readonly ApplicationDbContext _db;

        public CuentaController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
                                Auditoria auditoria, ILogger<CuentaController> logger, Documentos documentos,
                                RecuperacionPassword recuperacion, AccesoGoogle google, IConfiguration config,
                                PerfilActivo perfil, ApplicationDbContext db)
        {
            _perfil = perfil;
            _db = db;
            _google = google;
            _config = config;
            _documentos = documentos;
            _recuperacion = recuperacion;
            _userManager = userManager;
            _signInManager = signInManager;
            _auditoria = auditoria;
            _logger = logger;
        }

        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null, bool expirada = false, string? google = null)
        {
            if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
            if (expirada) ViewBag.Aviso = "Tu sesión se cerró por inactividad. Vuelve a entrar.";
            if (google == "cancelado") ViewBag.Aviso = "No se completó el inicio de sesión con Google. Puedes intentarlo de nuevo o entrar con tu correo y contraseña.";
            return View(ConGoogle(new LoginViewModel { ReturnUrl = returnUrl }));
        }

        /// <summary>El botón "Iniciar sesión con Google" solo aparece si el portal tiene las credenciales.</summary>
        private LoginViewModel ConGoogle(LoginViewModel m)
        {
            m.GoogleDisponible = AccesoGoogle.Configurado(_config);
            return m;
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> Login(LoginViewModel modelo)
        {
            ConGoogle(modelo);
            if (!ModelState.IsValid) return View(modelo);

            // Se entra con el correo o, si es la cuenta propia de un alumno (sin correo), con su usuario.
            modelo.Correo = modelo.Correo.Trim();
            var usuario = await _userManager.FindByEmailAsync(modelo.Correo) ?? await _userManager.FindByNameAsync(modelo.Correo);
            if (usuario is not null && !usuario.Activo)
            {
                // Solo se dice "desactivada" a quien sabe la contraseña: si no, cualquiera podría
                // averiguar qué correos tienen cuenta en la escuela.
                var correcta = await _signInManager.CheckPasswordSignInAsync(usuario, modelo.Password, lockoutOnFailure: true);
                _auditoria.Registrar("LOGIN_CUENTA_DESACTIVADA", "Usuario", usuario.Id, modelo.Correo, exito: false, usuario: usuario.Email);
                await GuardarAuditoriaAsync();
                ModelState.AddModelError(string.Empty, correcta.Succeeded
                    ? "Tu cuenta está desactivada. Comunícate con la Dirección de la escuela."
                    : "Correo (o usuario) o contraseña incorrectos.");
                return View(modelo);
            }

            // Tutor que se registró en la app y todavía no confirma su correo: no entra hasta
            // escribir el código. Igual que con "desactivada", solo se le dice a quien sabe la
            // contraseña; los intentos equivocados cuentan para el bloqueo de 15 minutos.
            if (usuario is not null && usuario.CorreoPorVerificar)
            {
                if (await _userManager.IsLockedOutAsync(usuario))
                {
                    ModelState.AddModelError(string.Empty, "Tu cuenta quedó bloqueada 15 minutos por 3 intentos fallidos. Puedes esperar o recuperar tu contraseña.");
                    return View(modelo);
                }
                if (!await _userManager.CheckPasswordAsync(usuario, modelo.Password))
                {
                    await _userManager.AccessFailedAsync(usuario);
                    _auditoria.Registrar("LOGIN_FALLIDO", "Usuario", usuario.Id, modelo.Correo, exito: false, usuario: usuario.Email);
                    await GuardarAuditoriaAsync();
                    ModelState.AddModelError(string.Empty, "Correo (o usuario) o contraseña incorrectos.");
                    return View(modelo);
                }
                await _userManager.ResetAccessFailedCountAsync(usuario);
                // Se manda un código nuevo de una vez (si el límite lo permite): lo más probable es
                // que el de la app ya haya vencido.
                await Verificacion.EnviarAsync(usuario, HttpContext.Connection.RemoteIpAddress?.ToString());
                TempData[ClaveCorreoVerificacion] = usuario.Email;
                TempData["Aviso"] = "Antes de entrar confirma tu correo con el código que te enviamos.";
                return RedirectToAction(nameof(VerificarCorreo));
            }

            // No hay "recordarme": la sesión expira a los 15 minutos de inactividad (W-RFNN-01).
            _perfil.Borrar(); // perfil de una sesión anterior en este navegador
            var resultado = usuario is null
                ? await _signInManager.PasswordSignInAsync(modelo.Correo, modelo.Password, isPersistent: false, lockoutOnFailure: true)
                : await _signInManager.PasswordSignInAsync(usuario, modelo.Password, isPersistent: false, lockoutOnFailure: true);

            if (resultado.Succeeded)
            {
                // Con 2 pasos activos, llegar aquí significa que el dispositivo es de confianza
                // (SignInManagerEyesofter lo reconoció y no pidió el código). Se deja constancia.
                _auditoria.Registrar(usuario?.TwoFactorEnabled == true ? "LOGIN_DISPOSITIVO_CONFIANZA" : "LOGIN", "Usuario", usuario?.Id, modelo.Correo, usuario: usuario?.Email);
                await GuardarAuditoriaAsync();
                if (!string.IsNullOrEmpty(modelo.ReturnUrl) && Url.IsLocalUrl(modelo.ReturnUrl)) return LocalRedirect(modelo.ReturnUrl);
                return RedirectToAction("Index", "Home");
            }
            // Contraseña correcta, falta el código de la app autenticadora (paso 2).
            if (resultado.RequiresTwoFactor)
                return RedirectToAction(nameof(LoginDosPasos), new { returnUrl = modelo.ReturnUrl });

            _auditoria.Registrar(resultado.IsLockedOut ? "LOGIN_BLOQUEADO" : "LOGIN_FALLIDO", "Usuario", usuario?.Id, modelo.Correo, exito: false, usuario: usuario?.Email);
            await GuardarAuditoriaAsync();
            ModelState.AddModelError(string.Empty, resultado.IsLockedOut
                ? "Tu cuenta quedó bloqueada 15 minutos por 3 intentos fallidos. Puedes esperar o recuperar tu contraseña."
                : "Correo (o usuario) o contraseña incorrectos.");
            return View(modelo);
        }

        // ---------- Cuenta compartida con los hijos: elegir perfil al entrar ----------

        /// <summary>Hijos del tutor que entran con su cuenta (vacío si no hay ninguno).</summary>
        private async Task<List<Alumno>> HijosQueCompartenAsync(ApplicationUser u) => u.TutorId is null ? new List<Alumno>()
            : await _db.Alumnos.IgnoreQueryFilters().AsNoTracking()
                .Where(a => a.TutorId == u.TutorId && a.AccesoConCuentaTutor && !a.Egresado)
                .OrderBy(a => a.Nombre).ToListAsync();

        /// <summary>"¿Quién va a usar EYESOFTER?": el tutor o uno de los hijos que comparten su cuenta.</summary>
        [Authorize(Roles = Roles.Tutor)]
        public async Task<IActionResult> ElegirPerfil()
        {
            var u = await _userManager.GetUserAsync(User);
            if (u is null) return RedirectToAction(nameof(Login));
            var hijos = await HijosQueCompartenAsync(u);
            if (hijos.Count == 0) { _perfil.Guardar(u.Id, 0); return RedirectToAction("Index", "Home"); }
            ViewBag.Tutor = u.NombreCompleto;
            return View(hijos);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Tutor)]
        public async Task<IActionResult> ElegirPerfil(int alumnoId)
        {
            var u = await _userManager.GetUserAsync(User);
            if (u is null) return RedirectToAction(nameof(Login));
            if (alumnoId > 0)
            {
                var hijo = (await HijosQueCompartenAsync(u)).FirstOrDefault(a => a.Id == alumnoId);
                if (hijo is null) return NotFound();
                _perfil.Guardar(u.Id, hijo.Id);
                _auditoria.Registrar("ENTRAR_COMO_ALUMNO", "Alumno", hijo.Id, hijo.NombreCompleto, plantelId: hijo.PlantelId);
                await GuardarAuditoriaAsync();
            }
            else _perfil.Guardar(u.Id, 0);
            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            _auditoria.Registrar("LOGOUT", "Usuario", _userManager.GetUserId(User));
            await GuardarAuditoriaAsync();
            await _signInManager.SignOutAsync();
            _perfil.Borrar();
            TempData["Exito"] = "Cerraste sesión correctamente.";
            return RedirectToAction("Index", "Home");
        }

        // ---------- Iniciar sesión con Google (OAuth 2.0) ----------
        // Las reglas (vincular por correo verificado, una cuenta de Google por cuenta, avisos por correo)
        // viven en Servicios/AccesoGoogle.cs. La verificación en dos pasos del personal se sigue pidiendo.

        /// <summary>Paso 1: manda a la persona a Google (formulario con antifalsificación, no un enlace).</summary>
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("acceso")]
        public IActionResult LoginGoogle(string? returnUrl = null)
        {
            if (!AccesoGoogle.Configurado(_config)) return RedirectToAction(nameof(Login));
            var regreso = Url.Action(nameof(RetornoGoogle), new { returnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });
            var propiedades = _signInManager.ConfigureExternalAuthenticationProperties(AccesoGoogle.Proveedor, regreso);
            return Challenge(propiedades, AccesoGoogle.Proveedor);
        }

        /// <summary>Paso 2: Google regresó (pasando por /signin-google). Se busca la cuenta y se inicia sesión.</summary>
        [AllowAnonymous]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> RetornoGoogle(string? returnUrl = null)
        {
            if (!AccesoGoogle.Configurado(_config)) return RedirectToAction(nameof(Login));
            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info is null)
            {
                TempData["Error"] = "No se pudo leer la respuesta de Google. Vuelve a intentarlo.";
                return RedirectToAction(nameof(Login));
            }

            var cuenta = await _google.ResolverAsync(info);
            if (!cuenta.Exito)
            {
                await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                TempData["Error"] = AccesoGoogle.Mensaje(cuenta.Rechazo!.Value);
                return RedirectToAction(nameof(Login));
            }

            // Mismo camino que una cuenta con contraseña: bloqueo por intentos y código de dos pasos.
            var resultado = await _signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: false);
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            var usuario = cuenta.Usuario!;
            if (cuenta.RecienVinculada)
                TempData["Exito"] = "Listo: tu cuenta de Google quedó vinculada. Te enviamos un aviso a tu correo.";

            if (resultado.Succeeded)
            {
                _auditoria.Registrar("LOGIN", "Usuario", usuario.Id, "Con Google", usuario: usuario.Email);
                await GuardarAuditoriaAsync();
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
                return RedirectToAction("Index", "Home");
            }
            if (resultado.RequiresTwoFactor)
                return RedirectToAction(nameof(LoginDosPasos), new { returnUrl });

            _auditoria.Registrar(resultado.IsLockedOut ? "LOGIN_BLOQUEADO" : "LOGIN_FALLIDO", "Usuario", usuario.Id, "Con Google", exito: false, usuario: usuario.Email);
            await GuardarAuditoriaAsync();
            TempData.Remove("Exito");
            TempData["Error"] = resultado.IsLockedOut
                ? "Tu cuenta está bloqueada 15 minutos por intentos fallidos. Puedes esperar o recuperar tu contraseña."
                : "No se pudo iniciar sesión con Google.";
            return RedirectToAction(nameof(Login));
        }

        /// <summary>Mi cuenta → Google: ver si está vinculada, vincular o quitarla.</summary>
        [Authorize]
        public async Task<IActionResult> Google()
        {
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario is null) return Challenge();
            return View(new CuentaGoogleViewModel
            {
                Disponible = AccesoGoogle.Configurado(_config),
                Vinculada = await _google.VinculadaAsync(usuario),
                Correo = usuario.Email ?? string.Empty
            });
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public IActionResult VincularGoogle()
        {
            if (!AccesoGoogle.Configurado(_config)) return RedirectToAction(nameof(Google));
            var propiedades = _signInManager.ConfigureExternalAuthenticationProperties(AccesoGoogle.Proveedor,
                Url.Action(nameof(RetornoVincularGoogle)), _userManager.GetUserId(User));
            return Challenge(propiedades, AccesoGoogle.Proveedor);
        }

        [Authorize]
        public async Task<IActionResult> RetornoVincularGoogle()
        {
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario is null) return Challenge();
            // Con el id de la cuenta: la respuesta de Google debe ser de esta misma sesión.
            var info = await _signInManager.GetExternalLoginInfoAsync(usuario.Id);
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            if (info is null)
            {
                TempData["Error"] = "No se pudo leer la respuesta de Google. Vuelve a intentarlo.";
                return RedirectToAction(nameof(Google));
            }
            var r = await _google.VincularAsync(usuario, info);
            if (r.Exito) TempData["Exito"] = "Listo: ya puedes entrar con Google. Te enviamos un aviso a tu correo.";
            else TempData["Error"] = AccesoGoogle.Mensaje(r.Rechazo!.Value);
            return RedirectToAction(nameof(Google));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DesvincularGoogle()
        {
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario is null) return Challenge();
            if (await _google.DesvincularAsync(usuario))
            {
                // Quitar un login cambia el sello de seguridad: se renueva esta sesión.
                await _signInManager.RefreshSignInAsync(usuario);
                TempData["Exito"] = "Quitaste el inicio de sesión con Google. Entra con tu correo y contraseña.";
            }
            return RedirectToAction(nameof(Google));
        }

        // ---------- "¿Olvidaste tu contraseña?" con código al correo o al celular (C-RFNN-02, C-RI-02) ----------
        // Las reglas viven en Servicios/RecuperacionPassword.cs (las mismas que la app).

        [AllowAnonymous]
        public IActionResult Olvide() => View(new OlvideViewModel());

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> Olvide(OlvideViewModel modelo)
        {
            if (!ModelState.IsValid) return View(modelo);
            var cuenta = modelo.Cuenta.Trim();
            if (!cuenta.Contains('@') && !RecuperacionPassword.EsTelefono(cuenta))
            {
                ModelState.AddModelError(nameof(modelo.Cuenta), "Escribe tu correo o tu celular de 10 dígitos.");
                return View(modelo);
            }
            await _recuperacion.SolicitarAsync(cuenta, HttpContext.Connection.RemoteIpAddress?.ToString());
            // Mismo resultado exista o no la cuenta: así no se puede averiguar quién está registrado.
            TempData[ClaveCuentaRecuperacion] = cuenta;
            return RedirectToAction(nameof(IngresarCodigo));
        }

        /// <summary>Paso 2: escribir el código y la contraseña nueva. También sirve con un código pedido en la app.</summary>
        [AllowAnonymous]
        public IActionResult IngresarCodigo()
        {
            var cuenta = TempData.Peek(ClaveCuentaRecuperacion) as string ?? "";
            return View(ModeloCodigo(new IngresarCodigoViewModel { Cuenta = cuenta }));
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> IngresarCodigo(IngresarCodigoViewModel modelo)
        {
            if (!ModelState.IsValid) return View(ModeloCodigo(modelo));
            var r = await _recuperacion.RestablecerAsync(modelo.Cuenta, modelo.Codigo, modelo.Password);
            if (!r.Exito)
            {
                if (r.Clave == RecuperacionPassword.ClavePasswordInvalida)
                    foreach (var e in r.Errores ?? new[] { r.Mensaje! }) ModelState.AddModelError(nameof(modelo.Password), e);
                else ModelState.AddModelError(string.Empty, r.Mensaje!);
                return View(ModeloCodigo(modelo));
            }
            TempData.Remove(ClaveCuentaRecuperacion);
            TempData["Exito"] = "Listo. Ya puedes entrar con tu nueva contraseña (también en la app).";
            return RedirectToAction(nameof(Login));
        }

        private const string ClaveCuentaRecuperacion = "RecuperarCuenta";

        private IngresarCodigoViewModel ModeloCodigo(IngresarCodigoViewModel m)
        {
            m.PorCelular = RecuperacionPassword.EsTelefono(m.Cuenta ?? "");
            m.SmsDisponible = _recuperacion.SmsDisponible;
            return m;
        }

        // ---------- Confirmar el correo de un tutor que se registró en la app ----------
        // El registro solo existe en la app. Si ese tutor entra por la web sin haber escrito el
        // código, llega aquí: escribe el código o pide otro con "Reenviar código".
        // Las reglas viven en Servicios/VerificacionCorreo.cs (las mismas que el servidor de la app).

        /// <summary>Correo que ya demostró su contraseña en Login (para calcular la cuenta regresiva real).</summary>
        private const string ClaveCorreoVerificacion = "VerificarCorreo";
        /// <summary>Correo escrito al pulsar "Reenviar código" (solo para volver a mostrarlo).</summary>
        private const string ClaveCorreoEscrito = "VerificarCorreoEscrito";

        /// <summary>El servicio se pide aquí (y no en el constructor) para no cambiar cómo las pruebas crean este controlador.</summary>
        private VerificacionCorreo Verificacion => HttpContext.RequestServices.GetRequiredService<VerificacionCorreo>();

        [AllowAnonymous]
        public async Task<IActionResult> VerificarCorreo()
        {
            if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
            // Recién se pidió otro código: el botón espera el minuto completo, exista o no la cuenta.
            if (TempData[ClaveCorreoEscrito] is string escrito)
                return View(new VerificarCorreoViewModel { Correo = escrito, SegundosParaReenviar = VerificacionCorreo.SegundosEntreCodigos });
            var correo = TempData.Peek(ClaveCorreoVerificacion) as string ?? "";
            return View(new VerificarCorreoViewModel { Correo = correo, SegundosParaReenviar = await SegundosAsync(correo) });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> VerificarCorreo(VerificarCorreoViewModel modelo)
        {
            if (!ModelState.IsValid)
            {
                modelo.SegundosParaReenviar = await SegundosAsync(modelo.Correo);
                return View(modelo);
            }
            var r = await Verificacion.VerificarAsync(modelo.Correo, modelo.Codigo);
            if (!r.Exito)
            {
                ModelState.AddModelError(string.Empty, r.Mensaje!);
                modelo.SegundosParaReenviar = await SegundosAsync(modelo.Correo);
                return View(modelo);
            }
            TempData.Remove(ClaveCorreoVerificacion);
            TempData["Exito"] = "¡Listo! Tu correo quedó confirmado. Ya puedes iniciar sesión aquí o en la app.";
            return RedirectToAction(nameof(Login));
        }

        /// <summary>Botón "Reenviar código". La respuesta es la misma exista o no la cuenta.</summary>
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> ReenviarCodigoVerificacion(string? correo)
        {
            correo = (correo ?? "").Trim();
            var usuario = await Verificacion.BuscarPendienteAsync(correo);
            if (usuario is not null) await Verificacion.EnviarAsync(usuario, HttpContext.Connection.RemoteIpAddress?.ToString());
            // Solo para volver a mostrar lo que escribió; NO cuenta como correo comprobado.
            TempData[ClaveCorreoEscrito] = correo;
            TempData["Exito"] = "Si la cuenta necesita confirmar su correo, te enviamos un código nuevo. Revisa también la carpeta de spam.";
            return RedirectToAction(nameof(VerificarCorreo));
        }

        /// <summary>
        /// Cuenta regresiva del botón "Reenviar código". Solo se calcula de verdad para el correo
        /// que ya demostró su contraseña (el que guardó Login); para cualquier otro se responde
        /// el tiempo completo, así la pantalla no revela si un correo tiene cuenta pendiente.
        /// </summary>
        private async Task<int> SegundosAsync(string? correo)
        {
            if (string.IsNullOrWhiteSpace(correo)) return 0;
            var comprobado = TempData.Peek(ClaveCorreoVerificacion) as string;
            var usuario = string.Equals(comprobado, correo.Trim(), StringComparison.OrdinalIgnoreCase)
                ? await Verificacion.BuscarPendienteAsync(correo) : null;
            return usuario is null ? 0 : await Verificacion.SegundosParaReenviarAsync(usuario);
        }

        // ---------- Crear la contraseña con el enlace del correo de bienvenida (alta de cuentas) ----------

        [AllowAnonymous]
        public IActionResult Restablecer(string? correo, string? token)
        {
            if (string.IsNullOrEmpty(correo) || string.IsNullOrEmpty(token)) return RedirectToAction(nameof(Olvide));
            return View(new RestablecerViewModel { Correo = correo, Token = token });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> Restablecer(RestablecerViewModel modelo)
        {
            if (!ModelState.IsValid) return View(modelo);
            var usuario = await _userManager.FindByEmailAsync(modelo.Correo);
            if (usuario is null)
            {
                TempData["Error"] = "El enlace no es válido o ya venció. Pide uno nuevo.";
                return RedirectToAction(nameof(Olvide));
            }
            var r = await _userManager.ResetPasswordAsync(usuario, modelo.Token, modelo.Password);
            if (!r.Succeeded)
            {
                foreach (var e in r.Errors) ModelState.AddModelError(string.Empty, e.Code == "InvalidToken" ? "El enlace no es válido o ya venció. Pide uno nuevo." : e.Description);
                return View(modelo);
            }
            await _userManager.SetLockoutEndDateAsync(usuario, null);
            await _userManager.ResetAccessFailedCountAsync(usuario);
            _auditoria.Registrar("PASSWORD_RESTABLECIDA", "Usuario", usuario.Id, usuario: usuario.Email);
            await GuardarAuditoriaAsync();
            TempData["Exito"] = "Listo. Ya puedes entrar con tu nueva contraseña (también en la app).";
            return RedirectToAction(nameof(Login));
        }

        [Authorize]
        public IActionResult CambiarPassword() => View(new CambiarPasswordViewModel());

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarPassword(CambiarPasswordViewModel modelo)
        {
            if (!ModelState.IsValid) return View(modelo);
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario is null) return Challenge();
            var r = await _userManager.ChangePasswordAsync(usuario, modelo.Actual, modelo.Nueva);
            if (!r.Succeeded)
            {
                foreach (var e in r.Errors) ModelState.AddModelError(string.Empty, e.Code == "PasswordMismatch" ? "La contraseña actual no es correcta." : e.Description);
                return View(modelo);
            }
            await _signInManager.RefreshSignInAsync(usuario);
            _auditoria.Registrar("PASSWORD_CAMBIADA", "Usuario", usuario.Id);
            await GuardarAuditoriaAsync();
            TempData["Exito"] = "Tu contraseña se cambió.";
            return RedirectToAction("Index", "Home");
        }

        // ---------- Verificación en dos pasos (TOTP) ----------
        // Obligatoria para Dirección (administra cuentas y ve todo el plantel); opcional para los demás: una
        // contraseña robada ya no basta. Funciona con Google Authenticator, Microsoft Authenticator,
        // Authy o cualquier app TOTP. El servidor de la app móvil pide el mismo código.

        [AllowAnonymous]
        public async Task<IActionResult> LoginDosPasos(string? returnUrl = null)
        {
            if (await _signInManager.GetTwoFactorAuthenticationUserAsync() is null) return RedirectToAction(nameof(Login));
            return View(new LoginDosPasosViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> LoginDosPasos(LoginDosPasosViewModel modelo)
        {
            var usuario = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (usuario is null) return RedirectToAction(nameof(Login));
            // La cuenta pudo desactivarse entre el paso 1 y el 2.
            if (!usuario.Activo)
            {
                await HttpContext.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
                _auditoria.Registrar("LOGIN_CUENTA_DESACTIVADA", "Usuario", usuario.Id, usuario.Email, exito: false, usuario: usuario.Email);
                await GuardarAuditoriaAsync();
                TempData["Error"] = "Tu cuenta está desactivada. Comunícate con la Dirección de la escuela.";
                return RedirectToAction(nameof(Login));
            }
            if (!ModelState.IsValid) return View(modelo);

            // El código de la app son 6 dígitos; los de respaldo llevan guion (XXXXX-XXXXX) y se conservan.
            var codigo = modelo.EsCodigoDeRespaldo
                ? new string(modelo.Codigo.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray()).ToUpperInvariant()
                : new string(modelo.Codigo.Where(char.IsDigit).ToArray());
            var resultado = modelo.EsCodigoDeRespaldo
                ? await _signInManager.TwoFactorRecoveryCodeSignInAsync(codigo)
                // rememberClient: si marcó "Confiar en este dispositivo", Identity llama a
                // SignInManagerEyesofter.RememberTwoFactorClientAsync (registro + cookie de 30 días).
                : await _signInManager.TwoFactorAuthenticatorSignInAsync(codigo, isPersistent: false, rememberClient: modelo.RecordarDispositivo);
            if (resultado.Succeeded)
            {
                // El inicio con código de respaldo no tiene "rememberClient": se registra aparte.
                if (modelo.EsCodigoDeRespaldo && modelo.RecordarDispositivo) await _signInManager.RememberTwoFactorClientAsync(usuario);
                if (modelo.RecordarDispositivo)
                    _auditoria.Registrar("CONFIAR_DISPOSITIVO", "Usuario", usuario.Id, SignInManagerEyesofter.NombreDispositivo(Request.Headers.UserAgent.ToString()), usuario: usuario.Email);
                _auditoria.Registrar(modelo.EsCodigoDeRespaldo ? "LOGIN_CODIGO_RESPALDO" : "LOGIN", "Usuario", usuario.Id, usuario.Email, usuario: usuario.Email);
                await GuardarAuditoriaAsync();
                if (modelo.EsCodigoDeRespaldo)
                    TempData["Error"] = "Usaste un código de respaldo (ya no sirve de nuevo). Si perdiste tu teléfono, vuelve a configurar la verificación en dos pasos.";
                if (!string.IsNullOrEmpty(modelo.ReturnUrl) && Url.IsLocalUrl(modelo.ReturnUrl)) return LocalRedirect(modelo.ReturnUrl);
                return RedirectToAction("Index", "Home");
            }
            _auditoria.Registrar(resultado.IsLockedOut ? "LOGIN_BLOQUEADO" : "LOGIN_2FA_FALLIDO", "Usuario", usuario.Id, usuario.Email, exito: false, usuario: usuario.Email);
            await GuardarAuditoriaAsync();
            ModelState.AddModelError(string.Empty, resultado.IsLockedOut
                ? "Tu cuenta quedó bloqueada 15 minutos por intentos fallidos."
                : "El código no es correcto o ya venció. Escribe el que aparece ahora en tu app.");
            return View(modelo);
        }

        /// <summary>Activar (o ver el estado de) la verificación en dos pasos.</summary>
        [Authorize]
        public async Task<IActionResult> DosPasos()
        {
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario is null) return Challenge();
            if (await _userManager.GetTwoFactorEnabledAsync(usuario))
            {
                // Dispositivos de confianza vigentes, para verlos y quitarlos. El contexto se pide
                // aquí (y no en el constructor) para no cambiar cómo las pruebas crean este controlador.
                var db = HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                var ahora = DateTime.UtcNow;
                var dispositivos = await db.DispositivosConfianza.AsNoTracking()
                    .Where(d => d.UsuarioId == usuario.Id && d.ExpiraEn > ahora)
                    .OrderByDescending(d => d.UltimoUsoEn).ToListAsync();
                ViewBag.Dispositivos = dispositivos;
                ViewBag.EsteDispositivoId = _signInManager is SignInManagerEyesofter sm
                    ? dispositivos.FirstOrDefault(sm.EsEsteDispositivo)?.Id : null;
                return View("DosPasosActiva", await _userManager.CountRecoveryCodesAsync(usuario));
            }
            return View(await ModeloDosPasosAsync(usuario));
        }

        /// <summary>Deja de confiar en un dispositivo: la próxima vez ahí se pedirá el código.</summary>
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QuitarDispositivo(int id)
        {
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario is null) return Challenge();
            var db = HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
            // Solo uno de SUS dispositivos (no se puede quitar el de otra cuenta adivinando el id).
            var d = await db.DispositivosConfianza.FirstOrDefaultAsync(x => x.Id == id && x.UsuarioId == usuario.Id);
            if (d is not null)
            {
                db.DispositivosConfianza.Remove(d);
                _auditoria.Registrar("QUITAR_DISPOSITIVO", "Usuario", usuario.Id, d.Nombre, usuario: usuario.Email);
                await db.SaveChangesAsync();
                TempData["Exito"] = $"Ya no se confía en «{d.Nombre}». Ahí se pedirá el código la próxima vez.";
            }
            return RedirectToAction(nameof(DosPasos));
        }

        /// <summary>Deja de confiar en TODOS los dispositivos (por ejemplo, si perdiste un teléfono).</summary>
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QuitarDispositivos()
        {
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario is null) return Challenge();
            var db = HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
            var todos = await db.DispositivosConfianza.Where(x => x.UsuarioId == usuario.Id).ToListAsync();
            db.DispositivosConfianza.RemoveRange(todos);
            _auditoria.Registrar("QUITAR_DISPOSITIVOS", "Usuario", usuario.Id, $"{todos.Count} dispositivo(s)", usuario: usuario.Email);
            await db.SaveChangesAsync();
            Response.Cookies.Delete(SignInManagerEyesofter.Cookie);
            TempData["Exito"] = "Listo: en todos tus dispositivos se volverá a pedir el código.";
            return RedirectToAction(nameof(DosPasos));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> DosPasos(DosPasosViewModel modelo)
        {
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario is null) return Challenge();
            var codigo = new string((modelo.Codigo ?? "").Where(char.IsDigit).ToArray());
            var valido = codigo.Length == 6 && await _userManager.VerifyTwoFactorTokenAsync(usuario, _userManager.Options.Tokens.AuthenticatorTokenProvider, codigo);
            if (!valido)
            {
                ModelState.AddModelError(nameof(modelo.Codigo), "El código no coincide. Revisa que la hora de tu teléfono sea automática y escribe el código que aparece ahora.");
                return View(await ModeloDosPasosAsync(usuario));
            }
            await _userManager.SetTwoFactorEnabledAsync(usuario, true);
            var codigos = (await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(usuario, 10) ?? Enumerable.Empty<string>()).ToList();
            _auditoria.Registrar("ACTIVAR_2FA", "Usuario", usuario.Id, usuario.Email);
            await GuardarAuditoriaAsync();
            await _signInManager.RefreshSignInAsync(usuario);
            return View("CodigosRespaldo", codigos);
        }

        /// <summary>Nuevos códigos de respaldo (los anteriores dejan de servir).</summary>
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> NuevosCodigos()
        {
            var usuario = await _userManager.GetUserAsync(User);
            if (usuario is null || !await _userManager.GetTwoFactorEnabledAsync(usuario)) return RedirectToAction(nameof(DosPasos));
            var codigos = (await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(usuario, 10) ?? Enumerable.Empty<string>()).ToList();
            _auditoria.Registrar("NUEVOS_CODIGOS_2FA", "Usuario", usuario.Id, usuario.Email);
            await GuardarAuditoriaAsync();
            return View("CodigosRespaldo", codigos);
        }

        private async Task<DosPasosViewModel> ModeloDosPasosAsync(ApplicationUser usuario)
        {
            var clave = await _userManager.GetAuthenticatorKeyAsync(usuario);
            if (string.IsNullOrEmpty(clave))
            {
                await _userManager.ResetAuthenticatorKeyAsync(usuario);
                clave = await _userManager.GetAuthenticatorKeyAsync(usuario);
                // Generar la clave cambia el sello de seguridad: sin esto la sesión actual se cerraría.
                await _signInManager.RefreshSignInAsync(usuario);
            }
            var uri = $"otpauth://totp/{Uri.EscapeDataString("EYESOFTER:" + usuario.Email)}?secret={clave}&issuer=EYESOFTER&digits=6";
            return new DosPasosViewModel
            {
                ClaveLegible = string.Join(" ", Enumerable.Range(0, (clave!.Length + 3) / 4).Select(i => clave.Substring(i * 4, Math.Min(4, clave.Length - i * 4)))).ToLowerInvariant(),
                QrDataUri = "data:image/png;base64," + Convert.ToBase64String(_documentos.QrPng(uri, 6)),
                Obligatoria = User.IsInRole(Roles.Administrador)
            };
        }

        [AllowAnonymous]
        public IActionResult AccesoDenegado(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View();
        }

        private async Task GuardarAuditoriaAsync()
        {
            try { await HttpContext.RequestServices.GetRequiredService<EyesofterWeb.Data.ApplicationDbContext>().SaveChangesAsync(); }
            catch (Exception e) { _logger.LogError(e, "No se pudo guardar la bitácora"); }
        }
    }
}
