using AOTech.Data.Contexto;
using AOTech.Data.Modelos;
using AOTech.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AOTech.Web.Controllers
{
    // Sitio público: lo ven los visitantes y los clientes.
    public class InicioController : ControladorConSesion
    {
        private readonly IConfiguration _configuracion;
        private readonly IWebHostEnvironment _entorno;

        public InicioController(AOTechDbContext contexto, IConfiguration configuracion, IWebHostEnvironment entorno) : base(contexto)
        {
            _configuracion = configuracion;
            _entorno = entorno;
        }

        [AllowAnonymous]
        public async Task<IActionResult> Index()
        {
            // Información del taller (sección "Taller" de appsettings.json)
            var taller = _configuracion.GetSection("Taller").Get<TallerInfo>() ?? new TallerInfo();

            // Si "Fotos" está vacío en appsettings, se muestran todas las imágenes de wwwroot/img/taller
            if (!taller.Fotos.Any(f => !string.IsNullOrWhiteSpace(f)))
            {
                var carpeta = Path.Combine(_entorno.WebRootPath ?? string.Empty, "img", "taller");
                var extensiones = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

                if (Directory.Exists(carpeta))
                {
                    taller.Fotos = Directory.GetFiles(carpeta)
                        .Where(f => extensiones.Contains(Path.GetExtension(f).ToLowerInvariant()))
                        .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                        .Select(f => "/img/taller/" + Path.GetFileName(f))
                        .ToList();
                }
            }

            var clienteId = await ObtenerClienteActualIdAsync();
            var esAdmin = User.IsInRole("Administrador");

            // ---------- Cursos publicados y sus videos ----------
            var cursos = await Contexto.Set<Curso>()
                .AsNoTracking()
                .Where(c => c.EstaPublicado)
                .OrderBy(c => c.Titulo)
                .Select(c => new { c.CursoId, c.Titulo, c.Descripcion })
                .ToListAsync();

            var idsCursos = cursos.Select(c => c.CursoId).ToList();

            var videos = await Contexto.Set<VideosCurso>()
                .AsNoTracking()
                .Where(v => idsCursos.Contains(v.CursoId))
                .OrderBy(v => v.VideoId)
                .Select(v => new { v.VideoId, v.CursoId, v.Titulo, v.Precio, v.DuracionMinutos })
                .ToListAsync();

            // Videos que este cliente ya desbloqueó
            var comprados = new HashSet<int>();

            if (clienteId.HasValue)
            {
                var ids = await Contexto.Set<ComprasVideo>()
                    .AsNoTracking()
                    .Where(x => x.ClienteId == clienteId.Value)
                    .Select(x => x.VideoId)
                    .ToListAsync();

                comprados = ids.ToHashSet();
            }

            var modelo = new InicioViewModel
            {
                Taller = taller,
                EstaAutenticado = User.Identity?.IsAuthenticated == true,
                EsCliente = User.IsInRole("Cliente"),
                Cursos = cursos.Select(c => new CursoPublicoViewModel
                {
                    CursoId = c.CursoId,
                    Titulo = c.Titulo,
                    Descripcion = c.Descripcion,
                    Videos = videos
                        .Where(v => v.CursoId == c.CursoId)
                        .Select(v => new VideoPublicoViewModel
                        {
                            VideoId = v.VideoId,
                            Titulo = v.Titulo,
                            Precio = v.Precio,
                            DuracionMinutos = v.DuracionMinutos,
                            // El administrador puede ver todo (para revisar el contenido)
                            Comprado = esAdmin || comprados.Contains(v.VideoId)
                        })
                        .ToList()
                }).ToList()
            };

            // ---------- Encuesta abierta (la más reciente publicada) ----------
            modelo.EncuestaActiva = await Contexto.Set<Encuesta>()
                .AsNoTracking()
                .Where(e => e.EstaPublicada)
                .OrderByDescending(e => e.FechaCreacion)
                .Select(e => new EncuestaActivaResumen { EncuestaId = e.EncuestaId, Titulo = e.Titulo })
                .FirstOrDefaultAsync();

            return View(modelo);
        }
    }
}