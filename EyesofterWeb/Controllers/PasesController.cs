using EyesofterWeb.Data;
using EyesofterWeb.Models;
using EyesofterWeb.Servicios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace EyesofterWeb.Controllers
{
    /// <summary>
    /// Código QR para compartir resultados (reemplaza al pase médico que generaba el tutor):
    ///
    ///   ESPECIALISTA (portal)              TUTOR (app o cámara del teléfono)
    ///   1. Index → "Generar código QR"
    ///   2. Ve el QR en pantalla      ───►  3. Lo escanea: abre /Pases/Compartir?codigo=...
    ///                                      4. Elige a su alumno y acepta compartir
    ///   5. Su pantalla consulta Estado ◄── (la solicitud queda "Compartida")
    ///      y lo lleva a los resultados del alumno (Especialista/Caso).
    ///
    /// W-RFNN-04: solo especialistas de clínicas asociadas y activas generan el código.
    /// W-RFNN-03: el código vence en minutos y sirve una sola vez.
    /// C-RC-06: el tutor solo puede compartir el caso de un alumno a SU cargo.
    /// </summary>
    [Authorize]
    public class PasesController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _usuarios;
        private readonly Expedientes _expedientes;
        private readonly Auditoria _auditoria;
        private readonly Documentos _documentos;

        public PasesController(ApplicationDbContext db, UserManager<ApplicationUser> usuarios, Expedientes expedientes,
            Auditoria auditoria, Documentos documentos)
        {
            _db = db;
            _usuarios = usuarios;
            _expedientes = expedientes;
            _auditoria = auditoria;
            _documentos = documentos;
        }

        // =====================================================================================
        //  Lado del ESPECIALISTA
        // =====================================================================================

        /// <summary>Pantalla del QR: muestra el código vigente (si hay) o el botón para generarlo.</summary>
        [Authorize(Roles = Roles.Especialista)]
        public async Task<IActionResult> Index()
        {
            var yo = await _usuarios.GetUserAsync(User);
            var clinica = await _expedientes.ClinicaHabilitadaAsync(yo!);
            ViewBag.Clinica = clinica ?? (yo!.ClinicaId is null ? null : await _db.Clinicas.FindAsync(yo.ClinicaId));
            ViewBag.Habilitado = clinica is not null;
            // El código pendiente más reciente que aún no vence (si recarga la página, lo sigue viendo).
            var vigente = await _db.SolicitudesResultados.AsNoTracking()
                .Where(s => s.EspecialistaId == yo!.Id && s.Estado == EstadoSolicitud.Pendiente && s.ExpiraEn > DateTime.UtcNow)
                .OrderByDescending(s => s.CreadaEn).FirstOrDefaultAsync();
            return View(vigente);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Especialista)]
        public async Task<IActionResult> Generar()
        {
            var yo = await _usuarios.GetUserAsync(User);
            var r = await _expedientes.GenerarSolicitudAsync(yo!);
            if (!r.Valido) TempData["Error"] = r.Mensaje;
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        /// <summary>Imagen PNG del QR. Solo para el especialista que lo generó.</summary>
        [Authorize(Roles = Roles.Especialista)]
        public async Task<IActionResult> Qr(int id)
        {
            var s = await SolicitudPropiaAsync(id);
            if (s is null || !s.EstaVigente) return NotFound();
            // no-store: el QR no se guarda en la caché del navegador ni en servidores intermedios.
            Response.Headers.CacheControl = "no-store";
            return File(_documentos.QrPng(_documentos.UrlCompartir(s.Codigo)), "image/png");
        }

        /// <summary>
        /// La página del QR pregunta aquí cada 3 segundos (wwwroot/js/codigo-especialista.js).
        /// Responde JSON: estado y, si ya se compartió, a dónde ir para ver los resultados.
        /// </summary>
        [Authorize(Roles = Roles.Especialista)]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Estado(int id)
        {
            var s = await SolicitudPropiaAsync(id);
            if (s is null) return NotFound();
            var estado = s.Estado == EstadoSolicitud.Pendiente && s.ExpiraEn <= DateTime.UtcNow ? "Vencida" : s.Estado.ToString();
            return Json(new
            {
                estado,
                segundosRestantes = Math.Max(0, (int)(s.ExpiraEn - DateTime.UtcNow).TotalSeconds),
                url = s.Estado == EstadoSolicitud.Compartida && s.CasoId is not null
                    ? Url.Action("Caso", "Especialista", new { id = s.CasoId })
                    : null
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Especialista)]
        public async Task<IActionResult> Cancelar(int id)
        {
            var s = await SolicitudPropiaAsync(id);
            if (s is not null && s.Estado == EstadoSolicitud.Pendiente)
            {
                s.Estado = EstadoSolicitud.Cancelada;
                await _db.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        /// <summary>La solicitud solo si la generó el especialista de la sesión (nadie más la ve).</summary>
        private async Task<SolicitudResultados?> SolicitudPropiaAsync(int id)
        {
            var yoId = _usuarios.GetUserId(User);
            return await _db.SolicitudesResultados.FirstOrDefaultAsync(s => s.Id == id && s.EspecialistaId == yoId);
        }

        // =====================================================================================
        //  Lado del TUTOR (a esta dirección lleva el QR)
        // =====================================================================================

        /// <summary>
        /// Pantalla que abre el QR: quién pide los resultados y cuál de sus alumnos compartir.
        /// Si el tutor no ha iniciado sesión, [Authorize] lo manda al login y después lo regresa aquí.
        /// </summary>
        [Authorize(Roles = Roles.Tutor)]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> Compartir(string? codigo)
        {
            var r = await _expedientes.BuscarSolicitudVigenteAsync(codigo);
            if (!r.Valido)
            {
                // W-RFNN-03: se rechaza con un mensaje claro y se deja constancia del intento.
                await _auditoria.DenegadoAsync("SolicitudResultados", Expedientes.NormalizarCodigo(codigo ?? ""), r.Mensaje);
                ViewBag.Mensaje = r.Mensaje;
                return View("Invalido");
            }
            ViewBag.Solicitud = r.Solicitud;
            ViewBag.Casos = await CasosCompartiblesAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = Roles.Tutor)]
        [EnableRateLimiting("acceso")]
        public async Task<IActionResult> Compartir(string? codigo, int? casoId, bool acepto)
        {
            var r = await _expedientes.BuscarSolicitudVigenteAsync(codigo);
            if (!r.Valido)
            {
                ViewBag.Mensaje = r.Mensaje;
                return View("Invalido");
            }

            var casos = await CasosCompartiblesAsync();
            var caso = casos.FirstOrDefault(c => c.Id == casoId);
            if (casoId is not null && caso is null)
            {
                // C-RFNN-06: intentó compartir un caso que no es de sus alumnos.
                await _auditoria.DenegadoAsync("Caso", casoId.Value, "Un tutor intentó compartir el caso de un alumno que no está a su cargo.");
                return NotFound();
            }
            if (caso is null) ModelState.AddModelError("casoId", "Elige a cuál de tus alumnos corresponde el resultado.");
            if (!acepto) ModelState.AddModelError("acepto", "Para compartir el resultado debes marcar que estás de acuerdo.");
            if (!ModelState.IsValid)
            {
                ViewBag.Solicitud = r.Solicitud;
                ViewBag.Casos = casos;
                return View();
            }

            var tutorId = (await _usuarios.GetUserAsync(User))!.TutorId!.Value;
            // Se vuelve a cargar con seguimiento de cambios (la lista de arriba es de solo lectura).
            var casoEditable = await _db.Casos.Include(c => c.Alumno).FirstAsync(c => c.Id == caso!.Id);
            await _expedientes.CompartirConEspecialistaAsync(r.Solicitud!, casoEditable, tutorId, User.Identity?.Name);
            await _db.SaveChangesAsync();

            ViewBag.Solicitud = r.Solicitud;
            ViewBag.Alumno = casoEditable.Alumno!.Nombre;
            return View("Compartido");
        }

        /// <summary>
        /// Casos que este tutor puede compartir: los de SUS alumnos, sin cerrar. Los resultados en
        /// verde no generan caso (no requieren seguimiento), así que no aparecen.
        /// </summary>
        private async Task<List<Caso>> CasosCompartiblesAsync()
        {
            var tutorId = (await _usuarios.GetUserAsync(User))?.TutorId;
            if (tutorId is null) return new List<Caso>();
            return await _db.Casos.AsNoTracking().Include(c => c.Alumno)
                .Where(c => c.Alumno!.TutorId == tutorId && c.Estado != EstadoCaso.Cerrado)
                .OrderBy(c => c.Alumno!.Nombre).ThenByDescending(c => c.FechaDeteccion)
                .ToListAsync();
        }
    }
}
