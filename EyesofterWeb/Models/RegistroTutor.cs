using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EyesofterWeb.Models
{
    // ==========================================================================================
    // Registro de tutores desde la app móvil.
    //
    // Hasta ahora solo Dirección creaba cuentas (C-RC-06: son datos de menores). Con el registro
    // en la app, el tutor crea SU cuenta, pero:
    //   1. La cuenta no sirve hasta que escribe el código de 6 dígitos que llega a su correo
    //      (ApplicationUser.CorreoPorVerificar + tabla codigos_verificacion).
    //   2. El alumno que da de alta NO se crea directo: queda como SOLICITUD pendiente
    //      (tabla solicitudes_alumno) hasta que Dirección de esa escuela la aprueba en el portal.
    //      Al aprobarla se crea el alumno de verdad. Así ningún dato de un menor entra a la
    //      escuela sin que el personal lo revise.
    //
    // El que crea las cuentas y las solicitudes es el servidor de la app (Ktor); el portal es el
    // dueño del esquema (estas migraciones), verifica correos de quien entra por la web y
    // aprueba o rechaza las solicitudes. Las reglas de los códigos están en
    // Servicios/VerificacionCorreo.cs y deben ser LAS MISMAS en Ktor.
    // ==========================================================================================

    /// <summary>
    /// Código de 6 dígitos para comprobar que el correo de una cuenta nueva es de quien la creó.
    /// Misma forma que <see cref="CodigoRecuperacion"/>, pero en otra tabla: así un código de
    /// verificación nunca sirve para cambiar una contraseña ni al revés.
    /// Nunca se guarda el código: solo su huella HMAC-SHA256 con la llave de datos.
    /// </summary>
    public class CodigoVerificacion
    {
        public int Id { get; set; }

        [Required, StringLength(450)]
        public string UsuarioId { get; set; } = string.Empty;
        public ApplicationUser? Usuario { get; set; }

        /// <summary>HMAC-SHA256 (hex) de "usuarioId:codigo" con el propósito "verificacion".</summary>
        [Required, StringLength(64)]
        public string CodigoHash { get; set; } = string.Empty;

        public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
        public DateTime VenceEn { get; set; }

        /// <summary>Códigos equivocados escritos; al llegar al máximo el código deja de servir.</summary>
        public int Intentos { get; set; }

        /// <summary>Cuándo se usó (o se anuló al pedir otro). null = vigente.</summary>
        public DateTime? UsadoEn { get; set; }

        [StringLength(45)]
        public string? Ip { get; set; }
    }

    public enum EstadoSolicitudAlumno
    {
        Pendiente,
        Aprobada,
        Rechazada
    }

    /// <summary>
    /// Alumno que un tutor dio de alta desde la app y espera la aprobación de Dirección.
    /// Es una tabla aparte (y no una marca en "alumnos") para que un alumno sin revisar NUNCA
    /// aparezca en listas, grupos, tamizajes ni reportes de la escuela.
    /// </summary>
    public class SolicitudAlumno
    {
        public int Id { get; set; }

        /// <summary>Tutor que la envió (el de la cuenta que la creó).</summary>
        public int TutorId { get; set; }
        public Tutor? Tutor { get; set; }

        /// <summary>Escuela a la que dice que va el alumno: solo su Dirección la ve.</summary>
        [Display(Name = "Escuela")]
        public int PlantelId { get; set; }
        public Plantel? Plantel { get; set; }

        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(80, MinimumLength = 2, ErrorMessage = "El nombre debe tener entre {2} y {1} caracteres.")]
        public string Nombre { get; set; } = string.Empty;

        [Required(ErrorMessage = "Los apellidos son obligatorios.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Los apellidos deben tener entre {2} y {1} caracteres.")]
        public string Apellidos { get; set; } = string.Empty;

        /// <summary>CURP del alumno: la misma regla que en el portal y el escritorio.</summary>
        [Required(ErrorMessage = "La CURP es obligatoria.")]
        [EyesofterWeb.Validation.Curp]
        [StringLength(18)]
        [Display(Name = "CURP")]
        public string? Curp { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Fecha de nacimiento")]
        public DateTime FechaNacimiento { get; set; }

        public NivelEducativo Nivel { get; set; }

        [Range(1, 6, ErrorMessage = "El grado debe estar entre {1} y {2}.")]
        public int Grado { get; set; } = 1;

        [RegularExpression(@"^[A-F]$", ErrorMessage = "El grupo debe ser una letra de la A a la F.")]
        [StringLength(1)]
        public string Grupo { get; set; } = "A";

        [Display(Name = "¿Usa lentes?")]
        public bool UsaLentes { get; set; }

        public EstadoSolicitudAlumno Estado { get; set; } = EstadoSolicitudAlumno.Pendiente;

        public DateTime CreadaEn { get; set; } = DateTime.UtcNow;

        // ---- Se llenan cuando Dirección la revisa ----

        public DateTime? RevisadaEn { get; set; }

        /// <summary>Cuenta de Dirección que la aprobó o rechazó.</summary>
        [StringLength(450)]
        public string? RevisadaPor { get; set; }

        /// <summary>Por qué se rechazó; el tutor lo ve en la app.</summary>
        [StringLength(300, ErrorMessage = "El motivo no puede pasar de {1} caracteres.")]
        [Display(Name = "Motivo")]
        public string? MotivoRechazo { get; set; }

        /// <summary>Alumno que se creó al aprobarla.</summary>
        public int? AlumnoId { get; set; }
        public Alumno? Alumno { get; set; }

        [NotMapped]
        public string NombreCompleto => $"{Nombre} {Apellidos}";

        [NotMapped]
        public string GradoGrupo => $"{Grado}° {Grupo} - {Nivel}";
    }
}
