using EyesofterWeb.Data;
using Microsoft.EntityFrameworkCore;

namespace EyesofterWeb.Servicios
{
    /// <summary>
    /// Matrícula cuando no se escribe una (alta desde el escritorio, o la escuela no maneja matrícula):
    /// 4 letras de la CURP + año y mes de nacimiento + 4 números, única en la escuela. Misma regla en el
    /// servidor (repos/AltaAlumnos.kt).
    /// </summary>
    public static class Matriculas
    {
        public static async Task<string> GenerarAsync(ApplicationDbContext db, int plantelId, string? curp)
        {
            var c = Validation.Curp.Normalizar(curp);
            var prefijo = c.Length >= 8 ? c[..4] + c.Substring(4, 4) : "AL" + DateTime.Today.ToString("yyMM");
            for (var i = 0; i < 50; i++)
            {
                var m = prefijo + Random.Shared.Next(0, 10000).ToString("D4");
                if (!await db.Alumnos.IgnoreQueryFilters().AnyAsync(a => a.PlantelId == plantelId && a.Matricula == m)) return m;
            }
            throw new InvalidOperationException("No se pudo generar una matrícula libre.");
        }
    }
}
