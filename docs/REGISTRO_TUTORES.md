# Registro de tutores desde la app y alta de alumnos

> Estado (2026-12-02): **portal, app y servidor Ktor listos** (en Ktor: `routes/RegistroRoutes.kt`,
> `seguridad/RegistroTutores.kt`, `seguridad/VerificacionCorreo.kt`, `repos/SolicitudesAlumno.kt`,
> pruebas en `RegistroTest.kt`). Este documento es el contrato que las tres partes deben respetar.

## Qué cambia

| Antes | Ahora |
|---|---|
| Solo Dirección creaba cuentas (C-RC-06). | Un tutor puede crear **su** cuenta en la app. Siempre queda con el rol **Tutor**: ni la app ni el servidor dejan elegir otro rol. El personal escolar sigue recibiendo su cuenta de Dirección. |
| Solo el personal daba de alta alumnos. | El tutor **solicita** el alta de su alumno. El alumno **no existe** para la escuela hasta que Dirección aprueba la solicitud en el portal (*Más → Solicitudes de alumnos*) y le pone matrícula. |
| — | La cuenta nueva no sirve hasta que el tutor escribe el código de 6 dígitos que llega a su correo. Hay botón **"Reenviar código"** en la app y en el portal (*Cuenta/VerificarCorreo*). |

## Flujo

```mermaid
sequenceDiagram
    actor T as Tutor (app)
    participant K as Servidor Ktor
    participant DB as PostgreSQL
    actor D as Dirección (portal)
    T->>K: POST /api/registro (datos + escuela)
    K->>DB: tutores + asp_net_users (correo_por_verificar = true) + rol Tutor
    K-->>T: 201 "Te enviamos un código"
    K->>T: correo con código de 6 dígitos
    T->>K: POST /api/registro/verificar (código)
    K->>DB: correo_por_verificar = false, email_confirmed = true
    T->>K: POST /api/login → token
    T->>K: POST /api/solicitudes-alumno
    K->>DB: solicitudes_alumno (Pendiente) + notificación a Dirección
    D->>DB: Aprueba (crea el alumno con matrícula) o rechaza (motivo)
    DB-->>T: notificación "Alta de alumno aprobada / no aprobada" (ruta mis-alumnos)
```

## Esquema (migración `20261203004113_RegistroTutores` del portal)

El portal es el dueño del esquema. Actualiza también `esquema.sql` del servidor Ktor.

- `asp_net_users.correo_por_verificar boolean not null default false`
  - `true` = cuenta creada por el tutor en la app, sin confirmar. **No puede iniciar sesión** (ni web ni app).
  - Las cuentas existentes y las que crea Dirección quedan en `false`.
- `codigos_verificacion` (id, usuario_id → asp_net_users ON DELETE CASCADE, codigo_hash varchar(64),
  creado_en, vence_en, intentos, usado_en null, ip varchar(45) null). Índice (usuario_id, creado_en).
- `solicitudes_alumno` (id, tutor_id → tutores CASCADE, plantel_id → planteles RESTRICT, nombre varchar(80),
  apellidos varchar(100), fecha_nacimiento date, nivel varchar(20) 'Primaria'|'Secundaria', grado int,
  grupo varchar(1), usa_lentes bool, estado varchar(12) 'Pendiente'|'Aprobada'|'Rechazada', creada_en,
  revisada_en null, revisada_por varchar(450) null, motivo_rechazo varchar(300) null,
  alumno_id → alumnos SET NULL). Índices (plantel_id, estado) y (tutor_id).

## Reglas del código de verificación (iguales en portal y Ktor)

Implementación de referencia: `EyesofterWeb/Servicios/VerificacionCorreo.cs`.

- 6 dígitos aleatorios criptográficos (`000000`–`999999`).
- Se guarda **solo** la huella: `CifradoDatos.firma("verificacion", "$usuarioId:$codigo")`
  (HMAC-SHA256 hex con `EYESOFTER_CLAVE_DATOS`). El propósito `verificacion` es distinto de
  `recuperacion`: un código nunca sirve para lo otro.
- Vence a los **15 minutos**; **5 intentos** (el intento se cuenta *antes* de comparar, con
  `UPDATE ... WHERE intentos < 5`); comparación en tiempo constante.
- Pedir otro anula los vigentes (`usado_en = now()`).
- Límite: **1 por minuto y 5 por hora** por cuenta. Pasado el límite no se manda nada, pero la
  respuesta es la misma.
- Al acertar: marcar el código usado (`UPDATE ... WHERE usado_en IS NULL`), y en la cuenta
  `correo_por_verificar = false`, `email_confirmed = true` y nuevo `security_stamp`. Bitácora `CORREO_VERIFICADO`.
- Correo: asunto *"EYESOFTER: confirma tu correo"*, mismo texto que `VerificacionCorreo.HtmlCorreo`.

## Rutas nuevas del servidor Ktor

Errores con el formato de siempre: `{ "error": "texto para la persona", "codigo": "CLAVE" }`.
Todas las rutas sin sesión llevan el mismo límite de peticiones por IP que `/api/recuperar/*`.

### `GET /api/registro/planteles` — sin sesión
`200 [{ "id": 1, "nombre": "Escuela Primaria-Secundaria METANOIA" }]`. Solo las escuelas activas, ordenadas por nombre.

### `POST /api/registro` — sin sesión
```json
{ "nombre": "Rosa", "apellidos": "Pérez Gómez", "telefono": "7751234567", "parentesco": "Madre",
  "correo": "rosa@ejemplo.mx", "password": "Eyesofter1", "plantelId": 1, "aceptaAviso": true }
```
Validar igual que el portal: nombre 2–80, apellidos 2–100, teléfono `^\d{10}$`, parentesco en
{Madre, Padre, Tutor legal, Abuela, Abuelo, Otro}, correo válido ≤ 120, escuela activa, contraseña
con las reglas de Identity (8+, mayúscula, minúscula, número) y `aceptaAviso = true`.
Error de validación → `400 { "codigo": "DATOS_INVALIDOS" }`.

Si los datos son válidos:
1. **Si el correo ya tiene cuenta**: no crear nada y mandarle un correo *"Ya tienes una cuenta en
   EYESOFTER; si olvidaste tu contraseña usa ¿Olvidaste tu contraseña?"* (máx. 1 por hora).
   Responder **lo mismo** que en el caso normal (así no se puede averiguar quién está registrado).
2. Si no: en una transacción, crear
   - `tutores` (nombre, apellidos, telefono, correo, parentesco, plantel_id).
   - `asp_net_users`: `user_name = email = correo`, `normalized_*` en mayúsculas,
     `email_confirmed = false`, `correo_por_verificar = true`, `activo = true`, `tutor_id`,
     `nombre_completo`, `password_hash` en **formato V3 de ASP.NET Identity** (PBKDF2-HMAC-SHA512,
     100 000 iteraciones, sal de 16 bytes, el mismo que ya sabe verificar), `security_stamp` y
     `concurrency_stamp` nuevos, `lockout_enabled = true`.
   - `asp_net_user_roles` con el rol **Tutor** (nunca otro).
   - `consentimientos` (usuario_id, version_aviso vigente, medio = 'app', ip).
   - Bitácora `REGISTRO_TUTOR`.
   - Mandar el código (reglas de arriba).

Respuesta (igual en los dos casos): `201 { "mensaje": "Te enviamos un código de 6 dígitos a rosa@ejemplo.mx.", "reenviarEnSegundos": 60 }`.

### `POST /api/registro/verificar` — sin sesión
`{ "correo": "...", "codigo": "123456" }` →
`200 { "mensaje": "Tu correo quedó confirmado." }`, o bien
`400 { "codigo": "CODIGO_INCORRECTO", "error": "El código no es correcto. Te quedan 3 intentos." }` /
`400 { "codigo": "CODIGO_VENCIDO", "error": "El código no es válido o ya venció. Pide uno nuevo." }`.

### `POST /api/registro/reenviar` — sin sesión ("Reenviar código")
`{ "correo": "..." }` → siempre `200 { "mensaje": "Si la cuenta necesita confirmar su correo, te enviamos un código nuevo.", "reenviarEnSegundos": 60 }`.

### Cambio en `POST /api/login`
Si la cuenta tiene `correo_por_verificar = true` **y la contraseña es correcta**: mandar un código
nuevo (si el límite lo permite) y responder
`403 { "codigo": "CORREO_POR_VERIFICAR", "error": "Confirma tu correo con el código que te enviamos." }`.
La app abre entonces "Confirma tu correo". Con contraseña incorrecta, el 401 de siempre
(cuenta como intento fallido para el bloqueo).

### `GET /api/solicitudes-alumno` — 🔒 rol Tutor
Las solicitudes del tutor de la sesión, la más nueva primero:
`200 [{ "id": 7, "nombre": "Luis", "apellidos": "Pérez", "plantel": "…", "nivel": "Primaria", "grado": 4, "grupo": "B", "estado": "Pendiente", "motivoRechazo": null, "creadaEn": "2026-12-02T18:00:00Z" }]`.

### `POST /api/solicitudes-alumno` — 🔒 rol Tutor
```json
{ "plantelId": 1, "nombre": "Luis", "apellidos": "Pérez", "fechaNacimiento": "2017-03-25",
  "nivel": "Primaria", "grado": 4, "grupo": "B", "usaLentes": false, "curp": "PEXL170325HHGRXSA1" }
```
Validar igual que `Models/Alumno.cs`: CURP con formato oficial y la fecha igual a la de la CURP (la app la pide
siempre; las versiones anteriores no la mandan y Dirección la captura al aprobar), nombre 2–80, apellidos 2–100, fecha real no futura con
edad 5–17, nivel Primaria/Secundaria, grado 1–6 (1–3 en secundaria), grupo A–F y escuela activa.
Máximo **10 solicitudes pendientes** por tutor (`429 { "codigo": "DEMASIADAS_SOLICITUDES" }`).
El `tutor_id` sale **de la sesión**, nunca del cuerpo.
Crear la fila `Pendiente`, avisar a Dirección de esa escuela (notificación tipo
`SOLICITUD_ALUMNO`, ruta `solicitudes-alumno`, igual que `Notificador.APersonalDeLaEscuelaAsync`)
y responder `201` con la solicitud.

## Lo que hace el portal (ya implementado)

- **Login web**: una cuenta con `correo_por_verificar` y contraseña correcta va a
  `Cuenta/VerificarCorreo` (y se le manda un código). `SignInManagerEyesofter.CanSignInAsync`
  bloquea cualquier otro camino (Google incluido).
- **`Cuenta/VerificarCorreo`**: escribir el código y botón **"Reenviar código"** con cuenta regresiva
  de 60 s (`wwwroot/js/reenviar-codigo.js`). Enlace en el login: *"¿Te registraste en la app y no
  confirmaste tu correo?"*.
- **`SolicitudesAlumno`** (solo Dirección, filtrado por escuela): pestañas Por revisar / Aprobadas /
  Rechazadas. *Aprobar* crea el alumno con matrícula (única en la escuela) y grupo opcional, en
  una transacción, y avisa al tutor. *Rechazar* pide motivo (5–300) y avisa al tutor. Las dos
  operaciones "reclaman" la solicitud con un `UPDATE ... WHERE estado = 'Pendiente'`: si dos
  personas la revisan a la vez, solo una gana.

## Pendiente / sugerencias para Ktor

- Borrar cuentas con `correo_por_verificar = true` y más de 7 días (y su tutor sin alumnos), para
  que un correo mal escrito no deje cuentas huérfanas.
- Mostrar en el panel de Dirección de la app (rol Administrador) el número de solicitudes pendientes.

## Cómo probar de punta a punta (cuando Ktor tenga las rutas)

1. App → *¿Eres tutor? Crea tu cuenta* → llenar datos → *Crear cuenta*.
2. Revisar el correo y escribir el código. Probar *Reenviar código* (se deshabilita 60 s).
3. Iniciar sesión → *Mis alumnos* → *Dar de alta a un alumno* → *Enviar a la escuela* (queda *En revisión*).
4. Portal con Dirección → *Más → Solicitudes de alumnos* → *Revisar* → poner matrícula → *Aprobar*.
5. En la app llega el aviso; *Mis alumnos* muestra *Aprobada*.
6. Probar el atajo: crear otra cuenta, **no** confirmar, intentar entrar en la app (abre
   "Confirma tu correo") y en el portal (abre `Cuenta/VerificarCorreo`).
