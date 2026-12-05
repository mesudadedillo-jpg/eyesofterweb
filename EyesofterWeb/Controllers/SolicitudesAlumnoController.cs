using EyesofterWeb.Data;
using EyesofterWeb.Models;
using EyesofterWeb.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EyesofterWeb.Controllers
{
    /// <summary>
    /// Bandeja de Dirección: alumnos que los tutores dieron de alta desde la app.
    ///
    /// Un tutor que se registró solo puede SOLICITAR el alta; el alumno no existe para la escuela
    /// hasta que Dirección lo aprueba aquí (C-RC-06: datos de menores). Al aprobar, Dirección pone
    /// la matrícula (el tutor no la sabe) y, si quiere, el grupo escolar; entonces se crea el
    /// alumno de verdad, ligado al tutor. Al rechazar, escribe el motivo y el tutor lo ve en la app.
    ///
    /// Cada Dirección ve solo las solicitudes de SUS escuelas (filtro global por escuela en
    /// ApplicationDbContext).
    /// </summary>
    [Authorize(Roles = Roles.Administrador)]
    public class SolicitudesAlumnoController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _usuarios;
        private readonly Notificador _notificador;
        private readonly Auditoria _auditoria;

        public SolicitudesAlumnoController(ApplicationDbContext db, UserManager<ApplicationUser> usuarios, Notificador notificador, Auditoria auditoria)
        {
            _db = db;
            _usuarios = usuarios;
            _notificador = notificador;
            _auditoria = auditoria;
        }

        // GET: SolicitudesAlumno?estado=Pendiente
        public async Task<IActionResult> Index(EstadoSolicitudAlumno estado = EstadoSolicitudAlumno.Pendiente)
        {
            var consulta = _db.SolicitudesAlumno.AsNoTracking().Include(s => s.Plantel).Where(s => s.Estado == estado);
            // Pendientes: la más vieja primero (se atienden en orden). Revisadas: la más reciente primero.
            consulta = estado == EstadoSolicitudAlumno.Pendiente
                ? consulta.OrderBy(s => s.CreadaEn)
                : consulta.OrderByDescending(s => s.RevisadaEn);
            var lista = await consulta.Take(200).ToListAsync();
            await CargarTutoresAsync(lista);

            ViewBag.Estado = estado;
            ViewBag.Pendientes = await _db.SolicitudesAlumno.CountAsync(s => s.Estado == EstadoSolicitudAlumno.Pendiente);
            return View(lista);
        }

        // GET: SolicitudesAlumno/Revisar/5
        public async Task<IActionResult> Revisar(int id)
        {
            var s = await BuscarAsync(id);
            if (s is null) return NotFound();
            if (s.Estado != EstadoSolicitudAlumno.Pendiente)
            {
                TempData["Error"] = "Esa solicitud ya fue revisada.";
                return RedirectToAction(nameof(Index), new { estado = s.Estado });
            }

            // Se propone un alumno con lo que escribió el tutor; Dirección agrega la matrícula.
            var alumno = new Alumno
            {
                Curp = s.Curp, Nombre = s.Nombre, Apellidos = s.Apellidos, FechaNacimiento = s.FechaNacimiento,
                Nivel = s.Nivel, Grado = s.Grado, Grupo = s.Grupo, UsaLentes = s.UsaLentes,
                TutorId = s.TutorId, PlantelId = s.PlantelId
            };
            await CargarGruposAsync(s.PlantelId, null);
            ViewBag.Solicitud = s;
            return View(alumno);
        }

        // POST: SolicitudesAlumno/Aprobar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Aprobar(int id, [Bind("Matricula,Curp,Nombre,Apellidos,FechaNacimiento,Nivel,Grado,Grupo,UsaLentes,GrupoEscolarId")] Alumno alumno)
        {
            var s = await BuscarAsync(id);
            if (s is null) return NotFound();
            if (s.Estado != EstadoSolicitudAlumno.Pendiente)
            {
                TempData["Error"] = "Esa solicitud ya fue revisada.";
                return RedirectToAction(nameof(Index));
            }

            // El tutor y la escuela salen de la solicitud, NUNCA del formulario.
            alumno.TutorId = s.TutorId;
            alumno.PlantelId = s.PlantelId;
            alumno.Matricula = (alumno.Matricula ?? "").Trim().ToUpperInvariant();
            alumno.Curp = Validation.Curp.Normalizar(alumno.Curp);
            // Se valida otra vez el alumno ya completo (con tutor, escuela y la matrícula en
            // mayúsculas): Data Annotations del modelo + reglas de varios campos (edad, grado).
            ModelState.Clear();
            TryValidateModel(alumno);
            if (alumno.Matricula.Length == 0) ModelState.Remove(nameof(Alumno.Matricula));
            await ValidarReglasAsync(alumno);
            if (!ModelState.IsValid)
            {
                await CargarGruposAsync(s.PlantelId, alumno.GrupoEscolarId);
                ViewBag.Solicitud = s;
                return View(nameof(Revisar), alumno);
            }

            // Transacción: o se crea el alumno Y la solicitud queda aprobada, o no pasa nada.
            await using var tx = await _db.Database.BeginTransactionAsync();
            // "Reclamar" la solicitud en una sola operación: si dos personas aprueban a la vez, solo una gana.
            var reclamada = await _db.SolicitudesAlumno.Where(x => x.Id == id && x.Estado == EstadoSolicitudAlumno.Pendiente)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Estado, EstadoSolicitudAlumno.Aprobada)
                                          .SetProperty(x => x.RevisadaEn, DateTime.UtcNow)
                                          .SetProperty(x => x.RevisadaPor, _usuarios.GetUserId(User)));
            if (reclamada == 0)
            {
                TempData["Error"] = "Otra persona acaba de revisar esa solicitud.";
                return RedirectToAction(nameof(Index));
            }

            // Sin matrícula escrita: se genera una (la escuela puede cambiarla después).
            if (string.IsNullOrWhiteSpace(alumno.Matricula))
                alumno.Matricula = await Matriculas.GenerarAsync(_db, alumno.PlantelId, alumno.Curp);
            _db.Alumnos.Add(alumno);
            await _db.SaveChangesAsync();
            await _db.SolicitudesAlumno.Where(x => x.Id == id).ExecuteUpdateAsync(u => u.SetProperty(x => x.AlumnoId, alumno.Id));

            await NotificarTutorAsync(s.TutorId, "Alta de alumno aprobada",
                $"La escuela aprobó el alta de {alumno.NombreCompleto}. Ya lo ves en la app.", s.Id);
            _auditoria.Registrar("SOLICITUD_ALUMNO_APROBADA", "Alumno", alumno.Id, $"Solicitud {s.Id} · {alumno.NombreCompleto}");
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Exito"] = $"Listo: {alumno.NombreCompleto} quedó registrado con la matrícula {alumno.Matricula}. Avisamos al tutor.";
            return RedirectToAction(nameof(Index));
        }

        // POST: SolicitudesAlumno/Rechazar/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Rechazar(int id, string? motivo)
        {
            var s = await BuscarAsync(id);
            if (s is null) return NotFound();
            motivo = (motivo ?? "").Trim();
            if (motivo.Length < 5 || motivo.Length > 300)
            {
                TempData["Error"] = "Escribe el motivo del rechazo (de 5 a 300 caracteres): el tutor lo verá en la app.";
                return RedirectToAction(nameof(Revisar), new { id });
            }

            var reclamada = await _db.SolicitudesAlumno.Where(x => x.Id == id && x.Estado == EstadoSolicitudAlumno.Pendiente)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Estado, EstadoSolicitudAlumno.Rechazada)
                                          .SetProperty(x => x.RevisadaEn, DateTime.UtcNow)
                                          .SetProperty(x => x.RevisadaPor, _usuarios.GetUserId(User))
                                          .SetProperty(x => x.MotivoRechazo, motivo));
            if (reclamada == 0)
            {
                TempData["Error"] = "Esa solicitud ya fue revisada.";
                return RedirectToAction(nameof(Index));
            }

            await NotificarTutorAsync(s.TutorId, "Alta de alumno no aprobada",
                $"La escuela no aprobó el alta de {s.NombreCompleto}. Motivo: {motivo}", s.Id);
            _auditoria.Registrar("SOLICITUD_ALUMNO_RECHAZADA", "SolicitudAlumno", s.Id, motivo);
            await _db.SaveChangesAsync();

            TempData["Exito"] = "Solicitud rechazada. Avisamos al tutor con el motivo.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>La solicitud (solo si es de una escuela de esta Dirección) con su escuela y su tutor.</summary>
        private async Task<SolicitudAlumno?> BuscarAsync(int id)
        {
            var s = await _db.SolicitudesAlumno.AsNoTracking().Include(x => x.Plantel).FirstOrDefaultAsync(x => x.Id == id);
            if (s is not null) await CargarTutoresAsync(new[] { s });
            return s;
        }

        /// <summary>
        /// El tutor de cada solicitud. Se busca SIN el filtro por escuela a propósito: un tutor que
        /// se registró eligiendo otra escuela (o que aún no tiene alumnos) no pasaría el filtro,
        /// pero Dirección SÍ debe ver quién pide el alta en su escuela. Solo se leen estos tutores.
        /// </summary>
        private async Task CargarTutoresAsync(IEnumerable<SolicitudAlumno> solicitudes)
        {
            var lista = solicitudes.ToList();
            var ids = lista.Select(s => s.TutorId).Distinct().ToList();
            var tutores = await _db.Tutores.IgnoreQueryFilters().AsNoTracking()
                .Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id);
            foreach (var s in lista) s.Tutor = tutores.GetValueOrDefault(s.TutorId);
        }

        /// <summary>Mismas reglas que AlumnosController: matrícula única en la escuela y grupo de esa escuela.</summary>
        private async Task ValidarReglasAsync(Alumno alumno)
        {
            // Una CURP = una persona, en cualquier escuela.
            alumno.Curp = Validation.Curp.Normalizar(alumno.Curp) is { Length: > 0 } c ? c : null;
            if (alumno.Curp is not null &&
                await _db.Alumnos.IgnoreQueryFilters().AnyAsync(a => a.Curp == alumno.Curp && a.Id != alumno.Id))
                ModelState.AddModelError(nameof(Alumno.Curp), "Ya hay un alumno registrado con esa CURP.");
            // Obligatoria y su formato ya los revisan las Data Annotations de Alumno.
            // Sin filtro para no chocar con el índice único (la matrícula es única dentro de la escuela).
            if (!string.IsNullOrWhiteSpace(alumno.Matricula) &&
                await _db.Alumnos.IgnoreQueryFilters().AnyAsync(a => a.Matricula == alumno.Matricula && a.PlantelId == alumno.PlantelId))
                ModelState.AddModelError(nameof(Alumno.Matricula), "Ya existe un alumno con esa matrícula en esta escuela.");

            if (alumno.GrupoEscolarId is int grupoId)
            {
                var grupo = await _db.GruposEscolares.AsNoTracking().FirstOrDefaultAsync(g => g.Id == grupoId);
                if (grupo is null || !grupo.Activo || grupo.PlantelId != alumno.PlantelId)
                {
                    ModelState.AddModelError(nameof(Alumno.GrupoEscolarId), "Elige un grupo activo de la misma escuela.");
                }
                else
                {
                    GruposEscolares.Sincronizar(alumno, grupo);
                    alumno.GrupoEscolar = null;
                    foreach (var campo in new[] { nameof(Alumno.Nivel), nameof(Alumno.Grado), nameof(Alumno.Grupo) })
                        ModelState.Remove(campo);
                }
            }
        }

        private async Task CargarGruposAsync(int plantelId, int? seleccionado)
        {
            var grupos = await _db.GruposEscolares.AsNoTracking().Where(g => g.Activo && g.PlantelId == plantelId)
                .OrderBy(g => g.Nivel).ThenBy(g => g.Grado).ThenBy(g => g.Letra).ToListAsync();
            ViewData["GrupoEscolarId"] = new SelectList(
                grupos.Select(g => new { g.Id, Texto = $"{g.Nombre} · {g.CicloEscolar}" }), "Id", "Texto", seleccionado);
        }

        /// <summary>Aviso en la app (push o correo lo entrega el servidor Ktor) a las cuentas activas del tutor.</summary>
        private async Task NotificarTutorAsync(int tutorId, string titulo, string mensaje, int solicitudId)
        {
            var cuentas = await _db.Users.Where(u => u.TutorId == tutorId && u.Activo).Select(u => u.Id).ToListAsync();
            foreach (var cuenta in cuentas)
                _notificador.AUsuario(cuenta, "SOLICITUD_ALUMNO", titulo, mensaje,
                    new Dictionary<string, string> { ["ruta"] = "mis-alumnos", ["solicitudId"] = solicitudId.ToString() });
        }
    }
}
