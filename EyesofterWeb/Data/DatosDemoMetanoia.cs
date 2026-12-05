using EyesofterWeb.Validation;
using System.Text.Json;
using EyesofterWeb.Models;
using EyesofterWeb.Servicios;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace EyesofterWeb.Data
{
    /// <summary>
    /// Datos de DEMOSTRACIÓN para la Escuela Primaria-Secundaria METANOIA: familias, alumnos por grupo,
    /// tamizajes de la campaña, casos en todas sus etapas, pases, citas, comprobantes, atenciones y
    /// avisos. Sirve para presentar el sistema cuando la escuela está de vacaciones.
    ///
    /// <para><b>Se activa</b> con <c>DEMO_METANOIA_PASSWORD</c> (contraseña de TODAS las cuentas de
    /// demostración; la decide quien despliega). Los correos salen de <c>DEMO_METANOIA_CORREO</c>
    /// (o <c>CUENTAS_PRUEBA_CORREO</c> / <c>ADMIN_CORREO</c>) con "+mtn.…": con micorreo@gmail.com, la
    /// mamá María López queda como <c>micorreo+mtn.maria.lopez.007@gmail.com</c>. Así nunca se escribe
    /// a personas reales y Gmail entrega todo al buzón de quien lo configuró.</para>
    ///
    /// <para><b>Se borra</b> con <c>DEMO_METANOIA_BORRAR=true</c>: quita alumnos (matrícula que empieza
    /// con <see cref="PrefijoMatricula"/>), sus expedientes, los tutores y las cuentas "+mtn.". No toca
    /// nada más de la escuela.</para>
    ///
    /// <para>Es idempotente: si ya existe, no duplica. Las notificaciones se crean con
    /// <c>pendiente_envio = false</c> para que el servidor no mande push ni correo a nadie.</para>
    /// </summary>
    public static class DatosDemoMetanoia
    {
        /// <summary>Todas las matrículas de demostración empiezan así (para poder borrarlas).</summary>
        public const string PrefijoMatricula = "MT26";
        public const string MarcaCorreo = "+mtn.";
        private const string NombreCampana = "Campaña de salud visual · otoño 2026";
        private const string NombreCampanaAnterior = "Campaña de salud visual · primavera 2026";

        /// <summary>Alumnos por grupo de secundaria (los de primaria van de 12 a 16, al azar).</summary>
        public const int AlumnosPorGrupoSecundaria = 6;

        /// <summary>Familias con dos hijos en la escuela; el resto de los alumnos tiene su propio tutor.</summary>
        public const int HermanosPares = 3;

        public sealed record Resumen(int Tutores, int Alumnos, int Tamizajes, int Casos, int Citas, int Comprobantes, int Cuentas);

        private static readonly string[] NombresNina = { "Ximena", "Valentina", "Regina", "Sofía", "Camila", "Renata", "Fernanda", "Natalia", "Mariana", "Daniela", "Isabella", "Victoria", "Andrea", "Paola", "Lucía", "Ana Paula", "Valeria", "Romina", "Itzel", "Montserrat", "Abril", "Jimena", "Emilia", "Alejandra", "Guadalupe", "Citlali", "Danna", "Arantza" };
        private static readonly string[] NombresNino = { "Santiago", "Mateo", "Sebastián", "Leonardo", "Emiliano", "Diego", "Miguel Ángel", "Daniel", "Alexander", "Iker", "Gael", "Jesús", "Tadeo", "Carlos", "Ángel", "José Luis", "Ricardo", "Fernando", "Rodrigo", "Josué", "Axel", "Iván", "Kevin", "Uriel", "Aarón", "Luis Ángel", "Joaquín", "Bruno" };
        private static readonly string[] NombresMama = { "María", "Guadalupe", "Verónica", "Adriana", "Claudia", "Gabriela", "Patricia", "Leticia", "Rocío", "Alejandra", "Karina", "Norma", "Laura", "Elizabeth", "Araceli", "Silvia", "Miriam", "Yesenia", "Lorena", "Diana" };
        private static readonly string[] NombresPapa = { "José", "Juan Carlos", "Alejandro", "Francisco", "Jorge", "Roberto", "Eduardo", "Ricardo", "Martín", "Arturo", "Raúl", "Óscar", "Fernando", "Héctor", "Javier", "Sergio" };
        private static readonly string[] Apellidos = { "Hernández", "García", "Martínez", "López", "González", "Pérez", "Rodríguez", "Sánchez", "Ramírez", "Cruz", "Flores", "Gómez", "Morales", "Vázquez", "Reyes", "Jiménez", "Torres", "Díaz", "Gutiérrez", "Ruiz", "Mendoza", "Aguilar", "Ortiz", "Castillo", "Romero", "Islas", "Escamilla", "Olvera", "Cabrera", "Téllez", "Lira", "Trejo", "Zúñiga", "Vargas", "Cortés", "Monroy", "Ángeles", "Baños", "Copca", "Godínez", "Ugalde", "Badillo", "Pacheco", "Rangel", "Serrano", "Villegas", "Ochoa", "Mejía", "Salinas", "Ávila", "Barrera", "Chávez", "Navarro", "Bautista", "Arteaga", "Meneses", "Oropeza", "Quezada", "Solís", "Tovar" };
        private static readonly string[] Docentes = { "Mtra. Rosa Elena Islas", "Mtro. Julio César Ortiz", "Mtra. Beatriz Monroy", "Mtra. Carmen Téllez", "Mtro. Alfredo Lira", "Mtra. Yolanda Escamilla", "Mtra. Irma Cabrera", "Mtro. Hugo Trejo", "Mtra. Sandra Olvera", "Mtra. Liliana Zúñiga", "Mtro. Pablo Cortés", "Mtra. Gloria Aguilar" };
        private static readonly string[] ObsAmarillo = { "Se acerca al cuaderno para leer.", "Refiere dolor de cabeza al final de clases.", "Entrecierra los ojos al leer el pizarrón.", "Lagrimeo y frotamiento de ojos durante la prueba.", "Lectura lenta en las últimas líneas de la tabla.", "La docente reporta que copia con errores del pizarrón." };
        private static readonly string[] ObsRojo = { "No distingue las letras de la segunda línea a 3 m.", "Desvía el ojo izquierdo al fijar la mirada.", "Inclina la cabeza para ver; la familia reporta caídas frecuentes.", "Usa lentes rotos desde hace meses; no ve el pizarrón desde la primera fila.", "Dificultad marcada en ambos ojos; se cansa rápido al leer." };
        private static readonly string[] ObsVerde = { "Sin hallazgos.", "Coopera bien en la prueba.", "Sin molestias referidas.", "" };

        public static async Task<Resumen?> AsegurarAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager, ILogger logger,
            string correoBase, string password, string versionAviso)
        {
            var escuela = await BuscarEscuelaAsync(db);
            if (escuela is null)
            {
                logger.LogWarning("DEMO_METANOIA_PASSWORD está definida pero no existe la escuela METANOIA: no se crearon datos de demostración.");
                return null;
            }

            // Ya existe: solo se asegura que las cuentas tengan la contraseña vigente (revisando UNA, para no tardar en cada arranque).
            if (await db.Alumnos.IgnoreQueryFilters().AnyAsync(a => a.PlantelId == escuela.Id && a.Matricula.StartsWith(PrefijoMatricula)))
            {
                await SincronizarContrasenasAsync(db, userManager, logger, password);
                return null;
            }

            var rnd = new Random(20261205);
            var hoy = DateTime.Today;
            var cicloInicio = hoy.Month >= 8 ? hoy.Year : hoy.Year - 1;
            var ciclo = $"{cicloInicio}-{cicloInicio + 1}";
            var cicloAnterior = $"{cicloInicio - 1}-{cicloInicio}";

            await using var tx = await db.Database.BeginTransactionAsync();
            // Mismo candado que usan el portal y el servidor de la app para numerar casos.
            await db.Database.ExecuteSqlRawAsync("select pg_advisory_xact_lock(hashtext('folio-caso'))");

            // ---------- Clínicas: se usan las que YA están registradas (con sus especialistas) ----------
            var conConvenio = await db.Convenios.IgnoreQueryFilters().Where(c => c.PlantelId == escuela.Id && c.Activo).Select(c => c.ClinicaId).ToListAsync();
            var clinicas = await db.Clinicas.Where(c => c.Activa).OrderByDescending(c => conConvenio.Contains(c.Id)).ThenByDescending(c => c.EsAsociada).ThenBy(c => c.Id).ToListAsync();
            var asociadas = clinicas.Where(c => c.EsAsociada).ToList();
            var especialistas = await db.Users.Where(u => u.ClinicaId != null && u.Activo).Select(u => new { u.ClinicaId, u.Email }).ToListAsync();
            string Especialista(int? clinicaId) => especialistas.FirstOrDefault(e => e.ClinicaId == clinicaId)?.Email ?? "especialista";

            // ---------- Campañas ----------
            var campana = await db.Campanas.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.PlantelId == escuela.Id && c.CicloEscolar == ciclo);
            if (campana is null)
            {
                campana = new Campana { Nombre = NombreCampana, CicloEscolar = ciclo, FechaInicio = new DateTime(cicloInicio, 9, 15), FechaFin = new DateTime(cicloInicio, 11, 28), PlantelId = escuela.Id };
                db.Campanas.Add(campana);
            }
            var campanaAnterior = await db.Campanas.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.PlantelId == escuela.Id && c.CicloEscolar == cicloAnterior);
            if (campanaAnterior is null)
            {
                campanaAnterior = new Campana { Nombre = NombreCampanaAnterior, CicloEscolar = cicloAnterior, FechaInicio = new DateTime(cicloInicio, 3, 9), FechaFin = new DateTime(cicloInicio, 4, 3), PlantelId = escuela.Id };
                db.Campanas.Add(campanaAnterior);
            }
            await db.SaveChangesAsync();

            // ---------- Personal de demostración ----------
            var correoEnfermeria = Correo(correoBase, "mtn.enfermeria");
            await DbSeeder.CrearUsuarioAsync(userManager, logger, correoEnfermeria, "Lic. Enf. Brenda Islas Cabrera", password, Roles.Enfermeria,
                u => u.Planteles.Add(new UsuarioPlantel { UsuarioId = u.Id, PlantelId = escuela.Id }));
            await DbSeeder.CrearUsuarioAsync(userManager, logger, Correo(correoBase, "mtn.direccion"), "Mtra. Ana Laura Monroy Téllez", password, Roles.Administrador,
                u => u.Planteles.Add(new UsuarioPlantel { UsuarioId = u.Id, PlantelId = escuela.Id }));
            var cuentas = 2;

            // ---------- Grupos escolares (se reutilizan si la escuela ya los tiene) ----------
            var grupos = await db.GruposEscolares.IgnoreQueryFilters().Where(g => g.PlantelId == escuela.Id && g.CicloEscolar == ciclo && g.Activo).ToListAsync();
            var plan = new List<(NivelEducativo Nivel, int Grado, string Letra)>();
            // Escuela pequeña: un solo grupo (A) por grado. Primaria de 12 a 16 alumnos, secundaria de 6.
            for (var g = 1; g <= 6; g++) plan.Add((NivelEducativo.Primaria, g, "A"));
            for (var g = 1; g <= 3; g++) plan.Add((NivelEducativo.Secundaria, g, "A"));
            var d = 0;
            foreach (var (nivel, grado, letra) in plan)
                if (!grupos.Any(x => x.Nivel == nivel && x.Grado == grado && x.Letra == letra))
                {
                    var nuevo = new GrupoEscolar { PlantelId = escuela.Id, Nivel = nivel, Grado = grado, Letra = letra, CicloEscolar = ciclo, Docente = Docentes[d++ % Docentes.Length], Activo = true };
                    db.GruposEscolares.Add(nuevo);
                    grupos.Add(nuevo);
                }
            await db.SaveChangesAsync();

            // ---------- Familias y alumnos ----------
            // Cada alumno tiene su propio tutor, salvo HermanosPares familias con dos hijos
            // en grados separados por 2 a 4 años (mismos apellidos, edades coherentes).
            var familias = new List<(Tutor Tutor, string Apellido1, string Apellido2, List<Alumno> Hijos)>();
            var alumnos = new List<Alumno>();
            var secuencia = 1;
            var combinaciones = new HashSet<string>();
            var telefonos = new HashSet<string>();
            var alias = new HashSet<string>();

            Tutor NuevaFamilia(out string ap1, out string ap2)
            {
                // Apellidos que no se repitan entre familias: dos alumnos con los mismos apellidos parecerían hermanos.
                do
                {
                    ap1 = Apellidos[rnd.Next(Apellidos.Length)];
                    do ap2 = Apellidos[rnd.Next(Apellidos.Length)]; while (ap2 == ap1);
                } while (!combinaciones.Add(ap1 + "|" + ap2));
                var mama = rnd.NextDouble() < 0.72;
                var nombre = mama ? NombresMama[rnd.Next(NombresMama.Length)] : NombresPapa[rnd.Next(NombresPapa.Length)];
                // Apellidos del tutor: el primero es el del alumno (papá) o el segundo (mamá).
                var apTutor = mama ? $"{ap2} {Apellidos[rnd.Next(Apellidos.Length)]}" : $"{ap1} {Apellidos[rnd.Next(Apellidos.Length)]}";
                var parentesco = rnd.NextDouble() < 0.06 ? "Abuela" : mama ? "Madre" : "Padre";
                if (parentesco == "Abuela") nombre = NombresMama[rnd.Next(NombresMama.Length)];
                return new Tutor
                {
                    Nombre = nombre, Apellidos = apTutor, Parentesco = parentesco, PlantelId = escuela.Id,
                    Telefono = TelefonoAleatorio(rnd, telefonos),
                    Correo = Correo(correoBase, "mtn." + AliasAleatorio(rnd, alias, nombre, apTutor))
                };
            }

            // Parejas de hermanos: (grupo del menor, grupo del mayor), seis grupos distintos.
            var parejas = new List<(int Menor, int Mayor)>();
            while (parejas.Count < HermanosPares)
            {
                var menor = rnd.Next(0, plan.Count - 2);
                var mayor = menor + rnd.Next(2, 5);
                if (mayor >= plan.Count) continue;
                if (parejas.Any(p => p.Menor == menor || p.Mayor == menor || p.Menor == mayor || p.Mayor == mayor)) continue;
                parejas.Add((menor, mayor));
            }
            var curpsUsadas = (await db.Alumnos.IgnoreQueryFilters().Where(x => x.Curp != null).Select(x => x.Curp!).ToListAsync()).ToHashSet();
            var familiaDeHermanos = new Dictionary<int, (Tutor Tutor, string Apellido1, string Apellido2, List<Alumno> Hijos)>();

            for (var gi = 0; gi < plan.Count; gi++)
            {
                var g = plan[gi];
                var grupo = grupos.First(x => x.Nivel == g.Nivel && x.Grado == g.Grado && x.Letra == g.Letra);
                var cupo = g.Nivel == NivelEducativo.Primaria ? rnd.Next(12, 17) : AlumnosPorGrupoSecundaria;
                var pareja = parejas.FindIndex(p => p.Menor == gi || p.Mayor == gi);
                var lugarHermano = pareja >= 0 ? rnd.Next(cupo) : -1;
                for (var i = 0; i < cupo; i++)
                {
                    (Tutor Tutor, string Apellido1, string Apellido2, List<Alumno> Hijos) familia;
                    if (i == lugarHermano && parejas[pareja].Mayor == gi)
                        familia = familiaDeHermanos[pareja];
                    else
                    {
                        var t = NuevaFamilia(out var a1, out var a2);
                        db.Tutores.Add(t);
                        familia = (t, a1, a2, new List<Alumno>());
                        familias.Add(familia);
                        if (i == lugarHermano) familiaDeHermanos[pareja] = familia;
                    }
                    var nina = rnd.NextDouble() < 0.5;
                    string nombreAlumno;
                    do nombreAlumno = nina ? NombresNina[rnd.Next(NombresNina.Length)] : NombresNino[rnd.Next(NombresNino.Length)];
                    while (familia.Hijos.Any(h => h.Nombre == nombreAlumno));
                    var anioNac = g.Nivel == NivelEducativo.Primaria ? (cicloInicio + 1) - 6 - g.Grado : (cicloInicio + 1) - 12 - g.Grado;
                    var alumno = new Alumno
                    {
                        Matricula = $"{PrefijoMatricula}{secuencia++:0000}",
                        Nombre = nombreAlumno,
                        Apellidos = $"{familia.Apellido1} {familia.Apellido2}",
                        // Corte de la SEP: cumple los años del grado a más tardar el 31 de diciembre del ciclo.
                        FechaNacimiento = NacimientoConHermanos(rnd, anioNac, familia.Hijos),
                        Nivel = g.Nivel, Grado = g.Grado, Grupo = g.Letra,
                        UsaLentes = rnd.NextDouble() < 0.08,
                        Tutor = familia.Tutor, PlantelId = escuela.Id, GrupoEscolar = grupo
                    };
                    // CURP con formato y dígito verificador correctos (no es de una persona real). La homoclave
                    // cambia si dos alumnos coinciden, como hace RENAPO.
                    var homoclaves = alumno.FechaNacimiento.Year < 2000 ? "0123456789" : "ABCDEFGHIJKLMNPQRSTUVWXYZ";
                    foreach (var h in homoclaves)
                    {
                        var curp = Curp.Generar(nombreAlumno, familia.Apellido1, familia.Apellido2, alumno.FechaNacimiento, nina ? 'M' : 'H', "HG", h);
                        if (curpsUsadas.Add(curp)) { alumno.Curp = curp; break; }
                    }
                    familia.Hijos.Add(alumno);
                    alumnos.Add(alumno);
                    db.Alumnos.Add(alumno);
                }
            }
            await db.SaveChangesAsync();

            // ---------- Cuentas de tutores (todas) y de alumnos de secundaria ----------
            var usuarioDeTutor = new Dictionary<int, string>();
            foreach (var f in familias)
            {
                var correo = f.Tutor.Correo!;
                await DbSeeder.CrearUsuarioAsync(userManager, logger, correo, f.Tutor.NombreCompleto, password, Roles.Tutor, u => u.TutorId = f.Tutor.Id);
                var u = await userManager.FindByEmailAsync(correo);
                if (u is null) continue;
                usuarioDeTutor[f.Tutor.Id] = u.Id;
                cuentas++;
                // La mayoría ya aceptó el aviso de privacidad (en la app o en la web).
                db.Consentimientos.Add(new Consentimiento { UsuarioId = u.Id, VersionAviso = versionAviso, AceptadoEn = new DateTime(cicloInicio, 9, 1).AddDays(rnd.Next(0, 40)).ToUniversalTime(), Medio = rnd.NextDouble() < 0.7 ? "app" : "web" });
            }
            // Cómo entra cada alumno a la app, sin pedirle correo ni teléfono a ningún menor:
            //  - la mayoría con la cuenta de su tutor (al entrar se elige "tutor" o "alumno"),
            //  - algunos de secundaria con su propia cuenta (usuario y contraseña, sin correo),
            //  - el resto no entra (su tutor ve todo).
            foreach (var a in alumnos)
            {
                var p = rnd.NextDouble();
                var secundaria = a.Nivel == NivelEducativo.Secundaria;
                if (secundaria && p < 0.40)
                {
                    string usuario;
                    do usuario = $"{AccesoAlumnos.Slug(a.Nombre.Split(' ')[0])}.{AccesoAlumnos.Slug(a.Apellidos.Split(' ')[0])}{rnd.Next(10, 100)}";
                    while (await userManager.FindByNameAsync(usuario) is not null);
                    var cuenta = new ApplicationUser { UserName = usuario, NombreCompleto = a.NombreCompleto, AlumnoId = a.Id, Activo = true };
                    var creada = await userManager.CreateAsync(cuenta, password);
                    if (creada.Succeeded) { await userManager.AddToRoleAsync(cuenta, Roles.Alumno); cuentas++; }
                    else logger.LogError("No se pudo crear la cuenta demo {Usuario}: {Errores}", usuario, string.Join("; ", creada.Errors.Select(e => e.Description)));
                }
                else if (p < (secundaria ? 0.80 : 0.65)) a.AccesoConCuentaTutor = true;
            }
            await db.SaveChangesAsync();

            // ---------- Tamizajes ----------
            var folioNum = await SiguienteFolioAsync(db);
            int tamizajes = 0, casos = 0, citas = 0, comprobantes = 0;
            var enfermeras = await db.Users.Where(u => u.Activo && u.Planteles.Any(p => p.PlantelId == escuela.Id)).ToListAsync();
            var idsEnfermeria = new List<string>();
            foreach (var u in enfermeras) if (await userManager.IsInRoleAsync(u, Roles.Enfermeria)) idsEnfermeria.Add(u.Id);

            foreach (var a in alumnos)
            {
                // Historial: quien no es de primer ingreso ya tuvo tamizaje en primavera (casi siempre verde).
                var deNuevoIngreso = a.Grado == 1;
                if (!deNuevoIngreso && rnd.NextDouble() < 0.7)
                {
                    var verdeAntes = rnd.NextDouble() < 0.85;
                    db.Tamizajes.Add(new Tamizaje
                    {
                        Folio = $"MTN-{cicloInicio}P-{a.Matricula}", AlumnoId = a.Id, CampanaId = campanaAnterior.Id,
                        Fecha = campanaAnterior.FechaInicio.AddDays(rnd.Next(0, 20)), Semaforo = verdeAntes ? Semaforo.Verde : Semaforo.Amarillo,
                        AgudezaOjoDerecho = verdeAntes ? "20/20" : "20/30", AgudezaOjoIzquierdo = verdeAntes ? "20/25" : "20/30",
                        Observaciones = verdeAntes ? "Sin hallazgos." : "Leve dificultad; se recomendó revisión.", Origen = "escritorio",
                        RecibidoEn = campanaAnterior.FechaInicio.AddDays(20).ToUniversalTime()
                    });
                    tamizajes++;
                }
                // Campaña actual: ~9 de cada 10 alumnos (algunos faltaron ese día).
                if (rnd.NextDouble() > 0.9) continue;
                var p = rnd.NextDouble();
                var semaforo = p < 0.71 ? Semaforo.Verde : p < 0.90 ? Semaforo.Amarillo : Semaforo.Rojo;
                var fecha = campana.FechaInicio.AddDays(rnd.Next(0, 60));
                if (fecha.DayOfWeek == DayOfWeek.Saturday) fecha = fecha.AddDays(-1);
                if (fecha.DayOfWeek == DayOfWeek.Sunday) fecha = fecha.AddDays(1);
                var (od, oi) = Agudezas(rnd, semaforo);
                var obs = semaforo switch { Semaforo.Rojo => ObsRojo[rnd.Next(ObsRojo.Length)], Semaforo.Amarillo => ObsAmarillo[rnd.Next(ObsAmarillo.Length)], _ => ObsVerde[rnd.Next(ObsVerde.Length)] };
                var tamizaje = new Tamizaje
                {
                    Folio = $"MTN-{cicloInicio}-{a.Matricula}", AlumnoId = a.Id, CampanaId = campana.Id, Fecha = fecha, Semaforo = semaforo,
                    AgudezaOjoDerecho = od, AgudezaOjoIzquierdo = oi, Observaciones = obs, Origen = "escritorio", RecibidoEn = fecha.AddHours(11).ToUniversalTime()
                };
                db.Tamizajes.Add(tamizaje);
                await db.SaveChangesAsync();
                tamizajes++;

                // Aviso del resultado al tutor (ya entregado: no vuelve a salir por push ni correo).
                usuarioDeTutor.TryGetValue(a.TutorId ?? 0, out var usuarioTutor);
                Caso? caso = null;
                if (semaforo != Semaforo.Verde)
                {
                    caso = new Caso
                    {
                        Folio = $"EYS-{hoy.Year}-{folioNum++:0000}", AlumnoId = a.Id, TamizajeId = tamizaje.Id, Semaforo = semaforo, Estado = EstadoCaso.Abierto,
                        FechaDeteccion = fecha, AgudezaOjoDerecho = od, AgudezaOjoIzquierdo = oi, Observaciones = obs, RegistradoPor = "escritorio"
                    };
                    db.Casos.Add(caso);
                    await db.SaveChangesAsync();
                    casos++;
                    var col = semaforo == Semaforo.Rojo ? "rojo" : "amarillo";
                    db.EventosCaso.Add(Evento(caso, TipoEvento.Tamizaje, fecha, $"Tamizaje Snellen (escritorio Enfermería PC1): OD {od}, OI {oi}. Semáforo {col}.", "escritorio"));
                    db.EventosCaso.Add(Evento(caso, TipoEvento.AvisoTutor, fecha, "Se notificó el resultado al tutor por la app.", "sistema"));
                    var (c1, c2) = await AvanzarCasoAsync(db, rnd, caso, a, usuarioTutor, clinicas, asociadas, Especialista, correoEnfermeria, idsEnfermeria);
                    citas += c1; comprobantes += c2;
                }
                if (usuarioTutor is not null)
                {
                    var leida = rnd.NextDouble() < (semaforo == Semaforo.Verde ? 0.7 : 0.85);
                    var texto = semaforo switch
                    {
                        Semaforo.Rojo => "requiere atención con un especialista",
                        Semaforo.Amarillo => "está en observación: conviene una revisión",
                        _ => "salió saludable"
                    };
                    var datos = new Dictionary<string, string> { ["ruta"] = $"tamizaje/{tamizaje.Id}", ["tamizajeId"] = tamizaje.Id.ToString(), ["alumno"] = a.NombreCompleto };
                    if (caso is not null) datos["casoId"] = caso.Id.ToString();
                    db.Notificaciones.Add(new Notificacion
                    {
                        UsuarioId = usuarioTutor, Tipo = "RESULTADO_TAMIZAJE", Titulo = "Resultado del tamizaje visual",
                        Mensaje = $"Ya está disponible el resultado del tamizaje visual de {a.Nombre}: {texto}. Tócala para verlo.",
                        Datos = JsonSerializer.Serialize(datos), CreadaEn = fecha.AddHours(12).ToUniversalTime(), UltimoAvisoEn = fecha.AddHours(12).ToUniversalTime(),
                        LeidaEn = leida ? fecha.AddHours(12 + rnd.Next(1, 72)).ToUniversalTime() : null, PendienteEnvio = false
                    });
                }
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            var r = new Resumen(familias.Count, alumnos.Count, tamizajes, casos, citas, comprobantes, cuentas);
            logger.LogInformation("Datos de demostración METANOIA creados: {Resumen}", r);
            return r;
        }

        /// <summary>Lleva el caso a una etapa realista. Devuelve (citas, comprobantes) creados.</summary>
        private static async Task<(int, int)> AvanzarCasoAsync(ApplicationDbContext db, Random rnd, Caso caso, Alumno alumno, string? usuarioTutor,
            List<Clinica> clinicas, List<Clinica> asociadas, Func<int?, string> especialista, string correoEnfermeria, List<string> idsEnfermeria)
        {
            int citas = 0, comprobantes = 0;
            var f = caso.FechaDeteccion;
            var etapa = rnd.NextDouble();
            var hayAsociada = asociadas.Count > 0;
            // Rojo siempre se canaliza a una clínica.
            if (caso.Semaforo == Semaforo.Rojo && clinicas.Count > 0) caso.ClinicaId = (hayAsociada ? asociadas : clinicas)[rnd.Next(hayAsociada ? asociadas.Count : clinicas.Count)].Id;

            if (etapa < 0.22 || usuarioTutor is null)
            {
                // ABIERTO: la familia aún no elige a dónde ir.
                if (caso.Semaforo == Semaforo.Rojo)
                    db.EventosCaso.Add(Evento(caso, TipoEvento.Seguimiento, f.AddDays(3), "Enfermería llamó a la familia para recordar la importancia de la revisión.", correoEnfermeria));
            }
            else if (etapa < 0.55 && hayAsociada)
            {
                // EN SEGUIMIENTO con pase QR vigente y (a veces) cita.
                var clinica = asociadas.FirstOrDefault(c => c.Id == caso.ClinicaId) ?? asociadas[rnd.Next(asociadas.Count)];
                caso.ClinicaId = clinica.Id;
                caso.Estado = EstadoCaso.EnSeguimiento;
                db.Pases.Add(new Pase { CasoId = caso.Id, ClinicaId = clinica.Id, Codigo = Servicios.Expedientes.NuevoCodigoPase(), CreadoEn = f.AddDays(2).ToUniversalTime(), ExpiraEn = DateTime.UtcNow.AddDays(rnd.Next(20, 55)), Estado = EstadoPase.Vigente });
                db.EventosCaso.Add(Evento(caso, TipoEvento.Destino, f.AddDays(2), $"Destino: {clinica.Nombre} (asociada). Se generó el pase médico con QR.", "tutor"));
                if (rnd.NextDouble() < 0.7)
                {
                    var confirmada = rnd.NextDouble() < 0.45;
                    var fechaCita = DateTime.Today.AddDays(rnd.Next(5, 40));
                    if (fechaCita.DayOfWeek == DayOfWeek.Sunday) fechaCita = fechaCita.AddDays(1);
                    var cita = new Cita
                    {
                        CasoId = caso.Id, ClinicaId = clinica.Id, FechaPreferida = fechaCita, Horario = rnd.NextDouble() < 0.5 ? "Por la mañana" : "Por la tarde",
                        Comentario = rnd.NextDouble() < 0.5 ? "Después de las vacaciones, por favor." : null,
                        Estado = confirmada ? EstadoCita.Confirmada : EstadoCita.Solicitada, SolicitadaPorId = usuarioTutor, CreadaEn = f.AddDays(4).ToUniversalTime()
                    };
                    db.Citas.Add(cita);
                    citas++;
                    db.EventosCaso.Add(Evento(caso, TipoEvento.Cita, f.AddDays(4), $"La familia solicitó cita para el {fechaCita:dd/MM/yyyy} ({cita.Horario?.ToLowerInvariant()})." + (confirmada ? " Enfermería la confirmó con la clínica." : ""), "tutor"));
                    if (!confirmada)
                    {
                        await db.SaveChangesAsync();
                        foreach (var id in idsEnfermeria)
                            db.Notificaciones.Add(Aviso(id, "CITA", "Nueva solicitud de cita", $"{alumno.NombreCompleto} solicitó cita en {clinica.Nombre} para el {fechaCita:dd/MM/yyyy}.", "seguimiento", f.AddDays(4), rnd.NextDouble() < 0.4));
                    }
                }
            }
            else if (etapa < 0.72)
            {
                // EN SEGUIMIENTO en una clínica particular (no asociada): la familia sube la receta.
                caso.Estado = EstadoCaso.EnSeguimiento;
                caso.ClinicaDestinoManual = rnd.NextDouble() < 0.5 ? "Óptica de confianza de la familia" : "Consultorio oftalmológico particular";
                db.EventosCaso.Add(Evento(caso, TipoEvento.Destino, f.AddDays(3), $"Destino: {caso.ClinicaDestinoManual}, no asociado. Se entregó el resumen del tamizaje.", "tutor"));
                var tipo = rnd.NextDouble() < 0.6 ? TipoComprobante.Receta : TipoComprobante.ComprobanteLentes;
                var pdf = DocumentoPdf(alumno, caso, tipo);
                var rechazado = rnd.NextDouble() < 0.2;
                db.Comprobantes.Add(new Comprobante
                {
                    CasoId = caso.Id, SubidoPorId = usuarioTutor, Tipo = tipo, ContentType = "application/pdf", TamanoBytes = pdf.Length, Contenido = pdf,
                    SubidoEn = f.AddDays(rnd.Next(8, 20)).ToUniversalTime(),
                    Estado = rechazado ? EstadoComprobante.Rechazado : EstadoComprobante.Pendiente,
                    RevisadoPor = rechazado ? correoEnfermeria : null, RevisadoEn = rechazado ? f.AddDays(21).ToUniversalTime() : null,
                    MotivoRechazo = rechazado ? "La foto salió borrosa; no se alcanza a leer la graduación. Súbela de nuevo, por favor." : null
                });
                comprobantes++;
                db.EventosCaso.Add(Evento(caso, TipoEvento.Comprobante, f.AddDays(10), (tipo == TipoComprobante.Receta ? "La familia subió la receta." : "La familia subió el comprobante de lentes.") + (rechazado ? " Enfermería la rechazó (ilegible)." : " Pendiente de revisión."), "tutor"));
                if (!rechazado)
                {
                    await db.SaveChangesAsync();
                    foreach (var id in idsEnfermeria)
                        db.Notificaciones.Add(Aviso(id, "COMPROBANTE_RECIBIDO", "Comprobante por revisar", $"La familia de {alumno.NombreCompleto} subió {(tipo == TipoComprobante.Receta ? "una receta" : "un comprobante de lentes")}.", "comprobantes", f.AddDays(10), rnd.NextDouble() < 0.3));
                }
            }
            else if (hayAsociada)
            {
                // CERRADO: atendido en clínica asociada con el pase (o con comprobante aprobado).
                var clinica = asociadas.FirstOrDefault(c => c.Id == caso.ClinicaId) ?? asociadas[rnd.Next(asociadas.Count)];
                caso.ClinicaId = clinica.Id;
                caso.Estado = EstadoCaso.Cerrado;
                var atencionF = f.AddDays(rnd.Next(7, 20));
                caso.FechaAtencion = atencionF;
                caso.FechaCierre = atencionF.AddDays(rnd.Next(1, 5));
                var pase = new Pase { CasoId = caso.Id, ClinicaId = clinica.Id, Codigo = Servicios.Expedientes.NuevoCodigoPase(), CreadoEn = f.AddDays(2).ToUniversalTime(), ExpiraEn = f.AddDays(62).ToUniversalTime(), Estado = EstadoPase.Usado, UsadoEn = atencionF.AddHours(10).ToUniversalTime(), UsadoPor = especialista(clinica.Id) };
                db.Pases.Add(pase);
                db.Citas.Add(new Cita { CasoId = caso.Id, ClinicaId = clinica.Id, FechaPreferida = atencionF, Horario = "Por la tarde", Estado = EstadoCita.Atendida, SolicitadaPorId = usuarioTutor, CreadaEn = f.AddDays(3).ToUniversalTime() });
                citas++;
                await db.SaveChangesAsync();
                var lentes = rnd.NextDouble() < 0.8;
                db.Atenciones.Add(new Atencion
                {
                    CasoId = caso.Id, ClinicaId = clinica.Id, Fecha = atencionF, Origen = OrigenAtencion.PaseQr, PaseId = pase.Id, RegistradoPor = especialista(clinica.Id),
                    CorreccionOptica = lentes,
                    Valoracion = lentes ? (caso.Semaforo == Semaforo.Rojo ? "Miopía moderada en ambos ojos." : "Astigmatismo leve.") : "Agudeza visual dentro de lo normal con la refracción; fatiga visual.",
                    Indicaciones = lentes ? "Uso permanente de lentes en clase. Revisión en 6 meses." : "Pausas 20-20-20 al leer. Revisión en un año."
                });
                db.EventosCaso.Add(Evento(caso, TipoEvento.Destino, f.AddDays(2), $"Destino: {clinica.Nombre} (asociada). Se generó el pase médico con QR.", "tutor"));
                db.EventosCaso.Add(Evento(caso, TipoEvento.Atencion, atencionF, $"Atención en {clinica.Nombre} (pase con QR)." + (lentes ? " Se indicó corrección óptica." : ""), especialista(clinica.Id)));
                db.EventosCaso.Add(Evento(caso, TipoEvento.Cierre, caso.FechaCierre.Value, lentes ? "Caso cerrado: alumno atendido y con lentes." : "Caso cerrado: alumno atendido.", correoEnfermeria));
                if (lentes) alumno.UsaLentes = true;
            }
            await db.SaveChangesAsync();
            return (citas, comprobantes);
        }

        // ------------------------------------------------------------------ borrar

        /// <summary>Quita TODO lo de demostración (DEMO_METANOIA_BORRAR=true). No toca datos reales.</summary>
        public static async Task<int> BorrarAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager, ILogger logger)
        {
            var escuela = await BuscarEscuelaAsync(db);
            if (escuela is null) return 0;
            await using var tx = await db.Database.BeginTransactionAsync();
            var alumnoIds = await db.Alumnos.IgnoreQueryFilters().Where(a => a.PlantelId == escuela.Id && a.Matricula.StartsWith(PrefijoMatricula)).Select(a => a.Id).ToListAsync();
            var casoIds = await db.Casos.IgnoreQueryFilters().Where(c => alumnoIds.Contains(c.AlumnoId)).Select(c => c.Id).ToListAsync();
            var usuarios = await db.Users.Where(u => u.Email!.Contains(MarcaCorreo) || (u.AlumnoId != null && alumnoIds.Contains(u.AlumnoId.Value))).ToListAsync();
            var usuarioIds = usuarios.Select(u => u.Id).ToList();

            // Avisos a Enfermería que hablan de estos alumnos.
            var nombres = await db.Alumnos.IgnoreQueryFilters().Where(a => alumnoIds.Contains(a.Id)).Select(a => a.Nombre + " " + a.Apellidos).ToListAsync();
            await db.Notificaciones.Where(n => usuarioIds.Contains(n.UsuarioId)).ExecuteDeleteAsync();
            var avisos = await db.Notificaciones.Where(n => n.Tipo == "CITA" || n.Tipo == "COMPROBANTE_RECIBIDO").ToListAsync();
            db.Notificaciones.RemoveRange(avisos.Where(n => nombres.Any(nm => n.Mensaje.Contains(nm))));
            await db.SaveChangesAsync();

            await db.Atenciones.IgnoreQueryFilters().Where(x => casoIds.Contains(x.CasoId)).ExecuteDeleteAsync();
            await db.Comprobantes.IgnoreQueryFilters().Where(x => casoIds.Contains(x.CasoId)).ExecuteDeleteAsync();
            await db.Citas.IgnoreQueryFilters().Where(x => casoIds.Contains(x.CasoId)).ExecuteDeleteAsync();
            await db.Pases.IgnoreQueryFilters().Where(x => casoIds.Contains(x.CasoId)).ExecuteDeleteAsync();
            await db.EventosCaso.IgnoreQueryFilters().Where(x => casoIds.Contains(x.CasoId)).ExecuteDeleteAsync();
            await db.Casos.IgnoreQueryFilters().Where(x => casoIds.Contains(x.Id)).ExecuteDeleteAsync();
            await db.Tamizajes.IgnoreQueryFilters().Where(x => alumnoIds.Contains(x.AlumnoId)).ExecuteDeleteAsync();
            await db.Consentimientos.Where(x => usuarioIds.Contains(x.UsuarioId)).ExecuteDeleteAsync();
            await db.Dispositivos.Where(x => usuarioIds.Contains(x.UsuarioId)).ExecuteDeleteAsync();
            foreach (var u in usuarios) await userManager.DeleteAsync(u);
            var tutorIds = await db.Alumnos.IgnoreQueryFilters().Where(a => alumnoIds.Contains(a.Id)).Select(a => a.TutorId).Distinct().ToListAsync();
            await db.Alumnos.IgnoreQueryFilters().Where(x => alumnoIds.Contains(x.Id)).ExecuteDeleteAsync();
            await db.Tutores.IgnoreQueryFilters().Where(t => tutorIds.Contains(t.Id) && t.Correo != null && t.Correo.Contains(MarcaCorreo) && !db.Alumnos.IgnoreQueryFilters().Any(a => a.TutorId == t.Id)).ExecuteDeleteAsync();
            // Campañas de demostración que quedaron vacías.
            await db.Campanas.IgnoreQueryFilters().Where(c => c.PlantelId == escuela.Id && (c.Nombre == NombreCampana || c.Nombre == NombreCampanaAnterior) && !db.Tamizajes.IgnoreQueryFilters().Any(t => t.CampanaId == c.Id)).ExecuteDeleteAsync();
            await tx.CommitAsync();
            logger.LogWarning("Se borraron los datos de demostración de METANOIA: {Alumnos} alumnos y {Cuentas} cuentas.", alumnoIds.Count, usuarios.Count);
            return alumnoIds.Count;
        }

        // ------------------------------------------------------------------ apoyo

        private static Task<Plantel?> BuscarEscuelaAsync(ApplicationDbContext db) =>
            db.Planteles.Where(p => p.Nombre.ToUpper().Contains("METANOIA")).OrderBy(p => p.Id).FirstOrDefaultAsync();

        private static async Task SincronizarContrasenasAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager, ILogger logger, string password)
        {
            var alumnosDemo = db.Alumnos.IgnoreQueryFilters().Where(a => a.Matricula.StartsWith(PrefijoMatricula)).Select(a => (int?)a.Id);
            var demo = await db.Users.Where(u => u.Email!.Contains(MarcaCorreo) || alumnosDemo.Contains(u.AlumnoId)).ToListAsync();
            var muestra = demo.FirstOrDefault();
            if (muestra is null || await userManager.CheckPasswordAsync(muestra, password)) return;
            foreach (var u in demo)
            {
                var token = await userManager.GeneratePasswordResetTokenAsync(u);
                await userManager.ResetPasswordAsync(u, token, password);
            }
            logger.LogInformation("Cuentas de demostración METANOIA: contraseña actualizada desde DEMO_METANOIA_PASSWORD ({Total}).", demo.Count);
        }

        private static async Task<int> SiguienteFolioAsync(ApplicationDbContext db)
        {
            var prefijo = $"EYS-{DateTime.Today.Year}-";
            var folios = await db.Casos.IgnoreQueryFilters().Where(c => c.Folio.StartsWith(prefijo)).Select(c => c.Folio).ToListAsync();
            var web = "WEB-" + prefijo;
            folios.AddRange((await db.Tamizajes.IgnoreQueryFilters().Where(t => t.Folio.StartsWith(web)).Select(t => t.Folio).ToListAsync()).Select(f => f["WEB-".Length..]));
            return folios.Select(f => int.TryParse(f[prefijo.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
        }

        private static (string, string) Agudezas(Random rnd, Semaforo s)
        {
            string[] verde = { "20/20", "20/20", "20/25" }, amarillo = { "20/30", "20/40", "20/40" }, rojo = { "20/50", "20/60", "20/70", "20/100" };
            var lista = s switch { Semaforo.Rojo => rojo, Semaforo.Amarillo => amarillo, _ => verde };
            var od = lista[rnd.Next(lista.Length)];
            // El otro ojo puede estar un poco mejor.
            var oi = rnd.NextDouble() < 0.5 ? od : (s == Semaforo.Verde ? "20/20" : lista[rnd.Next(lista.Length)]);
            return (od, oi);
        }

        private static Notificacion Aviso(string usuarioId, string tipo, string titulo, string mensaje, string ruta, DateTime fecha, bool leida) => new()
        {
            UsuarioId = usuarioId, Tipo = tipo, Titulo = titulo, Mensaje = mensaje, Datos = JsonSerializer.Serialize(new Dictionary<string, string> { ["ruta"] = ruta }),
            CreadaEn = fecha.AddHours(15).ToUniversalTime(), UltimoAvisoEn = fecha.AddHours(15).ToUniversalTime(), LeidaEn = leida ? fecha.AddDays(1).ToUniversalTime() : null, PendienteEnvio = false
        };

        private static EventoCaso Evento(Caso caso, TipoEvento tipo, DateTime fecha, string descripcion, string registradoPor) =>
            new() { CasoId = caso.Id, Tipo = tipo, Fecha = fecha, Descripcion = descripcion, RegistradoPor = registradoPor };

        private static readonly string[] Ladas = { "771", "772", "773", "774", "775", "776", "778", "779", "761", "759", "55", "56" };
        private static readonly Dictionary<string, string[]> Apodos = new()
        {
            ["Guadalupe"] = new[] { "lupita", "lupe" }, ["Verónica"] = new[] { "vero" }, ["Gabriela"] = new[] { "gaby", "gabs" },
            ["Patricia"] = new[] { "paty", "pati" }, ["Leticia"] = new[] { "lety" }, ["Rocío"] = new[] { "chio" },
            ["Alejandra"] = new[] { "ale", "alex" }, ["Elizabeth"] = new[] { "eli", "liz" }, ["Yesenia"] = new[] { "yese" },
            ["Francisco"] = new[] { "paco", "pancho" }, ["José"] = new[] { "pepe" }, ["Eduardo"] = new[] { "lalo" },
            ["Roberto"] = new[] { "beto" }, ["Alejandro"] = new[] { "alex", "ale" }, ["Javier"] = new[] { "javi" }, ["Sergio"] = new[] { "checo" },
        };

        /// <summary>Fecha dentro del año de nacimiento, a 20 meses o más de sus hermanos.</summary>
        private static DateTime NacimientoConHermanos(Random rnd, int anio, List<Alumno> hermanos)
        {
            DateTime f;
            var intentos = 0;
            do f = new DateTime(anio, 1, 1).AddDays(rnd.Next(0, 365));
            while (++intentos < 200 && hermanos.Any(h => Math.Abs((h.FechaNacimiento - f).TotalDays) < 610));
            return f;
        }

        /// <summary>Celular de 10 dígitos con lada de la región; no se repite entre tutores.</summary>
        private static string TelefonoAleatorio(Random rnd, HashSet<string> usados)
        {
            string tel;
            do
            {
                var lada = Ladas[rnd.Next(Ladas.Length)];
                var resto = rnd.Next(1, 10).ToString();
                while (lada.Length + resto.Length < 10) resto += rnd.Next(0, 10).ToString();
                tel = lada + resto;
            } while (!usados.Add(tel));
            return tel;
        }

        /// <summary>Alias de correo con formas variadas (apodo, iniciales, año, guion bajo); no se repite.</summary>
        private static string AliasAleatorio(Random rnd, HashSet<string> usados, string nombre, string apellidos)
        {
            var n = Slug(nombre.Split(' ')[0]);
            if (Apodos.TryGetValue(nombre, out var apodos) && rnd.NextDouble() < 0.6) n = apodos[rnd.Next(apodos.Length)];
            var aps = apellidos.Split(' ');
            var a1 = Slug(aps[0]);
            var a2 = aps.Length > 1 ? Slug(aps[1]) : "";
            string alias;
            do
            {
                var anio = rnd.Next(74, 100) is var y && rnd.NextDouble() < 0.8 ? y.ToString("00") : rnd.Next(0, 6).ToString("00");
                alias = rnd.Next(7) switch
                {
                    0 => $"{n}.{a1}{anio}",
                    1 => $"{n[0]}{a1}{(a2.Length > 0 ? a2[0] : 'x')}{rnd.Next(1, 100)}",
                    2 => $"{a1}_{n}{rnd.Next(1, 32):00}",
                    3 => $"{n}{a1[..Math.Min(3, a1.Length)]}{rnd.Next(100, 1000)}",
                    4 => $"{n}_{a2}{anio}",
                    5 => $"{n}.{a1[0]}.{a2}",
                    _ => $"{a1}{a2[..Math.Min(2, a2.Length)]}.{n}{rnd.Next(1, 10)}",
                };
            } while (!usados.Add(alias));
            return alias;
        }

        public static string Correo(string correoBase, string alias)
        {
            var arroba = correoBase.LastIndexOf('@');
            var usuario = correoBase[..arroba];
            var mas = usuario.IndexOf('+');
            if (mas >= 0) usuario = usuario[..mas];
            return $"{usuario}+{alias}{correoBase[arroba..]}".ToLowerInvariant();
        }

        private static string Slug(string texto)
        {
            var normal = texto.Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder();
            foreach (var c in normal)
                if (char.IsAsciiLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        /// <summary>Receta o comprobante en PDF, con aspecto real y la leyenda de que es de demostración.</summary>
        private static byte[] DocumentoPdf(Alumno alumno, Caso caso, TipoComprobante tipo) =>
            Document.Create(doc => doc.Page(pagina =>
            {
                pagina.Size(PageSizes.A5);
                pagina.Margin(32);
                pagina.Content().Column(col =>
                {
                    col.Spacing(8);
                    col.Item().Text(caso.ClinicaDestinoManual ?? "Consultorio").Bold().FontSize(15);
                    col.Item().Text(tipo == TipoComprobante.Receta ? "RECETA DE LENTES" : "NOTA DE ENTREGA DE LENTES").Bold();
                    col.Item().Text($"Paciente: {alumno.Nombre} {alumno.Apellidos}");
                    col.Item().Text($"Fecha: {caso.FechaDeteccion.AddDays(9):dd/MM/yyyy}");
                    col.Item().Text("OD: -1.25 esf  -0.50 cil  180°");
                    col.Item().Text("OI: -1.00 esf  -0.25 cil  175°");
                    col.Item().Text("Uso: permanente. Revisión en 6 meses.");
                    col.Item().PaddingTop(20).Text("Documento de demostración del sistema EYESOFTER · sin validez médica.").Italic().FontSize(8);
                });
            })).GeneratePdf();
    }
}
