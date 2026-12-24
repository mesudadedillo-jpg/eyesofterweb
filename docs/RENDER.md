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

Estas son las variables que hay en Railway (revisado el 23/12/2026) y a dónde van. Ninguna está oculta
(*sealed*): cada una tiene su botón **Copy value** en *Variables*. No las subas a GitHub ni las mandes por chat.

| Variable | De qué servicio copiarla | En Render |
|---|---|---|
| `EYESOFTER_CLAVE_DATOS` | eyesofterweb | Se pega una vez; sirve para los dos servicios |
| `ADMIN_CORREO`, `ADMIN_PASSWORD` | eyesofterweb | Se pegan |
| `CUENTAS_PRUEBA_PASSWORD`, `DEMO_METANOIA_PASSWORD` | eyesofterweb | Se pegan |
| `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` | eyesofterweb | Se pegan |
| `BREVO_API_KEY`, `CORREO_REMITENTE` | eyesofterweb | Se pegan una vez; sirven para los dos servicios |
| `FIREBASE_SERVICE_ACCOUNT` | eyesofterandroid | Se pega completo, es un JSON largo |
| `DATABASE_URL` | **No se copia**: es la de Neon (paso 2) | Se pega |
| `JWT_SECRET` | No se copia | Render crea uno nuevo |
| `URL_PORTAL`, `Eyesofter__UrlWeb`, `Eyesofter__UrlApi` | No se copian | Ya vienen con la dirección nueva |

Para la base, sigue la sección 2 de [`RESPALDO.md`](RESPALDO.md). Postgres tiene que estar encendido.
Si solo tenías las escuelas de prueba, puedes saltarte la base: el portal las vuelve a crear.

## 2. Crear la base en Neon

1. Crea un proyecto con **Postgres 18** en la región *AWS US East 1 (N. Virginia)*.
2. En *Connect*, apaga *Connection pooling* y copia la dirección. El host no debe decir `-pooler`.
3. Si tienes un respaldo, restáuralo **antes** de crear los servicios:

```bash
pg_restore --no-owner --no-privileges -d "<dirección de Neon>" eyesofter.dump
```

## 3. Crear los servicios en Render

1. Abre este enlace, que ya trae el repositorio y la rama, y entra con GitHub:
   <https://render.com/deploy?repo=https://github.com/mesudadedillo-jpg/eyesofterweb/tree/render-neon>
2. Llena el formulario con las variables de la tabla del paso 1.
3. Confirma el despliegue. El portal tarda más: compila también la versión web de la app y, la primera vez,
   crea las tablas y los alumnos de prueba (de 2 a 4 minutos). No lo canceles.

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
