package com.example.eyesofterapp.ui

import com.example.eyesofterapp.data.model.PlantelDto
import com.example.eyesofterapp.data.model.SolicitudAlumnoDto
import com.example.eyesofterapp.data.model.SolicitudAlumnoEntradaDto
import com.example.eyesofterapp.data.model.fechaMx
import com.example.eyesofterapp.data.network.EyesApi
import com.example.eyesofterapp.data.network.ResultadoRed
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

/** Lo que el tutor escribe para dar de alta a un alumno. */
data class FormAlumno(
    /** CURP del alumno: al escribirla se llena sola la fecha de nacimiento. */
    val curp: String = "",
    val nombre: String = "",
    val apellidos: String = "",
    /** Como la escribe la persona: "DD/MM/AAAA". */
    val fechaNacimiento: String = "",
    val nivel: String = "Primaria",
    val grado: Int = 1,
    val grupo: String = "A",
    val usaLentes: Boolean = false,
    val plantelId: Int? = null,
)

data class MisAlumnosUiState(
    val solicitudes: List<SolicitudAlumnoDto> = emptyList(),
    val planteles: List<PlantelDto> = emptyList(),
    val cargando: Boolean = false,
    /** true = se ve el formulario "Dar de alta a un alumno". */
    val formularioAbierto: Boolean = false,
    val form: FormAlumno = FormAlumno(),
    val enviando: Boolean = false,
    val error: String? = null,
    /** Aviso corto (se va solo), p. ej. "Enviamos la solicitud a la escuela". */
    val mensaje: String? = null,
)

/**
 * "Mis alumnos" del tutor (con sesión).
 *
 * El tutor da de alta a su alumno, pero NO se crea directo: el servidor guarda una SOLICITUD que
 * Dirección de esa escuela revisa en el portal (Solicitudes de alumnos). Mientras tanto se ve como
 * "En revisión"; al aprobarla, el alumno aparece en la escuela y sus resultados llegan a la app.
 * Así ningún dato de un menor entra a la escuela sin que el personal lo confirme (C-RC-06).
 */
class MisAlumnosViewModel(
    private val api: EyesApi,
    private val scope: CoroutineScope,
) {
    private val _state = MutableStateFlow(MisAlumnosUiState())
    val state: StateFlow<MisAlumnosUiState> = _state.asStateFlow()

    init {
        refrescar()
        // Cada 15 s se vuelve a consultar en silencio: si Dirección aprueba la solicitud en el
        // portal, el alumno pasa de "En revisión" a aprobado sin que el tutor tenga que recargar.
        // No se consulta mientras el tutor llena el formulario. Termina al cancelar el scope (cerrar sesión).
        scope.launch {
            while (isActive) {
                delay(15_000)
                if (!_state.value.formularioAbierto) refrescar(silencioso = true)
            }
        }
    }

    fun refrescar(silencioso: Boolean = false) {
        scope.launch {
            if (!silencioso) _state.update { it.copy(cargando = true) }
            val solicitudes = api.solicitudesAlumno()
            val planteles = if (_state.value.planteles.isEmpty()) api.planteles() else null
            _state.update { s ->
                var nuevo = s.copy(cargando = false)
                if (solicitudes is ResultadoRed.Exito) nuevo = nuevo.copy(solicitudes = solicitudes.data)
                else if (!silencioso) nuevo = nuevo.copy(error = solicitudes.aMensajeUsuario()) // en silencio no se molesta con errores de red
                if (planteles is ResultadoRed.Exito) {
                    val unica = planteles.data.singleOrNull()?.id
                    nuevo = nuevo.copy(planteles = planteles.data, form = nuevo.form.copy(plantelId = nuevo.form.plantelId ?: unica))
                }
                nuevo
            }
        }
    }

    fun abrirFormulario() = _state.update { it.copy(formularioAbierto = true, error = null) }
    fun cerrarFormulario() = _state.update { it.copy(formularioAbierto = false, error = null) }
    fun editar(form: FormAlumno) = _state.update { s ->
        // La CURP trae la fecha de nacimiento: al terminar de escribirla, se llena sola.
        val fecha = Curp.fechaIso(form.curp)?.takeIf { form.curp != s.form.curp }
            ?.split("-")?.let { (y, m, d) -> "$d/$m/$y" }
        s.copy(form = if (fecha != null) form.copy(fechaNacimiento = fecha) else form, error = null)
    }

    fun enviar() {
        val f = _state.value.form
        val problema = validar(f, fechaMx())
        if (problema != null) {
            _state.update { it.copy(error = problema) }
            return
        }
        if (_state.value.enviando) return
        scope.launch {
            _state.update { it.copy(enviando = true, error = null) }
            val datos = SolicitudAlumnoEntradaDto(
                plantelId = f.plantelId!!, nombre = f.nombre.trim(), apellidos = f.apellidos.trim(),
                fechaNacimiento = fechaIso(f.fechaNacimiento)!!, nivel = f.nivel, grado = f.grado,
                grupo = f.grupo, usaLentes = f.usaLentes, curp = Curp.normalizar(f.curp),
            )
            when (val r = api.solicitarAltaAlumno(datos)) {
                is ResultadoRed.Exito -> _state.update {
                    it.copy(
                        enviando = false, formularioAbierto = false,
                        solicitudes = listOf(r.data) + it.solicitudes,
                        // Se limpia para el siguiente hermano, pero se conserva la escuela.
                        form = FormAlumno(plantelId = f.plantelId),
                        mensaje = "Listo: enviamos la solicitud a la escuela. Te avisaremos cuando la revisen.",
                    )
                }
                else -> _state.update { it.copy(enviando = false, error = r.aMensajeUsuario()) }
            }
        }
    }

    fun mensajeVisto() = _state.update { it.copy(mensaje = null) }

    fun cerrar() = scope.cancel()

    companion object {
        val NIVELES = listOf("Primaria", "Secundaria")
        val GRUPOS = listOf("A", "B", "C", "D", "E", "F")

        /** "25/03/2016" → "2016-03-25"; null si no es una fecha real. */
        fun fechaIso(texto: String): String? {
            val p = texto.trim().split("/")
            if (p.size != 3) return null
            val d = p[0].toIntOrNull() ?: return null
            val m = p[1].toIntOrNull() ?: return null
            val y = p[2].toIntOrNull() ?: return null
            if (p[2].length != 4 || m !in 1..12 || d < 1) return null
            val bisiesto = (y % 4 == 0 && y % 100 != 0) || y % 400 == 0
            val diasMes = listOf(31, if (bisiesto) 29 else 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31)[m - 1]
            if (d > diasMes) return null
            return "$y-${m.toString().padStart(2, '0')}-${d.toString().padStart(2, '0')}"
        }

        /** Años cumplidos el día [hoy] ("AAAA-MM-DD") por alguien nacido en [nacimiento] ("AAAA-MM-DD"). */
        fun edad(nacimiento: String, hoy: String): Int {
            val (ny, nm, nd) = nacimiento.split("-").map(String::toInt)
            val (hy, hm, hd) = hoy.split("-").map(String::toInt)
            var anios = hy - ny
            if (hm < nm || (hm == nm && hd < nd)) anios--
            return anios
        }

        /**
         * Mismas reglas que Models/Alumno.cs del portal (el servidor vuelve a validar).
         * [hoy] se recibe de fuera para poder probarlo con una fecha fija.
         */
        fun validar(f: FormAlumno, hoy: String): String? {
            val iso = fechaIso(f.fechaNacimiento)
            val deCurp = Curp.fechaIso(f.curp)
            return when {
                f.curp.isBlank() -> "Escribe la CURP del alumno (18 letras y números). Viene en su acta de nacimiento."
                !Curp.esValida(f.curp) -> "Revisa la CURP: debe tener 18 caracteres, por ejemplo GOLA150310MHGRPNA4."
                f.nombre.trim().length !in 2..80 -> "Escribe el nombre del alumno (de 2 a 80 letras)."
                f.apellidos.trim().length !in 2..100 -> "Escribe los apellidos del alumno (de 2 a 100 letras)."
                iso == null -> "Escribe la fecha de nacimiento como DD/MM/AAAA, por ejemplo 25/03/2016."
                iso > hoy -> "La fecha de nacimiento no puede ser en el futuro."
                deCurp != null && deCurp != iso -> "La fecha de nacimiento no coincide con la CURP."
                edad(iso, hoy) !in 5..17 -> "La edad del alumno debe estar entre 5 y 17 años."
                f.nivel !in NIVELES -> "Elige primaria o secundaria."
                f.grado !in 1..6 -> "El grado debe estar entre 1 y 6."
                f.nivel == "Secundaria" && f.grado > 3 -> "En secundaria el grado solo puede ser 1, 2 o 3."
                f.grupo !in GRUPOS -> "El grupo debe ser una letra de la A a la F."
                f.plantelId == null -> "Elige la escuela del alumno."
                else -> null
            }
        }
    }
}
