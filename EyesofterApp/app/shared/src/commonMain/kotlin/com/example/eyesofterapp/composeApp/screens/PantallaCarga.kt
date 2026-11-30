package com.example.eyesofterapp.composeApp.screens

import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.width
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.scale
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.example.eyesofterapp.composeApp.theme.EyesColors
import com.example.eyesofterapp.composeApp.theme.EyesLogo

/**
 * Pantalla de carga de la app: fondo marino (el mismo color de la barra superior y del ícono),
 * el logotipo oficial con un "latido" suave y una barra de progreso.
 *
 * Se muestra al abrir la app mientras se revisa si hay una versión nueva (máximo unos segundos:
 * si no hay internet, se deja entrar igual). Así no aparece el login un instante y luego la
 * pantalla de "Actualiza la app".
 *
 * Para lectores de pantalla, toda la pantalla se anuncia como "Cargando EYESOFTER".
 */
@Composable
fun PantallaCarga(texto: String = "Cargando…") {
    val latido = rememberInfiniteTransition(label = "latido")
    val escala by latido.animateFloat(
        initialValue = 1f, targetValue = 1.05f,
        animationSpec = infiniteRepeatable(tween(800, easing = FastOutSlowInEasing), RepeatMode.Reverse),
        label = "escala"
    )
    val opacidad by latido.animateFloat(
        initialValue = 1f, targetValue = .8f,
        animationSpec = infiniteRepeatable(tween(800, easing = FastOutSlowInEasing), RepeatMode.Reverse),
        label = "opacidad"
    )
    Box(
        Modifier.fillMaxSize().background(EyesColors.Marino).semantics { contentDescription = "Cargando EYESOFTER" },
        contentAlignment = Alignment.Center
    ) {
        Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(24.dp)) {
            EyesLogo(width = 180.dp, color = EyesColors.Blanco, modifier = Modifier.scale(escala).alpha(opacidad))
            LinearProgressIndicator(
                modifier = Modifier.width(160.dp),
                color = EyesColors.Blanco,
                trackColor = EyesColors.Blanco.copy(alpha = .2f)
            )
            Text(texto, style = MaterialTheme.typography.bodyMedium, color = EyesColors.Blanco.copy(alpha = .8f))
        }
    }
}
