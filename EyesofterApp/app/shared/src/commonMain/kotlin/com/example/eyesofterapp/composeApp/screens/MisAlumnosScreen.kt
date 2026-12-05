package com.example.eyesofterapp.composeApp.screens

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Checkbox
import androidx.compose.material3.CheckboxDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusDirection
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.example.eyesofterapp.composeApp.theme.EyesBarraPantalla
import com.example.eyesofterapp.composeApp.theme.EyesBotonFantasma
import com.example.eyesofterapp.composeApp.theme.EyesBotonPrincipal
import com.example.eyesofterapp.composeApp.theme.EyesBotonTexto
import com.example.eyesofterapp.composeApp.theme.EyesColors
import com.example.eyesofterapp.composeApp.theme.EyesEtiqueta
import com.example.eyesofterapp.composeApp.theme.EyesIcono
import com.example.eyesofterapp.composeApp.theme.EyesIconos
import com.example.eyesofterapp.composeApp.theme.EyesMensaje
import com.example.eyesofterapp.composeApp.theme.EyesOpcion
import com.example.eyesofterapp.composeApp.theme.EyesShapes
import com.example.eyesofterapp.composeApp.theme.EyesTarjeta
import com.example.eyesofterapp.composeApp.theme.EyesVacio
import androidx.compose.ui.draw.clip
import com.example.eyesofterapp.data.model.SolicitudAlumnoDto
import com.example.eyesofterapp.ui.FormAlumno
import com.example.eyesofterapp.ui.MisAlumnosUiState
import com.example.eyesofterapp.ui.MisAlumnosViewModel

/**
 * "Mis alumnos" del tutor: lo que ha dado de alta y en qué va cada solicitud, y el formulario
 * "Dar de alta a un alumno". La escuela revisa cada solicitud antes de que el alumno exista.
 */
@Composable
fun MisAlumnosScreen(
    state: MisAlumnosUiState,
    onAbrirFormulario: () -> Unit,
    onCerrarFormulario: () -> Unit,
    onEditar: (FormAlumno) -> Unit,
    onEnviar: () -> Unit,
    onRefrescar: () -> Unit,
    onMensajeVisto: () -> Unit,
    onVolver: () -> Unit,
) {
    Box(Modifier.fillMaxSize().background(EyesColors.Fondo)) {
        Column(Modifier.fillMaxSize()) {
            EyesBarraPantalla("Mis alumnos", onVolver)
            Column(
                Modifier.fillMaxSize().verticalScroll(rememberScrollState()).imePadding().navigationBarsPadding().padding(16.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(12.dp),
            ) {
                Column(Modifier.fillMaxWidth().widthIn(max = 520.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    if (state.formularioAbierto) {
                        FormularioAlumno(state, onEditar, onEnviar, onCerrarFormulario)
                    } else {
                        EyesBotonPrincipal("Dar de alta a un alumno", onClick = onAbrirFormulario, modifier = Modifier.fillMaxWidth())
                        Text(
                            "La escuela revisa cada solicitud. Cuando la apruebe, verás aquí los resultados de la revisión visual.",
                            style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoSecundario
                        )
                    }

                    EyesEtiqueta("Solicitudes enviadas", EyesColors.TextoTenue)
                    if (state.solicitudes.isEmpty()) {
                        EyesTarjeta(Modifier.fillMaxWidth()) {
                            EyesVacio(
                                EyesIconos.Grupo, "Todavía no das de alta a nadie",
                                if (state.cargando) "Buscando tus solicitudes..." else "Usa el botón de arriba para registrar a tu hijo o hija."
                            )
                        }
                    } else {
                        state.solicitudes.forEach { FilaSolicitud(it) }
                    }
                    if (!state.formularioAbierto && state.error != null) {
                        MensajeErrorAlumno(state.error)
                        EyesBotonFantasma("Volver a intentar", onClick = onRefrescar, modifier = Modifier.fillMaxWidth())
                    }
                }
            }
        }
        EyesMensaje(state.mensaje, onMensajeVisto)
    }
}

@Composable
private fun FormularioAlumno(state: MisAlumnosUiState, onEditar: (FormAlumno) -> Unit, onEnviar: () -> Unit, onCancelar: () -> Unit) {
    val f = state.form
    val foco = LocalFocusManager.current
    val siguiente = KeyboardActions(onNext = { foco.moveFocus(FocusDirection.Down) })
    val colores = OutlinedTextFieldDefaults.colors(
        focusedBorderColor = EyesColors.Azul, unfocusedBorderColor = EyesColors.Borde,
        focusedLabelColor = EyesColors.Azul, unfocusedLabelColor = EyesColors.TextoSecundario,
        cursorColor = EyesColors.Azul, focusedContainerColor = EyesColors.Blanco, unfocusedContainerColor = EyesColors.Blanco
    )

    EyesTarjeta(Modifier.fillMaxWidth()) {
        Text("Dar de alta a un alumno", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold, color = EyesColors.Marino)
        OutlinedTextField(
            value = f.curp,
            // Solo letras y números, en mayúsculas (18 caracteres).
            onValueChange = { onEditar(f.copy(curp = it.filter { c -> c.isLetterOrDigit() }.uppercase().take(18))) },
            label = { Text("CURP del alumno") }, placeholder = { Text("18 letras y números") },
            supportingText = { Text("Con ella se llena sola la fecha de nacimiento.") },
            singleLine = true, shape = EyesShapes.Boton, colors = colores,
            keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Characters, imeAction = ImeAction.Next),
            keyboardActions = siguiente, modifier = Modifier.fillMaxWidth()
        )
        OutlinedTextField(
            value = f.nombre, onValueChange = { onEditar(f.copy(nombre = it.take(80))) },
            label = { Text("Nombre(s) del alumno") }, singleLine = true, shape = EyesShapes.Boton, colors = colores,
            keyboardOptions = KeyboardOptions(imeAction = ImeAction.Next), keyboardActions = siguiente, modifier = Modifier.fillMaxWidth()
        )
        OutlinedTextField(
            value = f.apellidos, onValueChange = { onEditar(f.copy(apellidos = it.take(100))) },
            label = { Text("Apellidos") }, singleLine = true, shape = EyesShapes.Boton, colors = colores,
            keyboardOptions = KeyboardOptions(imeAction = ImeAction.Next), keyboardActions = siguiente, modifier = Modifier.fillMaxWidth()
        )
        OutlinedTextField(
            value = f.fechaNacimiento,
            // Se aceptan solo números y "/" (DD/MM/AAAA = 10 caracteres).
            onValueChange = { onEditar(f.copy(fechaNacimiento = it.filter { c -> c.isDigit() || c == '/' }.take(10))) },
            label = { Text("Fecha de nacimiento") }, placeholder = { Text("DD/MM/AAAA") },
            singleLine = true, shape = EyesShapes.Boton, colors = colores,
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number, imeAction = ImeAction.Done),
            keyboardActions = KeyboardActions(onDone = { foco.clearFocus() }), modifier = Modifier.fillMaxWidth()
        )

        Text("Nivel", style = MaterialTheme.typography.labelLarge, color = EyesColors.Texto)
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            MisAlumnosViewModel.NIVELES.forEach { n ->
                // Al cambiar a secundaria, un grado 4-6 baja a 3 (en secundaria solo hay 1° a 3°).
                EyesOpcion(n, f.nivel == n, onClick = {
                    onEditar(f.copy(nivel = n, grado = if (n == "Secundaria") f.grado.coerceAtMost(3) else f.grado))
                }, modifier = Modifier.weight(1f))
            }
        }
        Text("Grado", style = MaterialTheme.typography.labelLarge, color = EyesColors.Texto)
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            val maximo = if (f.nivel == "Secundaria") 3 else 6
            (1..maximo).forEach { g ->
                EyesOpcion("$g°", f.grado == g, onClick = { onEditar(f.copy(grado = g)) }, modifier = Modifier.weight(1f))
            }
        }
        Text("Grupo", style = MaterialTheme.typography.labelLarge, color = EyesColors.Texto)
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            MisAlumnosViewModel.GRUPOS.forEach { g ->
                EyesOpcion(g, f.grupo == g, onClick = { onEditar(f.copy(grupo = g)) }, modifier = Modifier.weight(1f))
            }
        }

        if (state.planteles.size > 1) {
            Text("Escuela", style = MaterialTheme.typography.labelLarge, color = EyesColors.Texto)
            state.planteles.forEach { p ->
                EyesOpcion(p.nombre, f.plantelId == p.id, onClick = { onEditar(f.copy(plantelId = p.id)) }, modifier = Modifier.fillMaxWidth())
            }
        }

        Row(
            Modifier.fillMaxWidth().toggleable(value = f.usaLentes, role = Role.Checkbox, onValueChange = { onEditar(f.copy(usaLentes = it)) }),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Checkbox(f.usaLentes, onCheckedChange = null, colors = CheckboxDefaults.colors(checkedColor = EyesColors.Azul))
            Spacer(Modifier.padding(start = 4.dp))
            Text("Ya usa lentes", style = MaterialTheme.typography.bodyMedium, color = EyesColors.Texto)
        }

        MensajeErrorAlumno(state.error)
        EyesBotonPrincipal("Enviar a la escuela", onClick = { foco.clearFocus(); onEnviar() }, cargando = state.enviando, modifier = Modifier.fillMaxWidth())
        EyesBotonTexto("Cancelar", onClick = onCancelar, modifier = Modifier.fillMaxWidth())
    }
}

/** Una solicitud: nombre, grado y su estado con ícono + texto (nunca solo color, C-RC-10). */
@Composable
private fun FilaSolicitud(s: SolicitudAlumnoDto) {
    val (icono, texto, fondo, color) = when (s.estado) {
        "Aprobada" -> Estilo(EyesIconos.Bien, "Aprobada", EyesColors.VerdeBg, EyesColors.VerdeFg)
        "Rechazada" -> Estilo(EyesIconos.Urgente, "No aprobada", EyesColors.RojoBg, EyesColors.RojoFg)
        else -> Estilo(EyesIconos.Reloj, "En revisión", EyesColors.AmarilloBg, EyesColors.AmarilloFg)
    }
    EyesTarjeta(Modifier.fillMaxWidth()) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text(s.nombreCompleto, style = MaterialTheme.typography.titleSmall, color = EyesColors.Texto)
                Text(listOf(s.gradoGrupo, s.plantel).filter(String::isNotBlank).joinToString(" · "),
                    style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoSecundario)
            }
            Row(
                Modifier.clip(EyesShapes.Pildora).background(fondo).padding(start = 6.dp, end = 10.dp, top = 3.dp, bottom = 3.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                EyesIcono(icono, null, color, 14.dp)
                Spacer(Modifier.size(4.dp))
                Text(texto, style = MaterialTheme.typography.labelMedium, color = color)
            }
        }
        when (s.estado) {
            "Rechazada" -> s.motivoRechazo?.let {
                Text("Motivo: $it", style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoSecundario)
            }
            "Aprobada" -> Text("Ya está registrado en la escuela.", style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoSecundario)
            else -> Text("La escuela la está revisando. Te avisaremos.", style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoSecundario)
        }
    }
}

private data class Estilo(
    val icono: androidx.compose.ui.graphics.vector.ImageVector,
    val texto: String,
    val fondo: androidx.compose.ui.graphics.Color,
    val color: androidx.compose.ui.graphics.Color,
)

@Composable
private fun MensajeErrorAlumno(texto: String?) {
    if (texto == null) return
    Text(texto, color = EyesColors.RojoBg, style = MaterialTheme.typography.bodyMedium,
        modifier = Modifier.semantics { liveRegion = LiveRegionMode.Polite })
}
