package com.example.eyesofterapp.composeApp.screens

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.drawscope.scale
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.example.eyesofterapp.composeApp.theme.EyesColors
import com.example.eyesofterapp.composeApp.theme.EyesShapes

/**
 * Botón "Iniciar sesión con Google": blanco con borde gris y la "G" de colores, como pide la
 * guía de marca de Google y como el botón .btn-google del portal web.
 */
@Composable
fun BotonGoogle(onClick: () -> Unit, activo: Boolean = true, modifier: Modifier = Modifier.fillMaxWidth()) {
    OutlinedButton(
        onClick = onClick,
        enabled = activo,
        shape = EyesShapes.Boton,
        border = BorderStroke(1.dp, Color(0xFF747775)),
        colors = ButtonDefaults.outlinedButtonColors(containerColor = Color.White, contentColor = Color(0xFF1F1F1F)),
        modifier = modifier.height(48.dp),
    ) {
        LogoGoogle()
        Spacer(Modifier.width(10.dp))
        Text("Iniciar sesión con Google", style = MaterialTheme.typography.labelLarge, fontWeight = FontWeight.SemiBold)
    }
}

/** Separador "──── o ────" entre el inicio normal y Google (como .separador-o de la web). */
@Composable
fun SeparadorO() {
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
        Box(Modifier.weight(1f).height(1.dp).background(EyesColors.Borde))
        Text("o", style = MaterialTheme.typography.bodySmall, color = EyesColors.TextoSecundario)
        Box(Modifier.weight(1f).height(1.dp).background(EyesColors.Borde))
    }
}


/** Las 4 piezas de la "G" (mismas rutas que _LogoGoogle.cshtml de la web, lienzo de 48). */
private val PIEZAS_G = listOf(
    0xFFEA4335 to "M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z",
    0xFF4285F4 to "M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6c4.51-4.18 7.09-10.36 7.09-17.65z",
    0xFFFBBC05 to "M10.53 28.59c-.48-1.45-.76-2.99-.76-4.59s.27-3.14.76-4.59l-7.98-6.19C.92 16.46 0 20.12 0 24c0 3.88.92 7.54 2.56 10.78l7.97-6.19z",
    0xFF34A853 to "M24 48c6.48 0 11.93-2.13 15.89-5.81l-7.73-6c-2.15 1.45-4.92 2.3-8.16 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z",
)

@Composable
private fun LogoGoogle() {
    // Se convierten una sola vez las rutas SVG a Path de Compose.
    val piezas = remember { PIEZAS_G.map { (color, d) -> Color(color) to PathParser().parsePathString(d).toPath() } }
    Canvas(Modifier.size(20.dp)) {
        scale(size.width / 48f, pivot = androidx.compose.ui.geometry.Offset.Zero) {
            piezas.forEach { (color, ruta) -> drawPath(ruta, color) }
        }
    }
}
