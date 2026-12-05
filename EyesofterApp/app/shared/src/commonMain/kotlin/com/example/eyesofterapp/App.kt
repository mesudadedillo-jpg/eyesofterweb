package com.example.eyesofterapp

import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.mutableStateOf
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LifecycleEventEffect
import com.example.eyesofterapp.composeApp.screens.PantallaCarga
import com.example.eyesofterapp.data.network.VersionPublicada
import com.example.eyesofterapp.data.network.requiereActualizar
import kotlinx.coroutines.delay
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.setValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import com.example.eyesofterapp.ui.PanelViewModel
import com.example.eyesofterapp.plataforma.Push
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull
import androidx.lifecycle.viewmodel.compose.viewModel
import com.example.eyesofterapp.composeApp.navigation.AppNavHost
import com.example.eyesofterapp.composeApp.navigation.DirectorioNativo
import com.example.eyesofterapp.composeApp.theme.EyeSofterTheme
import com.example.eyesofterapp.location.LocationProvider
import com.example.eyesofterapp.plataforma.InicioGoogle
import com.example.eyesofterapp.plataforma.LocalAccionGoogle
import com.example.eyesofterapp.plataforma.LocalTelefono
import com.example.eyesofterapp.plataforma.Telefono
import com.example.eyesofterapp.ui.AuthViewModel

/**
 * @param telefono cámara, vibración, etc. Solo Android lo da; en escritorio y web
 *   queda en null y las pantallas ocultan esos botones.
 * @param directorioNativo el directorio con el mapa 3D real (MapLibre). Solo Android
 *   lo tiene; las otras plataformas usan el mapa ilustrado de OpticasScreen.
 */
@Composable
fun App(
    locationProvider: LocationProvider? = null,
    telefono: Telefono? = null,
    directorioNativo: DirectorioNativo? = null,
    /** Firebase Cloud Messaging en Android; null en las demás plataformas. */
    push: Push? = null,
    /** Ruta de la push que el usuario tocó ("tamizaje/12"...). */
    rutaExterna: StateFlow<String?>? = null,
    onRutaAtendida: () -> Unit = {},
    /**
     * versionCode del APK instalado (solo Android). Si hay uno más nuevo publicado,
     * la app pide actualizar antes de dejar entrar. null en escritorio y web.
     */
    versionInstalada: Int? = null,
    versionInstaladaNombre: String = "",
    /** Cuenta de Google del teléfono (solo Android). null = sin botón "Iniciar sesión con Google". */
    inicioGoogle: InicioGoogle? = null,
) {
    EyeSofterTheme {
        CompositionLocalProvider(LocalTelefono provides telefono) {
            val container = remember(locationProvider) { AppContainer(locationProvider) }

            // ---------------- Control de versiones (solo Android) ----------------
            // Cada APK publicado (workflow "Publicar APK", en cada cambio de la app en main) sube
            // version.json. Si su versionCode es mayor que el instalado, la app muestra
            // ActualizarScreen y no deja entrar hasta actualizar. Se revisa:
            //   1. Al abrir la app (con la pantalla de carga mientras tanto, máximo 4 s).
            //   2. Cada vez que la app vuelve al frente (estaba en segundo plano).
            //   3. Cada 30 minutos mientras está abierta.
            // Antes solo se revisaba en el punto 1: quien dejaba la app abierta no se enteraba.
            var nuevaVersion by remember { mutableStateOf<VersionPublicada?>(null) }
            var revisandoVersion by remember { mutableStateOf(versionInstalada != null) }
            if (versionInstalada != null) {
                val scopeVersion = rememberCoroutineScope()
                val revisar: suspend () -> Unit = {
                    val publicada = container.versionApi.ultima()
                    if (requiereActualizar(versionInstalada, publicada)) nuevaVersion = publicada
                }
                LaunchedEffect(versionInstalada) {
                    withTimeoutOrNull(4_000) { revisar() }   // sin internet: se deja entrar
                    revisandoVersion = false
                    while (true) {
                        delay(30 * 60_000L)
                        revisar()
                    }
                }
                LifecycleEventEffect(Lifecycle.Event.ON_RESUME) {
                    if (!revisandoVersion) scopeVersion.launch { revisar() }
                }
            }
            val pendiente = nuevaVersion
            if (revisandoVersion) {
                PantallaCarga()
            } else if (pendiente != null) {
                com.example.eyesofterapp.composeApp.screens.ActualizarScreen(pendiente, versionInstaladaNombre.ifBlank { versionInstalada.toString() })
            } else {

            val authViewModel = viewModel<AuthViewModel> {
                AuthViewModel(container.loginUseCase, container.opticasApi, container.sesionGuardada)
            }
            val state by authViewModel.state.collectAsState()
            val scope = rememberCoroutineScope()
            var panelActual by remember { androidx.compose.runtime.mutableStateOf<PanelViewModel?>(null) }

            // Botón "Iniciar sesión con Google": pide la cuenta al teléfono y se la pasa al ViewModel.
            val accionGoogle: (() -> Unit)? = inicioGoogle?.let { google ->
                {
                    scope.launch {
                        try {
                            google.idToken()?.let { authViewModel.loginGoogle(it) }
                        } catch (e: Exception) {
                            authViewModel.errorGoogle(e.message ?: "No se pudo iniciar sesión con Google.")
                        }
                    }
                }
            }

            CompositionLocalProvider(LocalAccionGoogle provides accionGoogle) {
            AppNavHost(
                container = container,
                state = state,
                onLogin = authViewModel::login,
                onLogout = {
                    // El teléfono deja de recibir avisos de esta cuenta y se borra lo guardado (teléfono compartido).
                    val panel = panelActual
                    val usuario = state.session?.user
                    scope.launch {
                        // El perfil de un hijo nunca registró el teléfono: no se toca el registro del tutor.
                        if (usuario?.perfilAlumno != true)
                            withTimeoutOrNull(3_000) { push?.token()?.let { panel?.olvidarPush(it) } }
                        usuario?.let { container.almacen.borrar(it.id.ifBlank { it.username }) }
                        authViewModel.logout()
                    }
                },
                token = { authViewModel.token },
                onSesionVencida = authViewModel::sesionVencida,
                onConsentimientoAceptado = authViewModel::consentimientoAceptado,
                onVerificacionAtendida = authViewModel::verificacionAtendida,
                directorioNativo = directorioNativo,
                rutaExterna = rutaExterna,
                onRutaAtendida = onRutaAtendida,
                alIniciarPanel = { panel ->
                    panelActual = panel
                    // Un hijo que entró con la cuenta del tutor no registra el teléfono: los avisos son del tutor.
                    if (push != null && state.session?.user?.perfilAlumno != true)
                        scope.launch { push.token()?.let { panel.registrarPush(it, push.plataforma) } }
                },
                onElegirPerfil = authViewModel::elegirPerfil,
                onCancelarPerfil = authViewModel::cancelarPerfil,
            )
            }
            }
        }
    }
}
