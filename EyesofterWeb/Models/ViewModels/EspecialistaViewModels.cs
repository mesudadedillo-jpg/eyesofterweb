using System.ComponentModel.DataAnnotations;

namespace EyesofterWeb.Models.ViewModels
{
    /// <summary>
    /// Datos del panel (dashboard) del especialista. Un ViewModel junta en un solo objeto lo que
    /// la vista necesita, para no llenar la vista de ViewBag ni de consultas.
    /// </summary>
    public class PanelEspecialistaViewModel
    {
        public Clinica? Clinica { get; set; }

        /// <summary>false si su clínica no está asociada y activa: el panel solo muestra un aviso.</summary>
        public bool Habilitado { get; set; }

        // ---- Tarjetas de indicadores ----
        public int CasosActivos { get; set; }
        public int CasosSinAtencion { get; set; }
        public int CitasPorConfirmar { get; set; }
        public int CitasHoy { get; set; }
        public int AtencionesDelMes { get; set; }

        // ---- Listas cortas ----
        /// <summary>Citas solicitadas o confirmadas desde hoy, las más próximas primero.</summary>
        public List<Cita> ProximasCitas { get; set; } = new();
        /// <summary>Casos que los tutores compartieron recientemente con el QR.</summary>
        public List<SolicitudResultados> CompartidosRecientes { get; set; } = new();
        /// <summary>Casos asociados que aún no tienen atención registrada (los más antiguos primero).</summary>
        public List<Caso> PendientesDeAtencion { get; set; } = new();
    }

    /// <summary>Expediente del alumno visto por el especialista (resultados + seguimiento).</summary>
    public class CasoEspecialistaViewModel
    {
        public Caso Caso { get; set; } = null!;
        public Clinica Clinica { get; set; } = null!;
        public Convenio? Convenio { get; set; }
        /// <summary>Citas del caso EN SU clínica (las de otras clínicas no le corresponden).</summary>
        public List<Cita> Citas { get; set; } = new();
        /// <summary>Atenciones registradas por SU clínica.</summary>
        public List<Atencion> Atenciones { get; set; } = new();
        public AtencionEspecialistaViewModel NuevaAtencion { get; set; } = new();
        public NotaSeguimientoViewModel NuevaNota { get; set; } = new();
    }

    /// <summary>Formulario para registrar la atención brindada (W-RFN-11).</summary>
    public class AtencionEspecialistaViewModel
    {
        public int CasoId { get; set; }

        [Required(ErrorMessage = "La fecha es obligatoria.")]
        [DataType(DataType.Date)]
        [Display(Name = "Fecha de atención")]
        public DateTime Fecha { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Describe la valoración.")]
        [StringLength(1000, MinimumLength = 5, ErrorMessage = "Escribe entre {2} y {1} caracteres.")]
        [DataType(DataType.MultilineText)]
        [Display(Name = "Valoración")]
        public string Valoracion { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "Escribe como máximo {1} caracteres.")]
        [DataType(DataType.MultilineText)]
        [Display(Name = "Indicaciones para la familia (en lenguaje claro)")]
        public string? Indicaciones { get; set; }

        [Display(Name = "¿Se indicó corrección óptica (lentes)?")]
        public bool CorreccionOptica { get; set; }
    }

    /// <summary>Nota de seguimiento que el especialista agrega a la línea de tiempo.</summary>
    public class NotaSeguimientoViewModel
    {
        public int CasoId { get; set; }

        [Required(ErrorMessage = "Escribe la nota de seguimiento.")]
        [StringLength(500, MinimumLength = 5, ErrorMessage = "Escribe entre {2} y {1} caracteres.")]
        [DataType(DataType.MultilineText)]
        [Display(Name = "Nota de seguimiento")]
        public string Descripcion { get; set; } = string.Empty;
    }
}
