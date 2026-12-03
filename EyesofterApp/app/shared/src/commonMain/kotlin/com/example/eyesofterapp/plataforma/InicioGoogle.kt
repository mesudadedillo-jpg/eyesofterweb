package com.example.eyesofterapp.plataforma

import androidx.compose.runtime.staticCompositionLocalOf

/**
 * "Iniciar sesión con Google" del teléfono. Cada plataforma pide la cuenta a Google a su modo
 * (Android: Credential Manager, en androidApp/InicioGoogleAndroid.kt) y devuelve el "ID token",
 * un comprobante firmado por Google que el servidor revisa en POST /api/login/google.
 * Donde no existe (escritorio, web, iOS por ahora) es null y el botón no aparece.
 */
interface InicioGoogle {
    /**
     * Abre la hoja de cuentas de Google y devuelve el ID token, o null si la persona la cerró.
     * @throws IllegalStateException con un mensaje para la persona si Google no pudo dar la cuenta.
     */
    suspend fun idToken(): String?
}

/**
 * Acción del botón "Iniciar sesión con Google" en LoginScreen. App la arma (pide el token y se lo
 * pasa al AuthViewModel). null = no hay Google en esta plataforma y el botón se oculta.
 */
val LocalAccionGoogle = staticCompositionLocalOf<(() -> Unit)?> { null }
