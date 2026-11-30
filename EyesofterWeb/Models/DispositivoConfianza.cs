using System.ComponentModel.DataAnnotations;

namespace EyesofterWeb.Models
{
    /// <summary>
    /// Navegador o dispositivo en el que la persona marcó "Confiar en este dispositivo" al poner
    /// el código de verificación en dos pasos. Mientras siga vigente, en ESE dispositivo ya no se
    /// le vuelve a pedir el código (solo la contraseña).
    ///
    /// Seguridad:
    ///  - El dispositivo guarda en una cookie un valor aleatorio (token). En la base NO se guarda
    ///    el token, solo su huella SHA-256: si alguien leyera la tabla, no podría usarla.
    ///  - Se guarda el "sello de seguridad" de la cuenta. Si cambia (nueva contraseña, se reinicia
    ///    la verificación en dos pasos...), todos los dispositivos dejan de ser de confianza.
    ///  - Vence a los 30 días y la persona puede quitarlo cuando quiera (Cuenta → Dos pasos).
    /// </summary>
    public class DispositivoConfianza
    {
        public int Id { get; set; }

        [Required, StringLength(450)]
        public string UsuarioId { get; set; } = string.Empty;
        public ApplicationUser? Usuario { get; set; }

        /// <summary>SHA-256 del token de la cookie, en hexadecimal (64 caracteres).</summary>
        [Required, StringLength(64)]
        public string TokenHash { get; set; } = string.Empty;

        /// <summary>Descripción para reconocerlo en la lista, por ejemplo "Chrome en Android".</summary>
        [Required, StringLength(100)]
        public string Nombre { get; set; } = string.Empty;

        /// <summary>Sello de seguridad de la cuenta cuando se registró (ver arriba).</summary>
        [StringLength(256)]
        public string? SelloSeguridad { get; set; }

        public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
        public DateTime UltimoUsoEn { get; set; } = DateTime.UtcNow;
        public DateTime ExpiraEn { get; set; }
    }
}
