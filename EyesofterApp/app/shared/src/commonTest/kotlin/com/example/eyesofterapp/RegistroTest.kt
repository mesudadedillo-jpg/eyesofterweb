package com.example.eyesofterapp

import com.example.eyesofterapp.composeApp.navigation.Screen
import com.example.eyesofterapp.composeApp.navigation.rutaAScreen
import com.example.eyesofterapp.ui.Curp
import com.example.eyesofterapp.ui.FormAlumno
import com.example.eyesofterapp.ui.FormRegistro
import com.example.eyesofterapp.ui.MisAlumnosViewModel
import com.example.eyesofterapp.ui.RegistroViewModel
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNotNull
import kotlin.test.assertNull

/**
 * Reglas del registro de tutores y del alta de alumnos en la app (sin red).
 * Son las mismas que el portal valida en Models/Tutor.cs y Models/Alumno.cs.
 */
class RegistroTest {

    private val valido = FormRegistro(
        nombre = "Rosa", apellidos = "Pérez Gómez", telefono = "7751234567", parentesco = "Madre",
        correo = "rosa@ejemplo.mx", password = "Eyesofter1", confirmar = "Eyesofter1",
        plantelId = 1, aceptaAviso = true,
    )

    @Test
    fun un_formulario_completo_es_valido() { assertNull(RegistroViewModel.validar(valido)) }

    @Test
    fun el_celular_debe_tener_10_digitos() {
        assertNotNull(RegistroViewModel.validar(valido.copy(telefono = "775123456")))
        assertNotNull(RegistroViewModel.validar(valido.copy(telefono = "77512345678")))
    }

    @Test
    fun el_correo_debe_parecer_correo() {
        assertNotNull(RegistroViewModel.validar(valido.copy(correo = "rosa")))
        assertNotNull(RegistroViewModel.validar(valido.copy(correo = "rosa@ejemplo")))
    }

    @Test
    fun hay_que_elegir_escuela_y_aceptar_el_aviso() {
        assertEquals("Elige la escuela de tu hijo o hija.", RegistroViewModel.validar(valido.copy(plantelId = null)))
        assertEquals("Para crear tu cuenta debes aceptar el aviso de privacidad.", RegistroViewModel.validar(valido.copy(aceptaAviso = false)))
    }

    @Test
    fun la_contrasena_sigue_las_reglas_del_portal() {
        assertEquals("Las contraseñas no coinciden.", RegistroViewModel.validar(valido.copy(confirmar = "Otra1234")))
        assertNotNull(RegistroViewModel.validar(valido.copy(password = "sinmayus1", confirmar = "sinmayus1")))
    }

    @Test
    fun el_parentesco_debe_ser_de_la_lista() { assertNotNull(RegistroViewModel.validar(valido.copy(parentesco = "Vecino"))) }

    // ---------- Alta de alumno ----------

    private val hoy = "2026-12-02"
    private val alumno = FormAlumno(curp = "PEXL170325HHGRXSA1", nombre = "Luis", apellidos = "Pérez", fechaNacimiento = "25/03/2017", nivel = "Primaria", grado = 4, grupo = "B", plantelId = 1)

    @Test
    fun un_alumno_completo_es_valido() { assertNull(MisAlumnosViewModel.validar(alumno, hoy)) }

    @Test
    fun la_fecha_se_convierte_a_iso_y_rechaza_fechas_imposibles() {
        assertEquals("2017-03-25", MisAlumnosViewModel.fechaIso("25/03/2017"))
        assertEquals("2016-02-29", MisAlumnosViewModel.fechaIso("29/02/2016"))   // bisiesto
        assertNull(MisAlumnosViewModel.fechaIso("29/02/2017"))
        assertNull(MisAlumnosViewModel.fechaIso("31/04/2017"))
        assertNull(MisAlumnosViewModel.fechaIso("2017-03-25"))
        assertNull(MisAlumnosViewModel.fechaIso("25/3/17"))
    }

    @Test
    fun la_edad_cuenta_si_ya_cumplio_anios() {
        assertEquals(9, MisAlumnosViewModel.edad("2017-03-25", hoy))
        assertEquals(8, MisAlumnosViewModel.edad("2017-12-03", hoy))   // cumple mañana
        assertEquals(9, MisAlumnosViewModel.edad("2017-12-02", hoy))   // cumple hoy
    }

    @Test
    fun la_edad_debe_estar_entre_5_y_17() {
        assertNotNull(MisAlumnosViewModel.validar(alumno.copy(fechaNacimiento = "01/01/2023"), hoy))
        assertNotNull(MisAlumnosViewModel.validar(alumno.copy(fechaNacimiento = "01/01/2005"), hoy))
        assertNotNull(MisAlumnosViewModel.validar(alumno.copy(fechaNacimiento = "01/01/2027"), hoy))
    }

    @Test
    fun en_secundaria_solo_hay_tres_grados() {
        assertEquals("En secundaria el grado solo puede ser 1, 2 o 3.",
            MisAlumnosViewModel.validar(alumno.copy(nivel = "Secundaria", curp = "PEXL130101HHGRXSA1", fechaNacimiento = "01/01/2013"), hoy))
        assertNull(MisAlumnosViewModel.validar(alumno.copy(nivel = "Secundaria", grado = 2, curp = "PEXL130101HHGRXSA1", fechaNacimiento = "01/01/2013"), hoy))
    }

    @Test
    fun la_curp_es_obligatoria_y_con_formato() {
        assertNotNull(MisAlumnosViewModel.validar(alumno.copy(curp = ""), hoy))
        assertNotNull(MisAlumnosViewModel.validar(alumno.copy(curp = "PEXL171325HHGRXSA1"), hoy))   // mes 13
        assertNotNull(MisAlumnosViewModel.validar(alumno.copy(curp = "PEXL170325HZZRXSA1"), hoy))   // entidad inexistente
    }

    @Test
    fun la_fecha_sale_de_la_curp_y_debe_coincidir() {
        assertEquals("2017-03-25", Curp.fechaIso("pexl170325hhgrxsa1"))
        assertEquals("1985-03-10", Curp.fechaIso("GOLA850310MHGMPN02"))
        assertEquals("La fecha de nacimiento no coincide con la CURP.",
            MisAlumnosViewModel.validar(alumno.copy(fechaNacimiento = "26/03/2017"), hoy))
    }

    @Test
    fun el_aviso_de_la_escuela_abre_mis_alumnos() { assertEquals(Screen.MisAlumnos, rutaAScreen("mis-alumnos")) }
}
