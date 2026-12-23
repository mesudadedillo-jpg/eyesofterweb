package com.example.eyesofterapp.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.example.eyesofterapp.data.network.BASE_URL
import com.example.eyesofterapp.data.network.OpticasApi
import com.example.eyesofterapp.data.network.ResultadoRed
import com.example.eyesofterapp.data.session.SesionGuardada
import com.example.eyesofterapp.domain.model.CorreoPorVerificarException
import com.example.eyesofterapp.domain.model.InvalidCredentialsException
import com.example.eyesofterapp.domain.model.RechazoDelServidorException
import com.example.eyesofterapp.domain.model.RequiereCodigoException
import com.example.eyesofterapp.domain.usecase.LoginUseCase
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

class AuthViewModel(
    private val loginUseCase: LoginUseCase,
    private val opticasApi: OpticasApi? = null,
    private val sesionGuardada: SesionGuardada? = null,
) : ViewModel() {

    // Si hay una sesión guardada, la app abre directo en el panel del usuario.
    private val _state = MutableStateFlow(AuthUiState(session = sesionGuardada?.leer()))
    val state: StateFlow<AuthUiState> = _state.asStateFlow()

    /** El token que mandan las rutas con sesión. */
    val token: String? get() = _state.value.session?.token

    init {
        despertarServidor()
    }

    // Render duerme el servidor gratis y tarda en "despertar": se le hace un ping al abrir la app.
    private fun despertarServidor() {
        viewModelScope.launch {
            try {
                opticasApi?.verificarSalud()
            } catch (_: Exception) {
            }
        }
    }

    /**
     * ID token de Google que espera el código de dos pasos. Así, después de escribir el código,
     * no hay que volver a elegir la cuenta de Google.
     */
    private var idTokenPendiente: String? = null

    /**
     * "Iniciar sesión con Google": [idToken] ya lo dio Google en el teléfono. El servidor revisa
     * que sea auténtico y busca la cuenta de EYESOFTER con ese correo (no crea cuentas nuevas).
     */
    fun loginGoogle(idToken: String, codigo: String? = null) {
        if (_state.value.isLoading) return
        viewModelScope.launch {
            _state.update { it.copy(isLoading = true, error = null) }
            val r = loginUseCase.conGoogle(idToken, codigo)
            r.getOrNull()?.let { idTokenPendiente = null; exito(it); return@launch }
            val mensaje = when (val e = r.exceptionOrNull()) {
                is RequiereCodigoException -> {
                    idTokenPendiente = idToken
                    _state.update { it.copy(pideCodigo = true) }
                    if (e.invalido || codigo != null) e.message else null
                }
                is RechazoDelServidorException -> e.message
                else -> "No se pudo iniciar sesión con Google. Revisa tu conexión e inténtalo de nuevo."
            }
            _state.update { it.copy(isLoading = false, error = mensaje) }
        }
    }

    /** Google no dio la cuenta (se canceló o el teléfono no tiene servicios de Google). */
    fun errorGoogle(mensaje: String?) {
        _state.update { it.copy(isLoading = false, error = mensaje) }
    }

    fun login(username: String, password: String, codigo: String? = null) {
        if (_state.value.isLoading) return
        // Se entró con Google y solo faltaba el código de dos pasos.
        val pendiente = idTokenPendiente
        if (pendiente != null && codigo != null) { loginGoogle(pendiente, codigo); return }
        idTokenPendiente = null

        viewModelScope.launch {
            _state.update { it.copy(isLoading = true, error = null) }

            val primerIntento = loginUseCase(username, password, timeoutMs = 3000L, codigo = codigo)
            primerIntento.getOrNull()?.let { exito(it); return@launch }

            // Rechazos del servidor (contraseña mala, cuenta bloqueada): no tiene caso reintentar.
            when (val e = primerIntento.exceptionOrNull()) {
                is RequiereCodigoException -> {
                    // Verificación en dos pasos: se pide el código de la app autenticadora.
                    _state.update { it.copy(isLoading = false, pideCodigo = true, error = if (e.invalido || codigo != null) e.message else null) }
                    return@launch
                }
                is InvalidCredentialsException -> {
                    _state.update { it.copy(isLoading = false, error = "Correo (o usuario) o contraseña incorrectos") }
                    return@launch
                }
                is CorreoPorVerificarException -> {
                    // Tutor registrado que no confirmó su correo: se abre "Confirma tu correo".
                    _state.update { it.copy(isLoading = false, error = null, correoPorVerificar = username.trim()) }
                    return@launch
                }
                is RechazoDelServidorException, is IllegalArgumentException -> {
                    _state.update { it.copy(isLoading = false, error = e.message) }
                    return@launch
                }
            }

            // Timeout o servidor dormido: se pregunta a /salud y se reintenta una vez con más tiempo.
            _state.update { it.copy(error = "El servidor está despertando. Puede tardar cerca de un minuto...") }
            val salud = opticasApi?.verificarSalud() ?: ResultadoRed.SinConexion

            if (salud is ResultadoRed.Exito) {
                _state.update { it.copy(error = "Conectando con el servidor...") }
                val segundo = loginUseCase(username, password, timeoutMs = 20_000L, codigo = codigo)
                segundo.getOrNull()?.let { exito(it); return@launch }
                val mensaje = when (val e = segundo.exceptionOrNull()) {
                    is RequiereCodigoException -> {
                        _state.update { it.copy(pideCodigo = true) }
                        if (e.invalido || codigo != null) e.message else null
                    }
                    is InvalidCredentialsException -> "Correo (o usuario) o contraseña incorrectos"
                    is CorreoPorVerificarException -> {
                        _state.update { it.copy(correoPorVerificar = username.trim()) }
                        null
                    }
                    is RechazoDelServidorException -> e.message
                    else -> "No se puede conectar al servidor ($BASE_URL). Revisa tu conexión."
                }
                _state.update { it.copy(isLoading = false, error = mensaje) }
            } else {
                _state.update {
                    it.copy(
                        isLoading = false,
                        error = "No se puede conectar al servidor ($BASE_URL). Presiona 'Iniciar sesión' para reintentar."
                    )
                }
            }
        }
    }

    private fun exito(sesion: com.example.eyesofterapp.domain.model.Session) {
        if (sesion.user.perfiles.isNotEmpty()) {
            // El tutor comparte su cuenta con uno o más hijos: primero se elige quién entra.
            _state.update { it.copy(isLoading = false, error = null, pideCodigo = false, eligiendoPerfil = sesion) }
            return
        }
        entrar(sesion)
    }

    private fun entrar(sesion: com.example.eyesofterapp.domain.model.Session) {
        sesionGuardada?.guardar(sesion)
        _state.update { it.copy(isLoading = false, session = sesion, error = null, pideCodigo = false, eligiendoPerfil = null) }
    }

    /** "¿Quién va a entrar?": null = el tutor; si no, el id del hijo (pide un token de alumno al servidor). */
    fun elegirPerfil(alumnoId: Int?) {
        val tutor = _state.value.eligiendoPerfil ?: return
        if (alumnoId == null) return entrar(tutor)
        if (_state.value.isLoading) return
        viewModelScope.launch {
            _state.update { it.copy(isLoading = true, error = null) }
            loginUseCase.entrarComo(tutor.token, alumnoId)
                .onSuccess(::entrar)
                .onFailure { e -> _state.update { it.copy(isLoading = false, error = e.message) } }
        }
    }

    /** Volver al login sin entrar. */
    fun cancelarPerfil() {
        _state.value = AuthUiState()
    }

    /** La pantalla "Confirma tu correo" ya se abrió (o el tutor regresó al login). */
    fun verificacionAtendida() = _state.update { it.copy(correoPorVerificar = null) }

    fun logout() {
        sesionGuardada?.borrar()
        _state.value = AuthUiState()
    }

    fun consentimientoAceptado() {
        sesionGuardada?.consentimientoAceptado()
        _state.update { s -> s.copy(session = s.session?.let { it.copy(user = it.user.copy(requiereConsentimiento = false)) }) }
    }

    /** El servidor rechazó el token (401): vuelve al login con un aviso. */
    fun sesionVencida() {
        sesionGuardada?.borrar()
        _state.value = AuthUiState(error = "Tu sesión venció. Inicia sesión de nuevo.")
    }
}
