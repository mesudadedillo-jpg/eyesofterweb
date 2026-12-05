package com.example.eyesofterapp

import com.example.eyesofterapp.data.network.AuthApi
import com.example.eyesofterapp.data.repository.AuthRepositoryImpl
import com.example.eyesofterapp.domain.model.Role
import io.ktor.client.HttpClient
import io.ktor.client.engine.mock.MockEngine
import io.ktor.client.engine.mock.respond
import io.ktor.client.plugins.contentnegotiation.ContentNegotiation
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.http.content.TextContent
import io.ktor.http.headersOf
import io.ktor.serialization.kotlinx.json.json
import kotlinx.coroutines.test.runTest
import kotlinx.serialization.json.Json
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue

/** Alumnos sin correo (docs/API.md §3.2): perfiles en el login y entrar como un hijo. */
class PerfilesTest {
    private val json = headersOf(HttpHeaders.ContentType, "application/json")

    private fun cliente(engine: MockEngine) = HttpClient(engine) { install(ContentNegotiation) { json(Json { ignoreUnknownKeys = true }) } }

    @Test
    fun elLoginTraeLosHijosQueCompartenLaCuenta() = runTest {
        val engine = MockEngine {
            respond(
                """{"token":"t-tutor","user":{"username":"lucia@correo.mx","fullName":"Lucía Islas","role":"CLIENTE",
                   "perfiles":[{"alumnoId":7,"nombre":"Ximena Olvera Islas","grado":"3° A · Primaria"}]}}""",
                HttpStatusCode.OK, json
            )
        }
        val sesion = AuthRepositoryImpl(AuthApi(cliente(engine))).login("lucia@correo.mx", "x").getOrThrow()
        assertEquals(listOf(7), sesion.user.perfiles.map { it.alumnoId })
        assertFalse(sesion.user.perfilAlumno)
    }

    @Test
    fun entrarComoUnHijoDevuelveUnaSesionDeAlumno() = runTest {
        var cuerpo = ""
        var autorizacion: String? = null
        val engine = MockEngine { req ->
            cuerpo = (req.body as TextContent).text
            autorizacion = req.headers[HttpHeaders.Authorization]
            assertEquals("/api/login/perfil", req.url.encodedPath)
            respond(
                """{"token":"t-hijo","user":{"username":"lucia@correo.mx","fullName":"Ximena Olvera Islas","role":"ALUMNO","perfilAlumno":true}}""",
                HttpStatusCode.OK, json
            )
        }
        val sesion = AuthRepositoryImpl(AuthApi(cliente(engine))).entrarComo("t-tutor", 7).getOrThrow()
        assertEquals("Bearer t-tutor", autorizacion)
        assertTrue(cuerpo.contains("\"alumnoId\":7"))
        assertEquals(Role.ALUMNO, sesion.user.role)
        assertTrue(sesion.user.perfilAlumno)
        assertEquals("t-hijo", sesion.token)
    }

    @Test
    fun siNoPuedeEntrarComoEseHijoSeMuestraElMotivo() = runTest {
        val engine = MockEngine {
            respond("""{"error":"Ese alumno no entra con tu cuenta.","codigo":"PERFIL_NO_PERMITIDO"}""", HttpStatusCode.Forbidden, json)
        }
        val r = AuthRepositoryImpl(AuthApi(cliente(engine))).entrarComo("t-tutor", 9)
        assertTrue(r.isFailure)
        assertEquals("Ese alumno no entra con tu cuenta.", r.exceptionOrNull()?.message)
    }
}
