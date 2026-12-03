package com.example.eyesofterapp.ui

import com.example.eyesofterapp.domain.model.Session

data class AuthUiState(
    val isLoading: Boolean = false,
    val error: String? = null,
    val session: Session? = null,
    /** La cuenta tiene verificación en dos pasos: se muestra el campo del código. */
    val pideCodigo: Boolean = false,
    /**
     * Correo de un tutor que intentó entrar sin haber confirmado su correo. Si no es null, la app
     * abre la pantalla "Confirma tu correo" (con "Reenviar código") en lugar de quedarse en el login.
     */
    val correoPorVerificar: String? = null,
)