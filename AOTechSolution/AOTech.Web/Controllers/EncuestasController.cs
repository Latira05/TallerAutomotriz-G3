using AOTech.Data.Contexto;
using AOTech.Data.Modelos;
using AOTech.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AOTech.Web.Controllers
{
    [Authorize(Roles = "Administrador")]
    public class EncuestasController : Controller
    {
        private readonly AOTechDbContext _contexto;

        public EncuestasController(AOTechDbContext contexto)
        {
            _contexto = contexto;
        }

        private DbSet<Encuesta> Encuestas => _contexto.Set<Encuesta>();
        private DbSet<RespuestasEncuestum> Respuestas => _contexto.Set<RespuestasEncuestum>();

        // =====================================================
        // HISTORIAL DE ENCUESTAS
        // =====================================================
        public async Task<IActionResult> Index()
        {
            var resumen = await Respuestas.AsNoTracking()
                .GroupBy(r => r.EncuestaId)
                .Select(g => new { EncuestaId = g.Key, Total = g.Count(), Promedio = g.Average(x => x.Calificacion) })
                .ToListAsync();

            var encuestas = await Encuestas.AsNoTracking()
                .OrderByDescending(e => e.FechaCreacion)
                .ToListAsync();

            var lista = encuestas.Select(e =>
            {
                var r = resumen.FirstOrDefault(x => x.EncuestaId == e.EncuestaId);

                return new EncuestaListaViewModel
                {
                    EncuestaId = e.EncuestaId,
                    Titulo = e.Titulo,
                    TipoCalificacion = e.TipoCalificacion,
                    EstaPublicada = e.EstaPublicada,
                    FechaCreacion = e.FechaCreacion,
                    TotalRespuestas = r?.Total ?? 0,
                    Promedio = r?.Promedio
                };
            }).ToList();

            return View(lista);
        }

        // =====================================================
        // CREAR — GET / POST
        // =====================================================
        public IActionResult Crear()
        {
            return View(new EncuestaFormViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(EncuestaFormViewModel modelo)
        {
            if (!EscalaCalificacion.Validas.Contains(modelo.TipoCalificacion))
            {
                ModelState.AddModelError(nameof(modelo.TipoCalificacion), "Elige un tipo de calificación válido.");
            }

            if (!ModelState.IsValid)
            {
                return View(modelo);
            }

            Encuestas.Add(new Encuesta
            {
                Titulo = modelo.Titulo.Trim(),
                TipoCalificacion = modelo.TipoCalificacion,
                EstaPublicada = false,
                FechaCreacion = DateTime.Now
            });

            await _contexto.SaveChangesAsync();

            TempData["Exito"] = "Encuesta creada como borrador. Publícala cuando esté lista para que los clientes la respondan.";
            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // EDITAR — GET / POST
        // =====================================================
        public async Task<IActionResult> Editar(int id)
        {
            var encuesta = await Encuestas.AsNoTracking().FirstOrDefaultAsync(e => e.EncuestaId == id);

            if (encuesta == null)
            {
                TempData["Error"] = "La encuesta no existe.";
                return RedirectToAction(nameof(Index));
            }

            return View(new EncuestaFormViewModel
            {
                EncuestaId = encuesta.EncuestaId,
                Titulo = encuesta.Titulo,
                TipoCalificacion = encuesta.TipoCalificacion,
                TipoBloqueado = await Respuestas.AnyAsync(r => r.EncuestaId == id)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar(EncuestaFormViewModel modelo)
        {
            var encuesta = await Encuestas.FirstOrDefaultAsync(e => e.EncuestaId == modelo.EncuestaId);

            if (encuesta == null)
            {
                TempData["Error"] = "La encuesta no existe.";
                return RedirectToAction(nameof(Index));
            }

            // Si ya hay respuestas, cambiar la escala falsearía los resultados: se conserva la original
            var tieneRespuestas = await Respuestas.AnyAsync(r => r.EncuestaId == encuesta.EncuestaId);
            modelo.TipoBloqueado = tieneRespuestas;

            if (tieneRespuestas)
            {
                ModelState.Remove(nameof(modelo.TipoCalificacion));
                modelo.TipoCalificacion = encuesta.TipoCalificacion;
            }
            else if (!EscalaCalificacion.Validas.Contains(modelo.TipoCalificacion))
            {
                ModelState.AddModelError(nameof(modelo.TipoCalificacion), "Elige un tipo de calificación válido.");
            }

            if (!ModelState.IsValid)
            {
                return View(modelo);
            }

            encuesta.Titulo = modelo.Titulo.Trim();
            encuesta.TipoCalificacion = modelo.TipoCalificacion;

            await _contexto.SaveChangesAsync();

            TempData["Exito"] = "Encuesta actualizada correctamente.";
            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // PUBLICAR / DESPUBLICAR
        // Solo hay una encuesta activa a la vez: al publicar una, las demás vuelven a borrador.
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarPublicacion(int id, bool publicar)
        {
            var encuesta = await Encuestas.FirstOrDefaultAsync(e => e.EncuestaId == id);

            if (encuesta == null)
            {
                TempData["Error"] = "La encuesta no existe.";
                return RedirectToAction(nameof(Index));
            }

            await using var transaccion = await _contexto.Database.BeginTransactionAsync();

            var otrasDespublicadas = 0;

            if (publicar)
            {
                otrasDespublicadas = await Encuestas
                    .Where(e => e.EncuestaId != id && e.EstaPublicada)
                    .ExecuteUpdateAsync(s => s.SetProperty(e => e.EstaPublicada, false));
            }

            encuesta.EstaPublicada = publicar;
            await _contexto.SaveChangesAsync();
            await transaccion.CommitAsync();

            TempData["Exito"] = publicar
                ? (otrasDespublicadas > 0
                    ? "Encuesta publicada. La anterior volvió a borrador, porque solo una encuesta puede estar activa."
                    : "Encuesta publicada. Los clientes ya pueden responderla.")
                : "Encuesta despublicada. Los clientes ya no pueden responderla.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // RESULTADOS: promedio simple, promedio ponderado, distribución, detalle por servicio
        // =====================================================
        public async Task<IActionResult> Resultados(int id)
        {
            var encuesta = await Encuestas.AsNoTracking().FirstOrDefaultAsync(e => e.EncuestaId == id);

            if (encuesta == null)
            {
                TempData["Error"] = "La encuesta no existe.";
                return RedirectToAction(nameof(Index));
            }

            var maximo = EscalaCalificacion.Maximo(encuesta.TipoCalificacion);

            // Promedio simple y ponderado. El peso de cada respuesta es el promedio de los pesos de los
            // servicios de su orden; si no tiene orden (experiencia general) pesa 1.
            var resumen = (await _contexto.Database.SqlQuery<ResumenFila>($@"
                SELECT COUNT(*) AS Total,
                       AVG(CAST(t.Calificacion AS FLOAT)) AS Promedio,
                       CASE WHEN SUM(t.Peso) > 0
                            THEN SUM(CAST(t.Calificacion AS FLOAT) * t.Peso) / SUM(t.Peso)
                            ELSE NULL END AS PromedioPonderado
                FROM (
                    SELECT r.RespuestaId, r.Calificacion,
                           CAST(ISNULL(po.Peso, 1.0) AS FLOAT) AS Peso
                    FROM Encuestas.RespuestasEncuesta r
                    LEFT JOIN (
                        SELECT d.OrdenServicioId,
                               AVG(CAST(ISNULL(p.Peso, 1.0) AS FLOAT)) AS Peso
                        FROM Servicios.DetalleOrdenServicio d
                        LEFT JOIN Encuestas.PonderacionesServicio p ON p.ServicioId = d.ServicioId
                        WHERE d.ServicioId IS NOT NULL
                        GROUP BY d.OrdenServicioId
                    ) po ON po.OrdenServicioId = r.OrdenServicioId
                    WHERE r.EncuestaId = {id}
                ) AS t").ToListAsync()).First();

            // Cuántas respuestas hay de cada calificación
            var grupos = await Respuestas.AsNoTracking()
                .Where(r => r.EncuestaId == id)
                .GroupBy(r => r.Calificacion)
                .Select(g => new { Valor = g.Key, Cantidad = g.Count() })
                .ToListAsync();

            var distribucion = new List<DistribucionItem>();

            for (var valor = 1; valor <= maximo; valor++)
            {
                var cantidad = grupos.Where(g => (int)g.Valor == valor).Sum(g => g.Cantidad);

                distribucion.Add(new DistribucionItem
                {
                    Valor = valor,
                    Cantidad = cantidad,
                    Porcentaje = resumen.Total > 0 ? cantidad * 100.0 / resumen.Total : 0
                });
            }

            // Resultados por tipo de servicio (una respuesta cuenta una vez por cada servicio de su orden)
            var porServicio = await _contexto.Database.SqlQuery<ServicioResultadoFila>($@"
                SELECT c.ServicioId AS ServicioId,
                       c.Nombre AS Servicio,
                       CAST(ISNULL(p.Peso, 1.0) AS DECIMAL(6,2)) AS Peso,
                       COUNT(*) AS Respuestas,
                       AVG(CAST(x.Calificacion AS FLOAT)) AS Promedio
                FROM (
                    SELECT DISTINCT r.RespuestaId, r.Calificacion, d.ServicioId
                    FROM Encuestas.RespuestasEncuesta r
                    JOIN Servicios.DetalleOrdenServicio d ON d.OrdenServicioId = r.OrdenServicioId
                    WHERE r.EncuestaId = {id} AND d.ServicioId IS NOT NULL
                ) AS x
                JOIN Servicios.CatalogoServicios c ON c.ServicioId = x.ServicioId
                LEFT JOIN Encuestas.PonderacionesServicio p ON p.ServicioId = c.ServicioId
                GROUP BY c.ServicioId, c.Nombre, p.Peso").ToListAsync();

            // Respuestas sin orden: experiencia general
            var generales = Respuestas.AsNoTracking().Where(r => r.EncuestaId == id && r.OrdenServicioId == null);
            var generalTotal = await generales.CountAsync();
            var generalPromedio = await generales.AverageAsync(r => (decimal?)r.Calificacion);

            // Últimas respuestas con el nombre del cliente
            var respuestas = await (from r in Respuestas.AsNoTracking()
                                    join c in _contexto.Clientes on r.ClienteId equals c.ClienteId
                                    join u in _contexto.Usuarios on c.UsuarioId equals u.UsuarioId
                                    where r.EncuestaId == id
                                    orderby r.FechaRespuesta descending
                                    select new RespuestaFilaViewModel
                                    {
                                        RespuestaId = r.RespuestaId,
                                        FechaRespuesta = r.FechaRespuesta,
                                        NombreCliente = u.NombreCompleto,
                                        OrdenServicioId = r.OrdenServicioId,
                                        Calificacion = r.Calificacion,
                                        Comentarios = r.Comentarios
                                    })
                                   .Take(50)
                                   .ToListAsync();

            return View(new EncuestaResultadosViewModel
            {
                EncuestaId = encuesta.EncuestaId,
                Titulo = encuesta.Titulo,
                TipoCalificacion = encuesta.TipoCalificacion,
                EstaPublicada = encuesta.EstaPublicada,
                FechaCreacion = encuesta.FechaCreacion,
                Maximo = maximo,
                Total = resumen.Total,
                Promedio = resumen.Promedio,
                PromedioPonderado = resumen.PromedioPonderado,
                Distribucion = distribucion,
                PorServicio = porServicio.OrderByDescending(f => f.Respuestas).ThenBy(f => f.Servicio).ToList(),
                GeneralTotal = generalTotal,
                GeneralPromedio = generalPromedio.HasValue ? (double)generalPromedio.Value : null,
                Respuestas = respuestas
            });
        }

        // =====================================================
        // PONDERACIONES por tipo de servicio — GET / POST
        // =====================================================
        public async Task<IActionResult> Ponderaciones()
        {
            return View(new PonderacionesViewModel { Servicios = await CargarPonderacionesAsync() });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ponderaciones(PonderacionesViewModel modelo)
        {
            if (!ModelState.IsValid)
            {
                return View(modelo);
            }

            await using var transaccion = await _contexto.Database.BeginTransactionAsync();

            foreach (var fila in modelo.Servicios)
            {
                // Crea la fila del servicio si no existe o actualiza su peso
                await _contexto.Database.ExecuteSqlInterpolatedAsync($@"
                    MERGE Encuestas.PonderacionesServicio AS destino
                    USING (SELECT {fila.ServicioId} AS ServicioId, {fila.Peso} AS Peso) AS origen
                        ON destino.ServicioId = origen.ServicioId
                    WHEN MATCHED THEN
                        UPDATE SET Peso = origen.Peso
                    WHEN NOT MATCHED THEN
                        INSERT (ServicioId, Peso) VALUES (origen.ServicioId, origen.Peso);");
            }

            await transaccion.CommitAsync();

            TempData["Exito"] = "Ponderaciones guardadas. Los resultados de las encuestas ya las usan.";
            return RedirectToAction(nameof(Ponderaciones));
        }

        // =====================================================
        // Auxiliares
        // =====================================================
        private async Task<List<PonderacionFila>> CargarPonderacionesAsync()
        {
            var filas = await _contexto.Database.SqlQuery<PonderacionFila>($@"
                SELECT c.ServicioId AS ServicioId,
                       c.Nombre AS Nombre,
                       c.EstaActivo AS EstaActivo,
                       CAST(ISNULL(p.Peso, 1.0) AS DECIMAL(6,2)) AS Peso
                FROM Servicios.CatalogoServicios c
                LEFT JOIN Encuestas.PonderacionesServicio p ON p.ServicioId = c.ServicioId").ToListAsync();

            return filas.OrderByDescending(f => f.EstaActivo).ThenBy(f => f.Nombre).ToList();
        }
    }
}