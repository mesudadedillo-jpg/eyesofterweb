using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using EyesofterWeb.Data;
using EyesofterWeb.Models;
using EyesofterWeb.Seguridad;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EyesofterWeb.Servicios
{
    /// <summary>Resultado de verificar el correo. <see cref="Clave"/> es la misma que devuelve la API de la app.</summary>
    public record ResultadoVerificacion(bool Exito, string? Clave = null, string? Mensaje = null)
    {
        public static readonly ResultadoVerificacion Correcto = new(true);
    }

    /// <summary>
    /// Verificación del correo de un tutor que creó su cuenta en la app.
    ///
    /// Cuando el tutor se registra, el servidor de la app (Ktor) crea la cuenta con
    /// CorreoPorVerificar = true y le manda un código de 6 dígitos. Este servicio hace lo mismo
    /// del lado del portal, por si ese tutor intenta entrar por la web antes de verificar:
    /// le pide el código y le deja pedir otro ("Reenviar código").
    ///
    /// Las reglas son las MISMAS en Ktor (ver docs/REGISTRO_TUTORES.md) y la tabla
    /// codigos_verificacion es compartida: un código pedido en la app sirve en el portal y al revés.
    ///  - El código vence en 15 minutos y se aceptan 5 intentos; pedir otro anula el anterior.
    ///  - Máximo un código por minuto y 5 por hora por cuenta (no se puede llenar de correos a nadie).
    ///  - Se guarda solo la huella HMAC con la llave de datos y el propósito "verificacion",
    ///    distinto de "recuperacion": un código no sirve para lo otro.
    ///  - Hacia fuera nunca se dice si la cuenta existe.
    /// </summary>
    public class VerificacionCorreo
    {
        public const int MinutosVigencia = 15;
        public const int IntentosMax = 5;
        public const int SegundosEntreCodigos = 60;
        public const int CodigosPorHora = 5;
        private const string Proposito = "verificacion";

        public const string ClaveCodigoIncorrecto = "CODIGO_INCORRECTO";
        public const string ClaveCodigoVencido = "CODIGO_VENCIDO";

        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _usuarios;
        private readonly CifradoDatos _cifrado;
        private readonly ICorreo _correo;
        private readonly Auditoria _auditoria;
        private readonly ILogger<VerificacionCorreo> _log;

        public VerificacionCorreo(ApplicationDbContext db, UserManager<ApplicationUser> usuarios, CifradoDatos cifrado,
                                  ICorreo correo, Auditoria auditoria, ILogger<VerificacionCorreo> log)
        {
            _db = db;
            _usuarios = usuarios;
            _cifrado = cifrado;
            _correo = correo;
            _auditoria = auditoria;
            _log = log;
        }

        /// <summary>Cuenta activa que todavía tiene el correo por verificar; null en cualquier otro caso.</summary>
        public async Task<ApplicationUser?> BuscarPendienteAsync(string? correo)
        {
            correo = (correo ?? "").Trim();
            if (correo.Length == 0) return null;
            var u = await _usuarios.FindByEmailAsync(correo);
            return u is { Activo: true, CorreoPorVerificar: true } ? u : null;
        }

        /// <summary>
        /// Segundos que faltan para poder pedir otro código (0 = ya se puede). Sirve para que el
        /// botón "Reenviar código" muestre la cuenta regresiva en lugar de fallar en silencio.
        /// </summary>
        public async Task<int> SegundosParaReenviarAsync(ApplicationUser usuario)
        {
            var ultimo = await _db.CodigosVerificacion.Where(c => c.UsuarioId == usuario.Id)
                .OrderByDescending(c => c.CreadoEn).Select(c => (DateTime?)c.CreadoEn).FirstOrDefaultAsync();
            if (ultimo is null) return 0;
            var faltan = (int)Math.Ceiling((ultimo.Value.AddSeconds(SegundosEntreCodigos) - DateTime.UtcNow).TotalSeconds);
            return Math.Max(0, faltan);
        }

        /// <summary>
        /// Manda un código nuevo si la cuenta lo necesita y no rebasó el límite.
        /// Devuelve true si se generó (aunque el proveedor de correo falle; eso queda en el log).
        /// </summary>
        public async Task<bool> EnviarAsync(ApplicationUser usuario, string? ip)
        {
            if (!usuario.Activo || !usuario.CorreoPorVerificar || string.IsNullOrWhiteSpace(usuario.Email)) return false;

            var ahora = DateTime.UtcNow;
            var recientes = await _db.CodigosVerificacion
                .Where(c => c.UsuarioId == usuario.Id && c.CreadoEn > ahora.AddHours(-1))
                .Select(c => c.CreadoEn).ToListAsync();
            if (recientes.Count >= CodigosPorHora || recientes.Any(f => f > ahora.AddSeconds(-SegundosEntreCodigos)))
            {
                _log.LogInformation("Verificación de correo: límite de códigos para la cuenta {Id}", usuario.Id);
                return false;
            }

            // Pedir otro código anula el anterior (si hay alguno vigente; en el primer envío no hay nada que anular).
            if (await _db.CodigosVerificacion.AnyAsync(c => c.UsuarioId == usuario.Id && c.UsadoEn == null))
                await _db.CodigosVerificacion.Where(c => c.UsuarioId == usuario.Id && c.UsadoEn == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsadoEn, ahora));

            var codigo = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            _db.CodigosVerificacion.Add(new CodigoVerificacion
            {
                UsuarioId = usuario.Id,
                CodigoHash = Huella(usuario.Id, codigo),
                CreadoEn = ahora,
                VenceEn = ahora.AddMinutes(MinutosVigencia),
                Ip = ip?[..Math.Min(ip.Length, 45)]
            });
            _auditoria.Registrar("VERIFICAR_CORREO_CODIGO", "Usuario", usuario.Id, "Código por correo (portal)", usuario: usuario.Email);
            await _db.SaveChangesAsync();

            var enviado = await _correo.EnviarAsync(usuario.Email!, "EYESOFTER: confirma tu correo", HtmlCorreo(usuario.NombreCompleto, codigo));
            if (!enviado) _log.LogWarning("No se pudo enviar el código de verificación a la cuenta {Id}", usuario.Id);
            return true;
        }

        /// <summary>Si el código es el vigente, la cuenta queda verificada y ya puede entrar.</summary>
        public async Task<ResultadoVerificacion> VerificarAsync(string? correo, string? codigo)
        {
            var usuario = await BuscarPendienteAsync(correo);
            if (usuario is null) return Vencido();

            var ahora = DateTime.UtcNow;
            var vigente = await _db.CodigosVerificacion.AsNoTracking()
                .Where(c => c.UsuarioId == usuario.Id && c.UsadoEn == null && c.VenceEn > ahora)
                .OrderByDescending(c => c.CreadoEn).FirstOrDefaultAsync();
            if (vigente is null) return Vencido();

            // El intento se cuenta ANTES de comparar y solo si quedan: dos peticiones a la vez no dan intentos de más.
            var contado = await _db.CodigosVerificacion.Where(c => c.Id == vigente.Id && c.Intentos < IntentosMax)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Intentos, c => c.Intentos + 1));
            if (contado == 0) return new(false, ClaveCodigoVencido, "Ese código ya no sirve por demasiados intentos. Pide uno nuevo.");

            var limpio = new string((codigo ?? "").Where(char.IsDigit).ToArray());
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Huella(usuario.Id, limpio)), Encoding.ASCII.GetBytes(vigente.CodigoHash)))
            {
                var quedan = IntentosMax - (vigente.Intentos + 1);
                _auditoria.Registrar("VERIFICAR_CORREO_FALLIDO", "Usuario", usuario.Id, exito: false, usuario: usuario.Email);
                await _db.SaveChangesAsync();
                return new(false, ClaveCodigoIncorrecto, quedan > 0
                    ? $"El código no es correcto. Te {(quedan == 1 ? "queda 1 intento" : $"quedan {quedan} intentos")}."
                    : "El código no es correcto y ya no sirve. Pide uno nuevo.");
            }

            // Se marca como usado en una sola operación: el mismo código no se usa dos veces.
            var reclamado = await _db.CodigosVerificacion.Where(c => c.Id == vigente.Id && c.UsadoEn == null)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsadoEn, ahora));
            if (reclamado == 0) return Vencido();

            usuario.CorreoPorVerificar = false;
            usuario.EmailConfirmed = true;
            var r = await _usuarios.UpdateAsync(usuario);
            if (!r.Succeeded)
            {
                _log.LogError("No se pudo marcar como verificada la cuenta {Id}: {Errores}", usuario.Id, string.Join("; ", r.Errors.Select(e => e.Description)));
                return new(false, ClaveCodigoVencido, "No se pudo confirmar tu correo. Intenta de nuevo en un momento.");
            }
            _auditoria.Registrar("CORREO_VERIFICADO", "Usuario", usuario.Id, "Desde el portal", usuario: usuario.Email);
            await _db.SaveChangesAsync();
            return ResultadoVerificacion.Correcto;
        }

        private static ResultadoVerificacion Vencido() =>
            new(false, ClaveCodigoVencido, "El código no es válido o ya venció. Pide uno nuevo.");

        /// <summary>Huella que se guarda. Ktor: CifradoDatos.firma("verificacion", "$usuarioId:$codigo").</summary>
        private string Huella(string usuarioId, string codigo) => _cifrado.Firma(Proposito, $"{usuarioId}:{codigo}");

        public static string HtmlCorreo(string nombre, string codigo) =>
            $"<p>Hola, {HtmlEncoder.Default.Encode(nombre)}:</p>" +
            "<p>Gracias por crear tu cuenta de tutor en EYESOFTER. Tu código para confirmar tu correo es:</p>" +
            $"<p style=\"font-size:28px;font-weight:bold;letter-spacing:6px\">{codigo}</p>" +
            $"<p>Escríbelo en la app o en el portal. Vence en {MinutosVigencia} minutos.</p>" +
            "<p>Si tú no creaste esta cuenta, ignora este correo. Nadie de la escuela te pedirá este código.</p>";
    }
}
