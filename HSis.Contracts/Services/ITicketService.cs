#nullable enable
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface ITicketService
{
    // Consultas (Queries)
    Task<IReadOnlyList<TicketDto>> ObtenerTicketsAsync(CancellationToken cancellationToken = default);
    Task<TicketDto?> ObtenerTicketPorIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> ObtenerTicketsPorSLAAsync(bool esUrgente, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> ObtenerTicketsPorEstatusAsync(string estatus, CancellationToken cancellationToken = default);
    Task<int> ObtenerCountTicketsPorSLAAsync(bool esUrgente, CancellationToken cancellationToken = default);
    Task<int> ObtenerCountTicketsPorEstatusAsync(string estatus, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<HistorialCambiosDto>> ObtenerHistorialPorTicketAsync(int idTicket, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> ObtenerTicketsPorUsuarioAsync(int idUsuario, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> ObtenerTicketsAsignadosATecnicoAsync(int idTecnico, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> ObtenerTicketsCerradosPorTecnicoAsync(int idTecnico, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> ObtenerTicketsDisponiblesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> ObtenerTicketsFiltradosAsync(TicketFilterDto filtros, CancellationToken cancellationToken = default);
    Task<PaginatedResultDto<TicketDto>> ObtenerTicketsFiltradosPaginadosAsync(
        TicketFilterDto filtros,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    // Comandos (Commands)
    Task<TicketDto> CrearTicketAsync(TicketCreateDto ticketDto, CancellationToken cancellationToken = default);
    Task ActualizarTicketAsync(TicketUpdateDto ticketDto, CancellationToken cancellationToken = default);
    Task<bool> RegistrarCalificacionAsync(int idTicket, int calificacion, string? comentario, CancellationToken cancellationToken = default);

    // KPIs e Indicadores
    Task<DashboardResumenDto> ObtenerResumenDashboardAsync(
        int? idTecnico = null,
        DateTime? fechaInicio = null,
        DateTime? fechaFin = null,
        CancellationToken cancellationToken = default);
    Task<IndicadoresTecnicoDto> ObtenerIndicadoresTecnicoAsync(int idTecnico, CancellationToken cancellationToken = default);
    Task<ResumenClienteDto> ObtenerResumenClienteAsync(int idUsuario, CancellationToken cancellationToken = default);
    Task<ReporteKpisDto> ObtenerReporteKpisAsync(DateTime inicio, DateTime fin, CancellationToken cancellationToken = default);
    Task<double> ObtenerPromedioCalificacionTecnicoAsync(int idTecnico, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketDto>> ObtenerFeedbackTecnicoAsync(int idTecnico, CancellationToken cancellationToken = default);
}
