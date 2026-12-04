using System.ComponentModel.DataAnnotations;
using SistemasDenuncias.Models;

namespace SistemasDenuncias.Api.Dtos;

// ------------------------------------------------------------ DTOs de entrada

/// <summary>Datos para crear una denuncia via API (rol Ciudadano).</summary>
public class CrearDenunciaRequest
{
    [Required(ErrorMessage = "Selecciona una categoria.")]
    [StringLength(60, ErrorMessage = "La categoria no puede superar 60 caracteres.")]
    public string Categoria { get; set; } = string.Empty;

    [Required(ErrorMessage = "Describe el problema.")]
    [StringLength(500, ErrorMessage = "La descripcion no puede superar 500 caracteres.")]
    public string Descripcion { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe la direccion.")]
    [StringLength(180, ErrorMessage = "La direccion no puede superar 180 caracteres.")]
    public string Direccion { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "La direccion automatica no puede superar 300 caracteres.")]
    public string? DireccionAutomatica { get; set; }

    [StringLength(180)]
    public string? Referencia { get; set; }

    [Range(-90, 90)]
    public decimal? Latitud { get; set; }

    [Range(-180, 180)]
    public decimal? Longitud { get; set; }

    public bool CoordenadaAproximada { get; set; } = true;
}

/// <summary>Datos para actualizar una denuncia existente via API.</summary>
public class ActualizarDenunciaRequest
{
    [Required(ErrorMessage = "Describe el problema.")]
    [StringLength(500, ErrorMessage = "La descripcion no puede superar 500 caracteres.")]
    public string Descripcion { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe la direccion.")]
    [StringLength(180, ErrorMessage = "La direccion no puede superar 180 caracteres.")]
    public string Direccion { get; set; } = string.Empty;

    [StringLength(180)]
    public string? Referencia { get; set; }

    [Range(-90, 90)]
    public decimal? Latitud { get; set; }

    [Range(-180, 180)]
    public decimal? Longitud { get; set; }

    public bool CoordenadaAproximada { get; set; } = true;
}

/// <summary>Datos para cambiar el estado de una denuncia via API (solo admins).</summary>
public class CambiarEstadoRequest
{
    [Required(ErrorMessage = "Selecciona un estado.")]
    [StringLength(30)]
    public string Estado { get; set; } = string.Empty;

    [StringLength(20)]
    public string? Prioridad { get; set; }

    [StringLength(80)]
    public string? Departamento { get; set; }

    [StringLength(500)]
    public string? Resultado { get; set; }
}

// ------------------------------------------------------------ DTOs de salida

/// <summary>Respuesta detallada de una denuncia.</summary>
public class DenunciaResponse
{
    public int Id { get; set; }
    public string Ticket { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string? DireccionAutomatica { get; set; }
    public string? Referencia { get; set; }
    public decimal? Latitud { get; set; }
    public decimal? Longitud { get; set; }
    public bool CoordenadaAproximada { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string Prioridad { get; set; } = string.Empty;
    public string? Departamento { get; set; }
    public string? Resultado { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaActualizacion { get; set; }
    public List<HistorialResponse> Historial { get; set; } = new();

    public static DenunciaResponse From(Denuncia d) => new()
    {
        Id = d.Id,
        Ticket = d.Ticket,
        Categoria = d.Categoria,
        Descripcion = d.Descripcion,
        Direccion = d.Direccion,
        DireccionAutomatica = d.DireccionAutomatica,
        Referencia = d.Referencia,
        Latitud = d.Latitud,
        Longitud = d.Longitud,
        CoordenadaAproximada = d.CoordenadaAproximada,
        Estado = d.Estado,
        Prioridad = d.Prioridad,
        Departamento = d.Departamento,
        Resultado = d.Resultado,
        FechaCreacion = d.FechaCreacion,
        FechaActualizacion = d.FechaActualizacion,
        Historial = d.Historial
            .OrderBy(h => h.FechaCambio)
            .Select(HistorialResponse.From)
            .ToList()
    };
}

/// <summary>Item del historial de estados de una denuncia.</summary>
public class HistorialResponse
{
    public string EstadoAnterior { get; set; } = string.Empty;
    public string EstadoNuevo { get; set; } = string.Empty;
    public string? Mensaje { get; set; }
    public DateTime FechaCambio { get; set; }

    public static HistorialResponse From(HistorialEstado h) => new()
    {
        EstadoAnterior = h.EstadoAnterior,
        EstadoNuevo = h.EstadoNuevo,
        Mensaje = h.Mensaje,
        FechaCambio = h.FechaCambio
    };
}

/// <summary>Resumen de denuncia para listas paginadas.</summary>
public class DenunciaResumenResponse
{
    public int Id { get; set; }
    public string Ticket { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public string Prioridad { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string? DireccionAutomatica { get; set; }
    public DateTime FechaCreacion { get; set; }

    public static DenunciaResumenResponse From(Denuncia d) => new()
    {
        Id = d.Id,
        Ticket = d.Ticket,
        Categoria = d.Categoria,
        Estado = d.Estado,
        Prioridad = d.Prioridad,
        Direccion = d.Direccion,
        DireccionAutomatica = d.DireccionAutomatica,
        FechaCreacion = d.FechaCreacion
    };
}

/// <summary>Respuesta paginada de denuncias.</summary>
public class ListaDenunciasResponse
{
    public List<DenunciaResumenResponse> Items { get; set; } = new();
    public int Pagina { get; set; }
    public int Tamano { get; set; }
    public int Total { get; set; }
}

/// <summary>
/// Respuesta liviana del endpoint GET /api/denuncias/estado/{ticket}.
/// Contiene solo los datos necesarios para actualizar la UI del ciudadano
/// (badge de estado, línea de tiempo e indicador de resultado) sin recargar la página.
/// </summary>
public class EstadoTicketResponse
{
    public string Ticket { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    public string? Resultado { get; set; }
    public string? MotivoNegacion { get; set; }
    public List<HistorialItemResponse> Historial { get; set; } = new();
}

/// <summary>Entrada del historial en la respuesta liviana de estado.</summary>
public class HistorialItemResponse
{
    public string Estado { get; set; } = string.Empty;
    public string? Mensaje { get; set; }
    public DateTime Fecha { get; set; }
}
