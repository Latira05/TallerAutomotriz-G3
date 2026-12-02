using System.ComponentModel.DataAnnotations;

namespace AOTech.Web.Models;

public class OpinionViewModel
{
    public int EncuestaId { get; set; }

    // Son solo para mostrar. Se declaran como string? para que no se exijan al enviar el formulario.
    public string? Titulo { get; set; }
    public string? TipoCalificacion { get; set; }

    public int Maximo => EscalaCalificacion.Maximo(TipoCalificacion);
    public bool EsEstrellas => TipoCalificacion == EscalaCalificacion.Estrellas;

    // Estado de la pantalla
    public bool HayEncuesta { get; set; }
    public bool SinPerfilCliente { get; set; }
    public bool YaRespondioTodo { get; set; }
    public List<OpcionEvaluar> Opciones { get; set; } = new();

    // Lo que el cliente llena
    [Required(ErrorMessage = "Elige qué quieres calificar.")]
    [Display(Name = "¿Qué quieres calificar?")]
    public int? Objetivo { get; set; }          // 0 = experiencia general; otro valor = Id de una orden finalizada

    [Required(ErrorMessage = "Elige una calificación.")]
    [Display(Name = "Tu calificación")]
    public int? Calificacion { get; set; }

    [StringLength(500, ErrorMessage = "El comentario puede tener hasta 500 caracteres.")]
    [Display(Name = "Comentario (opcional)")]
    public string? Comentarios { get; set; }
}

public class OpcionEvaluar
{
    public int Valor { get; set; }
    public string Etiqueta { get; set; } = string.Empty;
}