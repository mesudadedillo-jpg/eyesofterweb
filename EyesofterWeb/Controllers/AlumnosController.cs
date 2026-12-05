using EyesofterWeb.Data;
using EyesofterWeb.Models;
using EyesofterWeb.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EyesofterWeb.Controllers
{
    /// <summary>
    /// CRUD de alumnos.
    /// Consultar: todos los roles. Crear/editar: Administrador y Enfermería. Eliminar: Administrador.
    /// </summary>
    [Authorize(Roles = Roles.AdminOEnfermeria)]
    public class AlumnosController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly Escuelas _escuelas;

        private readonly AccesoAlumnos _acceso;

        public AlumnosController(ApplicationDbContext context, Escuelas escuelas, AccesoAlumnos acceso)
        {
            _acceso = acceso;
            _context = context;
            _escuelas = escuelas;
        }

        // GET: Alumnos
        public async Task<IActionResult> Index(string? buscar, NivelEducativo? nivel, int? grupoId, bool egresados = false)
        {
            var consulta = _context.Alumnos.Include(a => a.Tutor).Where(a => a.Egresado == egresados);

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                consulta = consulta.Where(a => a.Nombre.Contains(buscar) || a.Apellidos.Contains(buscar) || a.Matricula.Contains(buscar) || (a.Curp != null && a.Curp.Contains(buscar.Trim().ToUpper())));
            }
            if (nivel.HasValue)
            {
                consulta = consulta.Where(a => a.Nivel == nivel.Value);
            }
            if (grupoId == 0)
            {
                consulta = consulta.Where(a => a.GrupoEscolarId == null);
            }
            else if (grupoId.HasValue)
            {
                consulta = consulta.Where(a => a.GrupoEscolarId == grupoId);
            }

            ViewBag.Buscar = buscar;
            ViewBag.Nivel = nivel;
            ViewBag.GrupoId = grupoId;
            ViewBag.Egresados = egresados;
            ViewBag.Grupos = await _context.GruposEscolares.AsNoTracking().Where(g => g.Activo)
                .OrderBy(g => g.Nivel).ThenBy(g => g.Grado).ThenBy(g => g.Letra).ToListAsync();
            return View(await consulta
                .OrderBy(a => a.Nivel).ThenBy(a => a.Grado).ThenBy(a => a.Grupo).ThenBy(a => a.Apellidos)
                .ToListAsync());
        }

        // GET: Alumnos/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id is null) return NotFound();

            var alumno = await _context.Alumnos
                .Include(a => a.Tutor)
                .Include(a => a.GrupoEscolar)
                .Include(a => a.Casos).ThenInclude(c => c.Clinica)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (alumno is null) return NotFound();

            ViewBag.Acceso = await _acceso.EstadoAsync(alumno.Id);
            ViewBag.Sugerencia = await _acceso.SugerirUsuarioAsync(alumno);
            return View(alumno);
        }

        // ---------- Cómo entra el alumno a la app (lo mismo que puede hacer su tutor en Mis hijos) ----------
        // _context.Alumnos ya viene filtrado por las escuelas de la cuenta: otro alumno da 404.

        private IActionResult VolverAFicha(int id, string? error, string exito)
        {
            if (error is null) TempData["Exito"] = exito; else TempData["Error"] = error;
            return Redirect(Url.Action(nameof(Details), new { id })! + "#acceso-" + id);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConCuentaTutor(int id, bool activar)
        {
            var a = await _context.Alumnos.FirstOrDefaultAsync(x => x.Id == id);
            if (a is null) return NotFound();
            if (activar && a.TutorId is null)
                return VolverAFicha(id, $"{a.Nombre} aún no tiene tutor: asígnale uno primero.", "");
            await _acceso.CambiarConCuentaTutorAsync(a, activar, "escuela");
            return VolverAFicha(id, null, activar
                ? $"Listo. Cuando su tutor inicie sesión podrá elegir «Entrar como {a.Nombre}»."
                : $"{a.Nombre} ya no entra con la cuenta de su tutor.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CuentaAlumno(int id, string? usuario, string? password)
        {
            var a = await _context.Alumnos.FirstOrDefaultAsync(x => x.Id == id);
            if (a is null) return NotFound();
            var error = await _acceso.CrearCuentaPropiaAsync(a, usuario, password, "escuela");
            return VolverAFicha(id, error, $"Cuenta creada. {a.Nombre} entra con el usuario «{usuario?.Trim().ToLowerInvariant()}». Entrégale la contraseña en persona.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PasswordAlumno(int id, string? password)
        {
            var a = await _context.Alumnos.FirstOrDefaultAsync(x => x.Id == id);
            if (a is null) return NotFound();
            var error = await _acceso.CambiarPasswordAsync(a, password, "escuela");
            return VolverAFicha(id, error, $"Listo. {a.Nombre} ya puede entrar con la contraseña nueva.");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QuitarCuentaAlumno(int id)
        {
            var a = await _context.Alumnos.FirstOrDefaultAsync(x => x.Id == id);
            if (a is null) return NotFound();
            var error = await _acceso.QuitarCuentaPropiaAsync(a, "escuela");
            return VolverAFicha(id, error, $"Se quitó la cuenta propia de {a.Nombre}. Sus resultados se conservan.");
        }

        // GET: Alumnos/Create
        [Authorize(Roles = Roles.AdminOEnfermeria)]
        public async Task<IActionResult> Create(int? tutorId, int? grupoId)
        {
            await CargarTutoresAsync(tutorId);
            var plantel = await _escuelas.PorDefectoAsync();
            if (plantel is null) return View("~/Views/Home/SinEscuela.cshtml");

            var alumno = new Alumno { TutorId = tutorId, PlantelId = plantel.Value };
            // "Alumno nuevo en este grupo": se llena escuela, nivel, grado y letra desde el grupo.
            if (grupoId is int gid && await _context.GruposEscolares.FirstOrDefaultAsync(g => g.Id == gid && g.Activo) is { } grupo)
            {
                GruposEscolares.Sincronizar(alumno, grupo);
                alumno.GrupoEscolar = null;
            }
            await CargarEscuelasAsync(alumno.PlantelId);
            await CargarGruposAsync(alumno.GrupoEscolarId);
            return View(alumno);
        }

        // POST: Alumnos/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.AdminOEnfermeria)]
        public async Task<IActionResult> Create([Bind("Matricula,Curp,Nombre,Apellidos,FechaNacimiento,Nivel,Grado,Grupo,UsaLentes,TutorId,PlantelId,GrupoEscolarId")] Alumno alumno)
        {
            await ValidarReglasAsync(alumno);
            if (!ModelState.IsValid)
            {
                await CargarTutoresAsync(alumno.TutorId);
                await CargarEscuelasAsync(alumno.PlantelId);
                await CargarGruposAsync(alumno.GrupoEscolarId);
                return View(alumno);
            }

            if (string.IsNullOrWhiteSpace(alumno.Matricula))
                alumno.Matricula = await Matriculas.GenerarAsync(_context, alumno.PlantelId, alumno.Curp);
            _context.Add(alumno);
            await _context.SaveChangesAsync();
            TempData["Exito"] = alumno.TutorId is null
                ? $"Alumno {alumno.NombreCompleto} registrado sin tutor. Asígnalo cuando lo sepas."
                : $"Alumno {alumno.NombreCompleto} registrado.";
            return RedirectToAction(nameof(Details), new { id = alumno.Id });
        }

        // GET: Alumnos/Edit/5
        [Authorize(Roles = Roles.AdminOEnfermeria)]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id is null) return NotFound();
            var alumno = await _context.Alumnos.FindAsync(id);
            if (alumno is null) return NotFound();

            await CargarTutoresAsync(alumno.TutorId);
            await CargarEscuelasAsync(alumno.PlantelId);
            await CargarGruposAsync(alumno.GrupoEscolarId);
            return View(alumno);
        }

        // POST: Alumnos/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.AdminOEnfermeria)]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Matricula,Curp,Nombre,Apellidos,FechaNacimiento,Nivel,Grado,Grupo,UsaLentes,TutorId,PlantelId,GrupoEscolarId,Egresado")] Alumno alumno)
        {
            if (id != alumno.Id) return NotFound();
            // El alumno debe existir en las escuelas visibles: no se edita "a ciegas" un id de otra escuela.
            if (!await _context.Alumnos.AnyAsync(a => a.Id == id)) return NotFound();

            await ValidarReglasAsync(alumno);
            if (!ModelState.IsValid)
            {
                await CargarTutoresAsync(alumno.TutorId);
                await CargarEscuelasAsync(alumno.PlantelId);
                await CargarGruposAsync(alumno.GrupoEscolarId);
                return View(alumno);
            }

            if (string.IsNullOrWhiteSpace(alumno.Matricula))
                alumno.Matricula = await Matriculas.GenerarAsync(_context, alumno.PlantelId, alumno.Curp);
            try
            {
                _context.Update(alumno);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!await _context.Alumnos.AnyAsync(e => e.Id == alumno.Id)) return NotFound();
                throw;
            }
            TempData["Exito"] = "Alumno actualizado.";
            return RedirectToAction(nameof(Details), new { id = alumno.Id });
        }

        // GET: Alumnos/Delete/5
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id is null) return NotFound();

            var alumno = await _context.Alumnos
                .Include(a => a.Tutor)
                .Include(a => a.Casos)
                .FirstOrDefaultAsync(m => m.Id == id);
            if (alumno is null) return NotFound();

            return View(alumno);
        }

        // POST: Alumnos/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Administrador)]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var alumno = await _context.Alumnos.Include(a => a.Casos).FirstOrDefaultAsync(a => a.Id == id);
            if (alumno is null) return RedirectToAction(nameof(Index));

            // Regla de negocio: el historial clínico no se pierde.
            if (alumno.Casos.Any())
            {
                TempData["Error"] = $"No se puede eliminar a {alumno.NombreCompleto}: tiene {alumno.Casos.Count} caso(s) registrados.";
                return RedirectToAction(nameof(Details), new { id });
            }

            _context.Alumnos.Remove(alumno);
            await _context.SaveChangesAsync();
            TempData["Exito"] = "Alumno eliminado.";
            return RedirectToAction(nameof(Index));
        }

        private async Task ValidarReglasAsync(Alumno alumno)
        {
            alumno.Matricula = (alumno.Matricula ?? "").Trim().ToUpperInvariant();
            // Vacía = se genera al guardar (el "obligatorio" implícito del tipo string no aplica).
            if (alumno.Matricula.Length == 0) ModelState.Remove(nameof(Alumno.Matricula));
            // Una CURP = una persona, en cualquier escuela.
            alumno.Curp = Validation.Curp.Normalizar(alumno.Curp) is { Length: > 0 } c ? c : null;
            if (alumno.Curp is not null &&
                await _context.Alumnos.IgnoreQueryFilters().AnyAsync(a => a.Curp == alumno.Curp && a.Id != alumno.Id))
                ModelState.AddModelError(nameof(Alumno.Curp), "Ya hay un alumno registrado con esa CURP.");
            if (!await _escuelas.PuedeUsarAsync(alumno.PlantelId))
            {
                ModelState.AddModelError(nameof(Alumno.PlantelId), "Elige una de tus escuelas.");
            }
            // La matrícula es única dentro de la escuela. Se busca sin filtro para no chocar con el índice único.
            else if (!string.IsNullOrWhiteSpace(alumno.Matricula) &&
                await _context.Alumnos.IgnoreQueryFilters().AnyAsync(a => a.Matricula == alumno.Matricula && a.PlantelId == alumno.PlantelId && a.Id != alumno.Id))
            {
                ModelState.AddModelError(nameof(Alumno.Matricula), "Ya existe un alumno con esa matrícula en esta escuela.");
            }

            // El tutor es opcional: si aún no se sabe, se asigna después desde la ficha del alumno.
            if (alumno.TutorId is <= 0) alumno.TutorId = null;
            if (alumno.TutorId is int tid && !await _context.Tutores.AnyAsync(t => t.Id == tid))
            {
                ModelState.AddModelError(nameof(Alumno.TutorId), "El tutor seleccionado no existe.");
            }

            // Con grupo escolar, nivel / grado / letra los pone el grupo (así cambian solos al pasar de año).
            if (alumno.GrupoEscolarId is int grupoId)
            {
                var grupo = await _context.GruposEscolares.AsNoTracking().FirstOrDefaultAsync(g => g.Id == grupoId);
                if (grupo is null || !grupo.Activo || grupo.PlantelId != alumno.PlantelId)
                {
                    ModelState.AddModelError(nameof(Alumno.GrupoEscolarId), "Elige un grupo activo de la misma escuela.");
                }
                else if (!alumno.Egresado)
                {
                    GruposEscolares.Sincronizar(alumno, grupo);
                    alumno.GrupoEscolar = null; // no se vuelve a insertar el grupo
                    foreach (var campo in new[] { nameof(Alumno.Nivel), nameof(Alumno.Grado), nameof(Alumno.Grupo) })
                        ModelState.Remove(campo);
                }
            }
        }

        private async Task CargarGruposAsync(int? seleccionado)
        {
            var grupos = await _context.GruposEscolares.AsNoTracking().Where(g => g.Activo)
                .OrderBy(g => g.Nivel).ThenBy(g => g.Grado).ThenBy(g => g.Letra)
                .ToListAsync();
            ViewData["GrupoEscolarId"] = new SelectList(
                grupos.Select(g => new { g.Id, Texto = $"{g.Nombre} · {g.CicloEscolar}", g.PlantelId }), "Id", "Texto", seleccionado);
        }

        private async Task CargarEscuelasAsync(int? seleccionado) => ViewData["PlantelId"] = await _escuelas.ListaAsync(seleccionado);

        private async Task CargarTutoresAsync(int? seleccionado)
        {
            var tutores = await _context.Tutores
                .OrderBy(t => t.Apellidos).ThenBy(t => t.Nombre)
                .Select(t => new { t.Id, Texto = t.Nombre + " " + t.Apellidos + " (" + t.Parentesco + ")" })
                .ToListAsync();
            ViewData["TutorId"] = new SelectList(tutores, "Id", "Texto", seleccionado);
        }
    }
}
