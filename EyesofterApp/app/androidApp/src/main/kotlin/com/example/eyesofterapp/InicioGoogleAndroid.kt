package com.example.eyesofterapp

import android.app.Activity
import androidx.credentials.CredentialManager
import androidx.credentials.CustomCredential
import androidx.credentials.GetCredentialRequest
import androidx.credentials.exceptions.GetCredentialCancellationException
import androidx.credentials.exceptions.GetCredentialException
import androidx.credentials.exceptions.NoCredentialException
import com.example.eyesofterapp.plataforma.InicioGoogle
import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential

/**
 * "Iniciar sesión con Google" en Android con Credential Manager (la forma actual que recomienda
 * Google). Muestra la hoja del sistema con las cuentas de Google del teléfono; al elegir una,
 * Google entrega un ID token firmado que la app manda a POST /api/login/google.
 *
 * [clienteWeb] es el ID del cliente OAuth WEB (el mismo del portal). Google pone ese ID como
 * destinatario ("aud") del token, y el servidor solo acepta tokens para sus propios IDs.
 * Además, en Google Cloud debe existir un cliente tipo "Android" con el paquete mx.eyesofter.app
 * y la huella SHA-1 de la llave de firma; si no, Google responde que no hay credenciales.
 */
class InicioGoogleAndroid(private val actividad: Activity, private val clienteWeb: String) : InicioGoogle {

    override suspend fun idToken(): String? {
        val opcion = GetSignInWithGoogleOption.Builder(clienteWeb).build()
        val solicitud = GetCredentialRequest.Builder().addCredentialOption(opcion).build()
        return try {
            val respuesta = CredentialManager.create(actividad).getCredential(actividad, solicitud)
            val credencial = respuesta.credential
            if (credencial is CustomCredential && credencial.type == GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL) {
                GoogleIdTokenCredential.createFrom(credencial.data).idToken
            } else {
                throw IllegalStateException("Google devolvió un tipo de credencial que la app no reconoce.")
            }
        } catch (_: GetCredentialCancellationException) {
            null // La persona cerró la hoja de cuentas: no es un error.
        } catch (_: NoCredentialException) {
            throw IllegalStateException("No hay una cuenta de Google en este teléfono, o la app aún no está registrada en Google. Entra con tu correo y contraseña.")
        } catch (e: GetCredentialException) {
            throw IllegalStateException("Google no pudo iniciar sesión (${e.type}). Inténtalo de nuevo o entra con tu correo y contraseña.")
        }
    }
}
