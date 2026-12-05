package com.example.eyesofterapp.composeApp.screens

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import com.example.eyesofterapp.composeApp.theme.EyesBarraPantalla
import com.example.eyesofterapp.composeApp.theme.EyesBarraSuperior
import com.example.eyesofterapp.composeApp.theme.EyesBotonFantasma
import com.example.eyesofterapp.composeApp.theme.EyesBotonPrincipal
import com.example.eyesofterapp.composeApp.theme.EyesBotonTexto
import com.example.eyesofterapp.composeApp.theme.EyesColors
import com.example.eyesofterapp.composeApp.theme.EyesEtiqueta
import com.example.eyesofterapp.composeApp.theme.EyesMensaje
import com.example.eyesofterapp.composeApp.theme.EyesTarjeta
import com.example.eyesofterapp.composeApp.theme.EyesTarjetaAcento
import com.example.eyesofterapp.composeApp.theme.aparecer
import com.example.eyesofterapp.data.model.AccesoHijoDto
import com.example.eyesofterapp.domain.model.Session
import com.example.eyesofterapp.ui.PanelUiState

/**
 * "¿Quién va a entrar?" — el tutor comparte su cuenta con uno o más hijos (padres más estrictos:
 * el niño no tiene cuenta propia ni correo). Para volver al tutor hay que cerrar sesión.
 */
@Composable
fun ElegirPerfilScreen(
    sesionTutor: Session,
    cargando: Boolean,
    error: String?,
    onElegir: (alumnoId: Int?) -> Unit,
    onCancelar: () -> Unit,
) {
    Box(Modifier.fillMaxSize().background(EyesColors.Fondo)) {
        Column(Modifier.fillMaxSize()) {
            EyesBarraSuperior("Cancelar", onCancelar)
            Column(
                Modifier.fillMaxSize().verticalScroll(rememberScrollState()).navigationBarsPadding().padding(20.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
            ) {
                Column(Modifier.widthIn(max = 520.dp).fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    Text("¿Quién va a entrar?", style = MaterialTheme.typography.headlineSmall, color = EyesColors.Texto,
                        modifier = Modifier.semantics { heading() })
                    Text("Esta cuenta la comparten tú y tus hijos. Toca quién va a usar la app.",
                        style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario)

                    OpcionPerfil(
                        titulo = "Yo, ${sesionTutor.user.fullName.substringBefore(' ')}",
                        detalle = "Tutor · ves los resultados de todos tus hijos y recibes los avisos.",
                        etiqueta = "Tutor",
                        enabled = !cargando,
                        indice = 0,
                    ) { onElegir(null) }
                    sesionTutor.user.perfiles.forEachIndexed { i, hijo ->
                        OpcionPerfil(
                            titulo = hijo.nombre,
                            detalle = listOf(hijo.grado, "Solo ve sus propios resultados.").filter { it.isNotBlank() }.joinToString(" · "),
                            etiqueta = "Alumno",
                            enabled = !cargando,
                            indice = i + 1,
                        ) { onElegir(hijo.alumnoId) }
                    }
                    if (cargando) Text("Entrando…", color = EyesColors.TextoSecundario)
                    error?.let { Text(it, color = EyesColors.RojoBg, style = MaterialTheme.typography.bodyMedium) }
                    Text(
                        "Para cambiar de perfil después, cierra sesión y vuelve a entrar.",
                        style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoTenue,
                    )
                }
            }
        }
    }
}

@Composable
private fun OpcionPerfil(titulo: String, detalle: String, etiqueta: String, enabled: Boolean, indice: Int, onClick: () -> Unit) {
    EyesTarjeta(Modifier.fillMaxWidth().aparecer(indice), onClick = if (enabled) onClick else null) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(titulo, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold, color = EyesColors.Texto,
                modifier = Modifier.weight(1f))
            EyesEtiqueta(etiqueta)
        }
        Text(detalle, style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario)
    }
}

/**
 * Acceso de mis hijos (tutor). A un menor nunca se le pide correo ni teléfono. Tres formas:
 * no entra, entra con la cuenta del tutor (se elige al iniciar sesión) o tiene su propia cuenta
 * con usuario y contraseña que crea el tutor aquí mismo.
 */
@Composable
fun AccesoHijosScreen(
    state: PanelUiState,
    onCargar: () -> Unit,
    onCompartir: (alumnoId: Int, activar: Boolean) -> Unit,
    onCrearCuenta: (alumnoId: Int, usuario: String, password: String, alTerminar: () -> Unit) -> Unit,
    onPassword: (alumnoId: Int, password: String, alTerminar: () -> Unit) -> Unit,
    onQuitarCuenta: (alumnoId: Int) -> Unit,
    onMensajeVisto: () -> Unit,
    onVolver: () -> Unit,
) {
    LaunchedEffect(Unit) { onCargar() }
    Box(Modifier.fillMaxSize().background(EyesColors.Fondo)) {
        Column(Modifier.fillMaxSize()) {
            EyesBarraPantalla("Acceso de mis hijos", onVolver)
            Column(
                Modifier.fillMaxSize().verticalScroll(rememberScrollState()).imePadding().navigationBarsPadding().padding(16.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                EyesTarjetaAcento(EyesColors.Celeste100, Modifier.fillMaxWidth()) {
                    Text("A tus hijos nunca se les pide correo ni teléfono.", fontWeight = FontWeight.SemiBold, color = EyesColors.Texto)
                    Text(
                        "• Con tu cuenta: al iniciar sesión eliges si entras tú o tu hijo.\n" +
                            "• Su propia cuenta: entra con un usuario y contraseña que pones tú.\n" +
                            "• Si no eliges nada, solo tú ves sus resultados.",
                        style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario,
                    )
                }
                val hijos = state.accesoHijos
                when {
                    hijos == null && state.error != null -> Text(state.error, color = EyesColors.RojoBg)
                    hijos == null -> Text("Cargando…", color = EyesColors.TextoSecundario)
                    hijos.isEmpty() -> Text("Aún no tienes alumnos registrados. La escuela los vincula a tu cuenta.", color = EyesColors.TextoSecundario)
                    else -> hijos.forEachIndexed { i, h ->
                        TarjetaAccesoHijo(h, state.enviando, i, onCompartir, onCrearCuenta, onPassword, onQuitarCuenta)
                    }
                }
            }
        }
        EyesMensaje(state.mensaje, onMensajeVisto)
    }
}

@Composable
private fun TarjetaAccesoHijo(
    h: AccesoHijoDto,
    enviando: Boolean,
    indice: Int,
    onCompartir: (Int, Boolean) -> Unit,
    onCrearCuenta: (Int, String, String, () -> Unit) -> Unit,
    onPassword: (Int, String, () -> Unit) -> Unit,
    onQuitarCuenta: (Int) -> Unit,
) {
    val nombre = h.nombre.substringBefore(' ')
    var formulario by rememberSaveable(h.alumnoId) { mutableStateOf(false) }
    var confirmarQuitar by remember { mutableStateOf(false) }
    EyesTarjeta(Modifier.fillMaxWidth().aparecer(indice)) {
        Text(h.nombre, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold, color = EyesColors.Texto)
        if (h.grado.isNotBlank()) Text(h.grado, style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoTenue)
        EyesEtiqueta(
            when {
                h.usuarioPropio != null -> "Tiene su propia cuenta"
                h.conCuentaTutor -> "Entra con tu cuenta"
                else -> "No entra a la app"
            },
            color = if (h.usuarioPropio != null || h.conCuentaTutor) EyesColors.VerdeBg else EyesColors.Gris,
        )

        if (h.usuarioPropio != null) {
            Text("Entra con el usuario «${h.usuarioPropio}» y su contraseña. Si la olvida, ponle una nueva.",
                style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario)
            if (formulario) {
                FormularioCuenta(usuarioInicial = null, textoBoton = "Guardar contraseña", enviando = enviando,
                    onCancelar = { formulario = false }) { _, pass -> onPassword(h.alumnoId, pass) { formulario = false } }
            } else {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    EyesBotonFantasma("Contraseña nueva", onClick = { formulario = true }, enabled = !enviando, modifier = Modifier.weight(1f))
                    EyesBotonTexto("Quitar su cuenta", onClick = { confirmarQuitar = true }, enabled = !enviando, color = EyesColors.RojoBg)
                }
            }
        } else {
            if (h.conCuentaTutor) {
                Text("Al iniciar sesión con tu correo aparece «Entrar como $nombre».",
                    style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario)
            }
            EyesBotonFantasma(
                if (h.conCuentaTutor) "Ya no entra con mi cuenta" else "Que entre con mi cuenta",
                onClick = { onCompartir(h.alumnoId, !h.conCuentaTutor) }, enabled = !enviando, modifier = Modifier.fillMaxWidth(),
            )
            if (formulario) {
                FormularioCuenta(usuarioInicial = h.sugerencia, textoBoton = "Crear cuenta de $nombre", enviando = enviando,
                    onCancelar = { formulario = false }) { usuario, pass -> onCrearCuenta(h.alumnoId, usuario, pass) { formulario = false } }
            } else {
                EyesBotonTexto("Darle su propia cuenta", onClick = { formulario = true }, enabled = !enviando)
            }
        }
    }
    if (confirmarQuitar) {
        AlertDialog(
            onDismissRequest = { confirmarQuitar = false },
            title = { Text("¿Quitar la cuenta de $nombre?") },
            text = { Text("Ya no podrá entrar con su usuario. Sus resultados se conservan.") },
            confirmButton = { EyesBotonTexto("Quitar", onClick = { confirmarQuitar = false; onQuitarCuenta(h.alumnoId) }, color = EyesColors.RojoBg) },
            dismissButton = { EyesBotonTexto("Cancelar", onClick = { confirmarQuitar = false }) },
        )
    }
}

private val FORMATO_USUARIO = Regex("^[a-z0-9][a-z0-9._-]{3,29}$")

/** Usuario (si [usuarioInicial] no es null) y contraseña. Mismas reglas que el servidor. */
@Composable
private fun FormularioCuenta(
    usuarioInicial: String?,
    textoBoton: String,
    enviando: Boolean,
    onCancelar: () -> Unit,
    onEnviar: (usuario: String, password: String) -> Unit,
) {
    var usuario by rememberSaveable { mutableStateOf(usuarioInicial.orEmpty()) }
    var password by remember { mutableStateOf("") }
    val pideUsuario = usuarioInicial != null
    val usuarioOk = !pideUsuario || FORMATO_USUARIO.matches(usuario.trim().lowercase())
    val passwordOk = password.length >= 8 && password.any(Char::isUpperCase) && password.any(Char::isLowerCase) && password.any(Char::isDigit)
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        if (pideUsuario) {
            OutlinedTextField(
                usuario, { usuario = it.take(30).lowercase().filter { c -> !c.isWhitespace() } },
                label = { Text("Usuario") },
                singleLine = true,
                isError = usuario.isNotEmpty() && !usuarioOk,
                supportingText = { Text("Sin correo: letras sin acentos, números, punto o guion (4 a 30).") },
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Ascii),
                modifier = Modifier.fillMaxWidth(),
            )
        }
        OutlinedTextField(
            password, { password = it.take(64) },
            label = { Text(if (pideUsuario) "Contraseña" else "Contraseña nueva") },
            singleLine = true,
            visualTransformation = PasswordVisualTransformation(),
            supportingText = { Text("8 o más, con mayúscula, minúscula y número.") },
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password),
            modifier = Modifier.fillMaxWidth(),
        )
        EyesBotonPrincipal(textoBoton, onClick = { onEnviar(usuario, password) }, enabled = usuarioOk && passwordOk && !enviando,
            cargando = enviando, modifier = Modifier.fillMaxWidth())
        EyesBotonTexto("Cancelar", onClick = onCancelar)
    }
}
