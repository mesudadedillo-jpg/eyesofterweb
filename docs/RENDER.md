# EYESOFTER gratis en Render y Neon

| Pieza | Dónde | Costo |
|---|---|---|
| Portal web y servidor de la app | [Render](https://render.com), plan Free | 0 USD, sin tarjeta |
| Base PostgreSQL | [Neon](https://neon.com), plan Free | 0 USD, sin tarjeta |

Límites leídos el 23/12/2026 en sus páginas oficiales:

- Render duerme cada servicio tras **15 minutos sin uso** y tarda cerca de un minuto en despertar.
- Los dos servicios comparten **750 horas al mes** y 5 GB de tráfico. No uses un "ping" para tenerlos
  siempre despiertos: los dos juntos pasarían de 750 horas y Render los suspendería hasta el mes siguiente.
- Neon da 1 GB y 100 horas de cómputo al mes por proyecto. También se duerme solo.
- Mientras el servidor de la app duerme **no salen** avisos, correos ni recordatorios. Salen cuando alguien lo usa.

## 1. Sacar todo de Railway

No borres nada en Railway hasta terminar el paso 5. Railway elimina la base 30 días después de que vence
la prueba (alrededor del **18/01/2027**).

1. Abre el servicio **eyesofterweb** → *Variables* → *RAW Editor* y copia todo a un archivo de texto en
   tu computadora. Haz lo mismo con **eyesofterandroid**. No lo subas a GitHub ni lo mandes por chat.
2. Si un valor sale oculto (*sealed*), Railway ya no lo enseña: hay que crear uno nuevo en su sitio de origen
   (Brevo, Google, Firebase). La excepción es `EYESOFTER_CLAVE_DATOS`: sin la original no se leen los datos cifrados.
3. Para la base, sigue la sección 2 de [`RESPALDO.md`](RESPALDO.md). Postgres tiene que estar encendido.
   Si solo tenías las escuelas de prueba, puedes saltarte la base: el portal las vuelve a crear.

### Qué variables pasan

| Servicio en Railway | Van a Render tal cual, si existen |
|---|---|
| **eyesofterweb** (portal) | `EYESOFTER_CLAVE_DATOS`, `ADMIN_CORREO`, `ADMIN_PASSWORD`, `ADMIN_GLOBAL_CORREO`, `Eyesofter__Exigir2FAPersonal`, `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET`, `BREVO_API_KEY`, `RESEND_API_KEY`, `CORREO_REMITENTE`, `CUENTAS_PRUEBA_PASSWORD`, `CUENTAS_PRUEBA_CORREO`, `DEMO_METANOIA_PASSWORD`, `DEMO_METANOIA_CORREO`, `TWILIO_*`, `SMS_PREFIJO_PAIS` |
| **eyesofterandroid** (servidor) | `JWT_SECRET`, `ADMIN_EMAIL`, `ADMIN_PASSWORD`, `EXIGIR_2FA_PERSONAL`, `GOOGLE_CLIENT_IDS`, `FIREBASE_SERVICE_ACCOUNT`, `BREVO_API_KEY`, `RESEND_API_KEY`, `CORREO_REMITENTE`, `TWILIO_*`, `SMS_PREFIJO_PAIS` |

**No copies** estas, porque apuntan a Railway: `DATABASE_URL`, `DATABASE_PUBLIC_URL`, `PG*`, `POSTGRES_*`,
`RAILWAY_*`, `PORT`, `URL_PORTAL`, `Eyesofter__UrlWeb`, `Eyesofter__UrlApi`.

## 2. Crear la base en Neon

1. Crea un proyecto con **Postgres 18** en la región *AWS US East 1 (N. Virginia)*.
2. En *Connect*, apaga *Connection pooling* y copia la dirección. El host no debe decir `-pooler`.
3. Si tienes un respaldo, restáuralo **antes** de crear los servicios:

```bash
pg_restore --no-owner --no-privileges -d "<dirección de Neon>" eyesofter.dump
```

## 3. Crear los servicios en Render

1. Entra con GitHub y da acceso a `eyesofterweb` y `eyesofterandroid`.
2. *New → Blueprint*, elige `eyesofterweb` y la rama `render-neon`.
3. Llena lo que pide: `DATABASE_URL` (la de Neon), `EYESOFTER_CLAVE_DATOS`, `ADMIN_CORREO`, `ADMIN_PASSWORD` y `JWT_SECRET`.
4. *Deploy Blueprint*. El portal tarda más, porque también compila la versión web de la app.
5. En cada servicio: *Environment → Add variable → Import from .env* para pegar las demás variables de la tabla.
   `FIREBASE_SERVICE_ACCOUNT` es un JSON largo: agrégala aparte con *Add variable*.

Si Render agrega letras al final de una dirección porque el nombre ya estaba ocupado, hay que corregirla en
`render.yaml`, `PlatformConfig.kt`, `appsettings.json`, `CabecerasSeguridad.cs` y, en el escritorio, `AppConfig.java`.

## 4. Avisarles a los otros servicios

- **Google Cloud** → *Credenciales* → cliente web: agrega el URI de redireccionamiento
  `https://eyesofter-portal.onrender.com/signin-google`.
- **Brevo** → *Security → Authorised IPs*: si el bloqueo de IP desconocidas está activo, los correos desde Render no salen.

## 5. Comprobar

1. `https://eyesofter-api.onrender.com/salud` debe decir `"db":true`.
2. Entra al portal con la cuenta de Dirección.
3. Con las dos cosas bien, fusiona `render-neon` a `main` en los tres repositorios. Al llegar a `main` se publica
   un APK nuevo, y la app pide actualizar porque la versión anterior apunta a Railway.
