package com.example.eyesofterapp.domain.model


enum class Role {
    ADMINISTRADOR, SUPERVISOR, CLIENTE, DOCTOR, ALUMNO, DESCONOCIDO;

    companion object {
        fun fromString(value: String): Role =
            entries.firstOrNull { it.name.equals(value, ignoreCase = true) } ?: DESCONOCIDO
    }
}


data class User(
    /** Correo de la cuenta (las mismas cuentas del portal web) o usuario de un alumno sin correo. */
    val username: String,
    val fullName: String,
    val role: Role,
    val id: String = "",
    /** Tutor que aún no acepta el aviso de privacidad vigente (C-RC-08). */
    val requiereConsentimiento: Boolean = false,
    /** Hijos que entran con la cuenta de este tutor: al iniciar sesión se elige quién entra. */
    val perfiles: List<PerfilHijo> = emptyList(),
    /** Es un hijo que entró con la cuenta de su tutor (para volver al tutor hay que cerrar sesión). */
    val perfilAlumno: Boolean = false,
)

data class PerfilHijo(val alumnoId: Int, val nombre: String, val grado: String = "")


data class Session(
    val token: String,
    val user: User
)

class InvalidCredentialsException : Exception("Correo (o usuario) o contraseña incorrectos")

/** El servidor rechazó la petición con un motivo que se le muestra al usuario tal cual (p. ej. cuenta bloqueada). */
class RechazoDelServidorException(mensaje: String) : Exception(mensaje)

/**
 * La cuenta tiene verificación en dos pasos: falta el código de la app autenticadora
 * ([invalido] = se mandó uno y no era correcto).
 */
class RequiereCodigoException(mensaje: String, val invalido: Boolean) : Exception(mensaje)

/**
 * El tutor creó su cuenta en la app pero todavía no escribe el código que le llegó al correo.
 * El servidor solo lo dice si la contraseña es correcta, y ya le mandó un código nuevo.
 */
class CorreoPorVerificarException(mensaje: String) : Exception(mensaje)
