using AOTech.Data.Contexto;
using AOTech.Data.Modelos;
using AOTech.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace AOTech.Web.Controllers
{
    // Videos de aprendizaje con paywall. Hay que tener la sesión iniciada.
    [Authorize]
    public class AprendeController : ControladorConSesion
    {
        public AprendeController(AOTechDbContext contexto) : base(contexto)
        {
        }

        // =====================================================
        // DESBLOQUEAR un video (pago simulado en el entorno de pruebas)
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Cliente")]
        public async Task<IActionResult> Desbloquear(int id)
        {
            var clienteId = await ObtenerClienteActualIdAsync();

            if (clienteId == null)
            {
                TempData["Error"] = "No encontramos tu perfil de cliente. Escríbenos para revisarlo.";
                return RedirectToAction("Index", "Inicio", null, "aprende");
            }

            var video = await (from v in Contexto.Set<VideosCurso>().AsNoTracking()
                               join c in Contexto.Set<Curso>().AsNoTracking() on v.CursoId equals c.CursoId
                               where v.VideoId == id && c.EstaPublicado
                               select new { v.VideoId, v.Titulo, v.Precio })
                              .FirstOrDefaultAsync();

            if (video == null)
            {
                TempData["Error"] = "Ese video ya no está disponible.";
                return RedirectToAction("Index", "Inicio", null, "aprende");
            }

            // Gratis o ya desbloqueado: se va directo al video
            var yaTieneAcceso = video.Precio <= 0 ||
                await Contexto.Set<ComprasVideo>().AnyAsync(x => x.ClienteId == clienteId.Value && x.VideoId == id);

            if (yaTieneAcceso)
            {
                return RedirectToAction(nameof(Ver), new { id });
            }

            Contexto.Set<ComprasVideo>().Add(new ComprasVideo
            {
                ClienteId = clienteId.Value,
                VideoId = id,
                Monto = video.Precio,
                FechaCompra = DateTime.Now
            });

            try
            {
                await Contexto.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Lo más probable: se pulsó dos veces y la compra ya existe (hay una restricción única)
                return RedirectToAction(nameof(Ver), new { id });
            }

            TempData["Exito"] = $"Desbloqueaste \"{video.Titulo}\". Ya puedes verlo cuando quieras.";
            return RedirectToAction("Index", "Inicio", null, "aprende");
        }

        // =====================================================
        // VER un video: el servidor valida el acceso antes de entregar la dirección
        // =====================================================
        public async Task<IActionResult> Ver(int id)
        {
            var datos = await (from v in Contexto.Set<VideosCurso>().AsNoTracking()
                               join c in Contexto.Set<Curso>().AsNoTracking() on v.CursoId equals c.CursoId
                               where v.VideoId == id
                               select new
                               {
                                   v.Titulo,
                                   v.Precio,
                                   v.UrlVideo,
                                   v.DuracionMinutos,
                                   CursoTitulo = c.Titulo,
                                   c.EstaPublicado
                               })
                              .FirstOrDefaultAsync();

            var esAdmin = User.IsInRole("Administrador");

            if (datos == null || (!datos.EstaPublicado && !esAdmin))
            {
                TempData["Error"] = "Ese video no está disponible.";
                return RedirectToAction("Index", "Inicio", null, "aprende");
            }

            var tieneAcceso = datos.Precio <= 0 || esAdmin;

            if (!tieneAcceso)
            {
                var clienteId = await ObtenerClienteActualIdAsync();

                tieneAcceso = clienteId.HasValue &&
                    await Contexto.Set<ComprasVideo>().AnyAsync(x => x.ClienteId == clienteId.Value && x.VideoId == id);
            }

            if (!tieneAcceso)
            {
                TempData["Error"] = "Desbloquea este video para poder verlo.";
                return RedirectToAction("Index", "Inicio", null, "aprende");
            }

            var (tipo, url) = ConstruirReproductor(datos.UrlVideo);

            return View(new VerVideoViewModel
            {
                Titulo = datos.Titulo,
                CursoTitulo = datos.CursoTitulo,
                DuracionMinutos = datos.DuracionMinutos,
                Tipo = tipo,
                Url = url
            });
        }

        // Convierte el enlace guardado (YouTube, Vimeo o .mp4) en algo que se pueda incrustar
        private static (string Tipo, string Url) ConstruirReproductor(string? enlace)
        {
            if (string.IsNullOrWhiteSpace(enlace) ||
                !Uri.TryCreate(enlace, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return ("invalido", "");
            }

            var host = uri.Host.ToLowerInvariant();
            string? idVideo = null;

            if (host.EndsWith("youtube.com"))
            {
                // Formatos: /embed/ID, /shorts/ID y /live/ID
                var prefijo = new[] { "/embed/", "/shorts/", "/live/" }
                    .FirstOrDefault(p => uri.AbsolutePath.StartsWith(p, StringComparison.OrdinalIgnoreCase));

                if (prefijo != null)
                {
                    idVideo = uri.AbsolutePath[prefijo.Length..].Trim('/');
                }
                else
                {
                    var consulta = QueryHelpers.ParseQuery(uri.Query);
                    if (consulta.TryGetValue("v", out var valor))
                    {
                        idVideo = valor.ToString();
                    }
                }
            }
            else if (host == "youtu.be")
            {
                idVideo = uri.AbsolutePath.Trim('/');
            }

            if (!string.IsNullOrEmpty(idVideo))
            {
                return ("iframe", "https://www.youtube-nocookie.com/embed/" + Uri.EscapeDataString(idVideo));
            }

            if (host.EndsWith("vimeo.com"))
            {
                var ultimo = uri.AbsolutePath.Trim('/').Split('/').LastOrDefault();

                if (!string.IsNullOrEmpty(ultimo) && ultimo.All(char.IsDigit))
                {
                    return ("iframe", "https://player.vimeo.com/video/" + ultimo);
                }
            }

            if (uri.AbsolutePath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
            {
                return ("video", uri.ToString());
            }

            return ("iframe", uri.ToString());
        }
    }
}