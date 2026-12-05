using System.ComponentModel.DataAnnotations;
using EyesofterWeb.Models.ViewModels;

namespace EyesofterWeb.Tests
{
    /// <summary>Validación del formulario de inicio de sesión con correo y contraseña.</summary>
    public class LoginViewModelTests
    {
        private static List<ValidationResult> Validar(object modelo)
        {
            var errores = new List<ValidationResult>();
            Validator.TryValidateObject(modelo, new ValidationContext(modelo), errores, validateAllProperties: true);
            return errores;
        }

        [Fact]
        public void Correo_y_contrasena_validos_pasan()
        {
            Assert.Empty(Validar(new LoginViewModel { Correo = "ana@ejemplo.mx", Password = "Eyesofter123!" }));
        }

        [Fact]
        public void Correo_vacio_muestra_mensaje_en_espanol()
        {
            var errores = Validar(new LoginViewModel { Correo = "", Password = "x" });
            Assert.Contains(errores, e => e.ErrorMessage == "Escribe tu correo o tu usuario.");
        }

        [Fact]
        public void Acepta_el_usuario_de_un_alumno_sin_correo()
        {
            // Los alumnos con cuenta propia entran con un usuario: no se les pide correo.
            Assert.Empty(Validar(new LoginViewModel { Correo = "ximena.olvera27", Password = "Eyesofter123!" }));
        }

        [Fact]
        public void Contrasena_obligatoria()
        {
            var errores = Validar(new LoginViewModel { Correo = "ana@ejemplo.mx", Password = "" });
            Assert.Contains(errores, e => e.ErrorMessage == "La contraseña es obligatoria.");
        }
    }
}
