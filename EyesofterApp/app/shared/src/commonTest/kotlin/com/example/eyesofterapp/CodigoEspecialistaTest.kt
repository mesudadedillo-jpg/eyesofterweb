package com.example.eyesofterapp

import com.example.eyesofterapp.plataforma.urlCompartirDesdeQr
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull

/** Pruebas de la validación del QR del especialista (solo se abren direcciones de nuestro portal). */
class CodigoEspecialistaTest {
    private val portal = "https://portal.ejemplo.mx"
    private val codigo = "K7M2Q9XRT4HW8NBC3PZD6FJYEA"

    @Test
    fun aceptaElQrDelPortal() {
        assertEquals("$portal/Pases/Compartir?codigo=$codigo", urlCompartirDesdeQr("$portal/Pases/Compartir?codigo=$codigo", portal))
    }

    @Test
    fun normalizaMayusculasYQuitaParametrosExtra() {
        assertEquals(
            "$portal/Pases/Compartir?codigo=$codigo",
            urlCompartirDesdeQr("  $portal/pases/compartir?x=1&codigo=${codigo.lowercase()}&y=2  ", portal)
        )
    }

    @Test
    fun rechazaOtroSitio() {
        assertNull(urlCompartirDesdeQr("https://sitio-falso.com/Pases/Compartir?codigo=$codigo", portal))
        // Un dominio que solo EMPIEZA igual que el nuestro tampoco sirve.
        assertNull(urlCompartirDesdeQr("$portal.falso.com/Pases/Compartir?codigo=$codigo", portal))
    }

    @Test
    fun rechazaOtraPaginaDelPortal() {
        assertNull(urlCompartirDesdeQr("$portal/Cuenta/Login?codigo=$codigo", portal))
    }

    @Test
    fun rechazaCodigosRaros() {
        assertNull(urlCompartirDesdeQr("$portal/Pases/Compartir?codigo=ABC", portal))
        assertNull(urlCompartirDesdeQr("$portal/Pases/Compartir?codigo=$codigo%22%3E", portal))
        assertNull(urlCompartirDesdeQr("$portal/Pases/Compartir", portal))
        assertNull(urlCompartirDesdeQr(null, portal))
        assertNull(urlCompartirDesdeQr("texto cualquiera", portal))
    }
}
