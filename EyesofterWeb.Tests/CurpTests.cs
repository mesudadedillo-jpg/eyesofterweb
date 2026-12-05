using System.ComponentModel.DataAnnotations;
using EyesofterWeb.Models;
using EyesofterWeb.Servicios;
using EyesofterWeb.Validation;

namespace EyesofterWeb.Tests
{
    /// <summary>
    /// CURP obligatoria y tutor opcional: las mismas reglas que el escritorio y el servidor, para que un
    /// alumno capturado en cualquier plataforma sea el mismo en las otras.
    /// </summary>
    public class CurpTests
    {
        private static Alumno AlumnoValido(string? curp, DateTime nacimiento) => new()
        {
            Curp = curp, Nombre = "Ana", Apellidos = "Gómez López", FechaNacimiento = nacimiento,
            Nivel = NivelEducativo.Primaria, Grado = 3, Grupo = "A", Matricula = "",
        };

        private static List<ValidationResult> Validar(object o)
        {
            var errores = new List<ValidationResult>();
            Validator.TryValidateObject(o, new ValidationContext(o), errores, validateAllProperties: true);
            return errores;
        }

        [Theory]
        [InlineData("GOLA150310MHGMPNA2", true)]   // formato correcto (el dígito no se revisa: RENAPO a veces lo corrige)
        [InlineData("gola150310mhgmpna2", true)]   // minúsculas: se normaliza
        [InlineData("GOLA151310MHGMPNA2", false)]  // mes 13
        [InlineData("GOLA150310MZZMPNA2", false)]  // entidad inexistente
        [InlineData("GOLA150310MHGMPNA", false)]   // 17 caracteres
        [InlineData("", false)]
        public void Revisa_el_formato(string curp, bool valida) => Assert.Equal(valida, Curp.EsValida(curp));

        [Fact]
        public void La_fecha_sale_de_la_curp_con_el_siglo_correcto()
        {
            Assert.Equal(new DateTime(2015, 3, 10), Curp.FechaNacimiento("GOLA150310MHGMPNA2"));
            Assert.Equal(new DateTime(1985, 3, 10), Curp.FechaNacimiento("GOLA850310MHGMPN02"));
            Assert.Null(Curp.FechaNacimiento("no es curp"));
        }

        [Fact]
        public void La_curp_generada_es_valida_y_trae_su_digito()
        {
            var nacimiento = new DateTime(2016, 4, 10);
            var c = Curp.Generar("María Fernanda", "Gómez", "López", nacimiento, 'M');
            Assert.True(Curp.EsValida(c), c);
            Assert.StartsWith("GOLF160410MHG", c);   // nombre compuesto con María: se usa el segundo
            Assert.Equal(Curp.DigitoVerificador(c[..17]).ToString(), c[17..]);
            Assert.Equal(nacimiento, Curp.FechaNacimiento(c));
        }

        [Fact]
        public void Sin_curp_no_se_puede_guardar()
        {
            var errores = Validar(AlumnoValido(null, DateTime.Today.AddYears(-9)));
            Assert.Contains(errores, e => e.MemberNames.Contains(nameof(Alumno.Curp)));
        }

        [Fact]
        public void Basta_curp_nombre_y_fecha_el_tutor_puede_esperar()
        {
            var nacimiento = DateTime.Today.AddYears(-9).Date;
            var curp = Curp.Generar("Ana", "Gómez", "López", nacimiento, 'M');
            var alumno = AlumnoValido(curp, nacimiento);
            Assert.Null(alumno.TutorId);
            Assert.Empty(Validar(alumno));
        }

        [Fact]
        public void La_fecha_debe_coincidir_con_la_curp()
        {
            var nacimiento = DateTime.Today.AddYears(-9).Date;
            var curp = Curp.Generar("Ana", "Gómez", "López", nacimiento, 'M');
            var errores = Validar(AlumnoValido(curp, nacimiento.AddDays(-3)));
            Assert.Contains(errores, e => e.MemberNames.Contains(nameof(Alumno.FechaNacimiento)) && e.ErrorMessage!.Contains("CURP"));
        }

        [Fact]
        public async Task La_matricula_generada_sale_de_la_curp_y_no_se_repite()
        {
            using var entorno = new Entorno();
            var curp = "GOLA150310MHGMPNA2";
            var m = await Matriculas.GenerarAsync(entorno.Db, 1, curp);
            Assert.Matches("^GOLA1503\\d{4}$", m);
            Assert.Matches(@"^[A-Z0-9]{6,12}$", m);   // cumple la regla de la matrícula del portal

            entorno.Db.Alumnos.Add(new Alumno { Matricula = m, Curp = curp, Nombre = "Ana", Apellidos = "Gómez", PlantelId = 1 });
            await entorno.Db.SaveChangesAsync();
            for (var i = 0; i < 20; i++) Assert.NotEqual(m, await Matriculas.GenerarAsync(entorno.Db, 1, curp));
        }
    }
}
