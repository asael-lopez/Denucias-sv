using Microsoft.AspNetCore.Http;
using SistemasDenuncias.Models;
using SistemasDenuncias.ViewModels;

namespace SistemasDenuncias.Services;

public interface IDenunciaService
{
    Task<Denuncia?> CrearCiudadanoAsync(int ciudadanoId, CrearDenunciaViewModel vm, IFormFile? foto);
    Task<Denuncia?> CrearAdministradorAsync(int administradorId, CrearDenunciaViewModel vm, IFormFile? foto);
    Task<ListaDenunciasViewModel> ListarCiudadanoAsync(int ciudadanoId, string? busqueda, string? estado, string? categoria, int pagina, int tamano);
    Task<HomeCiudadanoViewModel> HomeCiudadanoAsync(int ciudadanoId, string? ticketBuscado);
    Task<ListaDenunciasViewModel> ListarAdministradorAsync(int? administradorId, bool esGeneral, string? categoriaArea, string? busqueda, string? estado, string? categoria, string? prioridad, DateTime? fecha, int pagina, int tamano);
    Task<Denuncia?> ObtenerPorIdAsync(int id, int? ciudadanoId, int? administradorId, bool esGeneral, string? categoriaArea);
    Task<Denuncia?> ObtenerPorTicketAsync(string ticket, int? ciudadanoId, int? administradorId, bool esGeneral, string? categoriaArea);
    Task<bool> CambiarEstadoAsync(int id, CambiarEstadoDenunciaViewModel vm, int administradorId, bool esGeneral, string? categoriaArea);
    Task<bool> DerivarAsync(int id, string departamento, int administradorId, bool esGeneral, string? categoriaArea);
    Task<bool> MarcarDuplicadoAsync(int duplicadaId, int originalId, int administradorId, bool esGeneral, string? categoriaArea);
    Task<EstadisticasDenunciasViewModel> EstadisticasAsync(bool esGeneral, string? categoriaArea);
    Task<ReportesViewModel> ReportesAsync(bool esGeneral, string? categoriaArea);
    Task<IReadOnlyList<Denuncia>> MapaAsync(bool esGeneral, string? categoriaArea);
    Task<IReadOnlyList<Denuncia>> DuplicadosPendientesAsync(bool esGeneral, string? categoriaArea);

    /// <summary>Actualiza los datos de una denuncia (descripcion, direccion, coordenadas).
    /// El ciudadano solo puede actualizar mientras este en estado Recibido.
    /// Devuelve null si no existe o no tiene permiso; lanza ConflictException si el ciudadano
    /// intenta editar fuera del estado inicial.</summary>
    Task<Denuncia?> ActualizarAsync(
        int id,
        string descripcion,
        string direccion,
        string? referencia,
        decimal? latitud,
        decimal? longitud,
        bool coordenadaAproximada,
        int? ciudadanoId,
        int? administradorId,
        bool esGeneral,
        string? categoriaArea,
        CancellationToken ct = default);

    /// <summary>Elimina una denuncia y sus datos relacionados. Solo AdminGeneral.
    /// Devuelve false si no existe o no tiene permiso.</summary>
    Task<bool> EliminarAsync(
        int id,
        int administradorId,
        bool esGeneral,
        string? categoriaArea,
        CancellationToken ct = default);
}
