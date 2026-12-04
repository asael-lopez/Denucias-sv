using SistemasDenuncias.Models;

namespace SistemasDenuncias.ViewModels;

public record PaginacionViewModel(int Pagina, int Tamano, int Total);

public class ListaDenunciasViewModel
{
    public IReadOnlyList<Denuncia> Denuncias { get; set; } = Array.Empty<Denuncia>();
    public PaginacionViewModel Paginacion { get; set; } = new(1, 10, 0);
    public string? Busqueda { get; set; }
    public string? Estado { get; set; }
    public string? Categoria { get; set; }
    public IReadOnlyList<string> Categorias { get; set; } = Array.Empty<string>();
    public string? Prioridad { get; set; }
    public DateTime? Fecha { get; set; }
}

public class EstadisticasDenunciasViewModel
{
    public int Total { get; set; }
    public int SuperUrgentes { get; set; }
    public int EnProceso { get; set; }
    public int Finalizadas { get; set; }
    public int Enviadas { get; set; }
}

/// <summary>Panel de administración: estadísticas + denuncias recientes filtrables.</summary>
public class DashboardAdminViewModel
{
    public EstadisticasDenunciasViewModel Estadisticas { get; set; } = new();
    public ListaDenunciasViewModel Recientes { get; set; } = new();
}

/// <summary>Una serie temporal de denuncias por período (etiquetas + valores).</summary>
public class ReportePeriodo
{
    public IReadOnlyList<string> Etiquetas { get; set; } = Array.Empty<string>();
    public IReadOnlyList<int> Recibidas { get; set; } = Array.Empty<int>();
    public IReadOnlyList<int> Finalizadas { get; set; } = Array.Empty<int>();
}

/// <summary>Conteo de denuncias por estado con su porcentaje del total.</summary>
public class ConteoEstadoReporte
{
    public string Estado { get; set; } = string.Empty;
    public int Cantidad { get; set; }
    public int Porcentaje { get; set; }
}

/// <summary>Datos de la pantalla de reportes (todo desde la base de datos).</summary>
public class ReportesViewModel
{
    public EstadisticasDenunciasViewModel Estadisticas { get; set; } = new();
    public IReadOnlyList<string> TiposEtiquetas { get; set; } = Array.Empty<string>();
    public IReadOnlyList<int> TiposValores { get; set; } = Array.Empty<int>();
    public IReadOnlyList<ConteoEstadoReporte> Estados { get; set; } = Array.Empty<ConteoEstadoReporte>();
    public ReportePeriodo Semana { get; set; } = new();
    public ReportePeriodo Mes { get; set; } = new();
    public ReportePeriodo Anio { get; set; } = new();
}

public class ReporteDuplicadoViewModel
{
    public int Id { get; set; }
    public string Ticket { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string Prioridad { get; set; } = "";
    public string FechaRelativa { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string? DireccionAutomatica { get; set; }
    public string Descripcion { get; set; } = "";
    public string? FotoEvidencia { get; set; }
}

public class DuplicadosViewModel
{
    public ParDuplicado? Par { get; set; }
    public ReporteDuplicadoViewModel? Reporte1 { get; set; }
    public ReporteDuplicadoViewModel? Reporte2 { get; set; }
    public int Pendientes { get; set; }
    public int Puntaje { get; set; }
    public string NivelCoincidencia { get; set; } = "";
    public double DistanciaMetros { get; set; }
}

public class NotificacionesViewModel
{
    public IReadOnlyList<Notificacion> Elementos { get; set; } = Array.Empty<Notificacion>();
    public PaginacionViewModel Paginacion { get; set; } = new(1, 10, 0);
}

/// <summary>Datos de la pantalla de inicio del ciudadano (todo desde la base de datos).</summary>
public class HomeCiudadanoViewModel
{
    /// <summary>Últimas denuncias reales del ciudadano (máximo 5).</summary>
    public IReadOnlyList<Denuncia> Recientes { get; set; } = Array.Empty<Denuncia>();

    /// <summary>Denuncias finalizadas en los últimos 7 días (dato real, no inventado).</summary>
    public int ResueltosUltimaSemana { get; set; }

    /// <summary>Ticket tecleado por el ciudadano (para repoblar el buscador).</summary>
    public string? BusquedaTicket { get; set; }

    /// <summary>Mensaje de error si el ticket consultado no existe o no pertenece al ciudadano.</summary>
    public string? ErrorTicket { get; set; }

    /// <summary>Ticket encontrado; el controlador redirige a /estado/{ticket}.</summary>
    public string? TicketEncontrado { get; set; }
}
