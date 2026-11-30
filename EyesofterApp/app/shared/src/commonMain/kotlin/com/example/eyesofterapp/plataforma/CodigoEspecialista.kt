package com.example.eyesofterapp.plataforma

import com.example.eyesofterapp.data.network.URL_PORTAL

/**
 * Revisa el texto que leyó la cámara al escanear el QR del especialista.
 *
 * El QR que genera el especialista en el portal lleva una dirección como:
 *     https://eyesofterweb-production.up.railway.app/Pases/Compartir?codigo=K7M2Q9XRT4HW8NBC3PZD6FJYEA
 *
 * Por SEGURIDAD la app solo abre direcciones de NUESTRO portal (URL_PORTAL) y de esa página:
 * un QR pegado por otra persona podría llevar a una página falsa que pida la contraseña.
 * Además, la dirección se vuelve a armar con el código limpio (solo letras y números), así
 * nada extra que traiga el QR llega al navegador.
 *
 * Devuelve la dirección lista para abrir, o null si el QR no es del especialista.
 */
fun urlCompartirDesdeQr(texto: String?, portal: String = URL_PORTAL): String? {
    val limpio = texto?.trim() ?: return null
    val base = portal.trimEnd('/') + "/Pases/Compartir"
    if (!limpio.startsWith("$base?", ignoreCase = true)) return null

    // Toma el valor de "codigo=" aunque venga con otros parámetros.
    val codigo = limpio.substringAfter('?')
        .split('&')
        .firstOrNull { it.startsWith("codigo=", ignoreCase = true) }
        ?.substringAfter('=')
        ?: return null
    // 26 caracteres en base32; se acepta un margen por si cambia el formato.
    if (codigo.length !in 20..40 || !codigo.all { it.isLetterOrDigit() && it.code < 128 }) return null
    return "$base?codigo=${codigo.uppercase()}"
}
