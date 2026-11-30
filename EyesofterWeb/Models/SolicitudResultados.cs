using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EyesofterWeb.Models
{
    /// <summary>Estados del código QR que genera el especialista.</summary>
    public enum EstadoSolicitud
    {
        /// <summary>Recién generado: espera a que un tutor lo escanee.</summary>
        Pendiente,
        /// <summary>Un tutor lo escaneó y compartió el resultado de su alumno.</summary>
        Compartida,
        /// <summary>El especialista generó otro código o lo canceló.</summary>
        Cancelada
    }

    /// <summary>
    /// Código QR que GENERA EL ESPECIALISTA en el portal para que el tutor lo escanee con la app
    /// (reemplaza al pase que antes generaba el tutor). Funciona así:
    ///
    ///  1. El especialista pulsa "Generar código QR": se crea esta fila en estado Pendiente.
    ///  2. El tutor escanea el QR con la app EYESOFTER (o con la cámara del teléfono). El QR lleva
    ///     la dirección /Pases/Compartir?codigo=..., donde el tutor elige a su alumno y acepta.
    ///  3. La fila pasa a Compartida y guarda el CasoId: el especialista ve los resultados en su
    ///     pantalla (la página consulta el estado cada pocos segundos) y el caso queda asociado
    ///     a su clínica.
    ///
    /// Es una tabla NUEVA (no se reutiliza "pases") porque el servidor de la app (Ktor) también
    /// lee y escribe en "pases"; cambiar sus columnas podría romperlo. Ktor no usa esta tabla.
    /// </summary>
    public class SolicitudResultados
    {
        public int Id { get; set; }

        /// <summary>Lo que va dentro del QR. 26 caracteres en base32 (128 bits): imposible de adivinar.</summary>
        [Required, StringLength(32)]
        public string Codigo { get; set; } = string.Empty;

        /// <summary>Cuenta del especialista que generó el código.</summary>
        [Required, StringLength(450)]
        public string EspecialistaId { get; set; } = string.Empty;
        public ApplicationUser? Especialista { get; set; }

        /// <summary>Clínica del especialista (asociada y activa) en el momento de generarlo.</summary>
        public int ClinicaId { get; set; }
        public Clinica? Clinica { get; set; }

        public DateTime CreadaEn { get; set; } = DateTime.UtcNow;

        /// <summary>Vence a los pocos minutos (ver OpcionesEyesofter.MinutosVigenciaQrEspecialista).</summary>
        public DateTime ExpiraEn { get; set; }

        public EstadoSolicitud Estado { get; set; } = EstadoSolicitud.Pendiente;

        // ---- Se llenan cuando el tutor comparte ----

        /// <summary>Caso del alumno que el tutor compartió. null mientras está Pendiente.</summary>
        public int? CasoId { get; set; }
        public Caso? Caso { get; set; }

        /// <summary>Tutor que compartió (para la bitácora y para mostrarle a quién se lo compartió).</summary>
        public int? TutorId { get; set; }

        public DateTime? CompartidaEn { get; set; }

        /// <summary>true si todavía se puede escanear: pendiente y sin vencer.</summary>
        [NotMapped]
        public bool EstaVigente => Estado == EstadoSolicitud.Pendiente && ExpiraEn > DateTime.UtcNow;
    }
}
