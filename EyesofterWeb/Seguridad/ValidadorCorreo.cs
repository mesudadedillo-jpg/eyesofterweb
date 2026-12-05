using EyesofterWeb.Models;
using Microsoft.AspNetCore.Identity;

namespace EyesofterWeb.Seguridad
{
    /// <summary>
    /// Reemplaza a RequireUniqueEmail: el correo sigue siendo único, pero una cuenta de ALUMNO puede
    /// no tener correo. Los menores entran con un nombre de usuario (o con la cuenta de su tutor) y
    /// no se les pide correo, teléfono ni otros datos de contacto. Las demás cuentas necesitan correo.
    /// </summary>
    public class ValidadorCorreo : IUserValidator<ApplicationUser>
    {
        public async Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
        {
            var describer = manager.ErrorDescriber;
            if (string.IsNullOrWhiteSpace(user.Email))
                return user.AlumnoId is not null ? IdentityResult.Success : IdentityResult.Failed(describer.InvalidEmail(user.Email));
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(user.Email))
                return IdentityResult.Failed(describer.InvalidEmail(user.Email));
            var otro = await manager.FindByEmailAsync(user.Email);
            if (otro is not null && !string.Equals(await manager.GetUserIdAsync(otro), await manager.GetUserIdAsync(user), StringComparison.Ordinal))
                return IdentityResult.Failed(describer.DuplicateEmail(user.Email));
            return IdentityResult.Success;
        }
    }
}
