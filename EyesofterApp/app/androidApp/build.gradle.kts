import org.jetbrains.kotlin.gradle.dsl.JvmTarget

plugins {
    alias(libs.plugins.androidApplication)
    alias(libs.plugins.composeCompiler)
}

// Firebase (push, M-RI-02): se activa al poner aquí el google-services.json del proyecto de
// Firebase (consola → Configuración del proyecto → Tus apps → Android). Sin él la app compila
// igual y los avisos llegan por la bandeja y el correo (M-RFNN-04).
if (file("google-services.json").exists()) {
    apply(plugin = "com.google.gms.google-services")
}

kotlin {
    compilerOptions {
        jvmTarget = JvmTarget.JVM_11
    }
}

dependencies {
    implementation(project(":app:shared"))

    implementation(libs.androidx.activity.compose)
    implementation(libs.androidx.lifecycle.runtimeCompose)
    implementation(libs.compose.uiToolingPreview)
    implementation(libs.compose.foundation)
    implementation(libs.compose.material3)
    implementation(libs.compose.ui)
    implementation(libs.androidx.graphics.path)
    implementation(libs.maplibre.android)
    implementation(libs.ktor.clientCore)
    implementation(libs.ktor.clientOkhttp)
    implementation(libs.kotlinx.coroutinesCore)
    implementation(libs.kotlinx.serializationJson)
    implementation(libs.firebase.messaging)
    implementation(libs.androidx.fragment)
    implementation(libs.play.services.code.scanner)   // escanear el QR del especialista
    implementation(libs.androidx.work.runtime)        // notificaciones de respaldo sin Firebase
    implementation(libs.androidx.credentials)         // "Iniciar sesión con Google"
    implementation(libs.androidx.credentials.play)
    implementation(libs.googleid)
    debugImplementation(libs.compose.uiTooling)
}

android {
    namespace = "com.example.eyesofterapp"
    compileSdk = libs.versions.android.compileSdk.get().toInt()

    defaultConfig {
        // Identidad pública de la app (Play Store, Firebase). El código sigue en el paquete
        // com.example.eyesofterapp (namespace); solo cambia cómo la reconoce Android.
        applicationId = "mx.eyesofter.app"
        minSdk = libs.versions.android.minSdk.get().toInt()
        targetSdk = libs.versions.android.targetSdk.get().toInt()
        // El flujo "Publicar APK" (.github/workflows/publicar-apk.yml) los sube en cada versión:
        // Android solo instala una actualización si versionCode es mayor que el instalado.
        versionCode = System.getenv("EYESOFTER_VERSION_CODE")?.toIntOrNull() ?: 1
        versionName = System.getenv("EYESOFTER_VERSION_NAME") ?: "1.0"
        // ID del cliente OAuth WEB de Google (el mismo GOOGLE_CLIENT_ID del portal). Android lo usa
        // como "serverClientId" para que el ID token sea para nuestro servidor. Se toma de la
        // variable de entorno o de gradle.properties (GOOGLE_WEB_CLIENT_ID). Vacío = sin botón de Google.
        val idGoogle = System.getenv("GOOGLE_WEB_CLIENT_ID") ?: (project.findProperty("GOOGLE_WEB_CLIENT_ID") as String?) ?: ""
        buildConfigField("String", "GOOGLE_WEB_CLIENT_ID", "\"${idGoogle.trim()}\"")
    }
    // Firma de la versión que se publica. La llave NUNCA está en el repositorio: el flujo de
    // GitHub la toma de los secretos del repositorio (ver README, "Publicar el APK").
    // Siempre debe ser la misma llave: con otra, los teléfonos rechazan la actualización.
    val llave = System.getenv("EYESOFTER_KEYSTORE")?.let { file(it) }?.takeIf { it.exists() }
    signingConfigs {
        if (llave != null) {
            create("publicacion") {
                storeFile = llave
                storePassword = System.getenv("EYESOFTER_KEYSTORE_PASSWORD")
                keyAlias = System.getenv("EYESOFTER_KEY_ALIAS")
                keyPassword = System.getenv("EYESOFTER_KEY_PASSWORD") ?: System.getenv("EYESOFTER_KEYSTORE_PASSWORD")
            }
        }
    }
    buildTypes {
        // C-RC-03: la versión que se publica solo habla HTTPS. HTTP solo en debug (servidor local).
        debug { manifestPlaceholders["permitirHttp"] = "true" }
        release { manifestPlaceholders["permitirHttp"] = "false" }
    }
    packaging {
        resources {
            excludes += "/META-INF/{AL2.0,LGPL2.1}"
        }
    }
    buildTypes {
        release {
            isMinifyEnabled = false
            if (llave != null) signingConfig = signingConfigs.getByName("publicacion")
            proguardFiles(
                getDefaultProguardFile("proguard-android-optimize.txt"),
                "proguard-rules.pro"
            )
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_11
        targetCompatibility = JavaVersion.VERSION_11
    }
    buildFeatures {
        compose = true
        buildConfig = true // BuildConfig.GOOGLE_WEB_CLIENT_ID
    }
}
