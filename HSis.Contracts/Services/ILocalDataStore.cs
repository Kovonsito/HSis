#nullable enable
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface ILocalDataStore
{
    Task InicializarAsync(CancellationToken cancellationToken = default);

    // Outbox
    Task<Guid> EncolarOperacionAsync(
        string tipo,
        string ruta,
        string metodo,
        string payloadJson,
        string? tempId = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OperacionOutboxDto>> ObtenerOperacionesPendientesAsync(CancellationToken cancellationToken = default);
    Task MarcarOperacionSincronizadaAsync(Guid idOperacion, int? idReal = null, CancellationToken cancellationToken = default);
    Task MarcarOperacionFallidaAsync(Guid idOperacion, string error, CancellationToken cancellationToken = default);
    Task<int> ObtenerConteoPendientesAsync(CancellationToken cancellationToken = default);

    // Cache Tickets
    Task GuardarTicketsCacheAsync(IReadOnlyCollection<TicketDto> tickets, CancellationToken cancellationToken = default);
    Task GuardarTicketIndividualCacheAsync(TicketDto ticket, bool esOffline = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> ObtenerTicketsCacheAsync(
        int? idUsuario = null,
        int? idTecnico = null,
        string? estatus = null,
        CancellationToken cancellationToken = default);
    Task<TicketDto?> ObtenerTicketCachePorIdAsync(int idTicket, CancellationToken cancellationToken = default);
    Task ActualizarEstatusTicketCacheAsync(int idTicket, string nuevoEstatus, CancellationToken cancellationToken = default);

    // Cache Catálogos
    Task GuardarCatalogoCacheAsync(
        string tipoCatalogo,
        IReadOnlyCollection<CatalogoItemDto> items,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CatalogoItemDto>> ObtenerCatalogoCacheAsync(
        string tipoCatalogo,
        CancellationToken cancellationToken = default);
}
