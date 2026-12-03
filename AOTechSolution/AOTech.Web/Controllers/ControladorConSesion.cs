using System.Security.Claims;
using AOTech.Data.Contexto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AOTech.Web.Controllers
{
    // Base para los controladores que necesitan saber QUIÉN tiene la sesión iniciada
    // (por ejemplo, para registrar una compra de video o una respuesta de encuesta).
    public abstract class ControladorConSesion : Controller
    {
        protected AOTechDbContext Contexto { get; }

        protected ControladorConSesion(AOTechDbContext contexto)
        {
            Contexto = contexto;
        }

        // Busca el Id del usuario con sesión. Como el inicio de sesión puede guardar los datos
        // en distintos claims, se prueban varios: primero un Id numérico y luego cualquier
        // texto que coincida con el nombre de usuario, el correo o el nombre completo.
        protected async Task<int?> ObtenerUsuarioActualIdAsync()
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var tiposId = new[] { ClaimTypes.NameIdentifier, "UsuarioId", "usuarioId", "sub", "id", "Id" };

            foreach (var tipo in tiposId)
            {
                foreach (var claim in User.FindAll(tipo))
                {
                    if (int.TryParse(claim.Value, out var id) &&
                        await Contexto.Usuarios.AnyAsync(u => u.UsuarioId == id))
                    {
                        return id;
                    }
                }
            }

            var textos = User.Claims
                .Select(c => c.Value?.Trim())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Append(User.Identity?.Name)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Distinct()
                .ToList();

            foreach (var texto in textos)
            {
                var usuario = await Contexto.Usuarios.AsNoTracking().FirstOrDefaultAsync(u =>
                    u.NombreUsuario == texto || u.Correo == texto || u.NombreCompleto == texto);

                if (usuario != null)
                {
                    return usuario.UsuarioId;
                }
            }

            return null;
        }

        // Id del cliente (tabla Clientes) asociado al usuario con sesión; null si es personal del taller
        protected async Task<int?> ObtenerClienteActualIdAsync()
        {
            var usuarioId = await ObtenerUsuarioActualIdAsync();

            if (usuarioId == null)
            {
                return null;
            }

            return await Contexto.Clientes
                .AsNoTracking()
                .Where(c => c.UsuarioId == usuarioId.Value && c.EstaActivo)
                .Select(c => (int?)c.ClienteId)
                .FirstOrDefaultAsync();
        }
    }
}