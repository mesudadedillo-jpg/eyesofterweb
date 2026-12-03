package com.example.eyesofterapp.composeApp.screens

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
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
import androidx.compose.material3.TextFieldColors
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusDirection
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.em
import com.example.eyesofterapp.composeApp.theme.EyesBarraPantalla
import com.example.eyesofterapp.composeApp.theme.EyesBotonFantasma
import com.example.eyesofterapp.composeApp.theme.EyesBotonPrincipal
import com.example.eyesofterapp.composeApp.theme.EyesBotonTexto
import com.example.eyesofterapp.composeApp.theme.EyesColors
import com.example.eyesofterapp.composeApp.theme.EyesEtiqueta
import com.example.eyesofterapp.composeApp.theme.EyesOpcion
import com.example.eyesofterapp.composeApp.theme.EyesShapes
import com.example.eyesofterapp.composeApp.theme.EyesTarjeta
import com.example.eyesofterapp.data.network.URL_PORTAL
import com.example.eyesofterapp.ui.FormRegistro
import com.example.eyesofterapp.ui.PasoRegistro
import com.example.eyesofterapp.ui.RegistroUiState
import com.example.eyesofterapp.ui.RegistroViewModel

/**
 * "Crear cuenta de tutor" (sin sesión). Tres pasos:
 *  - Datos: nombre, celular, parentesco, escuela, correo y contraseña.
 *  - Código: el de 6 dígitos que llegó al correo, con el botón "Reenviar código".
 *  - Listo: ya puede iniciar sesión.
 * La cuenta SIEMPRE es de tutor: la pantalla no deja elegir rol (el servidor tampoco lo acepta).
 * No sabe nada de red: muestra el estado y avisa con los callbacks.
 */
@Composable
fun RegistroScreen(
    state: RegistroUiState,
    onEditar: (FormRegistro) -> Unit,
    onRegistrar: () -> Unit,
    onVerificar: (codigo: String) -> Unit,
    onReenviar: () -> Unit,
    onCorregirDatos: () -> Unit,
    onReintentarEscuelas: () -> Unit,
    onIrALogin: () -> Unit,
    onVolver: () -> Unit,
) {
    val colores = OutlinedTextFieldDefaults.colors(
        focusedBorderColor = EyesColors.Azul,
        unfocusedBorderColor = EyesColors.Borde,
        focusedLabelColor = EyesColors.Azul,
        unfocusedLabelColor = EyesColors.TextoSecundario,
        cursorColor = EyesColors.Azul,
        focusedContainerColor = EyesColors.Blanco,
        unfocusedContainerColor = EyesColors.Blanco
    )

    Column(Modifier.fillMaxSize().background(EyesColors.Fondo)) {
        EyesBarraPantalla(if (state.paso == PasoRegistro.Datos) "Crear cuenta de tutor" else "Confirma tu correo", onVolver)
        Column(
            Modifier.fillMaxSize().verticalScroll(rememberScrollState()).imePadding().navigationBarsPadding().padding(16.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            EyesTarjeta(Modifier.fillMaxWidth().widthIn(max = 480.dp)) {
                when (state.paso) {
                    PasoRegistro.Datos -> PasoDatos(state, colores, onEditar, onRegistrar, onReintentarEscuelas, onIrALogin)
                    PasoRegistro.Codigo -> PasoCodigo(state, colores, onVerificar, onReenviar, onCorregirDatos)
                    PasoRegistro.Listo -> {
                        Text("¡Tu cuenta está lista!", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold, color = EyesColors.Marino)
                        Text(
                            "Confirmamos tu correo. Inicia sesión y entra a \"Mis alumnos\" para dar de alta a tu hijo o hija. " +
                                "La escuela revisará la solicitud y, cuando la apruebe, verás aquí sus resultados.",
                            style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario
                        )
                        EyesBotonPrincipal("Iniciar sesión", onClick = onIrALogin, modifier = Modifier.fillMaxWidth())
                    }
                }
            }
        }
    }
}

@Composable
private fun PasoDatos(
    state: RegistroUiState,
    colores: TextFieldColors,
    onEditar: (FormRegistro) -> Unit,
    onRegistrar: () -> Unit,
    onReintentarEscuelas: () -> Unit,
    onIrALogin: () -> Unit,
) {
    val f = state.form
    val foco = LocalFocusManager.current
    val uri = LocalUriHandler.current
    var ver by remember { mutableStateOf(false) }
    val transformacion = if (ver) VisualTransformation.None else PasswordVisualTransformation()
    val siguiente = KeyboardActions(onNext = { foco.moveFocus(FocusDirection.Down) })

    Text("Crea tu cuenta", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold, color = EyesColors.Marino)
    Text(
        "Es para madres, padres y tutores. Con ella verás los resultados de la revisión visual de tus hijos. " +
            "El personal de la escuela recibe su cuenta de Dirección.",
        style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario
    )

    EyesEtiqueta("Tus datos", EyesColors.TextoTenue)
    OutlinedTextField(
        value = f.nombre, onValueChange = { onEditar(f.copy(nombre = it.take(80))) },
        label = { Text("Nombre(s)") }, singleLine = true, shape = EyesShapes.Boton, colors = colores,
        keyboardOptions = KeyboardOptions(imeAction = ImeAction.Next), keyboardActions = siguiente,
        modifier = Modifier.fillMaxWidth()
    )
    OutlinedTextField(
        value = f.apellidos, onValueChange = { onEditar(f.copy(apellidos = it.take(100))) },
        label = { Text("Apellidos") }, singleLine = true, shape = EyesShapes.Boton, colors = colores,
        keyboardOptions = KeyboardOptions(imeAction = ImeAction.Next), keyboardActions = siguiente,
        modifier = Modifier.fillMaxWidth()
    )
    OutlinedTextField(
        value = f.telefono, onValueChange = { onEditar(f.copy(telefono = it.filter(Char::isDigit).take(10))) },
        label = { Text("Celular (10 dígitos)") }, singleLine = true, shape = EyesShapes.Boton, colors = colores,
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Phone, imeAction = ImeAction.Next), keyboardActions = siguiente,
        modifier = Modifier.fillMaxWidth()
    )

    Text("¿Qué eres del alumno?", style = MaterialTheme.typography.labelLarge, color = EyesColors.Texto)
    // 6 opciones en 2 filas de 3: cada píldora mide al menos 48 dp de alto (fácil de tocar).
    RegistroViewModel.PARENTESCOS.chunked(3).forEach { fila ->
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            fila.forEach { p ->
                EyesOpcion(p, seleccionada = f.parentesco == p, onClick = { onEditar(f.copy(parentesco = p)) }, modifier = Modifier.weight(1f))
            }
        }
    }

    EyesEtiqueta("Escuela de tu hijo o hija", EyesColors.TextoTenue)
    when {
        state.cargandoPlanteles -> Text("Cargando escuelas...", style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario)
        state.planteles.isEmpty() -> EyesBotonFantasma("Volver a cargar las escuelas", onClick = onReintentarEscuelas, modifier = Modifier.fillMaxWidth())
        else -> state.planteles.forEach { p ->
            EyesOpcion(p.nombre, seleccionada = f.plantelId == p.id, onClick = { onEditar(f.copy(plantelId = p.id)) }, modifier = Modifier.fillMaxWidth())
        }
    }

    EyesEtiqueta("Tu acceso", EyesColors.TextoTenue)
    OutlinedTextField(
        value = f.correo, onValueChange = { onEditar(f.copy(correo = it.trim().take(120))) },
        label = { Text("Correo electrónico") },
        supportingText = { Text("Te enviaremos un código para confirmarlo.") },
        singleLine = true, shape = EyesShapes.Boton, colors = colores,
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Email, imeAction = ImeAction.Next), keyboardActions = siguiente,
        modifier = Modifier.fillMaxWidth()
    )
    OutlinedTextField(
        value = f.password, onValueChange = { onEditar(f.copy(password = it.take(64))) },
        label = { Text("Contraseña") },
        supportingText = { Text("Mínimo 8 caracteres, con mayúscula, minúscula y número.") },
        singleLine = true, visualTransformation = transformacion,
        trailingIcon = { EyesBotonTexto(if (ver) "Ocultar" else "Mostrar", onClick = { ver = !ver }, color = EyesColors.Azul) },
        shape = EyesShapes.Boton, colors = colores,
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password, imeAction = ImeAction.Next), keyboardActions = siguiente,
        modifier = Modifier.fillMaxWidth()
    )
    OutlinedTextField(
        value = f.confirmar, onValueChange = { onEditar(f.copy(confirmar = it.take(64))) },
        label = { Text("Confirmar contraseña") }, singleLine = true, visualTransformation = transformacion,
        shape = EyesShapes.Boton, colors = colores,
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Password, imeAction = ImeAction.Done),
        keyboardActions = KeyboardActions(onDone = { foco.clearFocus() }),
        modifier = Modifier.fillMaxWidth()
    )

    // Aviso de privacidad (C-RC-08): toda la fila se puede tocar y TalkBack la lee como casilla.
    Row(
        Modifier.fillMaxWidth().toggleable(value = f.aceptaAviso, role = Role.Checkbox, onValueChange = { onEditar(f.copy(aceptaAviso = it)) }),
        verticalAlignment = Alignment.CenterVertically
    ) {
        Checkbox(f.aceptaAviso, onCheckedChange = null, colors = CheckboxDefaults.colors(checkedColor = EyesColors.Azul))
        Spacer(Modifier.padding(start = 4.dp))
        Text("Leí y acepto el aviso de privacidad.", style = MaterialTheme.typography.bodyMedium, color = EyesColors.Texto)
    }
    EyesBotonTexto("Leer el aviso de privacidad", onClick = { uri.openUri("$URL_PORTAL/Privacidad/Aviso") }, color = EyesColors.Azul)

    MensajeError(state.error)
    EyesBotonPrincipal(
        "Crear cuenta", onClick = { foco.clearFocus(); onRegistrar() },
        cargando = state.enviando, modifier = Modifier.fillMaxWidth()
    )
    EyesBotonTexto("Ya tengo cuenta: iniciar sesión", onClick = onIrALogin, modifier = Modifier.fillMaxWidth())
}

@Composable
private fun PasoCodigo(
    state: RegistroUiState,
    colores: TextFieldColors,
    onVerificar: (String) -> Unit,
    onReenviar: () -> Unit,
    onCorregirDatos: () -> Unit,
) {
    val foco = LocalFocusManager.current
    var codigo by remember { mutableStateOf("") }

    Text("Escribe el código de tu correo", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold, color = EyesColors.Marino)
    Text(
        state.aviso ?: "Te enviamos un código de 6 dígitos a ${state.form.correo}.",
        style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario
    )
    Text("Vence en 15 minutos. Si no llega, revisa la carpeta de spam.", style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoTenue)
    OutlinedTextField(
        value = codigo,
        onValueChange = { codigo = it.filter(Char::isDigit).take(6) },
        label = { Text("Código de 6 dígitos") },
        singleLine = true,
        textStyle = MaterialTheme.typography.titleLarge.copy(letterSpacing = 0.3.em, textAlign = TextAlign.Center),
        shape = EyesShapes.Boton,
        colors = colores,
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword, imeAction = ImeAction.Done),
        keyboardActions = KeyboardActions(onDone = { foco.clearFocus(); onVerificar(codigo) }),
        modifier = Modifier.fillMaxWidth()
    )
    MensajeError(state.error)
    EyesBotonPrincipal(
        "Confirmar correo", onClick = { foco.clearFocus(); onVerificar(codigo) },
        enabled = codigo.length == 6, cargando = state.enviando, modifier = Modifier.fillMaxWidth()
    )
    // "Reenviar código": deshabilitado mientras corre la cuenta regresiva de 1 minuto.
    EyesBotonFantasma(
        if (state.reenviarEn > 0) "Reenviar código en ${state.reenviarEn} s" else "Reenviar código",
        onClick = onReenviar, enabled = state.reenviarEn == 0 && !state.enviando,
        modifier = Modifier.fillMaxWidth()
    )
    EyesBotonTexto("Escribí mal mi correo: corregir datos", onClick = onCorregirDatos, modifier = Modifier.fillMaxWidth())
}

@Composable
private fun MensajeError(texto: String?) {
    if (texto == null) return
    Text(
        texto,
        color = EyesColors.RojoBg,
        style = MaterialTheme.typography.bodyMedium,
        modifier = Modifier.semantics { liveRegion = LiveRegionMode.Polite }
    )
}
