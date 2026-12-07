package com.example.eyesofterapp.composeApp.screens

import androidx.compose.foundation.background
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.animateColorAsState
import androidx.compose.animation.core.animateDpAsState
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.pager.HorizontalPager
import androidx.compose.foundation.pager.rememberPagerState
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.semantics.Role as RolSemantico
import com.example.eyesofterapp.composeApp.theme.EyesMotion
import com.example.eyesofterapp.composeApp.theme.aparecer
import kotlinx.coroutines.launch
import kotlin.math.absoluteValue
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Checkbox
import androidx.compose.material3.CheckboxDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.unit.dp
import com.example.eyesofterapp.composeApp.theme.EyesBarraPantalla
import com.example.eyesofterapp.composeApp.theme.EyesBotonPrincipal
import com.example.eyesofterapp.composeApp.theme.EyesBotonTexto
import com.example.eyesofterapp.composeApp.theme.EyesColors
import com.example.eyesofterapp.composeApp.theme.EyesEtiqueta
import com.example.eyesofterapp.composeApp.theme.EyesIcono
import com.example.eyesofterapp.composeApp.theme.EyesIconos
import com.example.eyesofterapp.composeApp.theme.EyesMarca
import com.example.eyesofterapp.composeApp.theme.EyesMensaje
import com.example.eyesofterapp.composeApp.theme.EyesSelector
import com.example.eyesofterapp.composeApp.theme.EyesSelectorOpcion
import com.example.eyesofterapp.composeApp.theme.EyesTarjeta
import com.example.eyesofterapp.composeApp.theme.EyesTarjetaAcento
import com.example.eyesofterapp.composeApp.theme.franjasBarra
import com.example.eyesofterapp.data.network.URL_PORTAL
import com.example.eyesofterapp.domain.model.Role
import com.example.eyesofterapp.ui.PanelUiState

// ---------------------------------------------------------------------------
// Aviso de privacidad (C-RC-08, C-RS-07)
// ---------------------------------------------------------------------------

/** Una lámina del carrusel del aviso de privacidad. */
private class PuntoAviso(val icono: ImageVector, val titulo: String, val texto: String)

private val PUNTOS_AVISO = listOf(
    PuntoAviso(EyesIconos.Ojo, "Solo para su salud visual", "Usamos los datos únicamente para el programa de salud visual de la escuela. Nada de publicidad ni otros fines."),
    PuntoAviso(EyesIconos.Atencion, "Es preventivo", "El resultado es un tamizaje: indica si conviene una revisión. No es un diagnóstico médico."),
    PuntoAviso(EyesIconos.Documento, "Datos protegidos", "Los datos de salud se guardan cifrados y solo los ve el personal autorizado de la escuela."),
    PuntoAviso(EyesIconos.Qr, "Tú decides con quién compartir", "El especialista de una clínica asociada solo ve el resultado si tú escaneas su QR y aceptas compartirlo."),
    PuntoAviso(EyesIconos.Grupo, "Tus derechos", "Puedes pedir en la escuela acceso, corrección o cancelación de tus datos (derechos ARCO) cuando quieras."),
)

/**
 * Antes de ver datos de sus hijos, el tutor acepta el aviso de privacidad vigente.
 * Aceptarlo aquí o en el portal cuenta para los dos.
 *
 * El resumen se muestra como un carrusel deslizable (una idea por lámina). La casilla
 * de aceptación se habilita al llegar a la última lámina, para que nadie acepte sin verlo.
 */
@Composable
fun ConsentimientoScreen(
    state: PanelUiState,
    onAceptar: () -> Unit,
    onLogout: () -> Unit,
    onMensajeVisto: () -> Unit,
) {
    val uri = LocalUriHandler.current
    val alcance = rememberCoroutineScope()
    val pager = rememberPagerState { PUNTOS_AVISO.size }
    val ultima = PUNTOS_AVISO.lastIndex
    var vioTodo by remember { mutableStateOf(false) }
    if (pager.currentPage == ultima) vioTodo = true
    var acepto by remember { mutableStateOf(false) }
    val c = state.consentimiento
    Box(Modifier.fillMaxSize().background(EyesColors.Fondo)) {
        Column(Modifier.fillMaxSize()) {
            Column(Modifier.fillMaxWidth().franjasBarra().statusBarsPadding().height(60.dp).padding(horizontal = 20.dp), verticalArrangement = Arrangement.Center) {
                EyesMarca(color = EyesColors.Blanco)
            }
            Column(
                Modifier.fillMaxSize().verticalScroll(rememberScrollState()).navigationBarsPadding().padding(vertical = 20.dp),
                verticalArrangement = Arrangement.spacedBy(14.dp)
            ) {
                Column(Modifier.padding(horizontal = 20.dp).aparecer(0), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Text("Antes de empezar", style = MaterialTheme.typography.headlineMedium, color = EyesColors.Texto)
                    Text(
                        "Para mostrarte los resultados de la revisión visual de tus hijos necesitamos que conozcas cómo cuidamos sus datos. Son 5 puntos: desliza para verlos.",
                        style = MaterialTheme.typography.bodyLarge, color = EyesColors.TextoSecundario
                    )
                }

                HorizontalPager(
                    state = pager,
                    contentPadding = PaddingValues(horizontal = 32.dp),
                    pageSpacing = 12.dp,
                    modifier = Modifier.fillMaxWidth().aparecer(1),
                ) { pagina ->
                    val desfase = ((pager.currentPage - pagina) + pager.currentPageOffsetFraction).absoluteValue.coerceIn(0f, 1f)
                    LaminaAviso(
                        punto = PUNTOS_AVISO[pagina],
                        numero = pagina + 1,
                        modifier = Modifier.graphicsLayer {
                            val escala = 1f - 0.08f * desfase
                            scaleX = escala
                            scaleY = escala
                            alpha = 1f - 0.45f * desfase
                        }
                    )
                }

                IndicadorPaginas(total = PUNTOS_AVISO.size, actual = pager.currentPage, modifier = Modifier.align(Alignment.CenterHorizontally))

                Row(Modifier.fillMaxWidth().padding(horizontal = 20.dp), verticalAlignment = Alignment.CenterVertically) {
                    AnimatedVisibility(pager.currentPage > 0, enter = fadeIn(tween(EyesMotion.Color)), exit = fadeOut(tween(EyesMotion.Salida))) {
                        EyesBotonTexto("Anterior", onClick = { alcance.launch { pager.animateScrollToPage(pager.currentPage - 1) } }, color = EyesColors.Azul)
                    }
                    Spacer(Modifier.weight(1f))
                    AnimatedVisibility(pager.currentPage < ultima, enter = fadeIn(tween(EyesMotion.Color)), exit = fadeOut(tween(EyesMotion.Salida))) {
                        EyesBotonTexto("Siguiente", onClick = { alcance.launch { pager.animateScrollToPage(pager.currentPage + 1) } }, color = EyesColors.Azul)
                    }
                }

                Column(Modifier.padding(horizontal = 20.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.Center) {
                        EyesBotonTexto("Leer el aviso completo", onClick = { uri.openUri(c?.urlAviso?.ifBlank { null } ?: "$URL_PORTAL/Privacidad/Aviso") }, color = EyesColors.Azul)
                        EyesBotonTexto("Términos de uso", onClick = { uri.openUri(c?.urlTerminos?.ifBlank { null } ?: "$URL_PORTAL/Privacidad/Terminos") }, color = EyesColors.Azul)
                    }

                    val fondoCasilla by animateColorAsState(
                        if (acepto) EyesColors.Celeste100 else EyesColors.Celeste050,
                        tween(EyesMotion.Color, easing = EyesMotion.Ease)
                    )
                    Row(
                        Modifier.fillMaxWidth().clip(RoundedCornerShape(16.dp)).background(fondoCasilla)
                            .border(1.dp, if (acepto) EyesColors.Azul.copy(alpha = 0.35f) else EyesColors.Borde, RoundedCornerShape(16.dp))
                            .toggleable(value = acepto, enabled = vioTodo, role = RolSemantico.Checkbox, onValueChange = { acepto = it })
                            .padding(horizontal = 8.dp, vertical = 10.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Checkbox(acepto, onCheckedChange = null, enabled = vioTodo, colors = CheckboxDefaults.colors(checkedColor = EyesColors.Azul))
                        Column(Modifier.weight(1f).padding(start = 8.dp)) {
                            Text(
                                "He leído y acepto el aviso de privacidad${c?.let { " (versión ${it.versionVigente})" } ?: ""}.",
                                style = MaterialTheme.typography.bodyMedium,
                                color = if (vioTodo) EyesColors.Texto else EyesColors.TextoSecundario,
                            )
                            AnimatedVisibility(!vioTodo) {
                                Text("Desliza hasta el punto 5 para poder aceptar.", style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoSecundario)
                            }
                        }
                    }
                    EyesBotonPrincipal("Aceptar y continuar", onClick = onAceptar, enabled = acepto && c != null && !state.enviando, cargando = state.enviando, modifier = Modifier.fillMaxWidth())
                    EyesBotonTexto("Ahora no, cerrar sesión", onClick = onLogout, modifier = Modifier.fillMaxWidth())
                    state.error?.let { Text(it, style = MaterialTheme.typography.bodySmall, color = EyesColors.RojoBg) }
                }
            }
        }
        EyesMensaje(state.mensaje, onMensajeVisto)
    }
}

@Composable
private fun LaminaAviso(punto: PuntoAviso, numero: Int, modifier: Modifier = Modifier) {
    Column(
        modifier.fillMaxWidth().height(250.dp).clip(RoundedCornerShape(24.dp))
            .background(Brush.verticalGradient(listOf(EyesColors.Celeste100, EyesColors.Blanco)))
            .border(1.dp, EyesColors.Borde, RoundedCornerShape(24.dp))
            .padding(22.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Box(
                Modifier.size(52.dp).clip(CircleShape).background(Brush.linearGradient(listOf(EyesColors.Azul, EyesColors.AzulVivo))),
                contentAlignment = Alignment.Center
            ) {
                EyesIcono(punto.icono, null, EyesColors.Blanco)
            }
            Spacer(Modifier.weight(1f))
            Text("$numero de ${PUNTOS_AVISO.size}", style = MaterialTheme.typography.labelLarge, color = EyesColors.Azul)
        }
        Text(punto.titulo, style = MaterialTheme.typography.titleLarge, color = EyesColors.Texto)
        Text(punto.texto, style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario)
    }
}

/** Puntos de página: el actual se estira a una píldora azul. */
@Composable
private fun IndicadorPaginas(total: Int, actual: Int, modifier: Modifier = Modifier) {
    Row(modifier, horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
        repeat(total) { i ->
            val activo = i == actual
            val ancho by animateDpAsState(if (activo) 24.dp else 8.dp, tween(EyesMotion.Entrada, easing = EyesMotion.EaseOut))
            val color by animateColorAsState(if (activo) EyesColors.Azul else EyesColors.Celeste200, tween(EyesMotion.Color, easing = EyesMotion.Ease))
            Box(Modifier.height(8.dp).width(ancho).clip(CircleShape).background(color))
        }
    }
}

// ---------------------------------------------------------------------------
// Guía rápida (M-RS-01)
// ---------------------------------------------------------------------------

@Composable
fun GuiaScreen(rol: Role, onVolver: () -> Unit) {
    val uri = LocalUriHandler.current
    val pasos: List<Triple<ImageVector, String, String>> = when (rol) {
        Role.CLIENTE -> listOf(
            Triple(EyesIconos.Campana, "Te llega un aviso", "Cuando Enfermería registra la revisión visual de tu hijo, recibes una notificación. Tócala para ver el resultado."),
            Triple(EyesIconos.Ojo, "Revisa el semáforo", "Verde: todo bien. Amarillo: conviene revisarlo con calma. Rojo: que lo vea un especialista pronto. No es un diagnóstico."),
            Triple(EyesIconos.Lugar, "Elige a dónde llevarlo", "En el resultado, elige una clínica. Si es asociada al programa, en la consulta escaneas el QR del especialista; si eliges otra, te damos el resumen del tamizaje."),
            Triple(EyesIconos.Qr, "Escanea el QR del especialista", "En la consulta, toca «Escanear QR del especialista», elige a tu hijo y acepta: el especialista verá su resultado en su pantalla."),
            Triple(EyesIconos.Reloj, "Pide cita", "Desde el resultado puedes pedir cita. Enfermería y la clínica reciben tu solicitud."),
            Triple(EyesIconos.Camara, "Sube la receta o los lentes", "Toma una foto de la receta o del comprobante de lentes. Enfermería lo revisa y cierra el caso."),
            Triple(EyesIconos.Documento, "Sin internet también", "El último resultado y el resumen se guardan en tu teléfono. Si subes una foto sin señal, se envía sola después."),
        )
        Role.SUPERVISOR, Role.ADMINISTRADOR -> listOf(
            Triple(EyesIconos.Grupo, "Seguimiento", "Ve qué familias ya leyeron su resultado y por dónde les llegó (push o correo). A los 3 días sin leer, el sistema reenvía y te avisa."),
            Triple(EyesIconos.Documento, "Comprobantes", "Revisa las recetas y comprobantes de lentes. Si rechazas uno, escribe el motivo para que la familia sepa qué corregir."),
            Triple(EyesIconos.Enviar, "Avisos", "Manda un aviso a todos los tutores o a algunos en específico."),
            Triple(EyesIconos.Capas, "Portal web", "Los expedientes completos, indicadores, reportes y la bitácora están en el portal web."),
        )
        Role.ALUMNO -> listOf(
            Triple(EyesIconos.Reloj, "Regla 20-20-20", "Cada 20 minutos de pantalla, mira algo a 6 metros durante 20 segundos. El teléfono vibra para recordártelo."),
            Triple(EyesIconos.Ojo, "Ejercicios", "Parpadeo, enfoque y relajación: hazlos cuando sientas los ojos cansados."),
        )
        else -> listOf(
            Triple(EyesIconos.Lugar, "Directorio", "Consulta las clínicas y ópticas del programa; las asociadas aparecen primero."),
            Triple(EyesIconos.Qr, "Código QR para la familia", "En el portal web genera tu código QR (Generar QR) y muéstralo al tutor; cuando lo escanee verás el resultado de su hijo."),
            Triple(EyesIconos.Reloj, "Citas y casos", "En tu panel del portal confirmas citas, das seguimiento a los casos de tu clínica y registras la atención."),
        )
    }
    Column(Modifier.fillMaxSize().background(EyesColors.Fondo)) {
        EyesBarraPantalla("Guía rápida", onVolver)
        Column(
            Modifier.fillMaxSize().verticalScroll(rememberScrollState()).navigationBarsPadding().padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            pasos.forEachIndexed { i, (icono, titulo, texto) ->
                EyesTarjeta(Modifier.fillMaxWidth()) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Box(Modifier.size(40.dp).clip(CircleShape).background(EyesColors.Celeste100), contentAlignment = Alignment.Center) {
                            EyesIcono(icono, null, EyesColors.Azul)
                        }
                        Text("${i + 1}. $titulo", style = MaterialTheme.typography.titleMedium, color = EyesColors.Texto, modifier = Modifier.padding(start = 12.dp))
                    }
                    Text(texto, style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario)
                }
            }
            EyesTarjetaAcento(EyesColors.Celeste200, Modifier.fillMaxWidth()) {
                Text("¿Más dudas?", style = MaterialTheme.typography.titleMedium, color = EyesColors.Texto)
                Text("La ayuda completa y el aviso de privacidad están en el portal.", style = MaterialTheme.typography.bodyMedium, color = EyesColors.Marino700)
                Row {
                    EyesBotonTexto("Ayuda", onClick = { uri.openUri("$URL_PORTAL/Soporte/Ayuda") }, color = EyesColors.Azul)
                    EyesBotonTexto("Aviso de privacidad", onClick = { uri.openUri("$URL_PORTAL/Privacidad/Aviso") }, color = EyesColors.Azul)
                }
                EyesBotonTexto("Tu información está segura: así la protegemos", onClick = { uri.openUri("$URL_PORTAL/Privacidad/Seguridad") }, color = EyesColors.Azul)
            }
            Spacer(Modifier.height(8.dp))
        }
    }
}

// ---------------------------------------------------------------------------
// Reportar una falla o duda (C-RS-04)
// ---------------------------------------------------------------------------

@Composable
fun ReportarScreen(
    state: PanelUiState,
    onEnviar: (tipo: String, mensaje: String, alTerminar: () -> Unit) -> Unit,
    onMensajeVisto: () -> Unit,
    onVolver: () -> Unit,
) {
    var tipo by remember { mutableStateOf("FALLA") }
    var mensaje by remember { mutableStateOf("") }
    Box(Modifier.fillMaxSize().background(EyesColors.Fondo)) {
        Column(Modifier.fillMaxSize()) {
            EyesBarraPantalla("Reportar un problema", onVolver)
            Column(
                Modifier.fillMaxSize().verticalScroll(rememberScrollState()).imePadding().navigationBarsPadding().padding(16.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                EyesSelector {
                    EyesSelectorOpcion("Algo no funciona", tipo == "FALLA") { tipo = "FALLA" }
                    EyesSelectorOpcion("Tengo una duda", tipo == "DUDA") { tipo = "DUDA" }
                }
                OutlinedTextField(
                    mensaje, { mensaje = it.take(1000) },
                    label = { Text("Cuéntanos qué pasó") },
                    minLines = 5,
                    supportingText = { Text("${mensaje.length}/1000 · No escribas contraseñas.") },
                    modifier = Modifier.fillMaxWidth()
                )
                Text("Dirección lo revisará y te responderá al correo de tu cuenta.", style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoSecundario)
                EyesBotonPrincipal(
                    "Enviar", onClick = { onEnviar(tipo, mensaje, onVolver) },
                    enabled = mensaje.trim().length >= 10 && !state.enviando, cargando = state.enviando, modifier = Modifier.fillMaxWidth()
                )
            }
        }
        EyesMensaje(state.mensaje, onMensajeVisto)
    }
}
