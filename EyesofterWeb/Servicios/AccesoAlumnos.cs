using System.Text.RegularExpressions;
using EyesofterWeb.Data;
using EyesofterWeb.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EyesofterWeb.Servicios
{
    /// <summary>
    /// Cómo entra un alumno a la app y al portal. Hay tres formas y ninguna le pide al menor correo,
    /// teléfono ni otros datos de contacto:
    ///  1. No entra (lo más común en primaria): su tutor ve todo desde su propia cuenta.
    ///  2. Con la cuenta de su tutor (familias más estrictas): al iniciar sesión, el tutor elige
    ///     "Entrar como tutor" o "Entrar como {alumno}". El menor no tiene cuenta propia.
    ///  3. Con su propia cuenta: un nombre de usuario y una contraseña que crea su tutor (o la escuela).
    ///     El correo es opcional; si la olvida, su tutor o Enfermería le pone una nueva.
    /// Lo usan Mis hijos (el tutor) y la ficha del alumno (Dirección y Enfermería).
    /// </summary>
    public class AccesoAlumnos
    {
        /// <summary>Usuario de la cuenta propia: minúsculas, números, punto, guion o guion bajo.</summary>
        public static readonly Regex FormatoUsuario = new("^[a-z0-9][a-z0-9._-]{3,29}$", RegexOptions.Compiled);

        public record Estado(bool ConCuentaTutor, string? UsuarioPropio, string? CorreoPropio)
        {
            public bool TieneCuentaPropia => UsuarioPropio is not null;
            public string Resumen => TieneCuentaPropia ? $"Cuenta propia ({UsuarioPropio})"
                : ConCuentaTutor ? "Entra con la cuenta de su tutor" : "No entra a la app";
        }

        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _usuarios;
        private readonly Auditoria _auditoria;

        public AccesoAlumnos(ApplicationDbContext db, UserManager<ApplicationUser> usuarios, Auditoria auditoria)
        {
            _db = db;
            _usuarios = usuarios;
            _auditoria = auditoria;
        }

        public async Task<Dictionary<int, Estado>> EstadosAsync(IEnumerable<int> alumnoIds)
        {
            var ids = alumnoIds.Distinct().ToList();
            var banderas = await _db.Alumnos.IgnoreQueryFilters().AsNoTracking().Where(a => ids.Contains(a.Id))
                .Select(a => new { a.Id, a.AccesoConCuentaTutor }).ToListAsync();
            var cuentas = await _db.Users.AsNoTracking().Where(u => u.AlumnoId != null && ids.Contains(u.AlumnoId.Value))
                .Select(u => new { AlumnoId = u.AlumnoId!.Value, u.UserName, u.Email }).ToListAsync();
            return banderas.ToDictionary(b => b.Id, b =>
            {
                var c = cuentas.FirstOrDefault(x => x.AlumnoId == b.Id);
                return new Estado(b.AccesoConCuentaTutor, c?.UserName, c?.Email);
            });
        }

        public async Task<Estado> EstadoAsync(int alumnoId) =>
            (await EstadosAsync(new[] { alumnoId })).GetValueOrDefault(alumnoId) ?? new Estado(false, null, null);

        /// <summary>Usuario sugerido: nombre.apellido y dos números (que no exista ya).</summary>
        public async Task<string> SugerirUsuarioAsync(Alumno a)
        {
            var baseUsuario = $"{Slug(a.Nombre.Split(' ')[0])}.{Slug(a.Apellidos.Split(' ')[0])}";
            if (baseUsuario.Length > 24) baseUsuario = baseUsuario[..24];
            var rnd = Random.Shared;
            for (var i = 0; i < 20; i++)
            {
                var candidato = $"{baseUsuario}{rnd.Next(10, 100)}";
                if (await _usuarios.FindByNameAsync(candidato) is null) return candidato;
            }
            return $"{baseUsuario}{rnd.Next(1000, 10000)}";
        }

        /// <summary>Activa o quita "Entra con la cuenta de su tutor".</summary>
        public async Task CambiarConCuentaTutorAsync(Alumno a, bool activar, string quien)
        {
            a.AccesoConCuentaTutor = activar;
            _auditoria.Registrar(activar ? "ALUMNO_CON_CUENTA_TUTOR" : "ALUMNO_SIN_CUENTA_TUTOR", "Alumno", a.Id, $"{a.NombreCompleto} · {quien}", plantelId: a.PlantelId);
            await _db.SaveChangesAsync();
        }

        /// <summary>Crea la cuenta propia del alumno con usuario y contraseña. null = todo bien; si no, el error.</summary>
        public async Task<string?> CrearCuentaPropiaAsync(Alumno a, string? usuario, string? password, string quien)
        {
            usuario = (usuario ?? string.Empty).Trim().ToLowerInvariant();
            if (!FormatoUsuario.IsMatch(usuario))
                return "El usuario debe tener de 4 a 30 letras sin acentos, números, punto o guion (por ejemplo, ximena.olvera27).";
            if (usuario.Contains('@')) return "El usuario no lleva @: no hace falta correo.";
            if (await _db.Users.AnyAsync(u => u.AlumnoId == a.Id)) return $"{a.Nombre} ya tiene su propia cuenta.";
            if (await _usuarios.FindByNameAsync(usuario) is not null || await _usuarios.FindByEmailAsync(usuario) is not null)
                return "Ese usuario ya está ocupado. Prueba con otro.";
            var u = new ApplicationUser { UserName = usuario, NombreCompleto = a.NombreCompleto, AlumnoId = a.Id, Activo = true };
            var r = await _usuarios.CreateAsync(u, password ?? string.Empty);
            if (!r.Succeeded) return string.Join(" ", r.Errors.Select(e => e.Description));
            await _usuarios.AddToRoleAsync(u, Roles.Alumno);
            _auditoria.Registrar("CREAR_CUENTA_ALUMNO", "Usuario", u.Id, $"{usuario} ({a.NombreCompleto}) · {quien}", plantelId: a.PlantelId);
            await _db.SaveChangesAsync();
            return null;
        }

        /// <summary>Le pone una contraseña nueva a la cuenta propia (el menor la olvidó; no tiene correo para recuperarla).</summary>
        public async Task<string?> CambiarPasswordAsync(Alumno a, string? password, string quien)
        {
            var u = await _db.Users.FirstOrDefaultAsync(x => x.AlumnoId == a.Id);
            if (u is null) return $"{a.Nombre} no tiene cuenta propia.";
            var token = await _usuarios.GeneratePasswordResetTokenAsync(u);
            var r = await _usuarios.ResetPasswordAsync(u, token, password ?? string.Empty);
            if (!r.Succeeded) return string.Join(" ", r.Errors.Select(e => e.Description));
            await _usuarios.SetLockoutEndDateAsync(u, null);
            await _usuarios.ResetAccessFailedCountAsync(u);
            _auditoria.Registrar("CAMBIAR_PASSWORD_ALUMNO", "Usuario", u.Id, $"{u.UserName} · {quien}", plantelId: a.PlantelId);
            await _db.SaveChangesAsync();
            return null;
        }

        /// <summary>Borra la cuenta propia (sus resultados se conservan: son del alumno, no de la cuenta).</summary>
        public async Task<string?> QuitarCuentaPropiaAsync(Alumno a, string quien)
        {
            var u = await _db.Users.FirstOrDefaultAsync(x => x.AlumnoId == a.Id);
            if (u is null) return null;
            await _db.Notificaciones.Where(n => n.UsuarioId == u.Id).ExecuteDeleteAsync();
            await _db.Dispositivos.Where(d => d.UsuarioId == u.Id).ExecuteDeleteAsync();
            var r = await _usuarios.DeleteAsync(u);
            if (!r.Succeeded) return string.Join(" ", r.Errors.Select(e => e.Description));
            _auditoria.Registrar("QUITAR_CUENTA_ALUMNO", "Usuario", u.Id, $"{u.UserName} ({a.NombreCompleto}) · {quien}", plantelId: a.PlantelId);
            await _db.SaveChangesAsync();
            return null;
        }

        public static string Slug(string texto)
        {
            var normal = texto.Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder();
            foreach (var c in normal)
                if (char.IsAsciiLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }
    }
}
