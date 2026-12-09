namespace AOTech.Web.Models;

// Datos del taller. Se leen de la sección "Taller" de appsettings.json,
// así se editan sin tocar código (y en el servidor se pueden definir como variables).
public class TallerInfo
{
    public string Nombre { get; set; } = "A.O Tech";
    public string Eslogan { get; set; } = "Mantenimiento claro para tu vehículo.";
    public string Descripcion { get; set; } = "Diagnóstico, mantenimiento y reparación, con seguimiento de cada orden de servicio.";
    public string Telefono { get; set; } = "";
    public string WhatsApp { get; set; } = "";          
    public string Correo { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string MapaEmbedUrl { get; set; } = "";      // opcional: el src del iframe de Google Maps
    public string Latitud { get; set; } = "";           // opcional: ej. 9.993473 (para el botón "Cómo llegar")
    public string Longitud { get; set; } = "";          // opcional: ej. -84.111321
    public string Facebook { get; set; } = "";
    public string Instagram { get; set; } = "";
    public string Moneda { get; set; } = "$";
    public List<string> Horario { get; set; } = new();
    public List<string> Fotos { get; set; } = new();     // rutas como /img/taller/fachada.jpg

    // ----- Enlaces calculados (no se leen de la configuración) -----

    public string TelefonoLink =>
        new string(Telefono.Where(c => char.IsDigit(c) || c == '+').ToArray());

    public string UrlWhatsApp =>
        string.IsNullOrWhiteSpace(WhatsApp)
            ? ""
            : "https://wa.me/" + new string(WhatsApp.Where(char.IsDigit).ToArray());

    // Si no se define MapaEmbedUrl, se arma el mapa a partir de la dirección
    public string UrlMapaEmbed =>
        !string.IsNullOrWhiteSpace(MapaEmbedUrl) ? MapaEmbedUrl
        : !string.IsNullOrWhiteSpace(Direccion) ? "https://www.google.com/maps?q=" + Uri.EscapeDataString(Direccion) + "&output=embed"
        : "";

    // Prioridad: coordenadas (exactas) > dirección escrita. Con coordenadas, Maps abre el punto exacto.
    public string UrlComoLlegar
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Latitud) && !string.IsNullOrWhiteSpace(Longitud))
            {
                return "https://www.google.com/maps/dir/?api=1&destination="
                    + Uri.EscapeDataString(Latitud.Trim() + "," + Longitud.Trim());
            }

            return string.IsNullOrWhiteSpace(Direccion)
                ? ""
                : "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(Direccion);
        }
    }
}

public class InicioViewModel
{
    public TallerInfo Taller { get; set; } = new();
    public List<CursoPublicoViewModel> Cursos { get; set; } = new();
    public EncuestaActivaResumen? EncuestaActiva { get; set; }
    public bool EstaAutenticado { get; set; }
    public bool EsCliente { get; set; }
}

public class CursoPublicoViewModel
{
    public int CursoId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public List<VideoPublicoViewModel> Videos { get; set; } = new();
}

// Ojo: aquí NO va la dirección del video. Solo se entrega cuando el acceso está validado.
public class VideoPublicoViewModel
{
    public int VideoId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public decimal Precio { get; set; }
    public int? DuracionMinutos { get; set; }
    public bool Comprado { get; set; }

    public bool Gratis => Precio <= 0;
    public bool PuedeVer => Gratis || Comprado;
}

public class EncuestaActivaResumen
{
    public int EncuestaId { get; set; }
    public string Titulo { get; set; } = string.Empty;
}

public class VerVideoViewModel
{
    public string Titulo { get; set; } = string.Empty;
    public string CursoTitulo { get; set; } = string.Empty;
    public string Tipo { get; set; } = "iframe";     // "iframe" | "video" | "invalido"
    public string Url { get; set; } = string.Empty;
    public int? DuracionMinutos { get; set; }
}