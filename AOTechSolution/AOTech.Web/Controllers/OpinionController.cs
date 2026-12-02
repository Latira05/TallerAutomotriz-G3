using AOTech.Data.Contexto;
using AOTech.Data.Modelos;
using AOTech.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AOTech.Web.Controllers
{
    // El cliente califica el servicio recibido con la encuesta que esté publicada.
    [Authorize(Roles = "Cliente")]
    public class OpinionController : ControladorConSesion
    {
        public OpinionController(AOTechDbContext contexto) : base(contexto)
        {
        }

        private DbSet<Encuesta> Encuestas => Contexto.Set<Encuesta>();
        private DbSet<RespuestasEncuestum> Respuestas => Contexto.Set<RespuestasEncuestum>();
        private DbSet<OrdenesServicio> Ordenes => Contexto.Set<OrdenesServicio>();

        // =====================================================
        // FORMULARIO
        // =====================================================
        public async Task<IActionResult> Index()
        {
            return View(await ConstruirModeloAsync());
        }

        // =====================================================
        // ENVIAR CALIFICACIÓN
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Enviar(OpinionViewModel enviado)
        {
            var encuesta = await Encuestas.AsNoTracking()
                .Where(e => e.EstaPublicada)
                .OrderByDescending(e => e.FechaCreacion)
                .FirstOrDefaultAsync();

            if (encuesta == null)
            {
                TempData["Error"] = "Ya no hay una encuesta abierta.";
                return RedirectToAction(nameof(Index));
            }

            if (enviado.EncuestaId != encuesta.EncuestaId)
            {
                TempData["Error"] = "La encuesta cambió mientras la llenabas. Vuelve a calificar.";
                return RedirectToAction(nameof(Index));
            }

            var clienteId = await ObtenerClienteActualIdAsync();

            if (clienteId == null)
            {
                TempData["Error"] = "No encontramos tu perfil de cliente. Escríbenos para revisarlo.";
                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
            {
                return View("Index", await ConstruirModeloAsync(enviado));
            }

            var maximo = EscalaCalificacion.Maximo(encuesta.TipoCalificacion);

            if (enviado.Calificacion < 1 || enviado.Calificacion > maximo)
            {
                ModelState.AddModelError(nameof(enviado.Calificacion), $"Elige una calificación de 1 a {maximo}.");
                return View("Index", await ConstruirModeloAsync(enviado));
            }

            // 0 = experiencia general (sin orden); otro valor = una orden finalizada del propio cliente
            int? ordenId = enviado.Objetivo == 0 ? null : enviado.Objetivo;

            if (ordenId.HasValue)
            {
                var ordenValida = await Ordenes.AnyAsync(o =>
                    o.OrdenServicioId == ordenId.Value &&
                    o.ClienteId == clienteId.Value &&
                    o.Estado == "Finalizada");

                if (!ordenValida)
                {
                    ModelState.AddModelError(nameof(enviado.Objetivo), "Esa orden no está disponible para calificar.");
                    return View("Index", await ConstruirModeloAsync(enviado));
                }
            }

            var yaCalificado = await Respuestas.AnyAsync(r =>
                r.EncuestaId == encuesta.EncuestaId &&
                r.ClienteId == clienteId.Value &&
                r.OrdenServicioId == ordenId);

            if (yaCalificado)
            {
                ModelState.AddModelError(nameof(enviado.Objetivo), "Ya calificaste esto. Gracias.");
                return View("Index", await ConstruirModeloAsync(enviado));
            }

            Respuestas.Add(new RespuestasEncuestum
            {
                EncuestaId = encuesta.EncuestaId,
                ClienteId = clienteId.Value,
                OrdenServicioId = ordenId,
                Calificacion = enviado.Calificacion!.Value,
                Comentarios = string.IsNullOrWhiteSpace(enviado.Comentarios) ? null : enviado.Comentarios.Trim(),
                FechaRespuesta = DateTime.Now
            });

            try
            {
                await Contexto.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Casi seguro: se envió dos veces y ya existe la respuesta (restricción única en la base)
                TempData["Error"] = "Tu calificación ya estaba registrada.";
                return RedirectToAction(nameof(Index));
            }

            TempData["Exito"] = "Gracias por tu calificación. Nos ayuda a mejorar el servicio.";
            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // Auxiliares
        // =====================================================
        // Arma la pantalla: encuesta activa + lo que este cliente todavía puede calificar
        private async Task<OpinionViewModel> ConstruirModeloAsync(OpinionViewModel? enviado = null)
        {
            var modelo = enviado ?? new OpinionViewModel();

            var encuesta = await Encuestas.AsNoTracking()
                .Where(e => e.EstaPublicada)
                .OrderByDescending(e => e.FechaCreacion)
                .FirstOrDefaultAsync();

            if (encuesta == null)
            {
                modelo.HayEncuesta = false;
                return modelo;
            }

            modelo.HayEncuesta = true;
            modelo.EncuestaId = encuesta.EncuestaId;
            modelo.Titulo = encuesta.Titulo;
            modelo.TipoCalificacion = encuesta.TipoCalificacion;
            modelo.Opciones = new List<OpcionEvaluar>();

            var clienteId = await ObtenerClienteActualIdAsync();

            if (clienteId == null)
            {
                modelo.SinPerfilCliente = true;
                return modelo;
            }

            // Lo que este cliente ya calificó en esta encuesta (null = experiencia general)
            var respondidas = await Respuestas.AsNoTracking()
                .Where(r => r.EncuestaId == encuesta.EncuestaId && r.ClienteId == clienteId.Value)
                .Select(r => r.OrdenServicioId)
                .ToListAsync();

            if (!respondidas.Contains(null))
            {
                modelo.Opciones.Add(new OpcionEvaluar { Valor = 0, Etiqueta = "Mi experiencia general en el taller" });
            }

            var ordenes = await Ordenes.AsNoTracking()
                .Where(o => o.ClienteId == clienteId.Value && o.Estado == "Finalizada")
                .OrderByDescending(o => o.FechaIngreso)
                .Select(o => new { o.OrdenServicioId, o.Descripcion, o.FechaIngreso })
                .ToListAsync();

            foreach (var orden in ordenes.Where(o => !respondidas.Contains(o.OrdenServicioId)))
            {
                var detalle = string.IsNullOrWhiteSpace(orden.Descripcion)
                    ? ""
                    : " - " + (orden.Descripcion.Length > 50 ? orden.Descripcion[..50] + "…" : orden.Descripcion);

                modelo.Opciones.Add(new OpcionEvaluar
                {
                    Valor = orden.OrdenServicioId,
                    Etiqueta = $"Orden #{orden.OrdenServicioId:D4} del {orden.FechaIngreso:dd/MM/yyyy}{detalle}"
                });
            }

            modelo.YaRespondioTodo = modelo.Opciones.Count == 0;
            return modelo;
        }
    }
}