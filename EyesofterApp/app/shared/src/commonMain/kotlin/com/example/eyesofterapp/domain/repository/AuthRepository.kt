package com.example.eyesofterapp.domain.repository

import com.example.eyesofterapp.domain.model.Session

interface AuthRepository {
    suspend fun login(username: String, password: String): Result<Session>
    /** [codigo]: el de la app autenticadora si la cuenta tiene verificación en dos pasos. */
    suspend fun loginConTimeout(username: String, password: String, timeoutMs: Long, codigo: String? = null): Result<Session>
    /** "Iniciar sesión con Google": [idToken] lo da Google en el teléfono; el servidor busca la cuenta. */
    suspend fun loginGoogle(idToken: String, codigo: String? = null): Result<Session>
}
