package com.example.eyesofterapp

import android.content.Context
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.NetworkType
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import com.example.eyesofterapp.data.network.EyesApi
import com.example.eyesofterapp.data.network.HttpClientFactory
import com.example.eyesofterapp.data.network.ResultadoRed
import com.example.eyesofterapp.data.session.SesionGuardada
import com.google.firebase.FirebaseApp
import io.ktor.client.HttpClient
import io.ktor.client.call.body
import io.ktor.client.request.get
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.booleanOrNull
import kotlinx.serialization.json.jsonPrimitive
import java.util.concurrent.TimeUnit

/**
 * Notificaciones de RESPALDO cuando el APK no trae Firebase (no hay push).
 *
 * El servidor guarda cada aviso en la bandeja (GET /api/notificaciones). Con Firebase, el
 * servidor además lo "empuja" al teléfono al instante. Sin Firebase, nadie avisaba al teléfono:
 * la persona solo lo veía si abría la app. Este trabajo de WorkManager corre cada 15 minutos
 * (el mínimo que permite Android) aunque la app esté cerrada, revisa la bandeja y muestra como
 * notificación lo que no se ha leído ni mostrado.
 *
 * - No hace nada si hay push de verdad: Firebase en el APK **y** en el servidor (/salud → "push": true).
 *   Si el APK trae Firebase pero el servidor no tiene FIREBASE_SERVICE_ACCOUNT, sigue revisando:
 *   si no, con la app cerrada no llegaba nada.
 * - Un hijo que entró con la cuenta de su tutor no tiene bandeja propia: no se revisa.
 * - Solo corre con internet (Constraints) y con sesión iniciada.
 * - Recuerda qué avisos ya mostró (SharedPreferences "avisos_respaldo"), para no repetirlos.
 * - La primera vez solo "aprende" los avisos que ya había: no llena el teléfono de avisos viejos.
 */
class RevisarAvisosWorker(context: Context, params: WorkerParameters) : CoroutineWorker(context, params) {

    override suspend fun doWork(): Result {
        val ctx = applicationContext
        val sesion = SesionGuardada().leer() ?: return Result.success()   // sin sesión, nada que revisar
        if (sesion.user.perfilAlumno) return Result.success()

        val cliente = HttpClientFactory.create()
        try {
            if (FirebaseApp.getApps(ctx).isNotEmpty() && pushEnServidor(cliente)) return Result.success()
            val api = EyesApi(cliente, token = { sesion.token }, alVencerSesion = {})
            val bandeja = when (val r = api.bandeja()) {
                is ResultadoRed.Exito -> r.data
                else -> return Result.retry()   // sin red o servidor dormido: se reintenta después
            }
            val prefs = ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
            // La lista es POR CUENTA: si otra persona inicia sesión en este teléfono, empieza de cero.
            val clave = CLAVE_MOSTRADOS + "_" + sesion.user.id.ifBlank { sesion.user.username }
            val primeraVez = !prefs.contains(clave)
            val mostrados = prefs.getStringSet(clave, emptySet()).orEmpty().toMutableSet()

            val nuevos = bandeja.notificaciones.filter { it.leidaEn == null && it.id !in mostrados }
            if (!primeraVez) {
                // Máximo 5 a la vez, del más viejo al más nuevo.
                nuevos.take(5).reversed().forEach { n ->
                    mostrarAviso(ctx, n.id, n.titulo, n.mensaje, n.datos["ruta"])
                }
            }
            mostrados += nuevos.map { it.id }
            // Solo se recuerdan los que siguen en la bandeja (la bandeja trae los 100 más recientes).
            val vigentes = bandeja.notificaciones.map { it.id }.toSet()
            prefs.edit().putStringSet(clave, mostrados.filter { it in vigentes }.toSet()).apply()
            return Result.success()
        } catch (e: Exception) {
            return Result.retry()
        } finally {
            cliente.close()
        }
    }

    /** /salud dice si el servidor manda push de Firebase. */
    private suspend fun pushEnServidor(cliente: HttpClient): Boolean = runCatching {
        cliente.get("/salud").body<JsonObject>()["push"]?.jsonPrimitive?.booleanOrNull == true
    }.getOrDefault(false)

    companion object {
        private const val NOMBRE = "revisar-avisos"
        private const val PREFS = "avisos_respaldo"
        private const val CLAVE_MOSTRADOS = "mostrados"

        /**
         * Lo llama MainActivity al abrir la app. "KEEP": si ya estaba programado, no lo duplica.
         * Siempre se programa: cada vez revisa si las push de verdad funcionan (ver doWork).
         */
        fun programar(context: Context) {
            val wm = WorkManager.getInstance(context)
            val pedido = PeriodicWorkRequestBuilder<RevisarAvisosWorker>(15, TimeUnit.MINUTES)
                .setConstraints(Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build())
                .build()
            wm.enqueueUniquePeriodicWork(NOMBRE, ExistingPeriodicWorkPolicy.KEEP, pedido)
        }
    }
}
