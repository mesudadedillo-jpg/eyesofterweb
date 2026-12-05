package com.example.eyesofterapp.ui

/**
 * CURP (Clave Única de Registro de Población): la identidad del alumno en las tres plataformas.
 * Mismas reglas que el portal (Validation/Curp.cs), el servidor (repos/AltaAlumnos.kt) y el
 * escritorio (registro/Curp.java).
 */
object Curp {
    private val FORMATO = Regex(
        "^[A-Z][AEIOUX][A-Z]{2}\\d{2}(0[1-9]|1[0-2])(0[1-9]|[12]\\d|3[01])[HMX]" +
            "(AS|BC|BS|CC|CL|CM|CS|CH|DF|DG|GT|GR|HG|JC|MC|MN|MS|NT|NL|OC|PL|QT|QR|SP|SL|SR|TC|TS|TL|VZ|YN|ZS|NE)" +
            "[B-DF-HJ-NP-TV-Z]{3}[A-Z\\d]\\d$"
    )

    fun normalizar(curp: String): String = curp.trim().uppercase()
    fun esValida(curp: String): Boolean = FORMATO.matches(normalizar(curp))

    /** Fecha que trae la CURP como "AAAA-MM-DD" (el carácter 17 dice el siglo), o null. */
    fun fechaIso(curp: String): String? {
        val c = normalizar(curp)
        if (!esValida(c)) return null
        val siglo = if (c[16].isDigit()) 1900 else 2000
        val iso = "${siglo + c.substring(4, 6).toInt()}-${c.substring(6, 8)}-${c.substring(8, 10)}"
        // Descarta fechas que no existen (p. ej. 31 de febrero).
        val (y, m, d) = iso.split("-")
        return iso.takeIf { MisAlumnosViewModel.fechaIso("$d/$m/$y") == iso }
    }
}
