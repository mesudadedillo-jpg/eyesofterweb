package com.example.eyesofterapp.data.repository

import com.example.eyesofterapp.data.model.LoginRequestDto
import com.example.eyesofterapp.data.model.LoginGoogleRequestDto
import com.example.eyesofterapp.data.model.toDomain
import com.example.eyesofterapp.data.network.AuthApi
import com.example.eyesofterapp.data.network.ResultadoRed
import com.example.eyesofterapp.domain.model.CorreoPorVerificarException
import com.example.eyesofterapp.domain.model.InvalidCredentialsException
import com.example.eyesofterapp.domain.model.RechazoDelServidorException
import com.example.eyesofterapp.domain.model.RequiereCodigoException
import com.example.eyesofterapp.domain.model.Session
import com.example.eyesofterapp.domain.repository.AuthRepository

class AuthRepositoryImpl(private val api: AuthApi) : AuthRepository {

    override suspend fun login(username: String, password: String): Result<Session> =
        loginConTimeout(username, password, 3000L)

    override suspend fun loginConTimeout(username: String, password: String, timeoutMs: Long, codigo: String?): Result<Session> =
        convertir(api.login(LoginRequestDto(username, password, limpiar(codigo)), timeoutMs))

    override suspend fun loginGoogle(idToken: String, codigo: String?): Result<Session> =
        convertir(api.loginGoogle(LoginGoogleRequestDto(idToken, limpiar(codigo))))

    private fun limpiar(codigo: String?) = codigo?.filter(Char::isDigit)?.ifBlank { null }

    /** Traduce la respuesta de la red a éxito o a una excepción del dominio (igual para los dos inicios). */
    private fun convertir(resultado: ResultadoRed<com.example.eyesofterapp.data.model.LoginResponseDto>): Result<Session> {
        return when (resultado) {
            is ResultadoRed.Exito -> Result.success(resultado.data.toDomain())
            // 401 = usuario o contraseña incorrectos: se usa la excepción del dominio para que
            // quien llame pueda distinguir este caso por su tipo (su mensaje es el mismo de antes).
            is ResultadoRed.ErrorCliente ->
                if (resultado.clave == "REQUIERE_2FA" || resultado.clave == "CODIGO_2FA_INVALIDO")
                    Result.failure(RequiereCodigoException(resultado.mensaje, invalido = resultado.clave == "CODIGO_2FA_INVALIDO"))
                else if (resultado.clave == "CORREO_POR_VERIFICAR") Result.failure(CorreoPorVerificarException(resultado.mensaje))
                // Rechazos de Google (GOOGLE_SIN_CUENTA, GOOGLE_TOKEN_INVALIDO…): su mensaje se muestra tal cual.
                else if (resultado.clave?.startsWith("GOOGLE_") == true) Result.failure(RechazoDelServidorException(resultado.mensaje))
                else if (resultado.codigo == 401) Result.failure(InvalidCredentialsException())
                else Result.failure(RechazoDelServidorException(resultado.mensaje))
            is ResultadoRed.ErrorServidor -> Result.failure(Exception(resultado.mensaje))
            is ResultadoRed.SinConexion -> Result.failure(Exception("Sin conexión a internet. Revisa tu red."))
            is ResultadoRed.ServidorInalcanzable -> Result.failure(Exception("No se puede conectar al servidor (${resultado.url})."))
            is ResultadoRed.Timeout -> Result.failure(Exception("Timeout al conectar con el servidor (${resultado.url})."))
            is ResultadoRed.Desconocido -> Result.failure(resultado.excepcion)
        }
    }

    override suspend fun entrarComo(tokenTutor: String, alumnoId: Int): Result<Session> =
        when (val r = api.entrarComo(tokenTutor, alumnoId)) {
            is ResultadoRed.Exito -> Result.success(r.data.toDomain())
            else -> Result.failure(RechazoDelServidorException(r.aMensajeUsuario()))
        }
}
