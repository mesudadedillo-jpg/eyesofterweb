using System.Security.Cryptography;
using EyesofterWeb.Data;
using EyesofterWeb.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EyesofterWeb.Servicios
{
    /// <summary>
    /// Reglas del expediente que usan varias pantallas: línea de tiempo, destino del alumno,
    /// código QR del especialista (el tutor lo escanea para compartir resultados), registro de
    /// atenciones y cierre del caso.
    ///
    /// El servidor de la app (eyesofter-backend) aplica las MISMAS reglas para lo que llega desde
    /// el teléfono y el escritorio. Si cambias una aquí, cámbiala también allá.
    /// </summary>
    public class Expedientes
    {
        private readonly ApplicationDbContext _db;
        private readonly Notificador _notificador;
        private readonly Auditoria _auditoria;
        private readonly OpcionesEyesofter _opciones;

        public Expedientes(ApplicationDbContext db, Notificador notificador, Auditoria auditoria, IOptions<OpcionesEyesofter> opciones)
        {
            _db = db;
            _notificador = notificador;
            _auditoria = auditoria;
            _opciones = opciones.Value;
        }

        public void Evento(int casoId, TipoEvento tipo, string descripcion, string? usuario, DateTime? fecha = null) =>
            _db.EventosCaso.Add(new EventoCaso
            {
                CasoId = casoId,
                Tipo = tipo,
                Fecha = (fecha ?? DateTime.Today).Date,
                Descripcion = descripcion.Length > 500 ? descripcion[..500] : descripcion,
                RegistradoPor = usuario
            });

        /// <summary>
        /// Siguiente folio EYS-AAAA-NNNN. Llamar DENTRO de una transacción: toma el mismo candado que
        /// el servidor de la app (pg_advisory_xact_lock('folio-caso')), así dos casos creados al mismo
        /// tiempo (portal y escritorio) no reciben el mismo folio. El candado se suelta al confirmar.
        /// </summary>
        public async Task<string> GenerarFolioAsync()
        {
            if (_db.Database.CurrentTransaction is not null)
                await _db.Database.ExecuteSqlRawAsync("select pg_advisory_xact_lock(hashtext('folio-caso'))");
            var prefijo = $"EYS-{DateTime.Today.Year}-";
            // Sin filtro por escuela: el folio es único en TODO el sistema (índice único) y el
            // servidor de la app usa la misma numeración.
            var folios = await _db.Casos.IgnoreQueryFilters().Where(c => c.Folio.StartsWith(prefijo)).Select(c => c.Folio).ToListAsync();
            // También los tamizajes "WEB-EYS-…" que deja un caso borrado: si no, el siguiente caso
            // repetiría su folio y el tamizaje chocaría con el índice único.
            var web = "WEB-" + prefijo;
            folios.AddRange((await _db.Tamizajes.IgnoreQueryFilters().Where(t => t.Folio.StartsWith(web)).Select(t => t.Folio).ToListAsync())
                .Select(f => f["WEB-".Length..]));
            var siguiente = folios.Select(f => int.TryParse(f[prefijo.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
            return $"{prefijo}{siguiente:D4}";
        }

        /// <summary>
        /// W-RFN-04: un caso solo se cierra cuando hay corrección óptica comprobada, es decir,
        /// una atención registrada o un comprobante (receta o lentes) validado por Enfermería.
        /// </summary>
        public async Task<(bool Puede, string? Motivo)> PuedeCerrarAsync(int casoId)
        {
            var atencion = await _db.Atenciones.AnyAsync(a => a.CasoId == casoId);
            var comprobante = await _db.Comprobantes.AnyAsync(c => c.CasoId == casoId && c.Estado == EstadoComprobante.Aprobado);
            return atencion || comprobante
                ? (true, null)
                : (false, "Para cerrar el caso debe existir una atención registrada o un comprobante validado (corrección óptica comprobada).");
        }

        /// <summary>
        /// Convenio vigente entre la escuela del alumno y la clínica (beneficio para el alumno).
        /// Sin filtro por escuela: lo consultan el tutor y el especialista, que no tienen escuela.
        /// </summary>
        public async Task<Convenio?> ConvenioVigenteAsync(int alumnoId, int clinicaId)
        {
            var hoy = DateTime.Today;
            var plantelId = await _db.Alumnos.IgnoreQueryFilters().Where(a => a.Id == alumnoId).Select(a => (int?)a.PlantelId).FirstOrDefaultAsync();
            if (plantelId is null) return null;
            return await _db.Convenios.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(c => c.PlantelId == plantelId && c.ClinicaId == clinicaId && c.Activo && (c.VigenteHasta == null || c.VigenteHasta >= hoy));
        }

        /// <summary>Convenios vigentes de las escuelas de los hijos de un tutor, por clínica (para el directorio).</summary>
        public async Task<Dictionary<int, Convenio>> ConveniosDelTutorAsync(int tutorId)
        {
            var hoy = DateTime.Today;
            var planteles = _db.Alumnos.IgnoreQueryFilters().Where(a => a.TutorId == tutorId).Select(a => a.PlantelId);
            var lista = await _db.Convenios.IgnoreQueryFilters().AsNoTracking().Include(c => c.Plantel)
                .Where(c => planteles.Contains(c.PlantelId) && c.Activo && (c.VigenteHasta == null || c.VigenteHasta >= hoy))
                .OrderByDescending(c => c.Descuento).ToListAsync();
            return lista.GroupBy(c => c.ClinicaId).ToDictionary(g => g.Key, g => g.First());
        }

        public static string NuevoCodigoPase()
        {
            // 16 bytes aleatorios en base32 (sin letras confundibles al escribirlo a mano).
            const string alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var bytes = RandomNumberGenerator.GetBytes(16);
            var chars = new char[26];
            for (var i = 0; i < chars.Length; i++)
            {
                var bit = i * 5;
                var valor = (bytes[bit / 8] << 8 | (bit / 8 + 1 < bytes.Length ? bytes[bit / 8 + 1] : 0)) >> (11 - bit % 8) & 31;
                chars[i] = alfabeto[valor];
            }
            return new string(chars);
        }

        /// <summary>Normaliza lo que escribe a mano el especialista: sin espacios ni guiones, en mayúsculas.</summary>
        public static string NormalizarCodigo(string codigo) =>
            new string(codigo.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();

        /// <summary>
        /// M-RFN-09 / C-RFN-04 / C-RFNN-07: guarda a dónde acudirá el alumno.
        /// Ya NO genera un pase con QR: ahora es el especialista quien muestra un QR en la consulta
        /// y el tutor lo escanea (ver <see cref="CompartirConEspecialistaAsync"/>).
        /// Devuelve true si la clínica es asociada y activa (ahí se comparte el resultado por QR);
        /// false si es otra clínica (se lleva el resumen del tamizaje, C-RFN-06).
        /// </summary>
        public async Task<bool> AsignarDestinoAsync(Caso caso, int? clinicaId, string? nombreManual, string? usuario)
        {
            Clinica? clinica = clinicaId is null ? null : await _db.Clinicas.FirstOrDefaultAsync(c => c.Id == clinicaId);
            caso.ClinicaId = clinica?.Id;
            caso.ClinicaDestinoManual = clinica is null ? nombreManual?.Trim() : null;
            if (caso.Estado == EstadoCaso.Abierto) caso.Estado = EstadoCaso.EnSeguimiento;

            // Los pases que haya generado el sistema anterior dejan de servir.
            var anteriores = await _db.Pases.Where(p => p.CasoId == caso.Id && p.Estado == EstadoPase.Vigente).ToListAsync();
            anteriores.ForEach(p => p.Estado = EstadoPase.Cancelado);

            var asociada = clinica is { EsAsociada: true, Activa: true };
            var nombre = clinica?.Nombre ?? caso.ClinicaDestinoManual ?? "sin especificar";
            Evento(caso.Id, TipoEvento.Destino,
                asociada ? $"Destino: {nombre} (asociada). En la consulta, el especialista mostrará un código QR para compartirle el resultado."
                         : $"Destino: {nombre} (no asociada{(clinica is null ? ", no registrada" : "")}). Se entrega el resumen del tamizaje, sin QR.",
                usuario);
            _auditoria.Registrar("ASIGNAR_DESTINO", "Caso", caso.Id, nombre);
            return asociada;
        }

        // =====================================================================================
        //  Código QR del especialista (reemplaza al pase que antes generaba el tutor)
        // =====================================================================================

        /// <summary>Resultado de las operaciones del QR: si se pudo, un mensaje claro y la solicitud.</summary>
        public record ResultadoSolicitud(bool Valido, string Mensaje, SolicitudResultados? Solicitud);

        /// <summary>
        /// W-RFNN-04: solo un especialista de una clínica ASOCIADA y ACTIVA puede generar el código.
        /// Devuelve la clínica o null si no cumple.
        /// </summary>
        public async Task<Clinica?> ClinicaHabilitadaAsync(ApplicationUser especialista)
        {
            if (especialista.ClinicaId is null) return null;
            var clinica = await _db.Clinicas.FindAsync(especialista.ClinicaId);
            return clinica is { EsAsociada: true, Activa: true } ? clinica : null;
        }

        /// <summary>
        /// El especialista genera un código nuevo. Los que tenía pendientes se cancelan: así solo
        /// hay UN QR válido en su pantalla y una foto vieja del QR ya no sirve.
        /// </summary>
        public async Task<ResultadoSolicitud> GenerarSolicitudAsync(ApplicationUser especialista)
        {
            var clinica = await ClinicaHabilitadaAsync(especialista);
            if (clinica is null)
                return new(false, "Tu cuenta no pertenece a una clínica asociada y activa. Solo esas clínicas pueden generar el código QR.", null);

            var pendientes = await _db.SolicitudesResultados
                .Where(s => s.EspecialistaId == especialista.Id && s.Estado == EstadoSolicitud.Pendiente).ToListAsync();
            pendientes.ForEach(s => s.Estado = EstadoSolicitud.Cancelada);

            var solicitud = new SolicitudResultados
            {
                Codigo = NuevoCodigoPase(),          // mismo generador seguro (128 bits) que usaban los pases
                EspecialistaId = especialista.Id,
                ClinicaId = clinica.Id,
                ExpiraEn = DateTime.UtcNow.AddMinutes(_opciones.MinutosVigenciaQrEspecialista)
            };
            _db.SolicitudesResultados.Add(solicitud);
            _auditoria.Registrar("GENERAR_QR_ESPECIALISTA", "Clinica", clinica.Id, clinica.Nombre);
            return new(true, "Código generado.", solicitud);
        }

        /// <summary>
        /// Busca el código que escaneó el tutor y revisa que todavía sirva (W-RFNN-03: un solo uso
        /// y con vencimiento). No revisa al tutor: eso lo hace el controlador con SUS alumnos.
        /// </summary>
        public async Task<ResultadoSolicitud> BuscarSolicitudVigenteAsync(string? codigo)
        {
            if (string.IsNullOrWhiteSpace(codigo)) return new(false, "Falta el código. Vuelve a escanear el QR del especialista.", null);
            var normal = NormalizarCodigo(codigo);
            var s = await _db.SolicitudesResultados.Include(x => x.Clinica).Include(x => x.Especialista)
                .FirstOrDefaultAsync(x => x.Codigo == normal);
            if (s is null) return new(false, "El código no existe. Vuelve a escanear el QR que te muestra el especialista.", null);
            if (s.Estado == EstadoSolicitud.Compartida) return new(false, "Este código ya se usó. Pide al especialista que genere uno nuevo.", null);
            if (s.Estado == EstadoSolicitud.Cancelada) return new(false, "Este código fue reemplazado por uno nuevo. Escanea el QR que aparece ahora en la pantalla del especialista.", null);
            if (s.ExpiraEn <= DateTime.UtcNow) return new(false, "El código venció. Pide al especialista que genere uno nuevo.", null);
            // La clínica pudo dejar de ser asociada después de generar el código.
            if (s.Clinica is not { EsAsociada: true, Activa: true }) return new(false, "La clínica ya no está asociada al programa. No se pueden compartir resultados con ella.", null);
            return new(true, "Código válido.", s);
        }

        /// <summary>
        /// El tutor aceptó compartir: el código queda usado, el caso queda ligado a la clínica del
        /// especialista (así aparece en "Casos asociados"), se anota en la línea de tiempo y se
        /// avisa al especialista y a Enfermería. El controlador debe llamar a SaveChangesAsync.
        /// </summary>
        public async Task CompartirConEspecialistaAsync(SolicitudResultados solicitud, Caso caso, int tutorId, string? usuario)
        {
            solicitud.Estado = EstadoSolicitud.Compartida;
            solicitud.CasoId = caso.Id;
            solicitud.TutorId = tutorId;
            solicitud.CompartidaEn = DateTime.UtcNow;

            // SUPOSICIÓN: si el caso todavía no tenía clínica de destino, la clínica del especialista
            // pasa a ser su destino (la familia ya está ahí). Si ya tenía otra, no se cambia.
            if (caso.ClinicaId is null && string.IsNullOrWhiteSpace(caso.ClinicaDestinoManual)) caso.ClinicaId = solicitud.ClinicaId;
            if (caso.Estado == EstadoCaso.Abierto) caso.Estado = EstadoCaso.EnSeguimiento;

            var clinica = solicitud.Clinica?.Nombre ?? "la clínica";
            var especialista = solicitud.Especialista?.NombreCompleto ?? "el especialista";
            Evento(caso.Id, TipoEvento.Seguimiento,
                $"El tutor compartió el resultado del tamizaje con {especialista} ({clinica}) escaneando su código QR.", usuario);
            _auditoria.Registrar("COMPARTIR_RESULTADOS", "Caso", caso.Id, clinica);

            var alumno = caso.Alumno ?? await _db.Alumnos.FindAsync(caso.AlumnoId);
            var datos = new Dictionary<string, string> { ["ruta"] = "especialista", ["casoId"] = caso.Id.ToString() };
            _notificador.AUsuario(solicitud.EspecialistaId, "CASO_ACTUALIZADO", "Resultados compartidos",
                $"El tutor de {alumno?.Nombre} te compartió el resultado de su tamizaje.", datos);
            await _notificador.APersonalDelAlumnoAsync(Roles.Enfermeria, caso.AlumnoId, "CASO_ACTUALIZADO", "Resultados compartidos con una clínica",
                $"El tutor de {alumno?.NombreCompleto} compartió el resultado con {clinica}.", new Dictionary<string, string> { ["ruta"] = "seguimiento", ["casoId"] = caso.Id.ToString() });
        }

        /// <summary>
        /// Casos ASOCIADOS a la clínica del especialista: los que tienen su clínica como destino,
        /// los que un tutor le compartió con el QR y los que tienen una cita en ella (la familia
        /// eligió esa clínica). Es la única definición: la usan el panel, la lista de casos y la
        /// comprobación de acceso, para que no haya dos reglas distintas.
        /// </summary>
        public IQueryable<Caso> CasosDeClinica(int clinicaId) =>
            _db.Casos.Where(c => c.ClinicaId == clinicaId
                || c.Solicitudes.Any(s => s.ClinicaId == clinicaId && s.Estado == EstadoSolicitud.Compartida)
                || c.Citas.Any(ci => ci.ClinicaId == clinicaId));

        /// <summary>W-RFN-10 / W-RFN-11: registra la atención, la agrega a la línea de tiempo y avisa al tutor.</summary>
        public async Task<Atencion> RegistrarAtencionAsync(Caso caso, Atencion atencion, string? usuario, Pase? pase = null)
        {
            atencion.CasoId = caso.Id;
            atencion.RegistradoPor = usuario;
            atencion.PaseId = pase?.Id;
            _db.Atenciones.Add(atencion);
            if (pase is not null)
            {
                pase.Estado = EstadoPase.Usado;
                pase.UsadoEn = DateTime.UtcNow;
                pase.UsadoPor = usuario;
            }
            if (caso.FechaAtencion is null || atencion.Fecha < caso.FechaAtencion) caso.FechaAtencion = atencion.Fecha.Date;
            if (caso.Estado == EstadoCaso.Abierto) caso.Estado = EstadoCaso.EnSeguimiento;

            var lugar = atencion.ClinicaNombre ?? (await _db.Clinicas.FindAsync(atencion.ClinicaId))?.Nombre ?? "clínica";
            Evento(caso.Id, TipoEvento.Atencion,
                $"Atención en {lugar} ({(atencion.Origen == OrigenAtencion.PaseQr ? "registrada por la clínica asociada" : "registro manual")})" +
                (atencion.CorreccionOptica ? ". Se indicó corrección óptica." : "."), usuario, atencion.Fecha);
            _auditoria.Registrar("REGISTRAR_ATENCION", "Caso", caso.Id, lugar);

            var alumno = caso.Alumno ?? await _db.Alumnos.FindAsync(caso.AlumnoId);
            await _notificador.ATutorDelAlumnoAsync(caso.AlumnoId, "CASO_ACTUALIZADO", "Se registró la atención",
                $"Quedó registrada la atención de {alumno?.Nombre} en {lugar}." +
                (string.IsNullOrWhiteSpace(atencion.Indicaciones) ? "" : " Revisa las indicaciones en la app o el portal."),
                new Dictionary<string, string> { ["ruta"] = $"tamizaje/{caso.TamizajeId}", ["casoId"] = caso.Id.ToString() });
            return atencion;
        }
    }
}
