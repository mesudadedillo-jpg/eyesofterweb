package com.example.eyesofterapp.data.network

import com.example.eyesofterapp.data.model.AceptarConsentimientoDto
import com.example.eyesofterapp.data.model.AccesoHijoDto
import com.example.eyesofterapp.data.model.CambiarAccesoHijoDto
import com.example.eyesofterapp.data.model.CuentaHijoDto
import com.example.eyesofterapp.data.model.CodigoEnviadoDto
import com.example.eyesofterapp.data.model.CorreoDto
import com.example.eyesofterapp.data.model.MensajeDto
import com.example.eyesofterapp.data.model.PlantelDto
import com.example.eyesofterapp.data.model.RegistroTutorDto
import com.example.eyesofterapp.data.model.SolicitudAlumnoDto
import com.example.eyesofterapp.data.model.SolicitudAlumnoEntradaDto
import com.example.eyesofterapp.data.model.VerificarCorreoDto
import com.example.eyesofterapp.data.model.CodigoSolicitadoDto
import com.example.eyesofterapp.data.model.RestablecerPasswordDto
import com.example.eyesofterapp.data.model.SolicitarCodigoDto
import com.example.eyesofterapp.data.model.AvisoEntradaDto
import com.example.eyesofterapp.data.model.CitaCreadaDto
import com.example.eyesofterapp.data.model.CitaEntradaDto
import com.example.eyesofterapp.data.model.ClinicaDto
import com.example.eyesofterapp.data.model.ConsentimientoDto
import com.example.eyesofterapp.data.model.DestinoDto
import com.example.eyesofterapp.data.model.DestinoEntradaDto
import com.example.eyesofterapp.data.model.RegistroDispositivoDto
import com.example.eyesofterapp.data.model.ReporteEntradaDto
import com.example.eyesofterapp.data.model.AvisoEnviadoDto
import com.example.eyesofterapp.data.model.BandejaDto
import com.example.eyesofterapp.data.model.ComprobanteDto
import com.example.eyesofterapp.data.model.ErrorDto
import com.example.eyesofterapp.data.model.NotificacionDto
import com.example.eyesofterapp.data.model.RevisionComprobanteDto
import com.example.eyesofterapp.data.model.SeguimientoDto
import com.example.eyesofterapp.data.model.TamizajeDto
import io.ktor.client.HttpClient
import io.ktor.client.call.body
import io.ktor.client.plugins.HttpRequestTimeoutException
import io.ktor.client.plugins.timeout
import io.ktor.client.request.HttpRequestBuilder
import io.ktor.client.request.bearerAuth
import io.ktor.client.request.delete
import io.ktor.client.request.forms.formData
import io.ktor.client.request.forms.submitFormWithBinaryData
import io.ktor.client.request.get
import io.ktor.client.request.parameter
import io.ktor.client.request.post
import io.ktor.client.request.put
import io.ktor.client.request.setBody
import io.ktor.client.statement.HttpResponse
import io.ktor.client.statement.readRawBytes
import io.ktor.http.ContentType
import io.ktor.http.Headers
import io.ktor.http.HttpHeaders
import io.ktor.http.contentType
import io.ktor.http.isSuccess
import kotlin.coroutines.cancellation.CancellationException

/**
 * Rutas del servidor que piden sesión (docs/API.md §5-§11). Todas mandan
 * "Authorization: Bearer <token>". Si el servidor responde 401 (token vencido),
 * se llama a [alVencerSesion] para que la app regrese al login.
 */
class EyesApi(
    private val client: HttpClient,
    private val token: () -> String?,
    private val alVencerSesion: () -> Unit,
    /** El servidor pidió aceptar el aviso de privacidad (403 CONSENTIMIENTO_PENDIENTE, C-RC-08). */
    private val alPedirConsentimiento: () -> Unit = {},
) {
    suspend fun bandeja(): ResultadoRed<BandejaDto> = pedir { get("/api/notificaciones") { con() } }

    suspend fun marcarLeida(id: String): ResultadoRed<NotificacionDto> =
        pedir { post("/api/notificaciones/$id/leida") { con() } }

    suspend fun marcarTodasLeidas(): ResultadoRed<Unit> = pedirSinCuerpo { post("/api/notificaciones/leidas") { con() } }

    suspend fun tamizajes(): ResultadoRed<List<TamizajeDto>> = pedir { get("/api/tamizajes") { con() } }

    suspend fun tamizaje(id: String): ResultadoRed<TamizajeDto> = pedir { get("/api/tamizajes/$id") { con() } }

    /** M-RFN-09: clínica del directorio o escrita a mano. Pase con QR si es asociada; si no, resumen. */
    suspend fun elegirDestino(tamizajeId: String, clinicaId: Int?, nombreManual: String?): ResultadoRed<DestinoDto> =
        pedir {
            post("/api/tamizajes/$tamizajeId/destino") {
                con(); contentType(ContentType.Application.Json); setBody(DestinoEntradaDto(clinicaId, nombreManual))
            }
        }

    /** PNG del QR del pase vigente (se guarda para verlo sin conexión, M-RFNN-03). */
    suspend fun pasePng(tamizajeId: String): ResultadoRed<ByteArray> = bytes("/api/tamizajes/$tamizajeId/pase.png?tamano=600")

    suspend fun solicitarCita(tamizajeId: String, cita: CitaEntradaDto): ResultadoRed<CitaCreadaDto> =
        pedir { post("/api/tamizajes/$tamizajeId/citas") { con(); contentType(ContentType.Application.Json); setBody(cita) } }

    /** Todo el directorio, también sin coordenadas (M-RFNN-05/06). */
    suspend fun clinicas(query: String? = null): ResultadoRed<List<ClinicaDto>> =
        pedir { get("/api/clinicas") { con(); query?.takeIf { it.isNotBlank() }?.let { parameter("query", it) } } }

    suspend fun consentimiento(): ResultadoRed<ConsentimientoDto> = pedir { get("/api/consentimiento") { con() } }

    suspend fun aceptarConsentimiento(version: String): ResultadoRed<Unit> = pedirSinCuerpo {
        post("/api/consentimiento") { con(); contentType(ContentType.Application.Json); setBody(AceptarConsentimientoDto(version, true)) }
    }

    /** Falla o duda (C-RS-04). Funciona también sin sesión. */
    suspend fun reportar(reporte: ReporteEntradaDto): ResultadoRed<Unit> = pedirSinCuerpo {
        post("/api/reportes") { con(); contentType(ContentType.Application.Json); setBody(reporte) }
    }

    /** Token de Firebase del teléfono (M-RI-02). */
    suspend fun registrarDispositivo(tokenPush: String, plataforma: String): ResultadoRed<Unit> = pedirSinCuerpo {
        post("/api/dispositivos") { con(); contentType(ContentType.Application.Json); setBody(RegistroDispositivoDto(tokenPush, plataforma)) }
    }

    suspend fun olvidarDispositivo(tokenPush: String): ResultadoRed<Unit> =
        pedirSinCuerpo { delete("/api/dispositivos") { con(); parameter("token", tokenPush) } }

    suspend fun comprobantes(estado: String? = null): ResultadoRed<List<ComprobanteDto>> =
        pedir { get("/api/comprobantes") { con(); estado?.let { parameter("estado", it) } } }

    /** Sube la foto o PDF. Puede tardar con datos móviles: se da más tiempo que al resto. */
    suspend fun subirComprobante(
        tamizajeId: String,
        tipo: String,
        bytes: ByteArray,
        nombreArchivo: String,
        contentType: String,
    ): ResultadoRed<ComprobanteDto> = pedir {
        submitFormWithBinaryData("/api/comprobantes", formData {
            append("tamizajeId", tamizajeId)
            append("tipo", tipo)
            append("archivo", bytes, Headers.build {
                append(HttpHeaders.ContentType, contentType)
                append(HttpHeaders.ContentDisposition, "filename=\"$nombreArchivo\"")
            })
        }) {
            con()
            timeout { requestTimeoutMillis = 60_000 }
        }
    }

    suspend fun archivoComprobante(id: String): ResultadoRed<ByteArray> = bytes("/api/comprobantes/$id/archivo")

    // --- "¿Olvidaste tu contraseña?" (sin sesión, §3.1) ---

    suspend fun solicitarCodigo(cuenta: String): ResultadoRed<CodigoSolicitadoDto> = pedir {
        post("/api/recuperar/solicitar") { contentType(ContentType.Application.Json); setBody(SolicitarCodigoDto(cuenta)) }
    }

    suspend fun restablecerPassword(cuenta: String, codigo: String, password: String): ResultadoRed<Unit> = pedirSinCuerpo {
        post("/api/recuperar/restablecer") { contentType(ContentType.Application.Json); setBody(RestablecerPasswordDto(cuenta, codigo, password)) }
    }

    // --- Registro de tutores (sin sesión) — docs/REGISTRO_TUTORES.md ---

    suspend fun planteles(): ResultadoRed<List<PlantelDto>> = pedir { get("/api/registro/planteles") }

    suspend fun registrarTutor(datos: RegistroTutorDto): ResultadoRed<CodigoEnviadoDto> = pedir {
        post("/api/registro") { contentType(ContentType.Application.Json); setBody(datos) }
    }

    suspend fun verificarCorreo(correo: String, codigo: String): ResultadoRed<MensajeDto> = pedir {
        post("/api/registro/verificar") { contentType(ContentType.Application.Json); setBody(VerificarCorreoDto(correo, codigo)) }
    }

    /** "Reenviar código": manda otro código de verificación al correo. */
    suspend fun reenviarCodigoVerificacion(correo: String): ResultadoRed<CodigoEnviadoDto> = pedir {
        post("/api/registro/reenviar") { contentType(ContentType.Application.Json); setBody(CorreoDto(correo)) }
    }

    // --- Alta de alumnos por el tutor (con sesión) ---

    suspend fun solicitudesAlumno(): ResultadoRed<List<SolicitudAlumnoDto>> = pedir { get("/api/solicitudes-alumno") { con() } }

    suspend fun solicitarAltaAlumno(datos: SolicitudAlumnoEntradaDto): ResultadoRed<SolicitudAlumnoDto> = pedir {
        post("/api/solicitudes-alumno") { con(); contentType(ContentType.Application.Json); setBody(datos) }
    }

    private suspend fun bytes(ruta: String): ResultadoRed<ByteArray> = try {
        val r = client.get(ruta) { con() }
        if (r.status.isSuccess()) ResultadoRed.Exito(r.readRawBytes()) else error(r)
    } catch (e: Exception) {
        if (e is CancellationException) throw e
        excepcion(e)
    }

    suspend fun revisarComprobante(id: String, aprobado: Boolean, motivo: String?): ResultadoRed<ComprobanteDto> =
        pedir {
            post("/api/comprobantes/$id/revision") {
                con(); contentType(ContentType.Application.Json); setBody(RevisionComprobanteDto(aprobado, motivo))
            }
        }

    suspend fun seguimiento(soloNoLeidas: Boolean = false): ResultadoRed<List<SeguimientoDto>> =
        pedir { get("/api/notificaciones/seguimiento") { con(); if (soloNoLeidas) parameter("soloNoLeidas", true) } }

    suspend fun enviarAviso(aviso: AvisoEntradaDto): ResultadoRed<AvisoEnviadoDto> =
        pedir { post("/api/notificaciones") { con(); contentType(ContentType.Application.Json); setBody(aviso) } }

    // --- Acceso de mis hijos (§3.2): solo tutores. A un menor nunca se le pide correo. ---

    suspend fun accesoHijos(): ResultadoRed<List<AccesoHijoDto>> = pedir { get("/api/hijos/acceso") { con() } }

    suspend fun cambiarAccesoHijo(alumnoId: Int, conCuentaTutor: Boolean): ResultadoRed<AccesoHijoDto> = pedir {
        put("/api/hijos/$alumnoId/acceso") { con(); contentType(ContentType.Application.Json); setBody(CambiarAccesoHijoDto(conCuentaTutor)) }
    }

    suspend fun crearCuentaHijo(alumnoId: Int, usuario: String, password: String): ResultadoRed<AccesoHijoDto> = pedir {
        post("/api/hijos/$alumnoId/cuenta") { con(); contentType(ContentType.Application.Json); setBody(CuentaHijoDto(usuario, password)) }
    }

    suspend fun passwordHijo(alumnoId: Int, password: String): ResultadoRed<Unit> = pedirSinCuerpo {
        post("/api/hijos/$alumnoId/cuenta/password") { con(); contentType(ContentType.Application.Json); setBody(CuentaHijoDto(password = password)) }
    }

    suspend fun quitarCuentaHijo(alumnoId: Int): ResultadoRed<AccesoHijoDto> = pedir { delete("/api/hijos/$alumnoId/cuenta") { con() } }

    // ------------------------------------------------------------------

    private fun HttpRequestBuilder.con() {
        token()?.let { bearerAuth(it) }
    }

    private suspend inline fun <reified T> pedir(crossinline llamada: suspend HttpClient.() -> HttpResponse): ResultadoRed<T> =
        try {
            val r = client.llamada()
            if (r.status.isSuccess()) ResultadoRed.Exito(r.body<T>()) else error(r)
        } catch (e: Exception) {
            if (e is CancellationException) throw e
            excepcion(e)
        }

    private suspend inline fun pedirSinCuerpo(crossinline llamada: suspend HttpClient.() -> HttpResponse): ResultadoRed<Unit> =
        try {
            val r = client.llamada()
            if (r.status.isSuccess()) ResultadoRed.Exito(Unit) else error(r)
        } catch (e: Exception) {
            if (e is CancellationException) throw e
            excepcion(e)
        }

    private suspend fun error(r: HttpResponse): ResultadoRed<Nothing> {
        val cuerpo = try { r.body<ErrorDto>() } catch (_: Exception) { ErrorDto() }
        val mensaje = cuerpo.error
        return when (val codigo = r.status.value) {
            401 -> {
                if (token() != null) alVencerSesion()
                ResultadoRed.ErrorCliente(401, "Tu sesión venció. Inicia sesión de nuevo.")
            }
            403 -> {
                if (cuerpo.codigo == "CONSENTIMIENTO_PENDIENTE") alPedirConsentimiento()
                ResultadoRed.ErrorCliente(403, mensaje.ifBlank { "No tienes permiso para esto." })
            }
            429 -> ResultadoRed.ErrorCliente(429, mensaje.ifBlank { "Demasiados intentos. Espera un minuto y vuelve a intentar." }, cuerpo.codigo)
            in 400..499 -> ResultadoRed.ErrorCliente(codigo, mensaje.ifBlank { "Solicitud inválida ($codigo)" }, cuerpo.codigo)
            else -> ResultadoRed.ErrorServidor(codigo, mensaje.ifBlank { "Error en el servidor ($codigo)" })
        }
    }

    private fun excepcion(e: Exception): ResultadoRed<Nothing> = when {
        e is HttpRequestTimeoutException -> ResultadoRed.Timeout(BASE_URL)
        (e.message ?: "").let { m -> listOf("Connect", "Host", "Network", "refused", "Unreachable", "offline").any { m.contains(it, true) } } ->
            ResultadoRed.SinConexion
        else -> ResultadoRed.Desconocido(e)
    }
}
