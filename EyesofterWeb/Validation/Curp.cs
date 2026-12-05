using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace EyesofterWeb.Validation
{
    /// <summary>
    /// CURP (Clave Única de Registro de Población). Es la identidad del alumno en las tres plataformas:
    /// el escritorio la usa como llave y el portal y el servidor la usan para encontrar al alumno aunque
    /// todavía no tenga matrícula. Las mismas reglas están en el servidor (seguridad/Curp.kt) y en el
    /// escritorio (registro/Curp.java).
    /// </summary>
    public static partial class Curp
    {
        /// <summary>4 letras, fecha AAMMDD, sexo H/M/X, entidad (2 letras), 3 consonantes, homoclave y dígito.</summary>
        [GeneratedRegex(@"^[A-Z][AEIOUX][A-Z]{2}\d{2}(0[1-9]|1[0-2])(0[1-9]|[12]\d|3[01])[HMX](AS|BC|BS|CC|CL|CM|CS|CH|DF|DG|GT|GR|HG|JC|MC|MN|MS|NT|NL|OC|PL|QT|QR|SP|SL|SR|TC|TS|TL|VZ|YN|ZS|NE)[B-DF-HJ-NP-TV-Z]{3}[A-Z\d]\d$")]
        private static partial Regex Formato();

        public const string MensajeFormato = "La CURP debe tener 18 caracteres, por ejemplo GOLA150310MHGRPNA4.";

        public static string Normalizar(string? curp) => (curp ?? "").Trim().ToUpperInvariant();

        public static bool EsValida(string? curp) => Formato().IsMatch(Normalizar(curp));

        /// <summary>Fecha de nacimiento que trae la CURP (el carácter 17 dice el siglo: dígito = 1900, letra = 2000).</summary>
        public static DateTime? FechaNacimiento(string? curp)
        {
            var c = Normalizar(curp);
            if (!EsValida(c)) return null;
            var siglo = char.IsDigit(c[16]) ? 1900 : 2000;
            return DateTime.TryParseExact($"{siglo + int.Parse(c.Substring(4, 2))}{c.Substring(6, 4)}", "yyyyMMdd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) ? f : null;
        }

        /// <summary>
        /// CURP con el algoritmo oficial (para datos de demostración: no corresponde a una persona real
        /// registrada en RENAPO, solo tiene el formato correcto).
        /// </summary>
        public static string Generar(string nombre, string apellidoPaterno, string apellidoMaterno, DateTime nacimiento, char sexo, string entidad = "HG", char homoclaveInicial = '0')
        {
            static string Limpio(string s) => new string(s.Normalize(NormalizationForm.FormD)
                .Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark).ToArray())
                .ToUpperInvariant().Replace('Ñ', 'X');
            static char PrimeraVocalInterna(string s) => s.Skip(1).FirstOrDefault(ch => "AEIOU".Contains(ch)) is var v && v != default ? v : 'X';
            static char PrimeraConsonanteInterna(string s) => s.Skip(1).FirstOrDefault(ch => ch is >= 'A' and <= 'Z' && !"AEIOU".Contains(ch)) is var v && v != default ? v : 'X';
            // Nombres compuestos comunes (José María, María Fernanda): se usa el segundo.
            var nombres = Limpio(nombre).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var n = nombres.Length > 1 && (nombres[0] is "JOSE" or "MARIA" or "MA" or "J") ? nombres[1] : nombres[0];
            var p = Limpio(apellidoPaterno).Split(' ', StringSplitOptions.RemoveEmptyEntries).Last();
            var m = string.IsNullOrWhiteSpace(apellidoMaterno) ? "X" : Limpio(apellidoMaterno).Split(' ', StringSplitOptions.RemoveEmptyEntries).Last();

            var sb = new StringBuilder();
            sb.Append(p[0]).Append(PrimeraVocalInterna(p)).Append(m[0]).Append(n[0]);
            sb.Append(nacimiento.ToString("yyMMdd", CultureInfo.InvariantCulture)).Append(char.ToUpperInvariant(sexo)).Append(entidad);
            sb.Append(PrimeraConsonanteInterna(p)).Append(PrimeraConsonanteInterna(m)).Append(PrimeraConsonanteInterna(n));
            sb.Append(nacimiento.Year < 2000 ? (char.IsDigit(homoclaveInicial) ? homoclaveInicial : '0') : (char.IsLetter(homoclaveInicial) ? homoclaveInicial : 'A'));
            var base17 = sb.ToString();
            return base17 + DigitoVerificador(base17);
        }

        /// <summary>CURP de un alumno de prueba a partir de "Nombre" y "Apellido1 Apellido2" (el sexo se deduce del nombre).</summary>
        public static string ParaPrueba(string nombre, string apellidos, DateTime nacimiento)
        {
            var partes = apellidos.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            var sexo = nombre.Trim().EndsWith('a') || nombre.Trim().EndsWith('A') ? 'M' : 'H';
            return Generar(nombre, partes[0], partes.Length > 1 ? partes[1] : "", nacimiento, sexo);
        }

        /// <summary>Dígito verificador oficial de la CURP (posición 18).</summary>
        public static int DigitoVerificador(string primeros17)
        {
            const string tabla = "0123456789ABCDEFGHIJKLMNÑOPQRSTUVWXYZ";
            var suma = 0;
            for (var i = 0; i < 17; i++) suma += tabla.IndexOf(primeros17[i]) * (18 - i);
            return (10 - suma % 10) % 10;
        }
    }

    /// <summary>Valida el formato de la CURP en formularios.</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class CurpAttribute : ValidationAttribute
    {
        public CurpAttribute() : base(Curp.MensajeFormato) { }
        public override bool IsValid(object? value) => value is not string s || string.IsNullOrWhiteSpace(s) || Curp.EsValida(s);
    }
}
