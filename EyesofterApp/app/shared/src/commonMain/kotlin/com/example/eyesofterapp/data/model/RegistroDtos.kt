package com.example.eyesofterapp.data.model

import kotlinx.serialization.Serializable

// ---------------------------------------------------------------------------
// CONTRATO CON EL SERVIDOR: registro de tutores y alta de alumnos.
// Lo describe docs/REGISTRO_TUTORES.md (raíz del monorepo). El servidor Ktor
// (eyesofterandroid) debe tener las mismas clases; si cambias un campo aquí,
// cámbialo allá y en el documento.
// ---------------------------------------------------------------------------

/** Escuela que el tutor puede elegir al registrarse (GET /api/registro/planteles, sin sesión). */
@Serializable
data class PlantelDto(val id: Int, val nombre: String)

/** POST /api/registro: el tutor crea su cuenta. Siempre queda con el rol Tutor. */
@Serializable
data class RegistroTutorDto(
    val nombre: String,
    val apellidos: String,
    /** 10 dígitos, sin espacios. */
    val telefono: String,
    /** Madre, Padre, Tutor legal, Abuela, Abuelo u Otro. */
    val parentesco: String,
    val correo: String,
    val password: String,
    /** Escuela de sus hijos (de /api/registro/planteles). */
    val plantelId: Int,
    /** Aceptó el aviso de privacidad vigente (C-RC-08). El servidor rechaza false. */
    val aceptaAviso: Boolean,
)

/**
 * Respuesta de /api/registro y /api/registro/reenviar. Es la MISMA exista o no ya una
 * cuenta con ese correo: así nadie puede averiguar quién está registrado.
 */
@Serializable
data class CodigoEnviadoDto(
    val mensaje: String = "",
    /** Segundos para poder pedir otro código (el servidor acepta uno por minuto). */
    val reenviarEnSegundos: Int = 60,
)

/** POST /api/registro/reenviar ("Reenviar código"). */
@Serializable
data class CorreoDto(val correo: String)

/** POST /api/registro/verificar: el código de 6 dígitos que llegó al correo. */
@Serializable
data class VerificarCorreoDto(val correo: String, val codigo: String)

@Serializable
data class MensajeDto(val mensaje: String = "")

/** POST /api/solicitudes-alumno (con sesión de tutor): pedir el alta de un alumno. */
@Serializable
data class SolicitudAlumnoEntradaDto(
    val plantelId: Int,
    val nombre: String,
    val apellidos: String,
    /** "AAAA-MM-DD". */
    val fechaNacimiento: String,
    /** "Primaria" o "Secundaria". */
    val nivel: String,
    val grado: Int,
    /** Una letra de la A a la F. */
    val grupo: String,
    val usaLentes: Boolean,
    /** CURP del alumno (obligatoria; la escuela la revisa al aprobar). */
    val curp: String = "",
)

/** Una solicitud de alta y en qué va (GET /api/solicitudes-alumno). */
@Serializable
data class SolicitudAlumnoDto(
    val id: Int,
    val nombre: String,
    val apellidos: String,
    val plantel: String = "",
    val nivel: String,
    val grado: Int,
    val grupo: String,
    /** "Pendiente", "Aprobada" o "Rechazada". */
    val estado: String,
    /** Por qué la rechazó Dirección (solo si estado = Rechazada). */
    val motivoRechazo: String? = null,
    val creadaEn: String = "",
) {
    val nombreCompleto: String get() = "$nombre $apellidos"
    val gradoGrupo: String get() = "$grado° $grupo · $nivel"
}
