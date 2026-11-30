package com.example.eyesofterapp.composeApp.screens

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.example.eyesofterapp.composeApp.theme.EyesBotonPrincipal
import com.example.eyesofterapp.composeApp.theme.EyesColors
import com.example.eyesofterapp.composeApp.theme.EyesEtiqueta
import com.example.eyesofterapp.composeApp.theme.EyesIcono
import com.example.eyesofterapp.composeApp.theme.EyesIconos
import com.example.eyesofterapp.composeApp.theme.EyesTarjeta
import com.example.eyesofterapp.plataforma.LocalTelefono
import com.example.eyesofterapp.plataforma.urlCompartirDesdeQr
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.launch

/**
 * Tarjeta "Escanear QR del especialista" (reemplaza al pase médico que antes mostraba la app).
 *
 * Cómo funciona:
 *  1. El tutor toca el botón y se abre el lector de QR del teléfono (Android).
 *  2. Si el código es del especialista (urlCompartirDesdeQr lo revisa), se abre esa página del
 *     portal en el navegador: ahí el tutor elige a su alumno y acepta compartir el resultado.
 *     Si no ha iniciado sesión en el navegador, el portal le pide su cuenta (la misma de la app).
 *  3. Si el código no es del especialista, se avisa y NO se abre nada (seguridad).
 *
 * En plataformas sin lector (escritorio, web, iPhone por ahora) se explica que usen la cámara
 * del teléfono: el QR lleva la dirección del portal y cualquier cámara la abre.
 *
 * @param nombreAlumno si se conoce (pantalla del resultado), para personalizar el texto.
 */
@Composable
fun EscanerEspecialista(modifier: Modifier = Modifier, nombreAlumno: String? = null) {
    val telefono = LocalTelefono.current
    val uri = LocalUriHandler.current
    val scope = rememberCoroutineScope()
    var escaneando by remember { mutableStateOf(false) }
    var aviso by remember { mutableStateOf<String?>(null) }

    EyesTarjeta(modifier.fillMaxWidth()) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            EyesIcono(EyesIconos.Qr, null, EyesColors.Azul, 32.dp)
            EyesEtiqueta("En la consulta", EyesColors.Azul)
        }
        Text(
            "¿Estás con el especialista de una clínica asociada?",
            style = MaterialTheme.typography.titleMedium, color = EyesColors.Texto
        )
        Text(
            "Pídele que te muestre su código QR y escanéalo para compartirle el resultado" +
                (nombreAlumno?.let { " de ${it.substringBefore(' ')}" } ?: " de tu hijo") +
                ". Solo se comparte si tú lo aceptas.",
            style = MaterialTheme.typography.bodyMedium, color = EyesColors.TextoSecundario
        )
        if (telefono?.puedeEscanearQr == true) {
            EyesBotonPrincipal(
                "Escanear QR del especialista",
                cargando = escaneando,
                modifier = Modifier.fillMaxWidth(),
                onClick = {
                    aviso = null
                    escaneando = true
                    scope.launch {
                        try {
                            val texto = telefono.escanearQr()
                            if (texto != null) {
                                val url = urlCompartirDesdeQr(texto)
                                if (url != null) uri.openUri(url)
                                else aviso = "Ese código no es de un especialista de EYESOFTER. Escanea el QR que aparece en la pantalla del especialista."
                            }
                        } catch (e: CancellationException) {
                            throw e   // la pantalla se cerró: no es un error que mostrar
                        } catch (e: Exception) {
                            aviso = "No se pudo abrir el lector de QR. Intenta de nuevo o escanéalo con la cámara de tu teléfono."
                        } finally {
                            escaneando = false
                        }
                    }
                }
            )
        } else {
            Text(
                "Escanéalo con la cámara de tu teléfono: se abrirá el portal para que elijas a tu hijo.",
                style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoTenue
            )
        }
        aviso?.let {
            // liveRegion: el lector de pantalla (TalkBack) anuncia el aviso cuando aparece.
            Text(
                it, style = MaterialTheme.typography.bodySmall, color = EyesColors.RojoFg,
                modifier = Modifier.padding(top = 4.dp).semantics { liveRegion = LiveRegionMode.Polite }
            )
        }
    }
}
