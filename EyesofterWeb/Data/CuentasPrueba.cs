using EyesofterWeb.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;     // Page(), Column(), Text()... para la receta ficticia en PDF
using QuestPDF.Helpers;    // PageSizes

namespace EyesofterWeb.Data
{
    /// <summary>
    /// Cuentas de prueba permanentes, una por rol, para recorrer la interfaz de cada perfil en
    /// producción sin tocar datos de escuelas reales.
    ///
    /// Se activan con CUENTAS_PRUEBA_PASSWORD (la decide quien despliega; no está en el código ni
    /// en el README). Los correos salen de CUENTAS_PRUEBA_CORREO (o ADMIN_CORREO) con "+rol":
    /// con micorreo@gmail.com quedan micorreo+direccion@gmail.com, micorreo+enfermeria@gmail.com,
    /// micorreo+tutor@gmail.com, micorreo+tutor2@gmail.com, micorreo+alumno@gmail.com y
    /// micorreo+especialista@gmail.com. Además hay ocho alumnos ficticios con casos en cada etapa
    /// (abierto, en seguimiento con pase y cita, receta por revisar, cerrado) y dos verdes.
    /// Gmail y Outlook entregan esos correos al buzón original, así que recuperar la contraseña
    /// llega a quien las configuró.
    ///
    /// Viven en una escuela ficticia aparte ("Escuela de prueba"): la Dirección y la Enfermería de
    /// prueba solo ven esa escuela, y el tutor, el alumno y la clínica de prueba solo tienen datos
    /// ficticios. Dirección y Enfermería de prueba también deben activar la verificación en dos pasos.
    ///
    /// Se revisa en cada arranque: si falta algo se vuelve a crear, el pase de prueba se renueva
    /// cuando vence y, si cambia CUENTAS_PRUEBA_PASSWORD, las cuentas toman la nueva contraseña.
    /// </summary>
    public static class CuentasPrueba
    {
        public const string ClaveEscuela = "PRUEBA0001";
        public const string NombreEscuela = "Escuela de prueba (datos ficticios)";
        public const string NombreClinica = "Óptica de prueba EYESOFTER (ficticia)";
        private const string MatriculaHijo = "PRB0001";
        private const string MatriculaHija = "PRB0002";

        public static string Correo(string correoBase, string rol)
        {
            var arroba = correoBase.LastIndexOf('@');
            var usuario = correoBase[..arroba];
            var mas = usuario.IndexOf('+');
            if (mas >= 0) usuario = usuario[..mas];
            return $"{usuario}+{rol}{correoBase[arroba..]}".ToLowerInvariant();
        }

        public static async Task AsegurarAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager, ILogger logger,
            string correoBase, string password)
        {
            var escuela = await db.Planteles.FirstOrDefaultAsync(p => p.Clave == ClaveEscuela);
            if (escuela is null)
            {
                escuela = new Plantel { Nombre = NombreEscuela, Clave = ClaveEscuela, Activo = true };
                db.Planteles.Add(escuela);
                await db.SaveChangesAsync();
                logger.LogInformation("Escuela de prueba creada (id {Id}).", escuela.Id);
            }

            var clinica = await db.Clinicas.FirstOrDefaultAsync(c => c.Nombre == NombreClinica);
            if (clinica is null)
            {
                clinica = new Clinica
                {
                    Nombre = NombreClinica, Tipo = TipoClinica.Optica, Direccion = "Clínica ficticia para pruebas", Ciudad = "Tulancingo",
                    CodigoPostal = "43600", Latitud = 20.0830, Longitud = -98.3630, Telefono = "0000000000", EsAsociada = true,
                    Horario = "Solo para pruebas del sistema"
                };
                db.Clinicas.Add(clinica);
                await db.SaveChangesAsync();
            }

            var correoTutor = Correo(correoBase, "tutor");
            // El tutor original se busca por su nombre: la escuela de prueba ahora tiene más tutores.
            var tutor = await db.Tutores.FirstOrDefaultAsync(t => t.PlantelId == escuela.Id && t.Nombre == "Tutor" && t.Apellidos == "De Prueba");
            if (tutor is null)
            {
                tutor = new Tutor { Nombre = "Tutor", Apellidos = "De Prueba", Telefono = "0000000000", Correo = correoTutor, Parentesco = "Madre", PlantelId = escuela.Id };
                db.Tutores.Add(tutor);
                await db.SaveChangesAsync();
            }

            var hijo = await db.Alumnos.FirstOrDefaultAsync(a => a.PlantelId == escuela.Id && a.Matricula == MatriculaHijo);
            if (hijo is null)
            {
                var hoy = DateTime.Today;
                var campana = new Campana { Nombre = "Campaña de prueba", CicloEscolar = $"{hoy.Year}-{hoy.Year + 1}", FechaInicio = hoy.AddDays(-30), PlantelId = escuela.Id };
                db.Campanas.Add(campana);
                hijo = new Alumno { Matricula = MatriculaHijo, Nombre = "Alumno", Apellidos = "De Prueba", FechaNacimiento = new DateTime(2016, 4, 10), Nivel = NivelEducativo.Primaria, Grado = 4, Grupo = "A", TutorId = tutor.Id, PlantelId = escuela.Id };
                var hija = new Alumno { Matricula = MatriculaHija, Nombre = "Alumna", Apellidos = "De Prueba", FechaNacimiento = new DateTime(2018, 9, 3), Nivel = NivelEducativo.Primaria, Grado = 2, Grupo = "B", TutorId = tutor.Id, PlantelId = escuela.Id };
                db.Alumnos.AddRange(hijo, hija);
                await db.SaveChangesAsync();

                var rojo = new Tamizaje { Folio = $"PRB-{campana.CicloEscolar}-{MatriculaHijo}", AlumnoId = hijo.Id, CampanaId = campana.Id, Fecha = hoy.AddDays(-10), Semaforo = Semaforo.Rojo,
                                          AgudezaOjoDerecho = "20/70", AgudezaOjoIzquierdo = "20/50", Observaciones = "Dato ficticio de prueba.", Origen = "escritorio" };
                var amarillo = new Tamizaje { Folio = $"PRB-{campana.CicloEscolar}-{MatriculaHija}", AlumnoId = hija.Id, CampanaId = campana.Id, Fecha = hoy.AddDays(-5), Semaforo = Semaforo.Amarillo,
                                              AgudezaOjoDerecho = "20/30", AgudezaOjoIzquierdo = "20/40", Observaciones = "Dato ficticio de prueba.", Origen = "escritorio" };
                db.Tamizajes.AddRange(rojo, amarillo);
                await db.SaveChangesAsync();

                var casoRojo = new Caso { Folio = $"PRB-{hoy.Year}-0001", AlumnoId = hijo.Id, TamizajeId = rojo.Id, ClinicaId = clinica.Id, Semaforo = Semaforo.Rojo, Estado = EstadoCaso.EnSeguimiento,
                                          FechaDeteccion = rojo.Fecha, AgudezaOjoDerecho = rojo.AgudezaOjoDerecho, AgudezaOjoIzquierdo = rojo.AgudezaOjoIzquierdo, Observaciones = rojo.Observaciones, RegistradoPor = "escritorio" };
                var casoAmarillo = new Caso { Folio = $"PRB-{hoy.Year}-0002", AlumnoId = hija.Id, TamizajeId = amarillo.Id, Semaforo = Semaforo.Amarillo, Estado = EstadoCaso.Abierto,
                                              FechaDeteccion = amarillo.Fecha, AgudezaOjoDerecho = amarillo.AgudezaOjoDerecho, AgudezaOjoIzquierdo = amarillo.AgudezaOjoIzquierdo, Observaciones = amarillo.Observaciones, RegistradoPor = "escritorio" };
                db.Casos.AddRange(casoRojo, casoAmarillo);
                await db.SaveChangesAsync();
                db.EventosCaso.AddRange(
                    new EventoCaso { CasoId = casoRojo.Id, Tipo = TipoEvento.Tamizaje, Fecha = casoRojo.FechaDeteccion, Descripcion = "Tamizaje de prueba: OD 20/70, OI 20/50. Semáforo rojo.", RegistradoPor = "escritorio" },
                    new EventoCaso { CasoId = casoAmarillo.Id, Tipo = TipoEvento.Tamizaje, Fecha = casoAmarillo.FechaDeteccion, Descripcion = "Tamizaje de prueba: OD 20/30, OI 20/40. Semáforo amarillo.", RegistradoPor = "escritorio" });
                await db.SaveChangesAsync();
                logger.LogInformation("Datos ficticios de la escuela de prueba creados.");
            }

            if (!await db.Convenios.AnyAsync(c => c.PlantelId == escuela.Id && c.ClinicaId == clinica.Id))
            {
                db.Convenios.Add(new Convenio { PlantelId = escuela.Id, ClinicaId = clinica.Id, Descuento = 20, Beneficio = "Convenio ficticio de prueba: 20 % de descuento en armazones.", Activo = true });
                await db.SaveChangesAsync();
            }

            // El especialista de prueba siempre tiene un pase vigente que validar.
            var casoConPase = await db.Casos.FirstOrDefaultAsync(c => c.AlumnoId == hijo.Id && c.ClinicaId == clinica.Id && c.Estado != EstadoCaso.Cerrado);
            if (casoConPase is not null && !await db.Pases.AnyAsync(p => p.CasoId == casoConPase.Id && p.Estado == EstadoPase.Vigente && p.ExpiraEn > DateTime.UtcNow))
            {
                db.Pases.Add(new Pase { CasoId = casoConPase.Id, ClinicaId = clinica.Id, Codigo = Servicios.Expedientes.NuevoCodigoPase(), ExpiraEn = DateTime.UtcNow.AddDays(60) });
                await db.SaveChangesAsync();
            }

            var escuelaId = escuela.Id;
            await AsegurarCuentaAsync(userManager, logger, Correo(correoBase, "direccion"), "Dirección de prueba", password, Roles.Administrador,
                u => u.Planteles.Add(new UsuarioPlantel { UsuarioId = u.Id, PlantelId = escuelaId }));
            await AsegurarCuentaAsync(userManager, logger, Correo(correoBase, "enfermeria"), "Enfermería de prueba", password, Roles.Enfermeria,
                u => u.Planteles.Add(new UsuarioPlantel { UsuarioId = u.Id, PlantelId = escuelaId }));
            await AsegurarCuentaAsync(userManager, logger, correoTutor, "Tutor De Prueba", password, Roles.Tutor, u => u.TutorId = tutor.Id);
            await AsegurarCuentaAsync(userManager, logger, Correo(correoBase, "alumno"), "Alumno De Prueba", password, Roles.Alumno, u => u.AlumnoId = hijo.Id);
            await AsegurarCuentaAsync(userManager, logger, Correo(correoBase, "especialista"), "Especialista de prueba", password, Roles.Especialista, u => u.ClinicaId = clinica.Id);

            // Más alumnos y casos en distintas etapas, para ver cada perfil con datos (ver abajo).
            await AsegurarEscenariosAsync(db, userManager, logger, correoBase, password, escuela, clinica);
        }

        // ======================================================================
        // ESCENARIOS DE PRUEBA
        // Seis alumnos más, todos ficticios, para que cada rol tenga algo que ver:
        //
        //   Tutor 2 (con cuenta "+tutor2"):
        //     PRB0003 Mateo  · rojo     · en seguimiento: pase QR vigente y cita solicitada
        //     PRB0004 Valeria· amarillo · en seguimiento: receta subida, pendiente de revisar
        //   Tutor 3 (sin cuenta: Enfermería debe avisarle por teléfono):
        //     PRB0005 Camila · rojo     · abierto: aún nadie ha elegido clínica
        //     PRB0006 Diego  · amarillo · cerrado: atendido con el pase QR
        //     PRB0007 Sofía  · verde    · solo tamizaje (sin caso)
        //   Sin hermanos:
        //     PRB0008 Andrés · verde    · solo tamizaje (sin caso)
        //
        // Cada alumno se crea solo si su matrícula todavía no existe en la escuela de prueba,
        // así que esto también funciona en una base que ya tenía la escuela de prueba.
        // ======================================================================
        private static async Task AsegurarEscenariosAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager, ILogger logger,
            string correoBase, string password, Plantel escuela, Clinica clinica)
        {
            var hoy = DateTime.Today;

            // La campaña de la escuela de prueba (se crea con los primeros datos; si faltara, se crea aquí).
            var campana = await db.Campanas.FirstOrDefaultAsync(c => c.PlantelId == escuela.Id);
            if (campana is null)
            {
                campana = new Campana
                {
                    Nombre = "Campaña de prueba",
                    CicloEscolar = $"{hoy.Year}-{hoy.Year + 1}",
                    FechaInicio = hoy.AddDays(-30),
                    PlantelId = escuela.Id
                };
                db.Campanas.Add(campana);
                await db.SaveChangesAsync();
            }

            // Tutor 2: tiene cuenta, así se ve la perspectiva de una familia con dos casos activos.
            var correoTutor2 = Correo(correoBase, "tutor2");
            var tutor2 = await db.Tutores.FirstOrDefaultAsync(t => t.PlantelId == escuela.Id && t.Correo == correoTutor2);
            if (tutor2 is null)
            {
                tutor2 = new Tutor
                {
                    Nombre = "Rosa",
                    Apellidos = "Prueba Vargas",
                    Telefono = "0000000002",
                    Correo = correoTutor2,
                    Parentesco = "Madre",
                    PlantelId = escuela.Id
                };
                db.Tutores.Add(tutor2);
                await db.SaveChangesAsync();
            }

            // Tutor 3: SIN cuenta (caso real frecuente). Sin correo, para que nunca se le envíe nada.
            var tutor3 = await db.Tutores.FirstOrDefaultAsync(t => t.PlantelId == escuela.Id && t.Nombre == "Jorge" && t.Apellidos == "Prueba Salas");
            if (tutor3 is null)
            {
                tutor3 = new Tutor
                {
                    Nombre = "Jorge",
                    Apellidos = "Prueba Salas",
                    Telefono = "0000000003",
                    Parentesco = "Padre",
                    PlantelId = escuela.Id
                };
                db.Tutores.Add(tutor3);
                await db.SaveChangesAsync();
            }

            // La cuenta del tutor 2 va antes de los casos: la cita y la receta las "subió" él.
            await AsegurarCuentaAsync(userManager, logger, correoTutor2, "Rosa Prueba Vargas", password, Roles.Tutor, u => u.TutorId = tutor2.Id);
            var usuarioTutor2 = await userManager.FindByEmailAsync(correoTutor2);
            if (usuarioTutor2 is null) return;   // si no se pudo crear, el error ya quedó en el log

            // ---------- PRB0003 · Mateo · rojo · en seguimiento con pase y cita ----------
            if (!await ExisteAlumnoAsync(db, escuela.Id, "PRB0003"))
            {
                var (_, caso) = await CrearAlumnoConCasoAsync(db, escuela, campana, tutor2, "PRB0003", "Mateo", "Prueba Vargas",
                    new DateTime(2013, 2, 18), NivelEducativo.Secundaria, 1, "A", diasAtras: 12, Semaforo.Rojo, "20/80", "20/60",
                    "Entrecierra los ojos al leer el pizarrón. Dato ficticio de prueba.", folio: 3, EstadoCaso.EnSeguimiento);

                caso.ClinicaId = clinica.Id;
                db.Pases.Add(new Pase
                {
                    CasoId = caso.Id,
                    ClinicaId = clinica.Id,
                    Codigo = Servicios.Expedientes.NuevoCodigoPase(),
                    ExpiraEn = DateTime.UtcNow.AddDays(60)
                });
                db.Citas.Add(new Cita
                {
                    CasoId = caso.Id,
                    ClinicaId = clinica.Id,
                    FechaPreferida = hoy.AddDays(4),
                    Horario = "Por la tarde",
                    Comentario = "Cita ficticia de prueba.",
                    Estado = EstadoCita.Solicitada,
                    SolicitadaPorId = usuarioTutor2.Id
                });
                db.EventosCaso.AddRange(
                    Evento(caso, TipoEvento.AvisoTutor, hoy.AddDays(-12), "Se notificó el resultado al tutor por la app.", "sistema"),
                    Evento(caso, TipoEvento.Destino, hoy.AddDays(-9), $"Destino: {clinica.Nombre} (asociada). Se generó el pase médico con QR.", correoTutor2),
                    Evento(caso, TipoEvento.Cita, hoy.AddDays(-2), $"La familia solicitó cita para el {hoy.AddDays(4):dd/MM/yyyy}, por la tarde.", correoTutor2));
                await db.SaveChangesAsync();
            }

            // ---------- PRB0004 · Valeria · amarillo · receta pendiente de revisar ----------
            if (!await ExisteAlumnoAsync(db, escuela.Id, "PRB0004"))
            {
                var (alumno, caso) = await CrearAlumnoConCasoAsync(db, escuela, campana, tutor2, "PRB0004", "Valeria", "Prueba Vargas",
                    new DateTime(2012, 7, 5), NivelEducativo.Secundaria, 2, "B", diasAtras: 20, Semaforo.Amarillo, "20/40", "20/30",
                    "Dato ficticio de prueba.", folio: 4, EstadoCaso.EnSeguimiento);

                // Clínica NO asociada: la familia la escribió a mano y por eso sube la receta.
                caso.ClinicaDestinoManual = "Consultorio particular (ficticio)";
                var receta = RecetaFicticiaPdf(alumno, caso);
                db.Comprobantes.Add(new Comprobante
                {
                    CasoId = caso.Id,
                    SubidoPorId = usuarioTutor2.Id,
                    Tipo = TipoComprobante.Receta,
                    ContentType = "application/pdf",
                    TamanoBytes = receta.Length,
                    Contenido = receta,
                    SubidoEn = DateTime.UtcNow.AddDays(-1),
                    Estado = EstadoComprobante.Pendiente
                });
                db.EventosCaso.AddRange(
                    Evento(caso, TipoEvento.AvisoTutor, hoy.AddDays(-20), "Se notificó el resultado al tutor por la app.", "sistema"),
                    Evento(caso, TipoEvento.Destino, hoy.AddDays(-15), "Destino: Consultorio particular (ficticio), no asociado. Se entregó el resumen del tamizaje.", correoTutor2),
                    Evento(caso, TipoEvento.Comprobante, hoy.AddDays(-1), "La familia subió una receta. Pendiente de revisión.", correoTutor2));
                await db.SaveChangesAsync();
            }

            // ---------- PRB0005 · Camila · rojo · abierto, tutor sin cuenta ----------
            if (!await ExisteAlumnoAsync(db, escuela.Id, "PRB0005"))
            {
                await CrearAlumnoConCasoAsync(db, escuela, campana, tutor3, "PRB0005", "Camila", "Prueba Salas",
                    new DateTime(2017, 11, 22), NivelEducativo.Primaria, 3, "A", diasAtras: 6, Semaforo.Rojo, "20/70", "20/70",
                    "Se acerca mucho al cuaderno. Dato ficticio de prueba.", folio: 5, EstadoCaso.Abierto);
                // Solo el evento de tamizaje: el tutor no tiene cuenta y Enfermería aún no le llama.
            }

            // ---------- PRB0006 · Diego · amarillo · cerrado tras la atención con el pase ----------
            if (!await ExisteAlumnoAsync(db, escuela.Id, "PRB0006"))
            {
                var (_, caso) = await CrearAlumnoConCasoAsync(db, escuela, campana, tutor3, "PRB0006", "Diego", "Prueba Salas",
                    new DateTime(2015, 3, 9), NivelEducativo.Primaria, 5, "A", diasAtras: 28, Semaforo.Amarillo, "20/40", "20/40",
                    "Dato ficticio de prueba.", folio: 6, EstadoCaso.Cerrado);

                caso.ClinicaId = clinica.Id;
                caso.FechaAtencion = hoy.AddDays(-14);
                caso.FechaCierre = hoy.AddDays(-10);
                var pase = new Pase
                {
                    CasoId = caso.Id,
                    ClinicaId = clinica.Id,
                    Codigo = Servicios.Expedientes.NuevoCodigoPase(),
                    ExpiraEn = DateTime.UtcNow.AddDays(30),
                    Estado = EstadoPase.Usado,
                    UsadoEn = DateTime.UtcNow.AddDays(-14),
                    UsadoPor = Correo(correoBase, "especialista")
                };
                db.Pases.Add(pase);
                await db.SaveChangesAsync();

                db.Atenciones.Add(new Atencion
                {
                    CasoId = caso.Id,
                    ClinicaId = clinica.Id,
                    Fecha = hoy.AddDays(-14),
                    Valoracion = "Valoración ficticia de prueba: se indicaron lentes para ver de lejos.",
                    Indicaciones = "Usar los lentes en clase. Revisión en 6 meses.",
                    CorreccionOptica = true,
                    Origen = OrigenAtencion.PaseQr,
                    PaseId = pase.Id,
                    RegistradoPor = Correo(correoBase, "especialista")
                });
                db.EventosCaso.AddRange(
                    Evento(caso, TipoEvento.AvisoTutor, hoy.AddDays(-27), "Enfermería avisó al tutor por teléfono (no tiene cuenta).", Correo(correoBase, "enfermeria")),
                    Evento(caso, TipoEvento.Destino, hoy.AddDays(-25), $"Destino: {clinica.Nombre} (asociada). Se generó el pase médico con QR.", Correo(correoBase, "enfermeria")),
                    Evento(caso, TipoEvento.Atencion, hoy.AddDays(-14), $"Atención en {clinica.Nombre} (pase con QR). Se indicó corrección óptica.", Correo(correoBase, "especialista")),
                    Evento(caso, TipoEvento.Cierre, hoy.AddDays(-10), "Caso cerrado: alumno atendido y con lentes.", Correo(correoBase, "enfermeria")));
                await db.SaveChangesAsync();
            }

            // ---------- PRB0007 y PRB0008 · verdes: solo tamizaje, sin caso ----------
            if (!await ExisteAlumnoAsync(db, escuela.Id, "PRB0007"))
            {
                await CrearAlumnoVerdeAsync(db, escuela, campana, tutor3, "PRB0007", "Sofía", "Prueba Salas",
                    new DateTime(2019, 1, 15), NivelEducativo.Primaria, 1, "B", diasAtras: 8);
            }
            if (!await ExisteAlumnoAsync(db, escuela.Id, "PRB0008"))
            {
                await CrearAlumnoVerdeAsync(db, escuela, campana, tutor2, "PRB0008", "Andrés", "Prueba Vargas",
                    new DateTime(2011, 10, 2), NivelEducativo.Secundaria, 3, "A", diasAtras: 8);
            }
        }

        private static Task<bool> ExisteAlumnoAsync(ApplicationDbContext db, int plantelId, string matricula) =>
            db.Alumnos.AnyAsync(a => a.PlantelId == plantelId && a.Matricula == matricula);

        /// <summary>Crea alumno, tamizaje, caso y el evento de tamizaje. Devuelve el alumno y el caso.</summary>
        private static async Task<(Alumno Alumno, Caso Caso)> CrearAlumnoConCasoAsync(ApplicationDbContext db, Plantel escuela, Campana campana, Tutor tutor,
            string matricula, string nombre, string apellidos, DateTime nacimiento, NivelEducativo nivel, int grado, string grupo,
            int diasAtras, Semaforo semaforo, string od, string oi, string observaciones, int folio, EstadoCaso estado)
        {
            var alumno = new Alumno
            {
                Matricula = matricula, Nombre = nombre, Apellidos = apellidos, FechaNacimiento = nacimiento,
                Nivel = nivel, Grado = grado, Grupo = grupo, TutorId = tutor.Id, PlantelId = escuela.Id
            };
            db.Alumnos.Add(alumno);
            await db.SaveChangesAsync();

            var tamizaje = new Tamizaje
            {
                Folio = $"PRB-{campana.CicloEscolar}-{matricula}", AlumnoId = alumno.Id, CampanaId = campana.Id,
                Fecha = DateTime.Today.AddDays(-diasAtras), Semaforo = semaforo,
                AgudezaOjoDerecho = od, AgudezaOjoIzquierdo = oi, Observaciones = observaciones, Origen = "escritorio"
            };
            db.Tamizajes.Add(tamizaje);
            await db.SaveChangesAsync();

            var caso = new Caso
            {
                Folio = $"PRB-{DateTime.Today.Year}-{folio:0000}", AlumnoId = alumno.Id, TamizajeId = tamizaje.Id,
                Semaforo = semaforo, Estado = estado, FechaDeteccion = tamizaje.Fecha,
                AgudezaOjoDerecho = od, AgudezaOjoIzquierdo = oi, Observaciones = observaciones, RegistradoPor = "escritorio"
            };
            db.Casos.Add(caso);
            await db.SaveChangesAsync();

            var color = semaforo == Semaforo.Rojo ? "rojo" : "amarillo";
            db.EventosCaso.Add(Evento(caso, TipoEvento.Tamizaje, tamizaje.Fecha, $"Tamizaje de prueba: OD {od}, OI {oi}. Semáforo {color}.", "escritorio"));
            await db.SaveChangesAsync();
            return (alumno, caso);
        }

        /// <summary>Alumno con tamizaje verde: cuenta en los indicadores, pero no abre caso.</summary>
        private static async Task CrearAlumnoVerdeAsync(ApplicationDbContext db, Plantel escuela, Campana campana, Tutor tutor,
            string matricula, string nombre, string apellidos, DateTime nacimiento, NivelEducativo nivel, int grado, string grupo, int diasAtras)
        {
            var alumno = new Alumno
            {
                Matricula = matricula, Nombre = nombre, Apellidos = apellidos, FechaNacimiento = nacimiento,
                Nivel = nivel, Grado = grado, Grupo = grupo, TutorId = tutor.Id, PlantelId = escuela.Id
            };
            db.Alumnos.Add(alumno);
            await db.SaveChangesAsync();
            db.Tamizajes.Add(new Tamizaje
            {
                Folio = $"PRB-{campana.CicloEscolar}-{matricula}", AlumnoId = alumno.Id, CampanaId = campana.Id,
                Fecha = DateTime.Today.AddDays(-diasAtras), Semaforo = Semaforo.Verde,
                AgudezaOjoDerecho = "20/20", AgudezaOjoIzquierdo = "20/20", Observaciones = "Dato ficticio de prueba.", Origen = "escritorio"
            });
            await db.SaveChangesAsync();
        }

        private static EventoCaso Evento(Caso caso, TipoEvento tipo, DateTime fecha, string descripcion, string registradoPor) =>
            new() { CasoId = caso.Id, Tipo = tipo, Fecha = fecha, Descripcion = descripcion, RegistradoPor = registradoPor };

        /// <summary>
        /// Una "receta" en PDF claramente marcada como ficticia, para que Enfermería tenga algo que
        /// abrir en Comprobantes → Revisar. Se genera con QuestPDF (ya se usa para los reportes).
        /// </summary>
        private static byte[] RecetaFicticiaPdf(Alumno alumno, Caso caso) =>
            Document.Create(doc => doc.Page(pagina =>
            {
                pagina.Size(PageSizes.A5);
                pagina.Margin(36);
                pagina.Content().Column(col =>
                {
                    col.Spacing(10);
                    col.Item().Text("DOCUMENTO FICTICIO DE PRUEBA").Bold().FontSize(16);
                    col.Item().Text("Receta de ejemplo para probar la revisión de comprobantes en EYESOFTER.");
                    col.Item().Text($"Alumno: {alumno.Nombre} {alumno.Apellidos}");
                    col.Item().Text($"Caso: {caso.Folio}");
                    col.Item().Text("Indicación: lentes para ver de lejos (dato inventado).");
                    col.Item().Text("No tiene validez médica.").Italic();
                });
            })).GeneratePdf();

        private static async Task AsegurarCuentaAsync(UserManager<ApplicationUser> userManager, ILogger logger,
            string correo, string nombre, string password, string rol, Action<ApplicationUser> vincular)
        {
            var existente = await userManager.FindByEmailAsync(correo);
            if (existente is null)
            {
                await DbSeeder.CrearUsuarioAsync(userManager, logger, correo, nombre, password, rol, vincular);
                return;
            }
            if (!await userManager.IsInRoleAsync(existente, rol)) await userManager.AddToRoleAsync(existente, rol);
            // CUENTAS_PRUEBA_PASSWORD manda: si se cambió en Railway, la cuenta toma la nueva.
            if (!await userManager.CheckPasswordAsync(existente, password))
            {
                var token = await userManager.GeneratePasswordResetTokenAsync(existente);
                var r = await userManager.ResetPasswordAsync(existente, token, password);
                if (r.Succeeded) logger.LogInformation("Cuenta de prueba {Correo}: contraseña actualizada desde CUENTAS_PRUEBA_PASSWORD.", correo);
                else logger.LogError("No se pudo actualizar la contraseña de {Correo}: {Errores}", correo, string.Join("; ", r.Errors.Select(e => e.Description)));
            }
        }
    }
}
