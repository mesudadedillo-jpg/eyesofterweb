using EyesofterWeb.Data;
using EyesofterWeb.Models;
using EyesofterWeb.Models.ViewModels;
using EyesofterWeb.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EyesofterWeb.Controllers
{
    /// <summary>
    /// Panel del especialista de una clínica asociada:
    ///  - Index: dashboard con indicadores, próximas citas y casos compartidos.
    ///  - Citas: citas agendadas en su clínica; las confirma, marca atendidas o cancela.
    ///  - Casos / Caso: casos ASOCIADOS a su clínica (destino o compartidos con el QR), con la
    ///    línea de tiempo; registra la atención y agrega notas de seguimiento.
    ///
    /// W-RFNN-04: todo exige que su clínica sea asociada y activa. Si deja de serlo, pierde el
    /// acceso a los datos de los alumnos (C-RC-06).
    /// El sistema no emite diagnósticos: el especialista registra SU valoración, que la familia
    /// no ve como diagnóstico.
    /// </summary>
    [Authorize(Roles = Roles.Especialista)]
    public class EspecialistaController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _usuarios;
        private readonly Expedientes _expedientes;
        private readonly Notificador _notificador;
        private readonly Auditoria _auditoria;

        public EspecialistaController(ApplicationDbContext db, UserManager<ApplicationUser> usuarios, Expedientes expedientes,
            Notificador notificador, Auditoria auditoria)
        {
            _db = db;
            _usuarios = usuarios;
            _expedientes = expedientes;
            _notificador = notificador;
            _auditoria = auditoria;
        }

        /// <summary>Clínica asociada y activa del especialista de la sesión, o null.</summary>
        private async Task<Clinica?> MiClinicaAsync()
        {
            var yo = await _usuarios.GetUserAsync(User);
            return yo is null ? null : await _expedientes.ClinicaHabilitadaAsync(yo);
        }

        private IActionResult SinClinica() => View("SinClinica");

        // =====================================================================================
        //  Dashboard
        // =====================================================================================

        public async Task<IActionResult> Index()
        {
            var clinica = await MiClinicaAsync();
            if (clinica is null) return SinClinica();

            var hoy = DateTime.Today;
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
            var casos = _expedientes.CasosDeClinica(clinica.Id).AsNoTracking();
            var citas = _db.Citas.AsNoTracking().Where(c => c.ClinicaId == clinica.Id);

            var vm = new PanelEspecialistaViewModel
            {
                Clinica = clinica,
                Habilitado = true,
                CasosActivos = await casos.CountAsync(c => c.Estado != EstadoCaso.Cerrado),
                // "Sin atención" = abiertos sin ninguna atención registrada todavía.
                CasosSinAtencion = await casos.CountAsync(c => c.Estado != EstadoCaso.Cerrado && !c.Atenciones.Any()),
                CitasPorConfirmar = await citas.CountAsync(c => c.Estado == EstadoCita.Solicitada),
                CitasHoy = await citas.CountAsync(c => c.Estado == EstadoCita.Confirmada && c.FechaPreferida == hoy),
                AtencionesDelMes = await _db.Atenciones.AsNoTracking().CountAsync(a => a.ClinicaId == clinica.Id && a.Fecha >= inicioMes),
                ProximasCitas = await citas.Include(c => c.Caso).ThenInclude(c => c!.Alumno)
                    .Where(c => (c.Estado == EstadoCita.Solicitada || c.Estado == EstadoCita.Confirmada) && c.FechaPreferida >= hoy)
                    .OrderBy(c => c.FechaPreferida).Take(6).ToListAsync(),
                CompartidosRecientes = await _db.SolicitudesResultados.AsNoTracking()
                    .Include(s => s.Caso).ThenInclude(c => c!.Alumno)
                    .Where(s => s.ClinicaId == clinica.Id && s.Estado == EstadoSolicitud.Compartida && s.CasoId != null)
                    .OrderByDescending(s => s.CompartidaEn).Take(5).ToListAsync(),
                PendientesDeAtencion = await casos.Include(c => c.Alumno)
                    .Where(c => c.Estado != EstadoCaso.Cerrado && !c.Atenciones.Any())
                    .OrderByDescending(c => c.Semaforo).ThenBy(c => c.FechaDeteccion).Take(6).ToListAsync()
            };
            return View(vm);
        }

        // =====================================================================================
        //  Citas agendadas y su seguimiento
        // =====================================================================================

        /// <param name="estado">Filtro opcional; sin filtro muestra las pendientes (solicitadas y confirmadas).</param>
        public async Task<IActionResult> Citas(EstadoCita? estado, bool todas = false)
        {
            var clinica = await MiClinicaAsync();
            if (clinica is null) return SinClinica();

            var q = _db.Citas.AsNoTracking().Include(c => c.Caso).ThenInclude(c => c!.Alumno)
                .Where(c => c.ClinicaId == clinica.Id);
            if (estado is not null) q = q.Where(c => c.Estado == estado);
            else if (!todas) q = q.Where(c => c.Estado == EstadoCita.Solicitada || c.Estado == EstadoCita.Confirmada);

            ViewBag.Clinica = clinica;
            ViewBag.Estado = estado;
            ViewBag.Todas = todas;
            // Las pendientes, de la más próxima a la más lejana; el historial, de la más reciente.
            var lista = estado is EstadoCita.Atendida or EstadoCita.Cancelada || todas
                ? await q.OrderByDescending(c => c.FechaPreferida).Take(200).ToListAsync()
                : await q.OrderBy(c => c.FechaPreferida).ToListAsync();
            return View(lista);
        }

        /// <summary>
        /// Cambia el estado de una cita de SU clínica. Transiciones permitidas:
        ///   Solicitada → Confirmada (puede ajustar fecha y horario) o Cancelada
        ///   Confirmada → Atendida o Cancelada
        /// Cada cambio queda en la línea de tiempo y se avisa al tutor.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Se llama CambiarCita (y no EstadoCita) para no chocar con el nombre del enum EstadoCita.
        public async Task<IActionResult> CambiarCita(int id, EstadoCita estado, DateTime? fecha, string? horario, string? volverA)
        {
            var clinica = await MiClinicaAsync();
            if (clinica is null) return SinClinica();
            var cita = await _db.Citas.Include(c => c.Caso).ThenInclude(c => c!.Alumno)
                .FirstOrDefaultAsync(c => c.Id == id && c.ClinicaId == clinica.Id);
            if (cita is null)
            {
                await _auditoria.DenegadoAsync("Cita", id, "Un especialista intentó cambiar una cita de otra clínica.");
                return NotFound();
            }

            var permitido = (cita.Estado, estado) switch
            {
                (Models.EstadoCita.Solicitada, Models.EstadoCita.Confirmada) => true,
                (Models.EstadoCita.Solicitada, Models.EstadoCita.Cancelada) => true,
                (Models.EstadoCita.Confirmada, Models.EstadoCita.Atendida) => true,
                (Models.EstadoCita.Confirmada, Models.EstadoCita.Cancelada) => true,
                _ => false
            };
            if (!permitido)
            {
                TempData["Error"] = $"Una cita {cita.Estado.ToString().ToLowerInvariant()} no puede pasar a {estado.ToString().ToLowerInvariant()}.";
                return VolverACitas(volverA, cita.CasoId);
            }
            if (estado == Models.EstadoCita.Confirmada && fecha is not null)
            {
                if (fecha.Value.Date < DateTime.Today)
                {
                    TempData["Error"] = "La fecha de la cita no puede ser anterior a hoy.";
                    return VolverACitas(volverA, cita.CasoId);
                }
                cita.FechaPreferida = fecha.Value.Date;
            }
            if (estado == Models.EstadoCita.Confirmada && !string.IsNullOrWhiteSpace(horario))
                cita.Horario = horario.Trim()[..Math.Min(horario.Trim().Length, 20)];

            cita.Estado = estado;
            var alumno = cita.Caso!.Alumno!;
            var cuando = $"{cita.FechaPreferida:dd/MM/yyyy}{(cita.Horario is null ? "" : " " + cita.Horario)}";
            var (evento, aviso) = estado switch
            {
                Models.EstadoCita.Confirmada => ($"{clinica.Nombre} confirmó la cita para el {cuando}.",
                                                 $"{clinica.Nombre} confirmó la cita de {alumno.Nombre} para el {cuando}."),
                Models.EstadoCita.Atendida => ($"El alumno acudió a la cita en {clinica.Nombre} ({cuando}).",
                                               $"Quedó registrado que {alumno.Nombre} acudió a su cita en {clinica.Nombre}."),
                _ => ($"{clinica.Nombre} canceló la cita del {cuando}.",
                      $"{clinica.Nombre} canceló la cita de {alumno.Nombre} del {cuando}. Puedes solicitar otra desde la app o el portal.")
            };
            _expedientes.Evento(cita.CasoId, TipoEvento.Cita, evento, User.Identity?.Name);
            await _notificador.ATutorDelAlumnoAsync(alumno.Id, "CITA", "Tu cita cambió", aviso,
                new Dictionary<string, string> { ["ruta"] = $"tamizaje/{cita.Caso.TamizajeId}", ["casoId"] = cita.CasoId.ToString() });
            _auditoria.Registrar("ESTADO_CITA_ESPECIALISTA", "Caso", cita.CasoId, estado.ToString());
            await _db.SaveChangesAsync();

            TempData["Exito"] = estado == Models.EstadoCita.Atendida
                ? "Cita marcada como atendida. Registra ahora la atención brindada."
                : "Cita actualizada y se avisó al tutor.";
            // Al marcarla atendida, lo natural es registrar la atención: se abre el caso.
            return estado == Models.EstadoCita.Atendida
                ? RedirectToAction(nameof(Caso), new { id = cita.CasoId })
                : VolverACitas(volverA, cita.CasoId);
        }

        private IActionResult VolverACitas(string? volverA, int casoId) =>
            volverA == "caso" ? RedirectToAction(nameof(Caso), new { id = casoId }) : RedirectToAction(nameof(Citas));

        // =====================================================================================
        //  Casos asociados y su seguimiento
        // =====================================================================================

        /// <param name="estado">Filtro por estado del caso; sin filtro, los que no están cerrados.</param>
        /// <param name="buscar">Parte del nombre o apellidos del alumno, o el folio.</param>
        public async Task<IActionResult> Casos(EstadoCaso? estado, string? buscar, bool todos = false)
        {
            var clinica = await MiClinicaAsync();
            if (clinica is null) return SinClinica();

            var q = _expedientes.CasosDeClinica(clinica.Id).AsNoTracking()
                .Include(c => c.Alumno).Include(c => c.Atenciones).Include(c => c.Citas).AsSplitQuery();
            if (estado is not null) q = q.Where(c => c.Estado == estado);
            else if (!todos) q = q.Where(c => c.Estado != EstadoCaso.Cerrado);
            if (!string.IsNullOrWhiteSpace(buscar))
            {
                var patron = $"%{buscar.Trim()}%";
                q = q.Where(c => EF.Functions.ILike(c.Alumno!.Nombre, patron) || EF.Functions.ILike(c.Alumno!.Apellidos, patron)
                                 || EF.Functions.ILike(c.Folio, patron));
            }
            ViewBag.Clinica = clinica;
            ViewBag.Estado = estado;
            ViewBag.Buscar = buscar;
            ViewBag.Todos = todos;
            return View(await q.OrderByDescending(c => c.Semaforo).ThenBy(c => c.FechaDeteccion).Take(300).ToListAsync());
        }

        /// <summary>Resultados del alumno + línea de tiempo + formularios de atención y seguimiento.</summary>
        public async Task<IActionResult> Caso(int id)
        {
            var clinica = await MiClinicaAsync();
            if (clinica is null) return SinClinica();
            var vm = await ArmarCasoAsync(id, clinica);
            if (vm is null) return NotFound();

            // C-RC-07: queda registrado quién consultó el expediente.
            _auditoria.Registrar("VER_EXPEDIENTE_ESPECIALISTA", "Caso", vm.Caso.Id, vm.Caso.Folio);
            await _db.SaveChangesAsync();
            return View(vm);
        }

        /// <summary>Carga el caso SOLO si está asociado a su clínica; si no, deja constancia y devuelve null.</summary>
        private async Task<CasoEspecialistaViewModel?> ArmarCasoAsync(int id, Clinica clinica)
        {
            var caso = await _expedientes.CasosDeClinica(clinica.Id)
                .Include(c => c.Alumno)
                .Include(c => c.Clinica)
                .Include(c => c.Eventos)
                .AsSplitQuery()
                .FirstOrDefaultAsync(c => c.Id == id);
            if (caso is null)
            {
                await _auditoria.DenegadoAsync("Caso", id, "Un especialista intentó ver un caso que no está asociado a su clínica.");
                return null;
            }
            return new CasoEspecialistaViewModel
            {
                Caso = caso,
                Clinica = clinica,
                Convenio = await _expedientes.ConvenioVigenteAsync(caso.AlumnoId, clinica.Id),
                Citas = await _db.Citas.AsNoTracking().Where(c => c.CasoId == caso.Id && c.ClinicaId == clinica.Id)
                    .OrderByDescending(c => c.FechaPreferida).ToListAsync(),
                Atenciones = await _db.Atenciones.AsNoTracking().Where(a => a.CasoId == caso.Id && a.ClinicaId == clinica.Id)
                    .OrderByDescending(a => a.Fecha).ToListAsync(),
                NuevaAtencion = new AtencionEspecialistaViewModel { CasoId = caso.Id },
                NuevaNota = new NotaSeguimientoViewModel { CasoId = caso.Id }
            };
        }

        /// <summary>W-RFN-11: registra la atención brindada. Se avisa al tutor y a Enfermería.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Atencion([Bind(Prefix = "NuevaAtencion")] AtencionEspecialistaViewModel m)
        {
            var clinica = await MiClinicaAsync();
            if (clinica is null) return SinClinica();
            var vm = await ArmarCasoAsync(m.CasoId, clinica);
            if (vm is null) return NotFound();
            var caso = vm.Caso;

            if (caso.Estado == EstadoCaso.Cerrado) ModelState.AddModelError(string.Empty, "El caso ya está cerrado.");
            if (m.Fecha.Date > DateTime.Today) ModelState.AddModelError("NuevaAtencion.Fecha", "La fecha no puede ser futura.");
            if (m.Fecha.Date < caso.FechaDeteccion) ModelState.AddModelError("NuevaAtencion.Fecha", "La atención no puede ser anterior al tamizaje.");
            if (!ModelState.IsValid)
            {
                vm.NuevaAtencion = m;
                return View(nameof(Caso), vm);
            }

            // Se recarga con seguimiento de cambios para poder actualizar el caso.
            var editable = await _db.Casos.Include(c => c.Alumno).FirstAsync(c => c.Id == caso.Id);
            await _expedientes.RegistrarAtencionAsync(editable, new Atencion
            {
                ClinicaId = clinica.Id, Fecha = m.Fecha.Date, Valoracion = m.Valoracion.Trim(), Indicaciones = m.Indicaciones?.Trim(),
                CorreccionOptica = m.CorreccionOptica, Origen = OrigenAtencion.PaseQr
            }, User.Identity?.Name);
            await _notificador.APersonalDelAlumnoAsync(Roles.Enfermeria, editable.AlumnoId, "CASO_ACTUALIZADO", "Atención registrada por la clínica",
                $"{clinica.Nombre} registró la atención de {editable.Alumno!.NombreCompleto}.",
                new Dictionary<string, string> { ["ruta"] = "seguimiento", ["casoId"] = editable.Id.ToString() });
            await _db.SaveChangesAsync();
            TempData["Exito"] = $"Atención de {editable.Alumno!.NombreCompleto} registrada. La escuela y la familia ya fueron notificadas.";
            return RedirectToAction(nameof(Caso), new { id = editable.Id });
        }

        /// <summary>Agrega una nota de seguimiento a la línea de tiempo del caso.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Nota([Bind(Prefix = "NuevaNota")] NotaSeguimientoViewModel m)
        {
            var clinica = await MiClinicaAsync();
            if (clinica is null) return SinClinica();
            var vm = await ArmarCasoAsync(m.CasoId, clinica);
            if (vm is null) return NotFound();
            if (vm.Caso.Estado == EstadoCaso.Cerrado) ModelState.AddModelError(string.Empty, "El caso ya está cerrado.");
            if (!ModelState.IsValid)
            {
                vm.NuevaNota = m;
                return View(nameof(Caso), vm);
            }
            _expedientes.Evento(vm.Caso.Id, TipoEvento.Seguimiento, $"{clinica.Nombre}: {m.Descripcion.Trim()}", User.Identity?.Name);
            _auditoria.Registrar("NOTA_SEGUIMIENTO_ESPECIALISTA", "Caso", vm.Caso.Id, clinica.Nombre);
            await _db.SaveChangesAsync();
            TempData["Exito"] = "Nota agregada a la línea de tiempo.";
            return RedirectToAction(nameof(Caso), new { id = vm.Caso.Id });
        }
    }
}
