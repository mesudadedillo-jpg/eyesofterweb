package com.example.eyesofterapp.domain.usecase

import com.example.eyesofterapp.domain.model.Session
import com.example.eyesofterapp.domain.repository.AuthRepository

class LoginUseCase(private val repository: AuthRepository) {

    suspend operator fun invoke(username: String, password: String, timeoutMs: Long = 3000L, codigo: String? = null): Result<Session> {
        if (username.isBlank() || password.isBlank()) {
            return Result.failure(IllegalArgumentException("Completa usuario y contraseña"))
        }
        return repository.loginConTimeout(username.trim(), password, timeoutMs, codigo)
    }

    /** Con la cuenta de Google del teléfono. */
    suspend fun conGoogle(idToken: String, codigo: String? = null): Result<Session> = repository.loginGoogle(idToken, codigo)

    /** El tutor entra como uno de sus hijos que comparten su cuenta. */
    suspend fun entrarComo(tokenTutor: String, alumnoId: Int): Result<Session> = repository.entrarComo(tokenTutor, alumnoId)
}
