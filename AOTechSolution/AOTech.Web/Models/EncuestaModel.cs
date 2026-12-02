using System.ComponentModel.DataAnnotations;

namespace AOTech.Web.Models;

// Escalas de calificación disponibles
public static class EscalaCalificacion
{
    public const string Estrellas = "Estrellas";
    public const string Numerica = "Numerica";

    public static readonly string[] Validas = { Estrellas, Numerica };

    public static int Maximo(string? tipo) => tipo == Estrellas ? 5 : 10;

    public static string Descripcion(string? tipo) =>
        tipo == Estrellas ? "Estrellas (1 a 5)" : "Escala numérica (1 a 10)";
}

// ---------- Historial ----------
public class EncuestaListaViewModel
{
    public int EncuestaId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string TipoCalificacion { get; set; } = string.Empty;
    public bool EstaPublicada { get; set; }
    public DateTime FechaCreacion { get; set; }
    public int TotalRespuestas { get; set; }
    public decimal? Promedio { get; set; }

    public int Maximo => EscalaCalificacion.Maximo(TipoCalificacion);
}

// ---------- Crear / editar ----------
public class EncuestaFormViewModel
{
    public int EncuestaId { get; set; }

    [Required(ErrorMessage = "Escribe el título de la encuesta.")]
    [StringLength(150)]
    [Display(Name = "Título")]
    public string Titulo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Elige el tipo de calificación.")]
    [Display(Name = "Tipo de calificación")]
    public string TipoCalificacion { get; set; } = EscalaCalificacion.Estrellas;

    // Si la encuesta ya tiene respuestas, el tipo no se puede cambiar
    public bool TipoBloqueado { get; set; }
}

// ---------- Resultados ----------
// Filas que llegan directo de consultas SQL (los nombres coinciden con las columnas)
public class ResumenFila
{
    public int Total { get; set; }
    public double? Promedio { get; set; }
    public double? PromedioPonderado { get; set; }
}

public class ServicioResultadoFila
{
    public int ServicioId { get; set; }
    public string Servicio { get; set; } = string.Empty;
    public decimal Peso { get; set; }
    public int Respuestas { get; set; }
    public double Promedio { get; set; }
}

public class DistribucionItem
{
    public int Valor { get; set; }
    public int Cantidad { get; set; }
    public double Porcentaje { get; set; }
}

public class RespuestaFilaViewModel
{
    public int RespuestaId { get; set; }
    public DateTime FechaRespuesta { get; set; }
    public string NombreCliente { get; set; } = string.Empty;
    public int? OrdenServicioId { get; set; }
    public decimal Calificacion { get; set; }
    public string? Comentarios { get; set; }
}

public class EncuestaResultadosViewModel
{
    public int EncuestaId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string TipoCalificacion { get; set; } = string.Empty;
    public bool EstaPublicada { get; set; }
    public DateTime FechaCreacion { get; set; }
    public int Maximo { get; set; }

    public int Total { get; set; }
    public double? Promedio { get; set; }
    public double? PromedioPonderado { get; set; }

    public double? SatisfaccionPct => Promedio.HasValue && Maximo > 0 ? Promedio.Value / Maximo * 100 : null;
    public double? SatisfaccionPonderadaPct => PromedioPonderado.HasValue && Maximo > 0 ? PromedioPonderado.Value / Maximo * 100 : null;

    public List<DistribucionItem> Distribucion { get; set; } = new();
    public List<ServicioResultadoFila> PorServicio { get; set; } = new();

    // Respuestas sin orden de servicio (experiencia general)
    public int GeneralTotal { get; set; }
    public double? GeneralPromedio { get; set; }

    public List<RespuestaFilaViewModel> Respuestas { get; set; } = new();
}

// ---------- Ponderaciones ----------
public class PonderacionFila
{
    public int ServicioId { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public bool EstaActivo { get; set; }

    [Range(0.1, 10, ErrorMessage = "El peso debe estar entre 0.1 y 10.")]
    public decimal Peso { get; set; }
}

public class PonderacionesViewModel
{
    public List<PonderacionFila> Servicios { get; set; } = new();
}