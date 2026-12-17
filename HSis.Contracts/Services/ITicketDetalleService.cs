#nullable enable
using HSis.Contracts.DTOs;

namespace HSis.Contracts.Services;

public interface ITicketDetalleService
{
    Task<IReadOnlyList<TicketDetalleDto>> ObtenerDetallesTicketAsync(int idTicket, CancellationToken cancellationToken = default);
    Task<TicketDetalleDto?> ObtenerDetallePorIdAsync(int idTicket, int idMaterial, CancellationToken cancellationToken = default);
    Task AgregarMaterialATicketAsync(TicketDetalleDto detalleDto, CancellationToken cancellationToken = default);
    Task ActualizarDetalleTicketAsync(TicketDetalleDto detalleDto, CancellationToken cancellationToken = default);
    Task EliminarMaterialDeTicketAsync(int idTicket, int idMaterial, CancellationToken cancellationToken = default);
    Task<decimal> ObtenerCostoTotalMaterialesTicketAsync(int idTicket, CancellationToken cancellationToken = default);
}
