package com.example.eyesofterapp.ui

import com.example.eyesofterapp.data.model.PlantelDto
import com.example.eyesofterapp.data.model.RegistroTutorDto
import com.example.eyesofterapp.data.network.EyesApi
import com.example.eyesofterapp.data.network.ResultadoRed
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

/** Pasos de "Crear cuenta de tutor". */
enum class PasoRegistro { Datos, Codigo, Listo }

/** Lo que el tutor escribe en el formulario (se guarda aquí para no perderlo al ir y venir). */
data class FormRegistro(
    val nombre: String = "",
    val apellidos: String = "",
    val telefono: String = "",
    val parentesco: String = "Madre",
    val correo: String = "",
    val password: String = "",
    val confirmar: String = "",
    val plantelId: Int? = null,
    val aceptaAviso: Boolean = false,
)

data class RegistroUiState(
    val paso: PasoRegistro = PasoRegistro.Datos,
    val form: FormRegistro = FormRegistro(),
    /** Escuelas para elegir (vienen del servidor). */
    val planteles: List<PlantelDto> = emptyList(),
    val cargandoPlanteles: Boolean = false,
    val enviando: Boolean = false,
    val error: String? = null,
    /** "Te enviamos un código a..." (lo dice el servidor). */
    val aviso: String? = null,
    /** Segundos que faltan para poder pedir otro código (el servidor acepta uno por minuto). */
    val reenviarEn: Int = 0,
)

/**
 * "Crear cuenta de tutor" dentro de la app, sin sesión:
 *  1. Datos del tutor + escuela + contraseña → el servidor crea la cuenta (rol Tutor, siempre)
 *     y manda un código de 6 dígitos al correo.
 *  2. Código → la cuenta queda activa. "Reenviar código" pide otro (uno por minuto).
 *  3. Listo → a iniciar sesión.
 * Después, ya con sesión, el tutor da de alta a sus alumnos en "Mis alumnos" (MisAlumnosViewModel).
 *
 * También se usa para el caso "me registré pero no confirmé mi correo": [empezarEnCodigo].
 */
class RegistroViewModel(
    private val api: EyesApi,
    private val scope: CoroutineScope,
) {
    private val _state = MutableStateFlow(RegistroUiState())
    val state: StateFlow<RegistroUiState> = _state.asStateFlow()
    private var cuentaAtras: Job? = null

    init {
        cargarPlanteles()
    }

    fun cargarPlanteles() {
        if (_state.value.cargandoPlanteles) return
        scope.launch {
            _state.update { it.copy(cargandoPlanteles = true) }
            when (val r = api.planteles()) {
                is ResultadoRed.Exito -> _state.update { s ->
                    // Si solo hay una escuela, se elige sola.
                    val unica = r.data.singleOrNull()?.id
                    s.copy(cargandoPlanteles = false, planteles = r.data, form = s.form.copy(plantelId = s.form.plantelId ?: unica))
                }
                else -> _state.update { it.copy(cargandoPlanteles = false, error = "No pudimos cargar la lista de escuelas. ${r.aMensajeUsuario()}") }
            }
        }
    }

    /** Cada cambio en el formulario (la pantalla manda el formulario completo). */
    fun editar(form: FormRegistro) = _state.update { it.copy(form = form, error = null) }

    /** Paso 1 → crea la cuenta y manda el código. */
    fun registrar() {
        val f = _state.value.form
        val problema = validar(f)
        if (problema != null) {
            _state.update { it.copy(error = problema) }
            return
        }
        if (_state.value.enviando) return
        scope.launch {
            _state.update { it.copy(enviando = true, error = null) }
            val datos = RegistroTutorDto(
                nombre = f.nombre.trim(), apellidos = f.apellidos.trim(), telefono = f.telefono.filter(Char::isDigit),
                parentesco = f.parentesco, correo = f.correo.trim().lowercase(), password = f.password,
                plantelId = f.plantelId!!, aceptaAviso = f.aceptaAviso,
            )
            when (val r = api.registrarTutor(datos)) {
                is ResultadoRed.Exito -> {
                    // La contraseña ya no se necesita: se borra de la memoria de la pantalla.
                    _state.update {
                        it.copy(enviando = false, paso = PasoRegistro.Codigo, aviso = r.data.mensaje.ifBlank { null },
                            form = it.form.copy(password = "", confirmar = ""))
                    }
                    iniciarCuentaAtras(r.data.reenviarEnSegundos)
                }
                else -> _state.update { it.copy(enviando = false, error = r.aMensajeUsuario()) }
            }
        }
    }

    /**
     * El tutor ya se había registrado y quiso entrar sin confirmar: se abre directo el paso del
     * código. El servidor ya le mandó uno nuevo al rechazar el inicio de sesión.
     */
    fun empezarEnCodigo(correo: String) {
        _state.update {
            it.copy(paso = PasoRegistro.Codigo, form = it.form.copy(correo = correo), error = null,
                aviso = "Antes de entrar confirma tu correo. Te enviamos un código de 6 dígitos a $correo.")
        }
        iniciarCuentaAtras(SEGUNDOS_REENVIO)
    }

    /** Paso 2 → confirma el correo con el código. */
    fun verificar(codigo: String) {
        val digitos = codigo.filter(Char::isDigit)
        if (digitos.length != 6) {
            _state.update { it.copy(error = "El código son 6 números.") }
            return
        }
        if (_state.value.enviando) return
        scope.launch {
            _state.update { it.copy(enviando = true, error = null) }
            when (val r = api.verificarCorreo(_state.value.form.correo.trim(), digitos)) {
                is ResultadoRed.Exito -> {
                    cuentaAtras?.cancel()
                    _state.update { it.copy(enviando = false, paso = PasoRegistro.Listo, aviso = null) }
                }
                else -> _state.update { it.copy(enviando = false, error = r.aMensajeUsuario()) }
            }
        }
    }

    /** Botón "Reenviar código". */
    fun reenviar() {
        val s = _state.value
        if (s.reenviarEn > 0 || s.enviando) return
        scope.launch {
            _state.update { it.copy(enviando = true, error = null) }
            when (val r = api.reenviarCodigoVerificacion(s.form.correo.trim())) {
                is ResultadoRed.Exito -> {
                    _state.update { it.copy(enviando = false, aviso = r.data.mensaje.ifBlank { "Te enviamos un código nuevo. Revisa también la carpeta de spam." }) }
                    iniciarCuentaAtras(r.data.reenviarEnSegundos)
                }
                else -> _state.update { it.copy(enviando = false, error = r.aMensajeUsuario()) }
            }
        }
    }

    /** "Corregir mis datos": regresa al formulario (por ejemplo, si escribió mal el correo). */
    fun corregirDatos() {
        cuentaAtras?.cancel()
        _state.update { it.copy(paso = PasoRegistro.Datos, error = null, aviso = null, reenviarEn = 0) }
    }

    fun errorVisto() = _state.update { it.copy(error = null) }

    private fun iniciarCuentaAtras(segundos: Int) {
        cuentaAtras?.cancel()
        cuentaAtras = scope.launch {
            for (s in segundos.coerceIn(0, 300) downTo 0) {
                _state.update { it.copy(reenviarEn = s) }
                if (s > 0) delay(1_000)
            }
        }
    }

    fun cerrar() = scope.cancel()

    companion object {
        const val SEGUNDOS_REENVIO = 60
        val PARENTESCOS = listOf("Madre", "Padre", "Tutor legal", "Abuela", "Abuelo", "Otro")

        private val CORREO = Regex("^[^@\\s]+@[^@\\s]+\\.[^@\\s]+$")

        /**
         * Mismas reglas que el portal (Models/Tutor.cs) y el servidor. Devuelve el PRIMER problema
         * para mostrarlo arriba del botón, o null si todo está bien. El servidor vuelve a validar.
         */
        fun validar(f: FormRegistro): String? = when {
            f.nombre.trim().length !in 2..80 -> "Escribe tu nombre (de 2 a 80 letras)."
            f.apellidos.trim().length !in 2..100 -> "Escribe tus apellidos (de 2 a 100 letras)."
            f.telefono.filter(Char::isDigit).length != 10 || f.telefono.any { !it.isDigit() && it != ' ' } ->
                "El celular debe tener 10 dígitos."
            f.parentesco !in PARENTESCOS -> "Elige tu parentesco con el alumno."
            f.correo.trim().length > 120 || !CORREO.matches(f.correo.trim()) -> "Escribe un correo electrónico válido."
            f.plantelId == null -> "Elige la escuela de tu hijo o hija."
            f.password != f.confirmar -> "Las contraseñas no coinciden."
            RecuperacionViewModel.erroresPassword(f.password).isNotEmpty() -> RecuperacionViewModel.erroresPassword(f.password).first()
            !f.aceptaAviso -> "Para crear tu cuenta debes aceptar el aviso de privacidad."
            else -> null
        }
    }
}
